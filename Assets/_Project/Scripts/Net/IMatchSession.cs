using System;
using MarbleCraft.Data;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Shared match session contract implemented by both LocalMatchLink (M2) and NetcodeMatchLink (M5).</summary>
    public interface IMatchSession : IMatchLink, IDisposable
    {
        GridWorld World { get; }
        MatchStateRunner StateRunner { get; }
        HostPhysicsRunner PhysicsRunner { get; }
        PlacementValidator Validator { get; }
        PieceSpec[] Specs { get; }
        PieceRegistrySO Registry { get; }

        byte LocalOwnerSlot { get; }
        bool UnlimitedBudget { get; }
        bool CanUndo { get; }
        bool CanRedo { get; }

        /// <summary>Raised immediately when a remote peer leaves cleanly or disconnects unexpectedly.</summary>
        event Action<string> PeerDisconnectedNotice;

        void Tick(float deltaTime);
        void SetUnlimitedBudget(bool unlimited);
        bool SendUndo();
        bool SendRedo();
        void SendClearBoard(ushort restoredKp = SimConstants.DefaultStartingKp);

        TrackData ExportTrackData(ushort budgetKp = SimConstants.DefaultStartingKp);
        bool LoadTrackData(in TrackData data, out RejectReason firstError);
        int ComputePeekTrajectory(Vector3[] outSimPositions, int stepsPerSample = 4, int totalSteps = 100);

        void StartLocalMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true);
        void StartCalibrationMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true);
        void ConfirmArOriginLocked();
        void ReturnToCalibration();
        void ReturnToBuildPreservingTrack();
        bool SetTrackingPaused(bool paused);
    }
}
