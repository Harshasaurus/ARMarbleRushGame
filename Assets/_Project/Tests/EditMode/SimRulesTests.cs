using System.Diagnostics;
using MarbleCraft.Sim;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M1 GridWorld rules, budgets, ownership, BFS solvability, zero-GC alloc, and match states.</summary>
    public sealed class SimRulesTests
    {
        private PieceSpec[] _specs;

        [SetUp]
        public void SetUp()
        {
            _specs = TestPieceSpecs.CreateCanonicalCatalog();
        }

        [Test]
        public void Occupancy_MultiCell_And_FourRotations_PreventPartialOverlaps()
        {
            var world = new GridWorld(GameMode.SharedChaos, 200);
            var validator = new PlacementValidator(world, _specs);

            // bridge_flat_2 (index 3) has offsets (0,0,0) and (1,0,0) at rot=0
            Assert.IsTrue(validator.TryPlace(3, new GridCoord(4, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(new GridCoord(5, 0, 4)));

            // Overlap on second cell (5,0,4) must be rejected cleanly
            PlacementResult overlap = validator.TryPlace(0, new GridCoord(5, 0, 4), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.IsFalse(overlap.Accepted);
            Assert.AreEqual(RejectReason.CellOccupied, overlap.Reason);

            // Check 90 deg rotation (rot=1 -> +X becomes -Z): origin (8,0,6) occupies (8,0,6) and (8,0,5)
            Assert.IsTrue(validator.TryPlace(3, new GridCoord(8, 0, 6), 1, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(new GridCoord(8, 0, 5)));

            // Check 180 deg rotation (rot=2 -> +X becomes -X): origin (10,0,2) occupies (10,0,2) and (9,0,2)
            Assert.IsTrue(validator.TryPlace(3, new GridCoord(10, 0, 2), 2, 2, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(new GridCoord(9, 0, 2)));

            // Check 270 deg rotation (rot=3 -> +X becomes +Z): origin (10,0,7) occupies (10,0,7) and (10,0,8)
            Assert.IsTrue(validator.TryPlace(3, new GridCoord(10, 0, 7), 3, 2, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(new GridCoord(10, 0, 8)));

            // Out-of-bounds extension at rot=3 from (10,0,9) -> tries (10,0,10)
            PlacementResult oob = validator.TryPlace(3, new GridCoord(10, 0, 9), 3, 2, 0, MatchPhase.BuildPhase);
            Assert.IsFalse(oob.Accepted);
            Assert.AreEqual(RejectReason.OutOfBounds, oob.Reason);
        }

        [Test]
        public void ProtectedHalos_And_DuelSplitLanes_AreStrictlyEnforced()
        {
            var world = new GridWorld(GameMode.Duel, 100);
            var validator = new PlacementValidator(world, _specs);

            // Start A halo (1,6,2), Start B halo (1,6,7), Finish halo (14,0,4)
            Assert.AreEqual(RejectReason.ProtectedHalo, validator.TryPlace(0, new GridCoord(1, 6, 2), 0, 1, 0, MatchPhase.BuildPhase).Reason);
            Assert.AreEqual(RejectReason.ProtectedHalo, validator.TryPlace(0, new GridCoord(1, 6, 7), 0, 2, 0, MatchPhase.BuildPhase).Reason);
            Assert.AreEqual(RejectReason.ProtectedHalo, validator.TryPlace(0, new GridCoord(14, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Reason);

            // Player A owns Z in [0..4], cannot build at Z=5; Player B owns Z in [5..9], cannot build at Z=4
            Assert.AreEqual(RejectReason.OutOfBounds, validator.TryPlace(0, new GridCoord(5, 0, 5), 0, 1, 0, MatchPhase.BuildPhase).Reason);
            Assert.AreEqual(RejectReason.OutOfBounds, validator.TryPlace(0, new GridCoord(5, 0, 4), 0, 2, 0, MatchPhase.BuildPhase).Reason);
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(5, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(5, 0, 5), 0, 2, 0, MatchPhase.BuildPhase).Accepted);
        }

        [Test]
        public void KpBudget_100PercentRefund_And_OwnershipRules_WorkAccurately()
        {
            var world = new GridWorld(GameMode.SharedChaos, 20);
            var validator = new PlacementValidator(world, _specs);

            // Place preset (ownerSlot 0) at no KP cost
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(4, 0, 2), 0, 0, 0, MatchPhase.BuildPhase).Accepted);

            // Player 1 places booster_em (18 KP) -> 2 KP left
            PlacementResult p1 = validator.TryPlace(5, new GridCoord(6, 0, 2), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.IsTrue(p1.Accepted);
            Assert.AreEqual(2, p1.RemainingKp);

            // Cannot afford ramp_gentle (5 KP) with 2 KP
            PlacementResult broke = validator.TryPlace(0, new GridCoord(7, 0, 2), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.AreEqual(RejectReason.InsufficientKP, broke.Reason);

            // Player 2 cannot delete or rotate Player 1 piece or Preset piece
            Assert.AreEqual(RejectReason.NotOwner, validator.TryRemove(new GridCoord(6, 0, 2), 2, MatchPhase.BuildPhase).Reason);
            Assert.AreEqual(RejectReason.NotOwner, validator.TryRotate(new GridCoord(6, 0, 2), 1, 2, MatchPhase.BuildPhase).Reason);
            Assert.AreEqual(RejectReason.NotOwner, validator.TryRemove(new GridCoord(4, 0, 2), 1, MatchPhase.BuildPhase).Reason);

            // Player 1 can rotate and remove their own piece, getting full 18 KP refund
            Assert.IsTrue(validator.TryRotate(new GridCoord(6, 0, 2), 1, 1, MatchPhase.BuildPhase).Accepted);
            PlacementResult removed = validator.TryRemove(new GridCoord(6, 0, 2), 1, MatchPhase.BuildPhase);
            Assert.IsTrue(removed.Accepted);
            Assert.AreEqual(20, removed.RemainingKp);
            Assert.IsFalse(world.IsOccupied(new GridCoord(6, 0, 2)));
        }

        [Test]
        public void PieceCaps_WrongPhase_And_RateLimit_ReturnCanonicalRejectReasons()
        {
            var world = new GridWorld(GameMode.SharedChaos, 500);
            var validator = new PlacementValidator(world, _specs);

            Assert.AreEqual(RejectReason.WrongPhase, validator.TryPlace(0, new GridCoord(4, 0, 1), 0, 1, 0, MatchPhase.RacePhase).Reason);

            // portal_pair (index 13) has MaxPerPlayer = 2
            Assert.IsTrue(validator.TryPlace(13, new GridCoord(4, 0, 1), 0, 1, 1, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(13, new GridCoord(8, 0, 1), 0, 1, 1, MatchPhase.BuildPhase).Accepted);
            Assert.AreEqual(RejectReason.PieceCap, validator.TryPlace(13, new GridCoord(10, 0, 1), 0, 1, 1, MatchPhase.BuildPhase).Reason);

            // Rate limiter allows 5 commands within 1.0s and blocks the 6th
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(validator.TryPlace(4, new GridCoord(3 + i, 0, 8), 0, 2, 0, MatchPhase.BuildPhase, nowSec: 10.0 + i * 0.05).Accepted);
            }

            PlacementResult rateLimited = validator.TryPlace(4, new GridCoord(10, 0, 8), 0, 2, 0, MatchPhase.BuildPhase, nowSec: 10.30);
            Assert.AreEqual(RejectReason.RateLimited, rateLimited.Reason);

            // Per-player 32 piece cap check
            world.Reset(GameMode.SharedChaos, 1000);
            int placed = 0;
            for (int x = 3; x <= 10 && placed < SimConstants.MaxPiecesPerPlayer; x++)
            {
                for (int z = 0; z < 4 && placed < SimConstants.MaxPiecesPerPlayer; z++)
                {
                    Assert.IsTrue(validator.TryPlace(4, new GridCoord(x, 0, z), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
                    placed++;
                }
            }

            Assert.AreEqual(RejectReason.PieceCap, validator.TryPlace(4, new GridCoord(11, 0, 0), 0, 1, 0, MatchPhase.BuildPhase).Reason);
        }

        [Test]
        public void SolvabilityBfs_RejectsCompletelyWalledFinish_And_AllowsBypassOrSockets()
        {
            var world = new GridWorld(GameMode.SharedChaos, 500);
            var validator = new PlacementValidator(world, _specs);

            // Surround the 2x2x2 Finish Halo (14..15, 0..1, 4..5) on left, sides, and ceiling with socketless riser_pillar (index 4).
            // Leave (13, 0, 5) as final sealing brick to test BlocksFinish trigger.
            for (int y = 0; y <= 1; y++)
            {
                Assert.IsTrue(validator.TryPlace(4, new GridCoord(14, y, 3), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
                Assert.IsTrue(validator.TryPlace(4, new GridCoord(15, y, 3), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
                Assert.IsTrue(validator.TryPlace(4, new GridCoord(14, y, 6), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
                Assert.IsTrue(validator.TryPlace(4, new GridCoord(15, y, 6), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            }

            // Cap top (14..15, 2, 4..5) and seal (13, 1, 4..5) + (13, 0, 4) -> still one open floor cell at (13, 0, 5)
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(14, 2, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(15, 2, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(14, 2, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(15, 2, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(13, 1, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(13, 1, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryPlace(4, new GridCoord(13, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);

            int kpBeforeWall = world.GetOwnerKp(1);

            // Placing solid riser_pillar at (13,0,5) seals every Finish entry -> rejected with BlocksFinish
            PlacementResult blocked = validator.TryPlace(4, new GridCoord(13, 0, 5), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.IsFalse(blocked.Accepted);
            Assert.AreEqual(RejectReason.BlocksFinish, blocked.Reason);
            Assert.AreEqual(kpBeforeWall, world.GetOwnerKp(1));
            Assert.IsFalse(world.IsOccupied(new GridCoord(13, 0, 5)));

            // Placing a connected straight track piece (ramp_gentle, index 0) at (13,0,5) provides socket -X -> +X into Finish!
            PlacementResult connected = validator.TryPlace(0, new GridCoord(13, 0, 5), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.IsTrue(connected.Accepted);
        }

        [Test]
        public void PlacementValidator_And_SolvabilityBfs_ExecuteUnderZeroPointTwoMs_WithZeroGcAlloc()
        {
            var world = new GridWorld(GameMode.SharedChaos, 500);
            var bfs = new SolvabilityBfs();
            var validator = new PlacementValidator(world, _specs, bfs);

            // Warmup JIT paths prior to GC and latency measurement
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(5, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(validator.TryRemove(new GridCoord(5, 0, 4), 1, MatchPhase.BuildPhase).Accepted);

            Assert.That(() =>
            {
                PlacementResult placed = validator.TryPlace(0, new GridCoord(6, 0, 4), 0, 1, 0, MatchPhase.BuildPhase, nowSec: 5.0);
                if (placed.Accepted)
                {
                    validator.TryRemove(new GridCoord(6, 0, 4), 1, MatchPhase.BuildPhase, nowSec: 6.0);
                }
            }, new NotConstraint(new AllocatingGCMemoryConstraint()));

            var sw = Stopwatch.StartNew();
            const int iterations = 100;
            for (int i = 0; i < iterations; i++)
            {
                validator.TryPlace(0, new GridCoord(7, 0, 4), 0, 1, 0, MatchPhase.BuildPhase);
                validator.TryRemove(new GridCoord(7, 0, 4), 1, MatchPhase.BuildPhase);
            }
            sw.Stop();

            double avgMs = sw.Elapsed.TotalMilliseconds / iterations;
            Assert.Less(avgMs, 0.2, $"Average Place+BFS+Remove took {avgMs:F4} ms (budget < 0.2 ms).");
        }

        [Test]
        public void MatchStateRunner_HandlesBestOf3_PauseResume_And_ForfeitTimeout()
        {
            var world = new GridWorld(GameMode.BestOf3, 100);
            var runner = new MatchStateRunner(GameMode.BestOf3);

            Assert.IsTrue(runner.BeginCalibration());
            Assert.IsTrue(runner.ConfirmLocalOriginLocked());
            Assert.IsTrue(runner.StartBuildPhase());
            Assert.AreEqual(MatchPhase.BuildPhase, runner.Phase);

            // Pause freezes build timer; resume restores BuildPhase
            float beforePause = runner.PhaseTimeRemaining;
            Assert.IsTrue(runner.Pause(PauseReason.TrackingLost));
            runner.Step(2.0f);
            Assert.AreEqual(MatchPhase.Paused, runner.Phase);
            Assert.AreEqual(beforePause, runner.PhaseTimeRemaining, 0.001f);
            Assert.IsTrue(runner.Resume());
            Assert.AreEqual(MatchPhase.BuildPhase, runner.Phase);

            // Round 1 -> Race -> Round 2 UpgradeBuildPhase (+50 KP)
            Assert.IsTrue(runner.ConfirmBuildReady());
            Assert.IsTrue(runner.CompleteValidateAndBake());
            runner.Step(SimConstants.CountdownDurationSec + 0.1f);
            Assert.AreEqual(MatchPhase.RacePhase, runner.Phase);

            Assert.IsTrue(runner.CompleteRace(1, world));
            Assert.AreEqual(MatchPhase.UpgradeBuildPhase, runner.Phase);
            Assert.AreEqual(2, runner.RoundNumber);
            Assert.AreEqual(150, world.GetOwnerKp(1));

            // Round 2 win by Player 1 finishes Best-of-3 cleanly (2-0)
            Assert.IsTrue(runner.ConfirmBuildReady());
            Assert.IsTrue(runner.CompleteValidateAndBake());
            runner.Step(SimConstants.CountdownDurationSec + 0.1f);
            Assert.IsTrue(runner.CompleteRace(1, world));
            Assert.AreEqual(MatchPhase.MatchEnded, runner.Phase);
            Assert.AreEqual(1, runner.MatchWinnerSlot);

            // Pause 20s forfeit timeout test
            var forfeitRunner = new MatchStateRunner(GameMode.Duel);
            forfeitRunner.BeginCalibration();
            forfeitRunner.ConfirmLocalOriginLocked();
            forfeitRunner.StartBuildPhase();
            forfeitRunner.Pause(PauseReason.PeerDisconnected);
            forfeitRunner.Step(SimConstants.PauseForfeitTimeoutSec + 0.1f);
            Assert.AreEqual(MatchPhase.MatchEnded, forfeitRunner.Phase);
        }

        [Test]
        public void Loop360_OccupiesCorkscrewDepthCells_PreventingAdjacentOverlaps()
        {
            var world = new GridWorld(GameMode.SharedChaos, 300);
            var validator = new PlacementValidator(world, _specs);

            // loop_360 (index 6) occupies 2x3x2: X in [6..7], Y in [0..2], Z in [4..5] at rot=0
            Assert.IsTrue(validator.TryPlace(6, new GridCoord(6, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(new GridCoord(7, 2, 5)));

            // Adjacent +Z overhang cell (6, 0, 5) must reject overlap cleanly
            PlacementResult sideOverlap = validator.TryPlace(0, new GridCoord(6, 0, 5), 0, 1, 0, MatchPhase.BuildPhase);
            Assert.IsFalse(sideOverlap.Accepted);
            Assert.AreEqual(RejectReason.CellOccupied, sideOverlap.Reason);

            // Non-overlapping exit after X=7 is still accepted
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(8, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
        }

        [Test]
        public void TrackExtensionAssist_CollectsValidOpenEndExtensions_ZeroAlloc()
        {
            var world = new GridWorld(GameMode.SoloPuzzle, 500);
            var validator = new PlacementValidator(world, _specs);
            var buffer = new ExtensionCandidate[8];

            // Bridge at (6, 0, 4), rot=0 -> forward (8, 0, 4) and backward (4, 0, 4)
            var bridgeRec = new PlacedPieceRecord(3, 6, 0, 4, 0, 1);
            Assert.IsTrue(validator.TryPlace(bridgeRec.PaletteIndex, bridgeRec.Origin, bridgeRec.RotStepsY, 1, 0, MatchPhase.BuildPhase).Accepted);

            int count = TrackExtensionAssist.CollectSamePieceExtensions(world, validator, _specs, bridgeRec, 1, buffer);
            Assert.AreEqual(2, count);
            Assert.AreEqual(new GridCoord(8, 0, 4), buffer[0].Origin);
            Assert.IsTrue(buffer[0].IsForwardExit);
            Assert.AreEqual(new GridCoord(4, 0, 4), buffer[1].Origin);
            Assert.IsFalse(buffer[1].IsForwardExit);

            // Occupy (5, 0, 4) upstream -> backward end no longer open, only forward (8, 0, 4) remains
            Assert.IsTrue(validator.TryPlace(0, new GridCoord(5, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            int openAfter = TrackExtensionAssist.CollectSamePieceExtensions(world, validator, _specs, bridgeRec, 1, buffer);
            Assert.AreEqual(1, openAfter);
            Assert.AreEqual(new GridCoord(8, 0, 4), buffer[0].Origin);

            // Ramp gentle steps cleanly downhill (Y-1) forward and uphill (Y+1) backward
            var rampRec = new PlacedPieceRecord(0, 4, 4, 2, 0, 1);
            Assert.IsTrue(validator.TryPlace(rampRec.PaletteIndex, rampRec.Origin, 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            int rampCount = TrackExtensionAssist.CollectSamePieceExtensions(world, validator, _specs, rampRec, 1, buffer);
            Assert.AreEqual(2, rampCount);
            Assert.AreEqual(new GridCoord(5, 3, 2), buffer[0].Origin);
            Assert.AreEqual(new GridCoord(3, 5, 2), buffer[1].Origin);

            // Riser pillar extends directly upward
            var pillarRec = new PlacedPieceRecord(4, 10, 0, 7, 0, 1);
            Assert.IsTrue(validator.TryPlace(pillarRec.PaletteIndex, pillarRec.Origin, 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            int pillarCount = TrackExtensionAssist.CollectSamePieceExtensions(world, validator, _specs, pillarRec, 1, buffer);
            Assert.AreEqual(1, pillarCount);
            Assert.AreEqual(new GridCoord(10, 1, 7), buffer[0].Origin);

            Assert.That(() =>
            {
                TrackExtensionAssist.CollectSamePieceExtensions(world, validator, _specs, bridgeRec, 1, buffer);
            }, UnityEngine.TestTools.Constraints.Is.Not.AllocatingGCMemory());

            // Cross-piece extension: switching selected piece type updates open-end shadow to new piece type
            // Bridge at (6, 0, 4) -> switch selection to turn_banked_90 (index 2) -> aligned at (8, 0, 4)
            int turnCount = TrackExtensionAssist.CollectExtensionsForPiece(world, validator, _specs, bridgeRec, 2, 0, 1, buffer);
            Assert.GreaterOrEqual(turnCount, 1);
            Assert.AreEqual(2, buffer[0].PaletteIndex);
            Assert.AreEqual(new GridCoord(8, 0, 4), buffer[0].Origin);

            // Downhill ramp at (4, 4, 2) -> switch to flush booster_em (index 5) connects at same exit Y=4!
            int boosterCount = TrackExtensionAssist.CollectExtensionsForPiece(world, validator, _specs, rampRec, 5, 0, 1, buffer);
            Assert.GreaterOrEqual(boosterCount, 1);
            Assert.AreEqual(5, buffer[0].PaletteIndex);
            Assert.AreEqual(new GridCoord(5, 4, 2), buffer[0].Origin);
        }
    }
}
