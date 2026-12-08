using System;
using System.Collections.Generic;
using System.IO;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M3 sim extensions (SocketSnapAssist, Undo/Redo, UnlimitedBudget, PuzzleGauntlets), QR encoder, JSON storage, and 15th-piece zero-code extensibility.</summary>
    public sealed class M3SimAndQrTests
    {
        [Test]
        public void SocketSnapAssist_AutoRotatesAndFlagsLowSpeedLoopWarning()
        {
            PieceSpec[] specs = TestPieceSpecs.CreateCanonicalCatalog();
            var world = new GridWorld(GameMode.SoloPuzzle, 500);
            var validator = new PlacementValidator(world, specs, new SolvabilityBfs());

            Assert.IsTrue(validator.TryPlace(0, new GridCoord(3, 5, 2), 0, 1, 0, MatchPhase.BuildPhase).Accepted);

            // Candidate ramp_gentle initially rotated 180 deg should auto-snap to rot=0 facing +X
            SocketSnapResult snap = SocketSnapAssist.Evaluate(world, validator, specs, 0, new GridCoord(4, 5, 2), 2, 1, allowAutoRotate: true);
            Assert.IsTrue(snap.IsValid);
            Assert.IsTrue(snap.SnappedToSocket);
            Assert.AreEqual(0, snap.RotStepsY);

            // Loop placed directly after gentle ramp lacks upstream boost -> LowSpeedWarning == true
            SocketSnapResult loopSlow = SocketSnapAssist.Evaluate(world, validator, specs, 6, new GridCoord(5, 5, 2), 0, 1, allowAutoRotate: false);
            Assert.IsTrue(loopSlow.IsValid);
            Assert.IsTrue(loopSlow.LowSpeedWarning);

            // Adding booster_em upstream clears warning
            Assert.IsTrue(validator.TryPlace(5, new GridCoord(4, 5, 2), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            SocketSnapResult loopFast = SocketSnapAssist.Evaluate(world, validator, specs, 6, new GridCoord(5, 5, 2), 0, 1, allowAutoRotate: false);
            Assert.IsTrue(loopFast.IsValid);
            Assert.IsFalse(loopFast.LowSpeedWarning);
        }

        [Test]
        public void TrackUndoHistory_And_UnlimitedBudget_RestoreExactGridAndKpState()
        {
            PieceSpec[] specs = TestPieceSpecs.CreateCanonicalCatalog();
            var world = new GridWorld(GameMode.SoloPuzzle, 100);
            var validator = new PlacementValidator(world, specs, new SolvabilityBfs());
            var history = new TrackUndoHistory();

            var rec = new PlacedPieceRecord(0, 6, 1, 4, 0, 1);
            Assert.IsTrue(validator.TryPlace(rec.PaletteIndex, rec.Origin, rec.RotStepsY, rec.OwnerSlot, rec.Flags, MatchPhase.BuildPhase).Accepted);
            history.Push(new TrackEditAction(TrackEditActionKind.Placed, rec));
            Assert.AreEqual(95, world.GetOwnerKp(1));

            Assert.IsTrue(history.TryUndo(validator, MatchPhase.BuildPhase).Accepted);
            Assert.IsFalse(world.IsOccupied(rec.Origin));
            Assert.AreEqual(100, world.GetOwnerKp(1));

            Assert.IsTrue(history.TryRedo(validator, MatchPhase.BuildPhase).Accepted);
            Assert.IsTrue(world.IsOccupied(rec.Origin));
            Assert.AreEqual(95, world.GetOwnerKp(1));

            validator.SetUnlimitedBudget(true);
            Assert.IsTrue(validator.TryPlace(13, new GridCoord(7, 1, 4), 0, 1, 1, MatchPhase.BuildPhase).Accepted);
            Assert.AreEqual(95, world.GetOwnerKp(1), "UnlimitedBudget must not charge KP.");
        }

        [Test]
        public void PuzzleGauntletCatalog_All5PresetsDecodeAndValidateCleanly()
        {
            PieceSpec[] specs = TestPieceSpecs.CreateCanonicalCatalog();
            PuzzleGauntletPreset[] presets = PuzzleGauntletCatalog.GetPresets(specs);
            Assert.AreEqual(5, presets.Length);
            Assert.AreEqual(30, presets[4].PieceCount);

            for (int i = 0; i < presets.Length; i++)
            {
                TrackDecodeResult dec = TrackCodeCodec.Decode(presets[i].TrackCode, specs);
                Assert.IsTrue(dec.IsSuccess, $"{presets[i].Id}: {dec.Status} - {dec.Message}");
                Assert.AreEqual(presets[i].PieceCount, dec.Track.Pieces.Length);
            }
        }

        [Test]
        public void QrCodeEncoder_GeneratesValidFinderPatterns_ForShortAnd150CharMr1Payloads()
        {
            Assert.IsTrue(QrCodeEncoder.EncodeMatrix("MR1-TEST", out int smallSize, out bool[] smallModules));
            Assert.AreEqual(21 + 8, smallSize);
            Assert.AreEqual(smallSize * smallSize, smallModules.Length);
            // Quiet zone top-left (4,4) begins dark finder border
            Assert.IsTrue(smallModules[4 * smallSize + 4]);
            Assert.IsTrue(smallModules[6 * smallSize + 6]);

            PieceSpec[] specs = TestPieceSpecs.CreateCanonicalCatalog();
            PuzzleGauntletPreset master30 = PuzzleGauntletCatalog.GetPresets(specs)[4];
            Assert.IsTrue(QrCodeEncoder.EncodeMatrix(master30.TrackCode, out int bigSize, out bool[] bigModules));
            Assert.GreaterOrEqual(bigSize, 37);
            Assert.IsTrue(bigModules[4 * bigSize + 4]);
            Assert.IsTrue(bigModules[4 * bigSize + (bigSize - 11)]);
        }

        [Test]
        public void TrackJsonStorage_RoundTripsTrackDataToDisk()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "MarbleCraft_M3JsonTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var track = new TrackData(GameMode.SoloPuzzle, 200, new[]
                {
                    new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                    new PlacedPieceRecord(13, 4, 2, 4, 1, 1, 2)
                });

                string path = TrackJsonStorage.SaveJson("Gauntlet Copy", track, tempDir);
                Assert.IsTrue(File.Exists(path));

                string[] list = TrackJsonStorage.ListSavedTracks(tempDir);
                Assert.AreEqual(1, list.Length);
                Assert.AreEqual("Gauntlet_Copy", list[0]);

                Assert.IsTrue(TrackJsonStorage.TryLoadJson("Gauntlet Copy", out TrackData loaded, tempDir));
                Assert.AreEqual(GameMode.SoloPuzzle, loaded.Mode);
                Assert.AreEqual(200, loaded.BudgetKp);
                Assert.AreEqual(2, loaded.Pieces.Length);
                Assert.AreEqual(track.Pieces[0], loaded.Pieces[0]);
                Assert.AreEqual(track.Pieces[1], loaded.Pieces[1]);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
        }

        [Test]
        public void ZeroCodeExtensibility_Adding15thPieceDefinitionAsset_ValidatesAndPlacesWithZeroCSharpEdits()
        {
            PieceRegistrySO canonical = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            Assert.IsNotNull(canonical);
            Assert.AreEqual(14, canonical.Pieces.Length);

            PieceDefinitionSO extra = ScriptableObject.CreateInstance<PieceDefinitionSO>();
            PieceRegistrySO extendedRegistry = ScriptableObject.CreateInstance<PieceRegistrySO>();
            try
            {
                PieceDefinitionSO template = canonical.Pieces[0];
                extra.PieceId = "custom_deck_15";
                extra.DisplayName = "Custom Deck 15";
                extra.Category = PieceCategory.Utility;
                extra.KpCost = 7;
                extra.MaxPerPlayer = 0;
                extra.OccupiedOffsets = new[] { Vector3Int.zero };
                extra.Sockets = template.Sockets;
                extra.PhysicsColliderPrefab = template.PhysicsColliderPrefab;
                extra.VisualPrefab = template.VisualPrefab;

                var list15 = new PieceDefinitionSO[15];
                Array.Copy(canonical.Pieces, list15, 14);
                list15[14] = extra;
                extendedRegistry.Pieces = list15;

                var errors = new List<string>();
                Assert.IsTrue(PieceDataValidator.ValidateRegistry(extendedRegistry, errors), string.Join("\n", errors));

                PieceSpec[] specs15 = DataBaker.BakePieces(extendedRegistry);
                Assert.AreEqual(15, specs15.Length);
                Assert.AreEqual("custom_deck_15", specs15[14].PieceId);

                var world = new GridWorld(GameMode.SoloPuzzle, 100);
                var validator = new PlacementValidator(world, specs15, new SolvabilityBfs());
                Assert.IsTrue(validator.TryPlace(14, new GridCoord(6, 0, 4), 0, 1, 0, MatchPhase.BuildPhase).Accepted);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(extra);
                UnityEngine.Object.DestroyImmediate(extendedRegistry);
            }
        }
    }
}
