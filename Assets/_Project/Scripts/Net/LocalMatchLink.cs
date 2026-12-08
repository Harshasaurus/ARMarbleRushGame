using System;
using MarbleCraft.Data;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Offline host-authoritative IMatchSession driving Match_Flat, Solo Puzzle, and PlayMode tests zero-alloc.</summary>
    public sealed class LocalMatchLink : IMatchSession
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
        private bool _pendingStarterRamp;

        /// <summary>Canonical simulation grid owned by this local host.</summary>
        public GridWorld World => _world;

        /// <summary>Match lifecycle runner tracking phases and timers.</summary>
        public MatchStateRunner StateRunner => _runner;

        /// <summary>Isolated 50 Hz physics world owned by this local host.</summary>
        public HostPhysicsRunner PhysicsRunner => _physicsRunner;

        /// <summary>Baked pure-C# piece specifications.</summary>
        public PieceSpec[] Specs => _specs;

        /// <summary>Piece registry asset backing baked specs.</summary>
        public PieceRegistrySO Registry => _registry;

        /// <summary>Local slot controlling pieces in single-player/host mode.</summary>
        public byte LocalOwnerSlot => 1;

        /// <inheritdoc />
        public event Action<MatchEvent> EventReceived;

        /// <inheritdoc />
        public event Action<RaceSnapshotFrame> SnapshotReceived;

        /// <inheritdoc />
        public event Action<BuildStateSync> BuildStateReceived;

        /// <inheritdoc />
        public event Action<string> PeerDisconnectedNotice;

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
            _pendingStarterRamp = false;
            StartCalibrationMatch(mode, loadStarterRamp);
            ConfirmArOriginLocked();
        }

        /// <summary>Initializes world and pauses state machine at Calibration until IArenaOrigin reaches Locked.</summary>
        public void StartCalibrationMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true)
        {
            _readyA = false;
            _readyB = false;
            _physicsAccumulator = 0f;
            _hasFirstFinisher = false;
            _postFinishGraceTimer = 0f;
            _pendingStarterRamp = loadStarterRamp;

            _physicsRunner.ClearAll();
            _world.Reset(mode, _rules.StartingKp);
            _runner.ResetToLobby(mode);
            _runner.BeginCalibration();
            PublishBuildState();
        }

        /// <summary>Transitions Calibration -> Syncing -> BuildPhase once AR Table Anchor locks.</summary>
        public void ConfirmArOriginLocked()
        {
            if (_runner.Phase != MatchPhase.Calibration)
            {
                return;
            }

            _runner.ConfirmLocalOriginLocked();
            _runner.StartBuildPhase();

            if (_pendingStarterRamp && _world.TotalPieceCount == 0 && _specs.Length >= 4)
            {
                // Starter downhill drop connecting Start A (0,6,2) onto lane floor so players can test or extend immediately
                _validator.TryPlace(1, new GridCoord(2, 4, 2), 0, 0, 0, MatchPhase.BuildPhase);
                _validator.TryPlace(1, new GridCoord(3, 2, 2), 0, 0, 0, MatchPhase.BuildPhase);
                _validator.TryPlace(0, new GridCoord(4, 1, 2), 0, 0, 0, MatchPhase.BuildPhase);
                if (_runner.Mode != GameMode.SoloPuzzle)
                {
                    _validator.TryPlace(1, new GridCoord(2, 4, 7), 0, 0, 0, MatchPhase.BuildPhase);
                    _validator.TryPlace(1, new GridCoord(3, 2, 7), 0, 0, 0, MatchPhase.BuildPhase);
                    _validator.TryPlace(0, new GridCoord(4, 1, 7), 0, 0, 0, MatchPhase.BuildPhase);
                }
            }

            _pendingStarterRamp = false;
            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
            PublishBuildState();
        }

        /// <summary>Re-enters Calibration to re-anchor the table while preserving already placed pieces.</summary>
        public void ReturnToCalibration()
        {
            _readyA = false;
            _readyB = false;
            _physicsAccumulator = 0f;
            _hasFirstFinisher = false;
            _postFinishGraceTimer = 0f;
            _pendingStarterRamp = false;
            _physicsRunner.ClearAll();
            _runner.ResetToLobby(_runner.Mode);
            _runner.BeginCalibration();
            PublishBuildState();
        }

        /// <summary>Pauses or resumes active match simulation cleanly on peer disconnect without shifting marbles.</summary>
        public bool SetPeerDisconnectedPaused(bool paused)
        {
            if (paused)
            {
                return _runner.Pause(PauseReason.PeerDisconnected);
            }

            if (_runner.Phase == MatchPhase.Paused && _runner.ActivePauseReason == PauseReason.PeerDisconnected)
            {
                return _runner.Resume();
            }

            return false;
        }

        /// <summary>Pauses or resumes active match simulation cleanly on >= 5s AR tracking loss without shifting marbles.</summary>
        public bool SetTrackingPaused(bool paused)
        {
            if (paused)
            {
                return _runner.Pause(PauseReason.TrackingLost);
            }

            if (_runner.Phase == MatchPhase.Paused && _runner.ActivePauseReason == PauseReason.TrackingLost)
            {
                return _runner.Resume();
            }

            return false;
        }

        /// <summary>Advances timers and executes deterministic 50 Hz physics steps without allocating memory.</summary>
        public void Tick(float deltaTime)
        {
            _simClockSec += deltaTime;

            MatchPhase phaseBefore = _runner.Phase;
            PauseReason pauseBefore = _runner.ActivePauseReason;
            _runner.Step(deltaTime);

            if (phaseBefore == MatchPhase.Paused && _runner.Phase == MatchPhase.MatchEnded && pauseBefore == PauseReason.PeerDisconnected)
            {
                PeerDisconnectedNotice?.Invoke("OPPONENT LEFT — MATCH ENDED");
                EventReceived?.Invoke(new MatchEvent(
                    MatchEventKind.MatchCompleted,
                    MatchPhase.MatchEnded,
                    RejectReason.None,
                    0,
                    1,
                    false,
                    _physicsRunner.ElapsedRaceTimeSec));
                return;
            }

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

        private readonly TrackUndoHistory _undoHistory = new TrackUndoHistory();

        /// <summary>Deterministic placement validator bound to World.</summary>
        public PlacementValidator Validator => _validator;

        /// <summary>True when at least one build mutation can be undone.</summary>
        public bool CanUndo => _undoHistory.CanUndo;

        /// <summary>True when at least one undone build mutation can be re-applied.</summary>
        public bool CanRedo => _undoHistory.CanRedo;

        /// <summary>True when sandbox KP budget enforcement is disabled (TrackEditor mode).</summary>
        public bool UnlimitedBudget => _validator.UnlimitedBudget;

        /// <summary>Toggles unlimited KP budget mode for Track Editor sandboxing.</summary>
        public void SetUnlimitedBudget(bool unlimited)
        {
            _validator.SetUnlimitedBudget(unlimited);
            PublishBuildState();
        }

        /// <summary>Attempts to undo the latest track mutation without charging rate limit.</summary>
        public bool SendUndo()
        {
            PlacementResult res = _undoHistory.TryUndo(_validator, _runner.Phase);
            if (!res.Accepted)
            {
                return false;
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
            PublishBuildState();
            return true;
        }

        /// <summary>Attempts to redo the latest undone track mutation without charging rate limit.</summary>
        public bool SendRedo()
        {
            PlacementResult res = _undoHistory.TryRedo(_validator, _runner.Phase);
            if (!res.Accepted)
            {
                return false;
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
            PublishBuildState();
            return true;
        }

        /// <summary>Clears all placed pieces owned by any player/preset and resets undo history.</summary>
        public void SendClearBoard(ushort restoredKp = SimConstants.DefaultStartingKp)
        {
            _world.Reset(_runner.Mode, restoredKp);
            _undoHistory.Clear();
            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
            PublishBuildState();
        }

        /// <summary>Replaces current board contents with decoded TrackData and broadcasts synchronization.</summary>
        public bool LoadTrackData(in TrackData data, out RejectReason firstError)
        {
            firstError = RejectReason.None;
            if (data == null || data.Pieces == null)
            {
                firstError = RejectReason.InvalidPiece;
                return false;
            }

            ushort budget = data.BudgetKp > 0 ? data.BudgetKp : (ushort)SimConstants.DefaultStartingKp;
            _world.Reset(_runner.Mode, budget);
            _undoHistory.Clear();

            for (int i = 0; i < data.Pieces.Length; i++)
            {
                PlacedPieceRecord rec = data.Pieces[i];
                PlacementResult res = _validator.TryPlace(
                    rec.PaletteIndex,
                    rec.Origin,
                    rec.RotStepsY,
                    rec.OwnerSlot,
                    rec.Flags,
                    MatchPhase.BuildPhase);
                if (!res.Accepted)
                {
                    firstError = res.Reason;
                    EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, rec.OwnerSlot));
                    EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
                    PublishBuildState();
                    return false;
                }
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _runner.Phase));
            PublishBuildState();
            return true;
        }

        /// <summary>Captures a portable TrackData snapshot of current board pieces for MR1- or JSON export.</summary>
        public TrackData ExportTrackData(ushort budgetKp = SimConstants.DefaultStartingKp)
        {
            int count = _world.CopyActiveRecordsTo(_recordScratch);
            var copy = new PlacedPieceRecord[count];
            Array.Copy(_recordScratch, copy, count);
            return new TrackData(_runner.Mode, budgetKp, copy);
        }

        /// <summary>Runs the M3 2-second isolated Peek Sim preview on the current board without disturbing active race state.</summary>
        public int ComputePeekTrajectory(UnityEngine.Vector3[] outSimPositions, int stepsPerSample = 4, int totalSteps = 100)
        {
            int count = _world.CopyActiveRecordsTo(_recordScratch);
            return HostPhysicsRunner.SamplePeekTrajectory(_registry, _recordScratch, count, _runner.Mode, outSimPositions, stepsPerSample, totalSteps);
        }

        /// <summary>Returns from MatchEnded/RacePhase directly to BuildPhase while preserving placed pieces for TrackEditor iteration.</summary>
        public void ReturnToBuildPreservingTrack()
        {
            _readyA = false;
            _readyB = false;
            _hasFirstFinisher = false;
            _postFinishGraceTimer = 0f;
            _physicsAccumulator = 0f;
            _physicsRunner.ClearAll();
            _runner.ResetToLobby(_runner.Mode);
            _runner.BeginCalibration();
            _runner.ConfirmLocalOriginLocked();
            _runner.StartBuildPhase();
            PublishBuildState();
        }

        private bool TryFindActiveRecordCoveringCell(GridCoord cell, out PlacedPieceRecord found)
        {
            int count = _world.CopyActiveRecordsTo(_recordScratch);
            var pieces = _registry != null ? _registry.Pieces : null;
            for (int i = 0; i < count; i++)
            {
                PlacedPieceRecord rec = _recordScratch[i];
                if (rec.X == cell.X && rec.Y == cell.Y && rec.Z == cell.Z)
                {
                    found = rec;
                    return true;
                }

                if (pieces == null || rec.PaletteIndex >= pieces.Length || pieces[rec.PaletteIndex] == null)
                {
                    continue;
                }

                UnityEngine.Vector3Int[] offsets = pieces[rec.PaletteIndex].OccupiedOffsets;
                if (offsets == null)
                {
                    continue;
                }

                for (int o = 0; o < offsets.Length; o++)
                {
                    GridOffset rotOff = GridRotation.RotateOffset(new GridOffset(offsets[o].x, offsets[o].y, offsets[o].z), rec.RotStepsY);
                    if (rec.X + rotOff.X == cell.X && rec.Y + rotOff.Y == cell.Y && rec.Z + rotOff.Z == cell.Z)
                    {
                        found = rec;
                        return true;
                    }
                }
            }

            found = default;
            return false;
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

            _undoHistory.Push(new TrackEditAction(
                TrackEditActionKind.Placed,
                new PlacedPieceRecord(cmd.PaletteIndex, cmd.X, cmd.Y, cmd.Z, cmd.RotStepsY, cmd.OwnerSlot, cmd.Flags)));
            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PiecePlaced, _runner.Phase, RejectReason.None, cmd.OwnerSlot));
            PublishBuildState();
        }

        /// <inheritdoc />
        public void SendRemovePiece(byte x, byte y, byte z, byte ownerSlot)
        {
            var coord = new GridCoord(x, y, z);
            bool hadRecord = TryFindActiveRecordCoveringCell(coord, out PlacedPieceRecord existingRecord);
            PlacementResult res = _validator.TryRemove(coord, ownerSlot, _runner.Phase, _simClockSec);
            if (!res.Accepted)
            {
                EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, ownerSlot));
                return;
            }

            if (hadRecord)
            {
                _undoHistory.Push(new TrackEditAction(TrackEditActionKind.Removed, existingRecord));
            }

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.PieceRemoved, _runner.Phase, RejectReason.None, ownerSlot));
            PublishBuildState();
        }

        /// <inheritdoc />
        public void SendRotatePiece(byte x, byte y, byte z, byte newRotStepsY, byte ownerSlot)
        {
            var coord = new GridCoord(x, y, z);
            bool hadRecord = TryFindActiveRecordCoveringCell(coord, out PlacedPieceRecord previousRecord);
            PlacementResult res = _validator.TryRotate(coord, newRotStepsY, ownerSlot, _runner.Phase, _simClockSec);
            if (!res.Accepted)
            {
                EventReceived?.Invoke(new MatchEvent(MatchEventKind.CommandRejected, _runner.Phase, res.Reason, ownerSlot));
                return;
            }

            if (hadRecord)
            {
                _undoHistory.Push(new TrackEditAction(
                    TrackEditActionKind.Rotated,
                    previousRecord.WithRotation(newRotStepsY),
                    previousRecord.RotStepsY));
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
