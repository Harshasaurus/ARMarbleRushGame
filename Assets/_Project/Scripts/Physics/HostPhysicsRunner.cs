using System;
using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarbleCraft.Physics
{
    /// <summary>Host-authoritative isolated 50 Hz PhysicsScene simulator at canonical (0,0,0) scale 1.0.</summary>
    public sealed class HostPhysicsRunner : IDisposable
    {
        public const float FixedStepDt = 0.02f;
        public const float FinishPlaneX = 14.5f;
        public const float FinishMinZ = 3.8f;
        public const float FinishMaxZ = 6.0f;
        public const float FinishMaxY = 2.2f;
        public const float PhotoFinishTieToleranceSec = 0.0001f;

        private static int s_nextSceneId;

        private readonly Scene _simScene;
        private readonly PhysicsScene _physicsScene;
        private readonly PhysicsMaterial _acrylicMaterial;
        private readonly float _canonicalGravity;
        private readonly List<GameObject> _bakedObjects = new List<GameObject>(64);
        private readonly List<BoosterVolume> _boosters = new List<BoosterVolume>(16);
        private readonly List<JumpSpringVolume> _jumpSprings = new List<JumpSpringVolume>(16);
        private readonly List<GelSlowVolume> _gelSlows = new List<GelSlowVolume>(16);
        private readonly List<SplitterPaddle> _splitters = new List<SplitterPaddle>(16);
        private readonly List<CheckpointGateVolume> _checkpoints = new List<CheckpointGateVolume>(16);
        private readonly List<PortalLinkVolume> _portals = new List<PortalLinkVolume>(16);
        private readonly List<PlacedPieceRecord> _portalRecords = new List<PlacedPieceRecord>(16);
        private readonly HashSet<int> _flatDeckColliderIds = new HashSet<int>();
        private readonly HashSet<int> _loopMeshColliderIds = new HashSet<int>();
        private readonly List<Vector3> _loopEntryPoints = new List<Vector3>(8);
        private readonly MarbleBody[] _marbles = new MarbleBody[4];
        private readonly FinishCrossEvent[] _finishOrder = new FinishCrossEvent[4];
        private readonly Action<PhysicsScene, NativeArray<ModifiableContactPair>> _contactModifyHandler;

        private GameObject _arenaFloor;
        private GameObject _startChutesRoot;
        private int _activeMarbleCount;
        private int _finishedCount;
        private float _raceElapsedSec;
        private bool _disposed;

        /// <summary>Total elapsed canonical simulation time in seconds.</summary>
        public float ElapsedRaceTimeSec => _raceElapsedSec;

        /// <summary>Number of marbles currently spawned in the physics scene.</summary>
        public int ActiveMarbleCount => _activeMarbleCount;

        /// <summary>Number of marbles that have crossed Finish.</summary>
        public int FinishedCount => _finishedCount;

        /// <summary>Winning slot once at least one marble finishes (0 = none or Photo-Finish Draw).</summary>
        public byte WinningOwnerSlot { get; private set; }

        /// <summary>True if top two finishers crossed within 0.0001 s Photo-Finish tolerance.</summary>
        public bool IsPhotoFinishDraw { get; private set; }

        /// <summary>Raised whenever a marble finishes.</summary>
        public event Action<FinishCrossEvent> MarbleFinished;

        /// <summary>Creates an isolated LocalPhysicsMode.Physics3D simulation world.</summary>
        public HostPhysicsRunner(float canonicalGravity = -14.0f)
        {
            _canonicalGravity = canonicalGravity;
            UnityEngine.Physics.defaultContactOffset = 0.004f;
            _acrylicMaterial = CanonicalPhysicsMaterial.CreateAcrylic();

            int id = ++s_nextSceneId;
            _simScene = SceneManager.CreateScene($"MarbleCraft_SimPhysics_{id}", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            _physicsScene = _simScene.GetPhysicsScene();
            _contactModifyHandler = OnContactModify;
            UnityEngine.Physics.ContactModifyEvent += _contactModifyHandler;

            CreateSafetyFloor();
            CreateStartChutes();
        }

        /// <summary>Rebuilds static piece colliders in the isolated physics scene from a TrackData snapshot.</summary>
        public void BakeTrack(PieceRegistrySO registry, PlacedPieceRecord[] pieces, int pieceCount)
        {
            ClearBakedObjects();

            if (registry == null || registry.Pieces == null || pieces == null)
            {
                return;
            }

            for (int i = 0; i < pieceCount; i++)
            {
                PlacedPieceRecord rec = pieces[i];
                if (rec.PaletteIndex >= registry.Pieces.Length)
                {
                    continue;
                }

                PieceDefinitionSO def = registry.Pieces[rec.PaletteIndex];
                if (def == null || def.PhysicsColliderPrefab == null)
                {
                    continue;
                }

                Vector3 simPos = new Vector3(rec.X + 0.5f, rec.Y, rec.Z + 0.5f);
                Quaternion simRot = Quaternion.Euler(0f, rec.RotStepsY * 90f, 0f);
                GameObject instance = UnityEngine.Object.Instantiate(def.PhysicsColliderPrefab, simPos, simRot);
                SceneManager.MoveGameObjectToScene(instance, _simScene);

                Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
                bool isLoop = def.PieceId == "loop_360";
                if (isLoop)
                {
                    _loopEntryPoints.Add(instance.transform.TransformPoint(new Vector3(-0.50f, 0.05f, 0f)));
                }

                for (int c = 0; c < colliders.Length; c++)
                {
                    if (!colliders[c].isTrigger)
                    {
                        if (colliders[c].sharedMaterial == null)
                        {
                            colliders[c].sharedMaterial = _acrylicMaterial;
                        }

                        if (!isLoop && colliders[c].name == "Deck")
                        {
                            _flatDeckColliderIds.Add(colliders[c].GetInstanceID());
                        }
                        else if (isLoop && colliders[c].name == "LoopTrackMesh")
                        {
                            _loopMeshColliderIds.Add(colliders[c].GetInstanceID());
                        }
                    }
                }

                RegisterTriggerVolumes(instance, rec);
                _bakedObjects.Add(instance);
            }

            PairPortals();
        }

        /// <summary>Spawns canonical Start Gate marbles matching Solo/Duel/SharedChaos settings.</summary>
        public void SpawnRaceMarbles(GameMode mode)
        {
            ClearMarbles();
            ResetRaceTriggers();
            _raceElapsedSec = 0f;
            _finishedCount = 0;
            WinningOwnerSlot = 0;
            IsPhotoFinishDraw = false;

            SpawnMarble(0, 1, new Vector3(0.5f, 6.26f, 2.5f), new Vector3(2.2f, 0f, 0f));

            if (mode != GameMode.SoloPuzzle)
            {
                SpawnMarble(1, 2, new Vector3(0.5f, 6.26f, 7.5f), new Vector3(2.2f, 0f, 0f));
            }
        }

        /// <summary>Spawns a deterministic marble at an exact canonical sim position and velocity (used by tests/editor).</summary>
        public MarbleBody SpawnTestMarble(byte marbleId, byte ownerSlot, Vector3 simPos, Vector3 initialVel)
        {
            if (marbleId >= _marbles.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(marbleId));
            }

            if (_marbles[marbleId] != null)
            {
                UnityEngine.Object.DestroyImmediate(_marbles[marbleId].gameObject);
                _marbles[marbleId] = null;
            }

            var go = new GameObject($"SimMarble_{marbleId}");
            SceneManager.MoveGameObjectToScene(go, _simScene);
            go.AddComponent<SphereCollider>();
            go.AddComponent<Rigidbody>();
            MarbleBody body = go.AddComponent<MarbleBody>();
            body.Configure(marbleId, ownerSlot, simPos, initialVel, _acrylicMaterial);

            _marbles[marbleId] = body;
            RecountActiveMarbles();
            return body;
        }

        /// <summary>Advances the isolated PhysicsScene by one fixed step (default 0.02 s = 50 Hz).</summary>
        public void Step(float fixedDt = FixedStepDt)
        {
            if (_disposed)
            {
                return;
            }

            Vector3 prevGravity = UnityEngine.Physics.gravity;
            UnityEngine.Physics.gravity = new Vector3(0f, _canonicalGravity, 0f);

            try
            {
                StepTriggers();

                for (int i = 0; i < _marbles.Length; i++)
                {
                    if (_marbles[i] != null)
                    {
                        _marbles[i].CapturePreStep();
                    }
                }

                _physicsScene.Simulate(fixedDt);
                _raceElapsedSec += fixedDt;

                for (int i = 0; i < _marbles.Length; i++)
                {
                    MarbleBody marble = _marbles[i];
                    if (marble == null || marble.IsFinished)
                    {
                        continue;
                    }

                    EvaluateFinishCrossing(marble, fixedDt);
                    if (!marble.IsFinished)
                    {
                        marble.StepFailsafe(fixedDt);
                    }
                }
            }
            finally
            {
                UnityEngine.Physics.gravity = prevGravity;
            }
        }

        /// <summary>Copies active marble snapshots into buffer without allocating memory.</summary>
        public int CopySnapshotsTo(MarbleSnapshot[] buffer)
        {
            int written = 0;
            for (int i = 0; i < _marbles.Length && written < buffer.Length; i++)
            {
                if (_marbles[i] != null)
                {
                    buffer[written++] = _marbles[i].ToSnapshot();
                }
            }

            return written;
        }

        /// <summary>Determines winner or closest-X progress winner if race timed out.</summary>
        public byte ResolveWinnerSlotOnTimeout()
        {
            if (_finishedCount > 0)
            {
                return WinningOwnerSlot;
            }

            float bestX = -1f;
            byte bestOwner = 0;
            for (int i = 0; i < _marbles.Length; i++)
            {
                MarbleBody m = _marbles[i];
                if (m == null)
                {
                    continue;
                }

                float x = m.Body.position.x;
                if (x > bestX)
                {
                    bestX = x;
                    bestOwner = m.OwnerSlot;
                }
                else if (Mathf.Abs(x - bestX) < 0.01f)
                {
                    bestOwner = 0;
                }
            }

            return bestOwner;
        }

        /// <summary>Removes baked geometry and simulation marbles.</summary>
        public void ClearAll()
        {
            ClearMarbles();
            ClearBakedObjects();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            UnityEngine.Physics.ContactModifyEvent -= _contactModifyHandler;
            ClearAll();
            if (_arenaFloor != null)
            {
                UnityEngine.Object.DestroyImmediate(_arenaFloor);
                _arenaFloor = null;
            }

            if (_startChutesRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_startChutesRoot);
                _startChutesRoot = null;
            }

            if (_simScene.IsValid() && _simScene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(_simScene);
            }
        }

        private MarbleBody SpawnMarble(byte marbleId, byte ownerSlot, Vector3 simPos, Vector3 initialVel)
            => SpawnTestMarble(marbleId, ownerSlot, simPos, initialVel);

        private void EvaluateFinishCrossing(MarbleBody marble, float fixedDt)
        {
            Vector3 prev = marble.PrevPosition;
            Vector3 curr = marble.Body.position;
            if (curr.x < FinishPlaneX || curr.y > FinishMaxY || curr.z < FinishMinZ || curr.z > FinishMaxZ)
            {
                return;
            }

            float dx = curr.x - prev.x;
            float tFrac = dx > 0.00001f ? Mathf.Clamp01((FinishPlaneX - prev.x) / dx) : 1f;
            float crossTime = (_raceElapsedSec - fixedDt) + tFrac * fixedDt;

            marble.MarkFinished(crossTime);
            var evt = new FinishCrossEvent(marble.MarbleId, marble.OwnerSlot, crossTime);
            if (_finishedCount < _finishOrder.Length)
            {
                _finishOrder[_finishedCount++] = evt;
            }

            UpdateWinnerFromFinishOrder();
            MarbleFinished?.Invoke(evt);
        }

        private void UpdateWinnerFromFinishOrder()
        {
            if (_finishedCount == 0)
            {
                return;
            }

            if (_finishedCount == 1)
            {
                WinningOwnerSlot = _finishOrder[0].OwnerSlot;
                IsPhotoFinishDraw = false;
                return;
            }

            FinishCrossEvent first = _finishOrder[0];
            FinishCrossEvent second = _finishOrder[1];
            for (int i = 0; i < _finishedCount; i++)
            {
                if (_finishOrder[i].FinishTimeSec < first.FinishTimeSec)
                {
                    second = first;
                    first = _finishOrder[i];
                }
                else if (i > 0 && _finishOrder[i].FinishTimeSec < second.FinishTimeSec)
                {
                    second = _finishOrder[i];
                }
            }

            if (Mathf.Abs(second.FinishTimeSec - first.FinishTimeSec) <= PhotoFinishTieToleranceSec
                && first.OwnerSlot != second.OwnerSlot)
            {
                WinningOwnerSlot = 0;
                IsPhotoFinishDraw = true;
            }
            else
            {
                WinningOwnerSlot = first.OwnerSlot;
                IsPhotoFinishDraw = false;
            }
        }

        private void CreateSafetyFloor()
        {
            _arenaFloor = new GameObject("CanonicalSafetyFloor");
            SceneManager.MoveGameObjectToScene(_arenaFloor, _simScene);
            BoxCollider floor = _arenaFloor.AddComponent<BoxCollider>();
            floor.center = new Vector3(8f, -0.85f, 5f);
            floor.size = new Vector3(24f, 0.2f, 16f);
            floor.sharedMaterial = _acrylicMaterial;
        }

        private void CreateStartChutes()
        {
            _startChutesRoot = new GameObject("StartGateChutes");
            SceneManager.MoveGameObjectToScene(_startChutesRoot, _simScene);
            CreateSingleStartChute("StartChuteA", 2.5f);
            CreateSingleStartChute("StartChuteB", 7.5f);
        }

        private void CreateSingleStartChute(string name, float centerZ)
        {
            // Gentle launch chute carrying marble cleanly from (0.2, 5.95) across halo out to (2.0, 5.55)
            var chute = new GameObject(name);
            chute.transform.SetParent(_startChutesRoot.transform, false);
            chute.transform.localPosition = new Vector3(1.1f, 5.84f, centerZ);
            chute.transform.localRotation = Quaternion.Euler(0f, 0f, -12.5f);

            BoxCollider deck = chute.AddComponent<BoxCollider>();
            deck.size = new Vector3(1.9f, 0.06f, 0.90f);
            deck.sharedMaterial = _acrylicMaterial;

            BoxCollider railL = chute.AddComponent<BoxCollider>();
            railL.center = new Vector3(0f, 0.22f, -0.42f);
            railL.size = new Vector3(1.9f, 0.42f, 0.07f);
            railL.sharedMaterial = _acrylicMaterial;

            BoxCollider railR = chute.AddComponent<BoxCollider>();
            railR.center = new Vector3(0f, 0.22f, 0.42f);
            railR.size = new Vector3(1.9f, 0.42f, 0.07f);
            railR.sharedMaterial = _acrylicMaterial;
        }

        private void ClearBakedObjects()
        {
            for (int i = 0; i < _bakedObjects.Count; i++)
            {
                if (_bakedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_bakedObjects[i]);
                }
            }

            _bakedObjects.Clear();
            _boosters.Clear();
            _jumpSprings.Clear();
            _gelSlows.Clear();
            _splitters.Clear();
            _checkpoints.Clear();
            _portals.Clear();
            _portalRecords.Clear();
            _flatDeckColliderIds.Clear();
            _loopMeshColliderIds.Clear();
            _loopEntryPoints.Clear();
        }

        private void RegisterTriggerVolumes(GameObject instance, PlacedPieceRecord rec)
        {
            BoosterVolume[] boosters = instance.GetComponentsInChildren<BoosterVolume>(true);
            for (int i = 0; i < boosters.Length; i++)
            {
                _boosters.Add(boosters[i]);
            }

            JumpSpringVolume[] jumps = instance.GetComponentsInChildren<JumpSpringVolume>(true);
            for (int i = 0; i < jumps.Length; i++)
            {
                _jumpSprings.Add(jumps[i]);
            }

            GelSlowVolume[] gels = instance.GetComponentsInChildren<GelSlowVolume>(true);
            for (int i = 0; i < gels.Length; i++)
            {
                _gelSlows.Add(gels[i]);
            }

            SplitterPaddle[] splitters = instance.GetComponentsInChildren<SplitterPaddle>(true);
            for (int i = 0; i < splitters.Length; i++)
            {
                _splitters.Add(splitters[i]);
            }

            CheckpointGateVolume[] cps = instance.GetComponentsInChildren<CheckpointGateVolume>(true);
            for (int i = 0; i < cps.Length; i++)
            {
                int idx = Mathf.Min(_checkpoints.Count + 1, 15);
                cps[i].ConfigureCheckpoint((byte)idx);
                _checkpoints.Add(cps[i]);
            }

            PortalLinkVolume[] portals = instance.GetComponentsInChildren<PortalLinkVolume>(true);
            for (int i = 0; i < portals.Length; i++)
            {
                _portals.Add(portals[i]);
                _portalRecords.Add(rec);
            }
        }

        private void PairPortals()
        {
            int count = _portals.Count;
            if (count == 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                PortalLinkVolume a = _portals[i];
                if (a == null || a.LinkedExit != null)
                {
                    continue;
                }

                PlacedPieceRecord recA = _portalRecords[i];
                byte chA = (byte)(recA.Flags & 0x7F);

                for (int j = i + 1; j < count; j++)
                {
                    PortalLinkVolume b = _portals[j];
                    if (b == null || b.LinkedExit != null)
                    {
                        continue;
                    }

                    PlacedPieceRecord recB = _portalRecords[j];
                    byte chB = (byte)(recB.Flags & 0x7F);
                    if (recA.OwnerSlot == recB.OwnerSlot && chA == chB)
                    {
                        a.ConfigureLink(recA.OwnerSlot, chA, b);
                        b.ConfigureLink(recB.OwnerSlot, chB, a);
                        break;
                    }
                }
            }
        }

        private void ResetRaceTriggers()
        {
            for (int i = 0; i < _splitters.Count; i++)
            {
                if (_splitters[i] != null)
                {
                    _splitters[i].ResetState();
                }
            }

            for (int i = 0; i < _checkpoints.Count; i++)
            {
                if (_checkpoints[i] != null)
                {
                    _checkpoints[i].ResetClaimState();
                }
            }

            for (int i = 0; i < _portals.Count; i++)
            {
                if (_portals[i] != null)
                {
                    _portals[i].SetSimTime(0f);
                }
            }
        }

        private void StepTriggers()
        {
            for (int i = 0; i < _boosters.Count; i++)
            {
                if (_boosters[i] != null)
                {
                    _boosters[i].SetSimTime(_raceElapsedSec);
                }
            }

            for (int i = 0; i < _jumpSprings.Count; i++)
            {
                if (_jumpSprings[i] != null)
                {
                    _jumpSprings[i].SetSimTime(_raceElapsedSec);
                }
            }

            for (int i = 0; i < _gelSlows.Count; i++)
            {
                if (_gelSlows[i] != null)
                {
                    _gelSlows[i].SetSimTime(_raceElapsedSec);
                }
            }

            for (int i = 0; i < _splitters.Count; i++)
            {
                if (_splitters[i] != null)
                {
                    _splitters[i].SetSimTime(_raceElapsedSec);
                }
            }

            for (int i = 0; i < _portals.Count; i++)
            {
                if (_portals[i] != null)
                {
                    _portals[i].SetSimTime(_raceElapsedSec);
                }
            }
        }

        /// <summary>Samples a 2-second dotted trajectory preview for BuildPhase Peek Sim using a transient runner.</summary>
        public static int SamplePeekTrajectory(
            PieceRegistrySO registry,
            PlacedPieceRecord[] pieces,
            int pieceCount,
            GameMode mode,
            Vector3[] outPositions,
            int stepsPerSample = 4,
            int totalSteps = 100)
        {
            if (registry == null || pieces == null || outPositions == null || outPositions.Length == 0)
            {
                return 0;
            }

            using var peekRunner = new HostPhysicsRunner();
            peekRunner.BakeTrack(registry, pieces, pieceCount);
            peekRunner.SpawnRaceMarbles(mode);

            int written = 0;
            int stepMod = Mathf.Max(1, stepsPerSample);
            for (int step = 0; step < totalSteps && written < outPositions.Length; step++)
            {
                peekRunner.Step(FixedStepDt);
                if (step % stepMod == 0 && peekRunner._marbles[0] != null)
                {
                    outPositions[written++] = peekRunner._marbles[0].Body.position;
                }
            }

            return written;
        }

        private void ClearMarbles()
        {
            for (int i = 0; i < _marbles.Length; i++)
            {
                if (_marbles[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_marbles[i].gameObject);
                    _marbles[i] = null;
                }
            }

            _activeMarbleCount = 0;
        }

        private void RecountActiveMarbles()
        {
            int count = 0;
            for (int i = 0; i < _marbles.Length; i++)
            {
                if (_marbles[i] != null)
                {
                    count++;
                }
            }

            _activeMarbleCount = count;
        }

        private void OnContactModify(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            if (scene != _physicsScene)
            {
                return;
            }

            for (int p = 0; p < pairs.Length; p++)
            {
                ModifiableContactPair pair = pairs[p];
                bool firstDynamic = pair.bodyInstanceID != 0;
                bool secondDynamic = pair.otherBodyInstanceID != 0;
                if (firstDynamic == secondDynamic)
                {
                    continue;
                }

                bool isFlatDeck = _flatDeckColliderIds.Contains(pair.colliderInstanceID)
                    || _flatDeckColliderIds.Contains(pair.otherColliderInstanceID);
                bool isLoopMesh = !isFlatDeck && (_loopMeshColliderIds.Contains(pair.colliderInstanceID)
                    || _loopMeshColliderIds.Contains(pair.otherColliderInstanceID));
                if (!isFlatDeck && !isLoopMesh)
                {
                    continue;
                }

                Vector3 marblePos = firstDynamic ? pair.position : pair.otherPosition;
                Vector3 marbleVel = firstDynamic ? pair.bodyVelocity : pair.otherBodyVelocity;
                if ((marbleVel.x * marbleVel.x + marbleVel.z * marbleVel.z) < 9.0f)
                {
                    continue;
                }

                int count = pair.contactCount;
                for (int i = 0; i < count; i++)
                {
                    float sep = pair.GetSeparation(i);
                    if (sep <= 0.002f)
                    {
                        continue;
                    }

                    Vector3 point = pair.GetPoint(i);
                    Vector3 rel = point - marblePos;
                    if (rel.y >= -0.16f)
                    {
                        continue;
                    }

                    if (isLoopMesh && !IsNearLoopEntry(point))
                    {
                        continue;
                    }

                    Vector3 rawN = pair.GetNormal(i);
                    Vector3 nIntoMarble = Vector3.Dot(rel, rawN) > 0f ? -rawN : rawN;
                    if (nIntoMarble.y <= 0.50f)
                    {
                        continue;
                    }

                    float horizOpposing = nIntoMarble.x * marbleVel.x + nIntoMarble.z * marbleVel.z;
                    if (horizOpposing < -0.15f)
                    {
                        Vector3 flatNormal = Vector3.Dot(rawN, Vector3.up) >= 0f ? Vector3.up : Vector3.down;
                        pair.SetNormal(i, flatNormal);
                    }
                }
            }
        }

        private bool IsNearLoopEntry(Vector3 point)
        {
            for (int i = 0; i < _loopEntryPoints.Count; i++)
            {
                Vector3 d = point - _loopEntryPoints[i];
                if ((d.x * d.x + d.y * d.y + d.z * d.z) <= 0.1225f) // 0.35m radius around loop entry lip
                {
                    return true;
                }
            }

            return false;
        }
    }
}
