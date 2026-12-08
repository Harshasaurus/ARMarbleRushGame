using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using MarbleCraft.Core;
using MarbleCraft.Sim;

namespace DotNetSimCheck
{
    internal static class Program
    {
        private enum TestPhase : byte { Init, Ready, Done }

        private readonly struct PingEvent
        {
            public readonly int Value;
            public PingEvent(int value) => Value = value;
        }

        private static int Main()
        {
            int passed = 0;

            VerifyZeroUnityReferences();
            passed++;

            VerifyCanonicalConstantsAndGridCoords();
            passed++;

            VerifyCoreMessagingAndStateMachine();
            passed++;

            PieceSpec[] specs = BuildTestSpecs();
            VerifyPlacementRulesAndZeroGcAlloc(specs);
            passed++;

            VerifyTrackCodeCodec(specs);
            passed++;

            VerifyMatchStateRunner();
            passed++;

            VerifyM3SimFeatures();
            passed++;

            Console.WriteLine($"[DotNetSimCheck] All {passed} test groups PASSED (M0 boundaries + M1/M3 Sim, SocketSnap, Undo, PuzzleGauntlet, 0 B GC verified).");
            return 0;
        }

        private static void VerifyZeroUnityReferences()
        {
            Assembly simAsm = typeof(GridCoord).Assembly;
            foreach (AssemblyName refAsm in simAsm.GetReferencedAssemblies())
            {
                string n = refAsm.Name ?? string.Empty;
                if (n.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception($"Forbidden Unity reference in MarbleCraft.Sim: {n}");
                }
            }
        }

        private static void VerifyCanonicalConstantsAndGridCoords()
        {
            AssertEqual(16, SimConstants.GridX, "GridX");
            AssertEqual(8, SimConstants.GridY, "GridY");
            AssertEqual(10, SimConstants.GridZ, "GridZ");
            if (Math.Abs(SimConstants.DefaultTableWidthMeters - 0.80f) > 0.0001f)
            {
                throw new Exception("DefaultTableWidthMeters must equal 0.80f");
            }

            if (Math.Abs(SimConstants.DefaultTableDepthMeters - 0.50f) > 0.0001f)
            {
                throw new Exception("DefaultTableDepthMeters must equal 0.50f");
            }

            AssertTrue(new GridCoord(0, 0, 0).IsInBounds(), "Origin in bounds");
            AssertTrue(new GridCoord(15, 7, 9).IsInBounds(), "Max corner in bounds");
            AssertTrue(!new GridCoord(-1, 0, 0).IsInBounds(), "Negative X out of bounds");
            AssertTrue(!new GridCoord(16, 0, 0).IsInBounds(), "X=16 out of bounds");
            AssertTrue(!new GridCoord(0, 8, 0).IsInBounds(), "Y=8 out of bounds");
            AssertTrue(!new GridCoord(0, 0, 10).IsInBounds(), "Z=10 out of bounds");
        }

        private static void VerifyCoreMessagingAndStateMachine()
        {
            var registry = new ServiceRegistry();
            var bus = new EventBus();
            registry.Register<IEventBus>(bus);

            int sum = 0;
            using (IDisposable sub = registry.Resolve<IEventBus>().Subscribe<PingEvent>(e => sum += e.Value))
            {
                bus.Publish(new PingEvent(42));
            }

            bus.Publish(new PingEvent(100));
            AssertEqual(42, sum, "EventBus dispatch & unsubscribe");

            var fsm = new StateMachine<TestPhase>(TestPhase.Init);
            int enterReady = 0;
            fsm.Configure(TestPhase.Ready, onEnter: () => enterReady++);
            AssertTrue(fsm.TransitionTo(TestPhase.Ready), "StateMachine transition");
            AssertTrue(!fsm.TransitionTo(TestPhase.Ready), "Duplicate transition suppressed");
            AssertEqual(1, enterReady, "OnEnter invoked once");
        }

        private static void VerifyPlacementRulesAndZeroGcAlloc(PieceSpec[] specs)
        {
            var world = new GridWorld(GameMode.SharedChaos, 500);
            var bfs = new SolvabilityBfs();
            var validator = new PlacementValidator(world, specs, bfs);

            // Multi-cell rotation + overlap
            AssertTrue(validator.TryPlace(3, new GridCoord(8, 0, 6), 1, 1, 0, MatchPhase.BuildPhase).Accepted, "Rot=1 bridge");
            AssertTrue(world.IsOccupied(new GridCoord(8, 0, 5)), "Rot=1 offset occupied");
            AssertEqual((int)RejectReason.CellOccupied, (int)validator.TryPlace(0, new GridCoord(8, 0, 5), 0, 1, 0, MatchPhase.BuildPhase).Reason, "Overlap");
            AssertEqual((int)RejectReason.ProtectedHalo, (int)validator.TryPlace(0, new GridCoord(14, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Reason, "Finish halo");

            // Ownership + KP refund
            AssertEqual((int)RejectReason.NotOwner, (int)validator.TryRemove(new GridCoord(8, 0, 6), 2, MatchPhase.BuildPhase).Reason, "Other owner remove");
            AssertEqual(500, validator.TryRemove(new GridCoord(8, 0, 6), 1, MatchPhase.BuildPhase).RemainingKp, "100% KP refund");

            // BlocksFinish test
            for (int y = 0; y <= 1; y++)
            {
                AssertTrue(validator.TryPlace(4, new GridCoord(14, y, 3), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Wall L");
                AssertTrue(validator.TryPlace(4, new GridCoord(15, y, 3), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Wall L2");
                AssertTrue(validator.TryPlace(4, new GridCoord(14, y, 6), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Wall R");
                AssertTrue(validator.TryPlace(4, new GridCoord(15, y, 6), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Wall R2");
            }

            AssertTrue(validator.TryPlace(4, new GridCoord(14, 2, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Roof 1");
            AssertTrue(validator.TryPlace(4, new GridCoord(15, 2, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Roof 2");
            AssertTrue(validator.TryPlace(4, new GridCoord(14, 2, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Roof 3");
            AssertTrue(validator.TryPlace(4, new GridCoord(15, 2, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Roof 4");
            AssertTrue(validator.TryPlace(4, new GridCoord(13, 1, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Front top 1");
            AssertTrue(validator.TryPlace(4, new GridCoord(13, 1, 5), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Front top 2");
            AssertTrue(validator.TryPlace(4, new GridCoord(13, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Front low 1");
            AssertEqual((int)RejectReason.BlocksFinish, (int)validator.TryPlace(4, new GridCoord(13, 0, 5), 0, 1, 0, MatchPhase.BuildPhase).Reason, "Wall finish rejected");

            // Zero-GC verification on hot path
            validator.TryPlace(0, new GridCoord(5, 0, 2), 0, 1, 0, MatchPhase.BuildPhase);
            validator.TryRemove(new GridCoord(5, 0, 2), 1, MatchPhase.BuildPhase);

            long before = GC.GetAllocatedBytesForCurrentThread();
            PlacementResult res = validator.TryPlace(0, new GridCoord(5, 0, 2), 0, 1, 0, MatchPhase.BuildPhase, 25.0);
            if (res.Accepted)
            {
                validator.TryRemove(new GridCoord(5, 0, 2), 1, MatchPhase.BuildPhase, 26.0);
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            AssertEqual(0, (int)(after - before), "Zero GC bytes allocated during Place+BFS+Remove");
        }

        private static void VerifyTrackCodeCodec(PieceSpec[] specs)
        {
            var pieces = new PlacedPieceRecord[64];
            int idx = 0;
            for (int x = 4; x < 12; x++)
            {
                for (int z = 0; z < 8; z++)
                {
                    pieces[idx++] = new PlacedPieceRecord((ushort)((idx & 1) == 0 ? 0 : 2), (byte)x, 0, (byte)z, (byte)((x + z) & 3), idx <= 32 ? (byte)1 : (byte)2, (byte)(idx & 3));
                }
            }

            string code = TrackCodeCodec.Encode(new TrackData(GameMode.SharedChaos, 500, pieces));
            TrackDecodeResult res = TrackCodeCodec.Decode(code, specs);
            AssertTrue(res.IsSuccess, "64-piece TrackCode decode");
            AssertEqual(64, res.Track.Pieces.Length, "64 pieces decoded");

            byte[] bomb = new byte[SimConstants.MaxTrackCodeDecompressedBytes + 2048];
            using (var ms = new MemoryStream())
            {
                using (var d = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                {
                    d.Write(bomb, 0, bomb.Length);
                }

                string bombCode = "MR1-" + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                AssertEqual((int)TrackDecodeStatus.ZipBombExceeded, (int)TrackCodeCodec.Decode(bombCode, specs).Status, "ZipBomb guard");
            }
        }

        private static void VerifyMatchStateRunner()
        {
            var world = new GridWorld(GameMode.BestOf3, 100);
            var runner = new MatchStateRunner(GameMode.BestOf3);
            AssertTrue(runner.BeginCalibration(), "BeginCalibration");
            AssertTrue(runner.ConfirmLocalOriginLocked(), "ConfirmLocalOriginLocked");
            AssertTrue(runner.StartBuildPhase(), "StartBuildPhase");
            AssertTrue(runner.ConfirmBuildReady(), "ConfirmBuildReady");
            AssertTrue(runner.CompleteValidateAndBake(), "CompleteValidateAndBake");
            runner.Step(3.5f);
            AssertEqual((int)MatchPhase.RacePhase, (int)runner.Phase, "Countdown to RacePhase");
            AssertTrue(runner.CompleteRace(1, world), "CompleteRace round 1");
            AssertEqual((int)MatchPhase.UpgradeBuildPhase, (int)runner.Phase, "BestOf3 UpgradeBuildPhase");
            AssertEqual(150, world.GetOwnerKp(1), "BestOf3 +50 KP");
        }

        private static void VerifyM3SimFeatures()
        {
            PieceSpec[] specs14 = BuildCanonical14Specs();
            var world = new GridWorld(GameMode.SoloPuzzle, 500);
            var bfs = new SolvabilityBfs();
            var validator = new PlacementValidator(world, specs14, bfs);

            // 1. SocketSnapAssist auto-rotation
            AssertTrue(validator.TryPlace(0, new GridCoord(3, 5, 2), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Seed ramp");
            SocketSnapResult snap = SocketSnapAssist.Evaluate(world, validator, specs14, 0, new GridCoord(4, 5, 2), 2, 1, allowAutoRotate: true);
            AssertTrue(snap.IsValid, "Snap target valid");
            AssertTrue(snap.SnappedToSocket, "Snapped to open exit");
            AssertEqual(0, snap.RotStepsY, "Auto-rotated from 2 to 0");

            // 2. Low-speed loop_360 warning
            SocketSnapResult loopNoBoost = SocketSnapAssist.Evaluate(world, validator, specs14, 6, new GridCoord(5, 5, 2), 0, 1, allowAutoRotate: false);
            AssertTrue(loopNoBoost.LowSpeedWarning, "No booster upstream -> warning");
            AssertTrue(validator.TryPlace(5, new GridCoord(4, 5, 2), 0, 1, 0, MatchPhase.BuildPhase).Accepted, "Place booster");
            SocketSnapResult loopWithBoost = SocketSnapAssist.Evaluate(world, validator, specs14, 6, new GridCoord(5, 5, 2), 0, 1, allowAutoRotate: false);
            AssertTrue(!loopWithBoost.LowSpeedWarning, "Booster upstream -> no warning");

            // 3. TrackUndoHistory push/undo/redo + UnlimitedBudget
            var history = new TrackUndoHistory();
            var recTest = new PlacedPieceRecord(0, 6, 0, 2, 0, 1);
            AssertTrue(validator.TryPlace(0, recTest.Origin, recTest.RotStepsY, recTest.OwnerSlot, recTest.Flags, MatchPhase.BuildPhase).Accepted, "Place test undo piece");
            history.Push(new TrackEditAction(TrackEditActionKind.Placed, recTest));
            AssertTrue(history.CanUndo, "CanUndo");
            AssertTrue(history.TryUndo(validator, MatchPhase.BuildPhase).Accepted, "TryUndo");
            AssertTrue(!world.IsOccupied(recTest.Origin), "Undo vacated cell");
            AssertTrue(history.CanRedo, "CanRedo");
            AssertTrue(history.TryRedo(validator, MatchPhase.BuildPhase).Accepted, "TryRedo");
            AssertTrue(world.IsOccupied(recTest.Origin), "Redo restored cell");
            validator.SetUnlimitedBudget(true);
            AssertTrue(validator.UnlimitedBudget, "UnlimitedBudget set");

            // 4. All 5 PuzzleGauntlet presets decode & place cleanly
            PuzzleGauntletPreset[] presets = PuzzleGauntletCatalog.GetPresets(specs14);
            AssertEqual(5, presets.Length, "5 presets");
            for (int i = 0; i < presets.Length; i++)
            {
                TrackDecodeResult dec = TrackCodeCodec.Decode(presets[i].TrackCode, specs14);
                if (!dec.IsSuccess)
                {
                    throw new Exception($"Preset {presets[i].Id} decode failed: {dec.Status} ({dec.PlacementReason}) - {dec.Message}");
                }
                var pWorld = new GridWorld(GameMode.SoloPuzzle, Math.Max((ushort)500, presets[i].BudgetKp));
                var pVal = new PlacementValidator(pWorld, specs14, new SolvabilityBfs());
                for (int p = 0; p < dec.Track.Pieces.Length; p++)
                {
                    PlacedPieceRecord rec = dec.Track.Pieces[p];
                    PlacementResult r = pVal.TryPlace(rec.PaletteIndex, new GridCoord(rec.X, rec.Y, rec.Z), rec.RotStepsY, rec.OwnerSlot, rec.Flags, MatchPhase.BuildPhase);
                    if (!r.Accepted)
                    {
                        throw new Exception($"Preset {presets[i].Id} piece #{p} (id={rec.PaletteIndex} at {rec.X},{rec.Y},{rec.Z} rot={rec.RotStepsY}) rejected: {r.Reason}");
                    }
                }
            }

            AssertEqual(30, presets[4].PieceCount, "G5_MASTER30 has 30 pieces");
        }

        private static PieceSpec[] BuildCanonical14Specs()
        {
            GridOffset[] single = { new GridOffset(0, 0, 0) };
            GridOffset[] span2X = { new GridOffset(0, 0, 0), new GridOffset(1, 0, 0) };
            GridOffset[] tall2Y = { new GridOffset(0, 0, 0), new GridOffset(0, 1, 0) };
            GridOffset[] loop2X3Y2Z =
            {
                new GridOffset(0, 0, 0), new GridOffset(1, 0, 0), new GridOffset(0, 0, 1), new GridOffset(1, 0, 1),
                new GridOffset(0, 1, 0), new GridOffset(1, 1, 0), new GridOffset(0, 1, 1), new GridOffset(1, 1, 1),
                new GridOffset(0, 2, 0), new GridOffset(1, 2, 0), new GridOffset(0, 2, 1), new GridOffset(1, 2, 1)
            };
            GridOffset[] funnel2X2X2 =
            {
                new GridOffset(0, 0, 0), new GridOffset(1, 0, 0), new GridOffset(0, 0, 1), new GridOffset(1, 0, 1),
                new GridOffset(0, 1, 0), new GridOffset(1, 1, 0), new GridOffset(0, 1, 1), new GridOffset(1, 1, 1)
            };
            SocketDef[] straight =
            {
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false)
            };
            return new[]
            {
                new PieceSpec(0, "ramp_gentle", PieceCategory.Structural, 5, 0, single, straight),
                new PieceSpec(1, "ramp_steep", PieceCategory.Structural, 8, 0, tall2Y, new[] { new SocketDef(new GridOffset(0, 1, 0), SocketMask.NegX, true, acceptsDropIn: true), new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false) }),
                new PieceSpec(2, "turn_banked_90", PieceCategory.Structural, 6, 0, single, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true), new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosZ, false) }),
                new PieceSpec(3, "bridge_flat_2", PieceCategory.Structural, 8, 0, span2X, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true), new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosX, false) }),
                new PieceSpec(4, "riser_pillar", PieceCategory.Structural, 3, 0, single, Array.Empty<SocketDef>()),
                new PieceSpec(5, "booster_em", PieceCategory.Kinetic, 18, 0, single, straight),
                new PieceSpec(6, "loop_360", PieceCategory.Kinetic, 22, 0, loop2X3Y2Z, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true), new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosX, false) }),
                new PieceSpec(7, "jump_spring", PieceCategory.Kinetic, 14, 0, single, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true), new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false, deltaY: 1) }),
                new PieceSpec(8, "funnel_spiral", PieceCategory.Kinetic, 20, 0, funnel2X2X2, new[]
                {
                    new SocketDef(new GridOffset(0, 1, 0), SocketMask.NegX | SocketMask.NegZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(1, 1, 0), SocketMask.PosX | SocketMask.NegZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 1, 1), SocketMask.NegX | SocketMask.PosZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(1, 1, 1), SocketMask.PosX | SocketMask.PosZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.None, false, deltaY: -1)
                }),
                new PieceSpec(9, "splitter_flipflop", PieceCategory.Tactical, 16, 0, span2X, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true), new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosZ | SocketMask.NegZ, false) }),
                new PieceSpec(10, "bumper_peg", PieceCategory.Tactical, 10, 0, single, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, true, acceptsDropIn: true), new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, false) }),
                new PieceSpec(11, "gel_slow", PieceCategory.Tactical, 12, 0, single, straight),
                new PieceSpec(12, "checkpoint_gate", PieceCategory.Utility, 10, 0, single, straight),
                new PieceSpec(13, "portal_pair", PieceCategory.Utility, 30, 2, single, new[] { new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true, acceptsDropIn: true), new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false) })
            };
        }

        private static PieceSpec[] BuildTestSpecs()
        {
            GridOffset[] single = { new GridOffset(0, 0, 0) };
            GridOffset[] span2X = { new GridOffset(0, 0, 0), new GridOffset(1, 0, 0) };
            SocketDef[] straight =
            {
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false)
            };

            return new[]
            {
                new PieceSpec(0, "ramp_gentle", PieceCategory.Structural, 5, 0, single, straight),
                new PieceSpec(1, "ramp_steep", PieceCategory.Structural, 8, 0, single, straight),
                new PieceSpec(2, "turn_banked_90", PieceCategory.Structural, 6, 0, single, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosZ, false)
                }),
                new PieceSpec(3, "bridge_flat_2", PieceCategory.Structural, 8, 0, span2X, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosX, false)
                }),
                new PieceSpec(4, "riser_pillar", PieceCategory.Structural, 3, 0, single, Array.Empty<SocketDef>())
            };
        }

        private static void AssertEqual(int expected, int actual, string label)
        {
            if (expected != actual)
            {
                throw new Exception($"{label}: expected {expected}, got {actual}");
            }
        }

        private static void AssertTrue(bool condition, string label)
        {
            if (!condition)
            {
                throw new Exception($"Assertion failed: {label}");
            }
        }
    }
}
