using System;

namespace MarbleCraft.Sim
{
    /// <summary>Deterministic match lifecycle state machine covering Lobby through MatchEnded and Pause/Best-of-3.</summary>
    public sealed class MatchStateRunner
    {
        private readonly float _buildDurationSec;
        private readonly float _upgradeDurationSec;
        private readonly float _raceTimeoutSec;

        /// <summary>Current match lifecycle phase.</summary>
        public MatchPhase Phase { get; private set; }

        /// <summary>Phase captured immediately prior to entering Paused.</summary>
        public MatchPhase PrePausePhase { get; private set; }

        /// <summary>Active pause cause when Phase is Paused.</summary>
        public PauseReason ActivePauseReason { get; private set; }

        /// <summary>Configured game mode.</summary>
        public GameMode Mode { get; private set; }

        /// <summary>1-based round counter (1..3 in BestOf3).</summary>
        public int RoundNumber { get; private set; }

        /// <summary>Wins recorded by Player A.</summary>
        public int WinsA { get; private set; }

        /// <summary>Wins recorded by Player B.</summary>
        public int WinsB { get; private set; }

        /// <summary>Seconds remaining in the current timed phase.</summary>
        public float PhaseTimeRemaining { get; private set; }

        /// <summary>Elapsed pause time waiting for resume before forfeit.</summary>
        public float PauseElapsedSec { get; private set; }

        /// <summary>Winning slot on match completion (1 = A, 2 = B, 0 = Draw).</summary>
        public byte MatchWinnerSlot { get; private set; }

        /// <summary>Raised whenever Phase changes (previousPhase, nextPhase).</summary>
        public event Action<MatchPhase, MatchPhase> PhaseChanged;

        /// <summary>Initializes a match state runner in Lobby.</summary>
        public MatchStateRunner(
            GameMode mode = GameMode.SharedChaos,
            float buildDurationSec = SimConstants.DefaultBuildDurationSec,
            float upgradeDurationSec = SimConstants.DefaultUpgradeBuildDurationSec,
            float raceTimeoutSec = SimConstants.DefaultRaceTimeoutSec)
        {
            Mode = mode;
            _buildDurationSec = buildDurationSec;
            _upgradeDurationSec = upgradeDurationSec;
            _raceTimeoutSec = raceTimeoutSec;
            Phase = MatchPhase.Lobby;
            RoundNumber = 1;
        }

        /// <summary>Resets all match state back to Lobby.</summary>
        public void ResetToLobby(GameMode mode)
        {
            Mode = mode;
            RoundNumber = 1;
            WinsA = 0;
            WinsB = 0;
            MatchWinnerSlot = 0;
            PauseElapsedSec = 0f;
            ActivePauseReason = PauseReason.None;
            PhaseTimeRemaining = 0f;
            TransitionTo(MatchPhase.Lobby);
        }

        /// <summary>Transitions from Lobby into Calibration.</summary>
        public bool BeginCalibration()
            => Phase == MatchPhase.Lobby && TransitionTo(MatchPhase.Calibration);

        /// <summary>Transitions from Calibration into Syncing after local table lock.</summary>
        public bool ConfirmLocalOriginLocked()
            => Phase == MatchPhase.Calibration && TransitionTo(MatchPhase.Syncing);

        /// <summary>Transitions from Syncing (or Calibration in solo) into BuildPhase.</summary>
        public bool StartBuildPhase()
        {
            if (Phase != MatchPhase.Syncing && Phase != MatchPhase.Calibration)
            {
                return false;
            }

            PhaseTimeRemaining = _buildDurationSec;
            return TransitionTo(MatchPhase.BuildPhase);
        }

        /// <summary>Ends the active build phase early when all peers confirm Ready.</summary>
        public bool ConfirmBuildReady()
        {
            if (Phase != MatchPhase.BuildPhase && Phase != MatchPhase.UpgradeBuildPhase)
            {
                return false;
            }

            PhaseTimeRemaining = 0f;
            return TransitionTo(MatchPhase.ValidateAndBake);
        }

        /// <summary>Transitions from ValidateAndBake into 3-second Countdown.</summary>
        public bool CompleteValidateAndBake()
        {
            if (Phase != MatchPhase.ValidateAndBake)
            {
                return false;
            }

            PhaseTimeRemaining = SimConstants.CountdownDurationSec;
            return TransitionTo(MatchPhase.Countdown);
        }

        /// <summary>Records race completion and advances either to RoundResult (Best-of-3) or MatchEnded.</summary>
        public bool CompleteRace(byte winnerSlot, GridWorld world = null)
        {
            if (Phase != MatchPhase.RacePhase)
            {
                return false;
            }

            if (winnerSlot == 1)
            {
                WinsA++;
            }
            else if (winnerSlot == 2)
            {
                WinsB++;
            }

            if (Mode == GameMode.BestOf3 && WinsA < 2 && WinsB < 2 && RoundNumber < 3)
            {
                TransitionTo(MatchPhase.RoundResult);
                RoundNumber++;
                world?.AddOwnerKp(1, SimConstants.DefaultUpgradeBonusKp);
                world?.AddOwnerKp(2, SimConstants.DefaultUpgradeBonusKp);
                PhaseTimeRemaining = _upgradeDurationSec;
                return TransitionTo(MatchPhase.UpgradeBuildPhase);
            }

            MatchWinnerSlot = WinsA > WinsB ? (byte)1 : (WinsB > WinsA ? (byte)2 : winnerSlot);
            PhaseTimeRemaining = 0f;
            return TransitionTo(MatchPhase.MatchEnded);
        }

        /// <summary>Freezes active timed state into Paused with a reason.</summary>
        public bool Pause(PauseReason reason)
        {
            if (Phase == MatchPhase.Paused || Phase == MatchPhase.Lobby || Phase == MatchPhase.MatchEnded)
            {
                return false;
            }

            PrePausePhase = Phase;
            ActivePauseReason = reason;
            PauseElapsedSec = 0f;
            return TransitionTo(MatchPhase.Paused);
        }

        /// <summary>Resumes the pre-pause phase when cause is resolved.</summary>
        public bool Resume()
        {
            if (Phase != MatchPhase.Paused)
            {
                return false;
            }

            ActivePauseReason = PauseReason.None;
            PauseElapsedSec = 0f;
            return TransitionTo(PrePausePhase);
        }

        /// <summary>Advances timers deterministically by deltaTime seconds.</summary>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (Phase == MatchPhase.Paused)
            {
                PauseElapsedSec += deltaTime;
                if (PauseElapsedSec >= SimConstants.PauseForfeitTimeoutSec)
                {
                    PhaseTimeRemaining = 0f;
                    TransitionTo(MatchPhase.MatchEnded);
                }

                return;
            }

            if (Phase == MatchPhase.BuildPhase || Phase == MatchPhase.UpgradeBuildPhase)
            {
                PhaseTimeRemaining -= deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    PhaseTimeRemaining = 0f;
                    TransitionTo(MatchPhase.ValidateAndBake);
                }

                return;
            }

            if (Phase == MatchPhase.Countdown)
            {
                PhaseTimeRemaining -= deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    PhaseTimeRemaining = _raceTimeoutSec;
                    TransitionTo(MatchPhase.RacePhase);
                }

                return;
            }

            if (Phase == MatchPhase.RacePhase)
            {
                PhaseTimeRemaining -= deltaTime;
                if (PhaseTimeRemaining <= 0f)
                {
                    PhaseTimeRemaining = 0f;
                }
            }
        }

        private bool TransitionTo(MatchPhase next)
        {
            if (Phase == next)
            {
                return false;
            }

            MatchPhase prev = Phase;
            Phase = next;
            PhaseChanged?.Invoke(prev, next);
            return true;
        }

        /// <summary>Applies authoritative host lifecycle fields onto a non-host client mirror.</summary>
        public void ApplyMirrorState(
            GameMode mode,
            MatchPhase phase,
            float phaseTimeRemaining,
            int roundNumber,
            int winsA,
            int winsB,
            byte matchWinnerSlot)
        {
            Mode = mode;
            RoundNumber = roundNumber;
            WinsA = winsA;
            WinsB = winsB;
            MatchWinnerSlot = matchWinnerSlot;
            PhaseTimeRemaining = phaseTimeRemaining;
            TransitionTo(phase);
        }
    }
}
