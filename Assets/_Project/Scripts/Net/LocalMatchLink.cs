using System;
using MarbleCraft.Data;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Offline host-authoritative IMatchLink driving Match_Flat, Solo Puzzle, and PlayMode tests zero-alloc.</summary>
    public sealed class LocalMatchLink : IMatchLink, IDisposable
    {
        private readonly PieceRegistrySO _registry;
        private readonly PieceSpec[] _specs;
        private readonly MatchRulesConfig _rules;
        private readonly GridWorld _world;
        private readonly PlacementValidator _validator;
        private readonly MatchStateRunner _runner;
        private readonly HostPhysicsRunner _physicsRunner;
        private readonly PlacedPieceRecord[] _recordScratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
        private readonly MarbleSnapshot[] _snapshotBuffer = new MarbleSnapshot[4];

        private bool _readyA;
        private bool _readyB;
        private float _physicsAccumulator;
        private double _simClockSec;
        private float _postFinishGraceTimer;
        private bool _hasFirstFinisher;

        /// <summary>Canonical simulation grid owned by this local host.</summary>
        public GridWorld World => _world;

        /// <summary>Match lifecycle runner tracking phases and timers.</summary>
        public MatchStateRunner StateRunner => _runner;

        /// <summary>Isolated 50 Hz physics world owned by this local host.</summary>
        public HostPhysicsRunner PhysicsRunner => _physicsRunner;

        /// <summary>Baked pure-C# piece specifications.</summary>
        public PieceSpec[] Specs => _specs;

        /// <inheritdoc />
        public event Action<MatchEvent> EventReceived;

        /// <inheritdoc />
        public event Action<RaceSnapshotFrame> SnapshotReceived;

        /// <inheritdoc />
        public event Action<BuildStateSync> BuildStateReceived;

        /// <summary>Initializes an offline local match link with baked rules and isolated 50 Hz PhysicsScene.</summary>
        public LocalMatchLink(PieceRegistrySO registry, MatchConfigSO config = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _specs = DataBaker.BakePieces(registry);
            _rules = DataBaker.BakeMatchConfig(config);

            _world = new GridWorld(_rules.DefaultMode, _rules.StartingKp);
            _validator = new PlacementValidator(_world, _specs);
            _runner = new MatchStateRunner(_rules.DefaultMode, _rules.BuildDurationSec, _rules.UpgradeBuildDurationSec, _rules.RaceTimeoutSec);
            _physicsRunner = new HostPhysicsRunner(_rules.CanonicalGravity);

            _runner.PhaseChanged += HandlePhaseChanged;
            _physicsRunner.MarbleFinished += HandleMarbleFinished;
        }

        /// <summary>Starts or restarts a match directly into BuildPhase (assuming FixedPoseOrigin locked).</summary>
        public void StartLocalMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true)
        {
            _readyA = false;
            _readyB = false;
            _physicsAccumulator = 0f;
            _hasFirstFinisher = false;
            _postFinishGraceTimer = 0f;

            _physicsRunner.ClearAll();
            _world.Reset(mode, _rules.StartingKp);
            _runner.ResetToLobby(mode);
            _runner.BeginCalibration();
            _runner.ConfirmLocalOriginLocked();
            _runner.StartBuildPhase();

            if (loadStarterRamp && _specs.Length >= 4)
            {
                // Starter downhill drop connecting Start A (0,6,2) onto lane floor so players can test or extend immediately
                _validator.TryPlace(1, new GridCoord(2, 4, 2), 0, 0, 0, MatchPhase.BuildPhase);
                _validator.TryPlace(1, new GridCoord(3, 2, 2), 0, 0, 0, MatchPhase.BuildPhase);
                _validator.TryPlace(0, new GridCoord(4, 1, 2), 0, 0, 0, MatchPhase.BuildPhase);
            }

            PublishBuildState();
        }

        /// <summary>Advances timers and executes deterministic 50 Hz physics steps without allocating memory.</summary>
        public void Tick(float deltaTime)
        {
            _simClockSec += deltaTime;

            MatchPhase phaseBefore = _runner.Phase;
            _runner.Step(deltaTime);

            if (phaseBefore == MatchPhase.BuildPhase || phaseBefore == MatchPhase.UpgradeBuildPhase)
            {
                if (_runner.Phase == MatchPhase.ValidateAndBake)
                {
                    ExecuteValidateAndBake();
                }

                return;
            }

            if (_runner.Phase == MatchPhase.RacePhase)
            {
                _physicsAccumulator += deltaTime;
                while (_physicsAccumulator >= HostPhysicsRunner.FixedStepDt)
                {
                    _physicsAccumulator -= HostPhysicsRunner.FixedStepDt;
                    _physicsRunner.Step(HostPhysicsRunner.FixedStepDt);
                    EmitSnapshots();

                    if (_hasFirstFinisher)
                    {
                        _postFinishGraceTimer += HostPhysicsRunner.FixedStepDt;
                        bool allDone = _physicsRunner.FinishedCount >= _physicsRunner.ActiveMarbleCount;
                        if (allDone || _postFinishGraceTimer >= 0.75f)
                        {
                            CompleteRaceNow(_physicsRunner.WinningOwnerSlot);
                            return;
                        }
                    }

                    if (_runner.PhaseTimeRemaining <= 0f)
                    {
                        byte fallbackWinner = _physicsRunner.ResolveWinnerSlotOnTimeout();
                        CompleteRaceNow(fallbackWinner);
                        return;
                    }
                }
            }
        }

        /// <inheritdoc />
        public void SendPlacePiece(in PlacePieceCommand cmd)
        {
            PlacementResult res = _validator.TryPlace(
                cmd.PaletteIndex,
                new GridCoord(cmd.X, cmd.Y, cmd.Z),
                cmd.RotStepsY,
                cmd.OwnerSlot,
                cmd.Flags,
                _runner.Phase,
                _simClockSec);

            if (!res.Accepted)
            {
                EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, cmd.OwnerSlot));
                return;
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PiecePlaced, _runner.Phase, RejectReason.None, cmd.OwnerSlot));
            PublishBuildState();
        }

        /// <inheritdoc />
        public void SendRemovePiece(byte x, byte y, byte z, byte ownerSlot)
        {
            PlacementResult res = _validator.TryRemove(new GridCoord(x, y, z), ownerSlot, _runner.Phase, _simClockSec);
            if (!res.Accepted)
            {
                EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, ownerSlot));
                return;
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PieceRemoved, _runner.Phase, RejectReason.None, ownerSlot));
            PublishBuildState();
        }

        /// <inheritdoc />
        public void SendRotatePiece(byte x, byte y, byte z, byte newRotStepsY, byte ownerSlot)
        {
            PlacementResult res = _validator.TryRotate(new GridCoord(x, y, z), newRotStepsY, ownerSlot, _runner.Phase, _simClockSec);
            if (!res.Accepted)
            {
                EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, ownerSlot));
                return;
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PieceRotated, _runner.Phase, RejectReason.None, ownerSlot));
            PublishBuildState();
        }

        /// <inheritdoc />
        public void SendReadyToggle(byte ownerSlot, bool isReady)
        {
            if (_runner.Phase != MatchPhase.BuildPhase && _runner.Phase != MatchPhase.UpgradeBuildPhase)
            {
                return;
            }

            if (ownerSlot == 1)
            {
                _readyA = isReady;
            }
            else if (ownerSlot == 2)
            {
                _readyB = isReady;
            }

            if (_runner.Mode == GameMode.SoloPuzzle)
            {
                if (_readyA)
                {
                    _runner.ConfirmBuildReady();
                    ExecuteValidateAndBake();
                }
            }
            else if (_readyA && _readyB)
            {
                _runner.ConfirmBuildReady();
                ExecuteValidateAndBake();
            }

            PublishBuildState();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _runner.PhaseChanged -= HandlePhaseChanged;
            _physicsRunner.MarbleFinished -= HandleMarbleFinished;
            _physicsRunner.Dispose();
        }

        private void ExecuteValidateAndBake()
        {
            _readyA = false;
            _readyB = false;
            _hasFirstFinisher = false;
            _postFinishGraceTimer = 0f;
            _physicsAccumulator = 0f;

            int count = _world.CopyActiveRecordsTo(_recordScratch);
            _physicsRunner.BakeTrack(_registry, _recordScratch, count);
            _physicsRunner.SpawnRaceMarbles(_runner.Mode);
            EmitSnapshots();
            _runner.CompleteValidateAndBake();
        }

        private void CompleteRaceNow(byte winnerSlot)
        {
            _runner.CompleteRace(winnerSlot, _world);
            if (_runner.Phase == MatchPhase.MatchEnded)
            {
                EventReceived?.Invoke(new MatchEvent(
                    MatchEventKind.MatchCompleted,
                    MatchPhase.MatchEnded,
                    RejectReason.None,
                    0,
                    _physicsRunner.IsPhotoFinishDraw ? (byte)0 : winnerSlot,
                    _physicsRunner.IsPhotoFinishDraw,
                    _physicsRunner.ElapsedRaceTimeSec));
            }
        }

        private void EmitSnapshots()
        {
            int count = _physicsRunner.CopySnapshotsTo(_snapshotBuffer);
            SnapshotReceived?.Invoke(new RaceSnapshotFrame(_physicsRunner.ElapsedRaceTimeSec, count, _snapshotBuffer));
        }

        private void HandleMarbleFinished(FinishCrossEvent evt)
        {
            _hasFirstFinisher = true;
            EventReceived?.Invoke(new MatchEvent(
                MatchEventKind.MarbleFinished,
                _runner.Phase,
                RejectReason.None,
                evt.OwnerSlot,
                evt.OwnerSlot,
                false,
                evt.FinishTimeSec));
        }

        private void HandlePhaseChanged(MatchPhase previous, MatchPhase next)
        {
            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PhaseChanged, next));
            PublishBuildState();
        }

        private void PublishBuildState()
        {
            BuildStateReceived?.Invoke(new BuildStateSync(
                _world.GetOwnerKp(1),
                _world.GetOwnerKp(2),
                _world.TotalPieceCount,
                _readyA,
                _readyB));
        }
    }
}
