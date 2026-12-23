using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-churn pool managing Arena-Local visual track piece GameObjects from PieceRegistrySO.</summary>
    public sealed class PieceViewPool
    {
        private readonly ArenaMapper _mapper;
        private readonly Transform _parent;
        private PieceRegistrySO _registry;
        private Stack<GameObject>[] _pools;
        private VisualHitPart[][] _hitBoxesByPalette;
        private readonly Dictionary<int, ActivePieceView> _active = new Dictionary<int, ActivePieceView>(SimConstants.MaxBoardPieces);
        private readonly List<int> _keyScratch = new List<int>(SimConstants.MaxBoardPieces);
        private readonly Dictionary<int, float> _popTimers = new Dictionary<int, float>(32);
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private readonly int _teamColorId = Shader.PropertyToID("_TeamColor");
        private readonly int _teamStrengthId = Shader.PropertyToID("_TeamTintStrength");
        private readonly Color _p1Color = new Color(0.18f, 0.49f, 1.00f, 1f);
        private readonly Color _p2Color = new Color(0.91f, 0.27f, 0.24f, 1f);
        private Material _badgeMatP1;
        private Material _badgeMatP2;

        private readonly struct ActivePieceView
        {
            public readonly ushort PaletteIndex;
            public readonly GameObject Instance;
            public readonly PlacedPieceRecord Record;

            public ActivePieceView(ushort paletteIndex, GameObject instance, PlacedPieceRecord record)
            {
                PaletteIndex = paletteIndex;
                Instance = instance;
                Record = record;
            }
        }

        /// <summary>Creates a visual piece pool parenting views beneath ArenaRoot.</summary>
        public PieceViewPool(ArenaMapper mapper, Transform parent)
        {
            _mapper = mapper;
            _parent = parent;
        }

        /// <summary>Initializes pool buckets and optionally prewarms instances to avoid runtime Instantiate spikes.</summary>
        public void Initialize(PieceRegistrySO registry, int prewarmPerPiece = 4)
        {
            ClearActive();
            _registry = registry;
            if (registry == null || registry.Pieces == null)
            {
                _pools = System.Array.Empty<Stack<GameObject>>();
                _hitBoxesByPalette = System.Array.Empty<VisualHitPart[]>();
                return;
            }

            _pools = new Stack<GameObject>[registry.Pieces.Length];
            _hitBoxesByPalette = new VisualHitPart[registry.Pieces.Length][];
            Shader badgeShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (badgeShader != null)
            {
                _badgeMatP1 = new Material(badgeShader) { color = _p1Color };
                _badgeMatP2 = new Material(badgeShader) { color = _p2Color };
            }
            for (int i = 0; i < registry.Pieces.Length; i++)
            {
                _pools[i] = new Stack<GameObject>(prewarmPerPiece);
                PieceDefinitionSO def = registry.Pieces[i];
                if (def == null || def.VisualPrefab == null)
                {
                    _hitBoxesByPalette[i] = System.Array.Empty<VisualHitPart>();
                    continue;
                }

                _hitBoxesByPalette[i] = VisualRaycaster.BuildHitParts(def.VisualPrefab);

                int warmCount = prewarmPerPiece;
                for (int k = 0; k < warmCount; k++)
                {
                    GameObject go = Object.Instantiate(def.VisualPrefab, _parent, false);
                    go.SetActive(false);
                    _pools[i].Push(go);
                }
            }
        }

        /// <summary>Reconciles visual instances deterministically against the current GridWorld state.</summary>
        public void SyncFromGrid(GridWorld world, PlacedPieceRecord[] scratchRecords)
        {
            ClearActive();
            if (world == null || scratchRecords == null)
            {
                return;
            }

            int count = world.CopyActiveRecordsTo(scratchRecords);
            for (int i = 0; i < count; i++)
            {
                PlacedPieceRecord rec = scratchRecords[i];
                int key = GridWorld.CellToIndex(rec.X, rec.Y, rec.Z);
                SpawnOrUpdate(key, rec);
            }
        }

        /// <summary>Spawns or repositions a visual piece instance for recordKey without GC allocation when pooled.</summary>
        public void SpawnOrUpdate(int recordKey, PlacedPieceRecord record)
        {
            if (_active.TryGetValue(recordKey, out ActivePieceView existing))
            {
                if (existing.PaletteIndex == record.PaletteIndex)
                {
                    PositionView(existing.Instance, record);
                    _active[recordKey] = new ActivePieceView(record.PaletteIndex, existing.Instance, record);
                    return;
                }

                ReturnToPool(existing.PaletteIndex, existing.Instance);
                _active.Remove(recordKey);
            }

            GameObject go = Rent(record.PaletteIndex);
            if (go == null)
            {
                return;
            }

            PositionView(go, record);
            ApplyTeamTrim(go, record.OwnerSlot);
            go.SetActive(true);
            _active[recordKey] = new ActivePieceView(record.PaletteIndex, go, record);
            _popTimers[recordKey] = 0.16f;
        }

        /// <summary>Triggers a subtle scale-pop bounce on newly placed pieces without GC allocation.</summary>
        public void TickAnimations(float deltaTime)
        {
            if (_popTimers.Count == 0)
            {
                return;
            }

            _keyScratch.Clear();
            foreach (KeyValuePair<int, float> kvp in _popTimers)
            {
                _keyScratch.Add(kvp.Key);
            }

            for (int i = 0; i < _keyScratch.Count; i++)
            {
                int key = _keyScratch[i];
                float remaining = _popTimers[key] - deltaTime;
                if (!_active.TryGetValue(key, out ActivePieceView view) || view.Instance == null)
                {
                    _popTimers.Remove(key);
                    continue;
                }

                if (remaining <= 0f)
                {
                    view.Instance.transform.localScale = Vector3.one;
                    _popTimers.Remove(key);
                }
                else
                {
                    _popTimers[key] = remaining;
                    float t = 1f - (remaining / 0.16f);
                    float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
                    view.Instance.transform.localScale = Vector3.one * overshoot;
                }
            }
        }

        /// <summary>Zero-allocation raycast against active placed piece visuals, returning hit cell and top-of-stack Y.</summary>
        public bool TryRaycastPlacedPieces(
            Ray worldRay,
            GridWorld world,
            PieceSpec[] specs,
            out PlacedPieceRecord hitRecord,
            out GridCoord hitOccupiedCell,
            out int stackTopY,
            out float hitWorldDistance)
        {
            hitRecord = default;
            hitOccupiedCell = default;
            stackTopY = 0;
            hitWorldDistance = float.PositiveInfinity;

            if (_active.Count == 0 || _hitBoxesByPalette == null || world == null || specs == null || _mapper == null)
            {
                return false;
            }

            bool foundHit = false;
            foreach (KeyValuePair<int, ActivePieceView> kvp in _active)
            {
                ActivePieceView view = kvp.Value;
                if (view.Instance == null || !view.Instance.activeInHierarchy || view.PaletteIndex >= _hitBoxesByPalette.Length)
                {
                    continue;
                }

                if (VisualRaycaster.TryIntersectInstance(worldRay, view.Instance.transform, _hitBoxesByPalette[view.PaletteIndex], ref hitWorldDistance))
                {
                    hitRecord = view.Record;
                    foundHit = true;
                }
            }

            if (!foundHit)
            {
                return false;
            }

            Vector3 worldHit = worldRay.origin + worldRay.direction * hitWorldDistance;
            Vector3 simHit = _mapper.WorldToSim(worldHit);

            int bestX = hitRecord.X;
            int bestY = hitRecord.Y;
            int bestZ = hitRecord.Z;
            int maxYAtHitXz = hitRecord.Y;

            if (hitRecord.PaletteIndex < specs.Length && specs[hitRecord.PaletteIndex].IsValid)
            {
                GridOffset[] offsets = specs[hitRecord.PaletteIndex].OccupiedOffsets;
                float bestXzDistSq = float.PositiveInfinity;
                for (int i = 0; i < offsets.Length; i++)
                {
                    GridCoord cell = GridRotation.LocalToWorld(hitRecord.Origin, offsets[i], hitRecord.RotStepsY);
                    if (!cell.IsInBounds())
                    {
                        continue;
                    }

                    float dx = (cell.X + 0.5f) - simHit.x;
                    float dz = (cell.Z + 0.5f) - simHit.z;
                    float xzDistSq = dx * dx + dz * dz;
                    if (xzDistSq < bestXzDistSq - 0.0001f || (Mathf.Abs(xzDistSq - bestXzDistSq) <= 0.0001f && cell.Y > bestY))
                    {
                        bestXzDistSq = xzDistSq;
                        bestX = cell.X;
                        bestY = cell.Y;
                        bestZ = cell.Z;
                    }
                }

                // Highest occupied Y of the hit piece at chosen XZ column
                maxYAtHitXz = bestY;
                for (int i = 0; i < offsets.Length; i++)
                {
                    GridCoord cell = GridRotation.LocalToWorld(hitRecord.Origin, offsets[i], hitRecord.RotStepsY);
                    if (cell.X == bestX && cell.Z == bestZ && cell.Y > maxYAtHitXz)
                    {
                        maxYAtHitXz = cell.Y;
                    }
                }
            }

            hitOccupiedCell = new GridCoord(bestX, bestY, bestZ);
            stackTopY = maxYAtHitXz + 1;
            while (stackTopY < SimConstants.GridY && world.IsOccupied(bestX, stackTopY, bestZ))
            {
                stackTopY++;
            }

            return true;
        }

        /// <summary>Returns all active pieces cleanly back into their pools.</summary>
        public void ClearActive()
        {
            if (_active.Count == 0)
            {
                return;
            }

            _keyScratch.Clear();
            foreach (KeyValuePair<int, ActivePieceView> kvp in _active)
            {
                _keyScratch.Add(kvp.Key);
            }

            for (int i = 0; i < _keyScratch.Count; i++)
            {
                ActivePieceView view = _active[_keyScratch[i]];
                ReturnToPool(view.PaletteIndex, view.Instance);
            }

            _active.Clear();
            _popTimers.Clear();
        }

        private GameObject Rent(ushort paletteIndex)
        {
            if (_pools == null || paletteIndex >= _pools.Length)
            {
                return null;
            }

            Stack<GameObject> bucket = _pools[paletteIndex];
            if (bucket.Count > 0)
            {
                return bucket.Pop();
            }

            PieceDefinitionSO def = _registry.Pieces[paletteIndex];
            if (def == null || def.VisualPrefab == null)
            {
                return null;
            }

            return Object.Instantiate(def.VisualPrefab, _parent, false);
        }

        private void ReturnToPool(ushort paletteIndex, GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.SetActive(false);
            if (_pools != null && paletteIndex < _pools.Length)
            {
                _pools[paletteIndex].Push(go);
            }
            else
            {
                Object.Destroy(go);
            }
        }

        private void PositionView(GameObject go, PlacedPieceRecord rec)
        {
            Vector3 simOrigin = _mapper.GridOriginToSim(rec.Origin);
            go.transform.localPosition = _mapper.SimToArenaLocal(simOrigin);
            go.transform.localRotation = Quaternion.Euler(0f, rec.RotStepsY * 90f, 0f);
            go.transform.localScale = Vector3.one;
        }

        private void ApplyTeamTrim(GameObject go, byte ownerSlot)
        {
            Color teamColor = ownerSlot == 2 ? _p2Color : _p1Color;
            float strength = ownerSlot == 0 ? 0f : 0.34f;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r.gameObject.name == "MC_TeamTrimBadge")
                {
                    continue;
                }

                _mpb.Clear();
                _mpb.SetColor(_teamColorId, teamColor);
                _mpb.SetFloat(_teamStrengthId, strength);
                r.SetPropertyBlock(_mpb);
            }

            Transform existing = go.transform.Find("MC_TeamTrimBadge");
            if (ownerSlot == 0)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            GameObject badge;
            MeshFilter mf;
            MeshRenderer mr;
            if (existing == null)
            {
                badge = new GameObject("MC_TeamTrimBadge");
                badge.transform.SetParent(go.transform, false);
                badge.transform.localPosition = new Vector3(-0.32f, 0.24f, 0.42f);
                mf = badge.AddComponent<MeshFilter>();
                mr = badge.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            else
            {
                badge = existing.gameObject;
                mf = badge.GetComponent<MeshFilter>();
                mr = badge.GetComponent<MeshRenderer>();
            }

            mf.sharedMesh = ownerSlot == 2 ? AccessibilityTrimMesh.GetDiamondMesh() : AccessibilityTrimMesh.GetHexPlateMesh();
            Material mat = ownerSlot == 2 ? _badgeMatP2 : _badgeMatP1;
            if (mat != null) mr.sharedMaterial = mat;
            badge.transform.localScale = Vector3.one * 0.65f;
            badge.SetActive(true);
        }
    }
}
