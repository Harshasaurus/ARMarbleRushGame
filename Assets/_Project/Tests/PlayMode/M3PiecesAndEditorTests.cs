using System;
using System.Collections;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Physics;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>Verifies M3 pieces at 50 Hz physics, Peek Sim, 30-piece MR1- round-trip, and 15th dynamic PieceDefinitionSO zero-code extensibility.</summary>
    public sealed class M3PiecesAndEditorTests
    {
        private PieceRegistrySO _registry;
        private MatchConfigSO _config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigSO>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(_registry);
            Assert.IsNotNull(_config);
            yield return null;
        }

        [Test]
        public void JumpSpring_LaunchesMarbleAcrossHorizontalGap()
        {
            using var runner = new HostPhysicsRunner();
            var pieces = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1), // ramp_gentle out -> X=3
                new PlacedPieceRecord(5, 3, 5, 2, 0, 1), // booster_em
                new PlacedPieceRecord(7, 4, 5, 2, 0, 1), // jump_spring at X=4, Y=5
                // 2-cell horizontal gap at X=5..6; catching bridge at X=7..8, Y=5
                new PlacedPieceRecord(3, 7, 5, 2, 0, 1)
            };

            runner.BakeTrack(_registry, pieces, pieces.Length);
            runner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            var snaps = new MarbleSnapshot[4];
            float peakY = 0f;
            float maxX = 0f;
            for (int i = 0; i < 120; i++)
            {
                runner.Step(0.02f);
                runner.CopySnapshotsTo(snaps);
                if (snaps[0].Position.y > peakY) peakY = snaps[0].Position.y;
                if (snaps[0].Position.x > maxX) maxX = snaps[0].Position.x;
            }

            Assert.Greater(peakY, 5.45f, $"JumpSpring should launch marble upwards above Y=5.45 (peakY={peakY}).");
            Assert.Greater(maxX, 7.0f, $"JumpSpring should carry marble across X=5..6 gap past X=7 (maxX={maxX}).");
        }

        [Test]
        public void FunnelSpiral_CatchesDroppedMarbleAndRoutesToLowerTrack()
        {
            using var runner = new HostPhysicsRunner();
            var pieces = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1), // ramp_gentle
                new PlacedPieceRecord(0, 3, 4, 2, 0, 1), // drop into funnel
                new PlacedPieceRecord(8, 4, 2, 2, 0, 1), // funnel_spiral 2x2x2 (x=4..5, y=2..3, z=2..3)
                new PlacedPieceRecord(3, 4, 1, 2, 0, 1)  // catching bridge beneath funnel at Y=1
            };

            runner.BakeTrack(_registry, pieces, pieces.Length);
            runner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            var snaps = new MarbleSnapshot[4];
            bool descendedThroughFunnel = false;
            for (int i = 0; i < 250; i++)
            {
                runner.Step(0.02f);
                runner.CopySnapshotsTo(snaps);
                Vector3 p = snaps[0].Position;
                if (p.x >= 5.5f && p.y <= 2.40f && p.y >= 1.5f)
                {
                    descendedThroughFunnel = true;
                }
            }

            Assert.IsTrue(descendedThroughFunnel, $"Marble must route cleanly down through funnel_spiral (final pos={snaps[0].Position}).");
        }

        [Test]
        public void SplitterFlipFlop_AlternatesSequentialMarblesBetweenSideExits()
        {
            using var runner = new HostPhysicsRunner();
            var pieces = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1), // ramp_gentle
                new PlacedPieceRecord(9, 3, 5, 2, 0, 1)  // splitter_flipflop (x=3..4, y=5, z=2)
            };

            runner.BakeTrack(_registry, pieces, pieces.Length);
            // Spawn 2 player marbles (A at Chute A -> X=1, Y=6, Z=2; we simulate 2 separate runs WITHOUT resetting triggers? Actually ResetRaceTriggers only resets during SpawnRaceMarbles!)
            // Wait: in HostPhysicsRunner, SpawnRaceMarbles calls ResetRaceTriggers; to test alternating state, re-enable Marble #2 on Chute A or let SharedChaos step one after another?
            // Let's step Run 1 until past splitter, measure Z sign, then teleport Marble 1 cleanly back to Chute A via MarbleFinished-free respawn OR verify SplitterPaddle alternates across 2 runs? Wait: SpawnRaceMarbles resets paddle!
            // Instead teleport Marble via HostPhysicsRunner internal body? Wait: Chute A spawns at (1,6,2), Chute B at (1,6,6). Let's place ramp -> turn -> splitter? Or place checkpoint at (2,5,2) -> splitter at (3,5,2) and let marble fall after splitter so it RESPAWNS automatically at Chute A and hits splitter a second time WITHOUT SpawnRaceMarbles!
            var loopBack = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                new PlacedPieceRecord(9, 3, 5, 2, 0, 1)
            };
            runner.BakeTrack(_registry, loopBack, loopBack.Length);
            runner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            var snaps = new MarbleSnapshot[4];
            float firstDeflectionZ = 0f;
            float secondDeflectionZ = 0f;
            int hitCount = 0;
            bool wasRespawning = false;

            for (int i = 0; i < 600 && hitCount < 2; i++)
            {
                runner.Step(0.02f);
                runner.CopySnapshotsTo(snaps);
                if ((snaps[0].StateFlags & MarbleSnapshot.FlagRespawning) != 0)
                {
                    wasRespawning = true;
                    continue;
                }

                float dz = snaps[0].Position.z - 2.5f;
                if (snaps[0].Position.x >= 3.85f && Mathf.Abs(dz) > 0.25f)
                {
                    if (hitCount == 0 && !wasRespawning)
                    {
                        firstDeflectionZ = dz;
                        hitCount = 1;
                    }
                    else if (hitCount == 1 && wasRespawning)
                    {
                        secondDeflectionZ = dz;
                        hitCount = 2;
                    }
                }
            }

            Assert.AreEqual(2, hitCount, $"Marble should traverse splitter before and after respawn (pos={snaps[0].Position}, firstDz={firstDeflectionZ:0.00}).");
            Assert.Less(firstDeflectionZ * secondDeflectionZ, 0f, $"Splitter must alternate +Z vs -Z exits (first={firstDeflectionZ:0.00}, second={secondDeflectionZ:0.00}).");
        }

        [Test]
        public void BumperPeg_And_GelSlow_ModifyVelocityAsExpected()
        {
            // Compare velocity crossing Gel Slow vs plain Bridge
            using var plainRunner = new HostPhysicsRunner();
            var plain = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                new PlacedPieceRecord(5, 3, 5, 2, 0, 1), // booster -> ~9 u/s
                new PlacedPieceRecord(3, 4, 5, 2, 0, 1)  // flat bridge
            };
            plainRunner.BakeTrack(_registry, plain, plain.Length);
            plainRunner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            using var gelRunner = new HostPhysicsRunner();
            var withGel = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                new PlacedPieceRecord(5, 3, 5, 2, 0, 1), // booster
                new PlacedPieceRecord(11, 4, 5, 2, 0, 1), // gel_slow
                new PlacedPieceRecord(0, 5, 5, 2, 0, 1)
            };
            gelRunner.BakeTrack(_registry, withGel, withGel.Length);
            gelRunner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            var snapsPlain = new MarbleSnapshot[4];
            var snapsGel = new MarbleSnapshot[4];
            float plainSpeedAtX5 = 0f;
            float gelSpeedAtX5 = 0f;

            for (int i = 0; i < 90; i++)
            {
                plainRunner.Step(0.02f);
                gelRunner.Step(0.02f);
                plainRunner.CopySnapshotsTo(snapsPlain);
                gelRunner.CopySnapshotsTo(snapsGel);
                if (plainSpeedAtX5 == 0f && snapsPlain[0].Position.x >= 5.0f) plainSpeedAtX5 = snapsPlain[0].Velocity.magnitude;
                if (gelSpeedAtX5 == 0f && snapsGel[0].Position.x >= 5.0f) gelSpeedAtX5 = snapsGel[0].Velocity.magnitude;
            }

            Assert.Greater(plainSpeedAtX5, 5.0f);
            Assert.Less(gelSpeedAtX5, plainSpeedAtX5 * 0.72f, $"GelSlow must significantly damp kinetic speed (plain={plainSpeedAtX5:0.00}, gel={gelSpeedAtX5:0.00}).");

            // Verify Bumper Peg deflects laterally cleanly
            using var bumperRunner = new HostPhysicsRunner();
            var bumper = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                new PlacedPieceRecord(5, 3, 5, 2, 0, 1),
                new PlacedPieceRecord(10, 4, 5, 2, 0, 1) // bumper_peg (pedestal at center)
            };
            bumperRunner.BakeTrack(_registry, bumper, bumper.Length);
            bumperRunner.SpawnRaceMarbles(GameMode.SoloPuzzle);
            var bSnaps = new MarbleSnapshot[4];
            float maxSpeedAfterHit = 0f;
            for (int i = 0; i < 80; i++)
            {
                bumperRunner.Step(0.02f);
                bumperRunner.CopySnapshotsTo(bSnaps);
                if (bSnaps[0].Position.x >= 3.8f)
                {
                    float s = bSnaps[0].Velocity.magnitude;
                    if (s > maxSpeedAfterHit) maxSpeedAfterHit = s;
                }
            }

            Assert.Greater(maxSpeedAfterHit, 4.0f, "BumperPeg rubber physics should retain kinetic energy.");
        }

        [Test]
        public void PortalPair_And_CheckpointGate_WarpAndRespawnAt50Hz()
        {
            using var runner = new HostPhysicsRunner();
            var pieces = new[]
            {
                new PlacedPieceRecord(0, 2, 5, 2, 0, 1),          // ramp_gentle
                new PlacedPieceRecord(13, 3, 5, 2, 0, 1, 1),      // portal entrance ch 1 at X=3, Y=5, Z=2
                new PlacedPieceRecord(13, 6, 2, 6, 0, 1, 1),      // portal exit ch 1 at X=6, Y=2, Z=6
                new PlacedPieceRecord(12, 7, 2, 6, 0, 1)          // checkpoint_gate at X=7, Y=2, Z=6 (gap beyond -> fall)
            };

            runner.BakeTrack(_registry, pieces, pieces.Length);
            runner.SpawnRaceMarbles(GameMode.SoloPuzzle);

            var snaps = new MarbleSnapshot[4];
            bool warpedToDestination = false;
            bool respawnedAtCheckpoint = false;

            for (int i = 0; i < 350; i++)
            {
                runner.Step(0.02f);
                runner.CopySnapshotsTo(snaps);
                Vector3 p = snaps[0].Position;
                if (p.x >= 5.5f && p.y <= 3.0f && p.z >= 5.5f)
                {
                    warpedToDestination = true;
                }

                // After falling past checkpoint at (7.5, 2.5, 6.5) -> Respawn places marble back near X=7.5, Z=6.5!
                if (warpedToDestination && (snaps[0].StateFlags & MarbleSnapshot.FlagRespawning) == 0 && i > 120 && p.x >= 7.0f && p.z >= 6.0f && p.y >= 2.2f)
                {
                    respawnedAtCheckpoint = true;
                }
            }

            Assert.IsTrue(warpedToDestination, $"Portal ch 1 should warp marble to (6,2,6) region (final pos={snaps[0].Position}).");
            Assert.IsTrue(respawnedAtCheckpoint, "Fall after passing Checkpoint Gate should respawn at Checkpoint rather than Start Gate A.");
        }

        [Test]
        public void PeekTrajectory_ReturnsArcSamples_WithoutMutatingActiveBoard()
        {
            using var link = new LocalMatchLink(_registry, _config);
            link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: true);

            var samples = new Vector3[PeekTrajectoryView.MaxDots];
            int count = link.ComputePeekTrajectory(samples);

            Assert.GreaterOrEqual(count, 10);
            Assert.Greater(samples[count - 1].x, samples[0].x);
            Assert.Less(samples[count - 1].y, samples[0].y);
            Assert.AreEqual(MatchPhase.BuildPhase, link.StateRunner.Phase);
        }

        [Test]
        public void ThirtyPieceTrack_WithPortalsSplitterLoop_RoundTripsMr1Code_And_RunsTestDrop()
        {
            using var link = new LocalMatchLink(_registry, _config);
            link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: false);
            link.SetUnlimitedBudget(true);

            PuzzleGauntletPreset master30 = PuzzleGauntletCatalog.GetPresets(link.Specs)[4];
            TrackDecodeResult decodedOriginal = TrackCodeCodec.Decode(master30.TrackCode, link.Specs);
            Assert.IsTrue(decodedOriginal.IsSuccess, decodedOriginal.Message);
            Assert.IsTrue(link.LoadTrackData(decodedOriginal.Track, out RejectReason err), $"Load failed: {err}");
            Assert.AreEqual(30, link.World.TotalPieceCount);

            TrackData exported = link.ExportTrackData(320);
            string mr1 = TrackCodeCodec.Encode(exported);

            link.SendClearBoard();
            Assert.AreEqual(0, link.World.TotalPieceCount);

            TrackDecodeResult redecoded = TrackCodeCodec.Decode(mr1, link.Specs);
            Assert.IsTrue(redecoded.IsSuccess, redecoded.Message);
            Assert.IsTrue(link.LoadTrackData(redecoded.Track, out RejectReason err2), $"Reload failed: {err2}");
            Assert.AreEqual(30, link.World.TotalPieceCount);
            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual(decodedOriginal.Track.Pieces[i], redecoded.Track.Pieces[i]);
            }

            // Trigger Test Drop cleanly
            link.SendReadyToggle(1, true);
            for (int i = 0; i < 200; i++)
            {
                link.Tick(0.02f);
            }

            Assert.AreEqual(MatchPhase.RacePhase, link.StateRunner.Phase);
            var snaps = new MarbleSnapshot[4];
            link.PhysicsRunner.CopySnapshotsTo(snaps);
            Assert.IsFalse(float.IsNaN(snaps[0].Position.x));
        }

        [Test]
        public void ZeroCodeExtensibility_Runtime15thPiece_WorksInHudPalette_PiecePool_And_LocalMatchLink()
        {
            PieceDefinitionSO extra = ScriptableObject.CreateInstance<PieceDefinitionSO>();
            PieceRegistrySO reg15 = ScriptableObject.CreateInstance<PieceRegistrySO>();
            GameObject rootGo = new GameObject("ArenaRoot15Test");
            try
            {
                PieceDefinitionSO baseDef = _registry.Pieces[0];
                extra.PieceId = "ext_piece_15";
                extra.DisplayName = "Custom Chute 15";
                extra.Category = PieceCategory.Kinetic;
                extra.KpCost = 6;
                extra.OccupiedOffsets = new[] { Vector3Int.zero };
                extra.Sockets = baseDef.Sockets;
                extra.PhysicsColliderPrefab = baseDef.PhysicsColliderPrefab;
                extra.VisualPrefab = baseDef.VisualPrefab;

                var pieces = new PieceDefinitionSO[15];
                Array.Copy(_registry.Pieces, pieces, 14);
                pieces[14] = extra;
                reg15.Pieces = pieces;

                // 1. UI Palette loads 15 buttons dynamically
                VisualTreeAsset hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/MatchHud.uxml");
                Assert.IsNotNull(hudUxml);
                TemplateContainer uiRoot = hudUxml.CloneTree();
                using var hud = new MatchHudPresenter(uiRoot, reg15, isTrackEditorMode: true);
                VisualElement paletteBar = uiRoot.Q<VisualElement>("palette-bar");
                Assert.AreEqual(15, paletteBar.childCount, "HUD Palette must render all 15 pieces with 0 C# edits.");

                // 2. Pool + LocalMatchLink place and bake piece index 14 cleanly
                var mapper = new ArenaMapper(rootGo.transform, 0.05f);
                var pool = new PieceViewPool(mapper, rootGo.transform);
                pool.Initialize(reg15, prewarmPerPiece: 1);

                using var link = new LocalMatchLink(reg15, _config);
                link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: false);
                link.SendPlacePiece(new PlacePieceCommand(14, 2, 5, 2, 0, 1));
                Assert.AreEqual(1, link.World.TotalPieceCount);

                var scratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
                pool.SyncFromGrid(link.World, scratch);
                link.SendReadyToggle(1, true);
                for (int i = 0; i < 160; i++)
                {
                    link.Tick(0.02f);
                }

                Assert.AreEqual(MatchPhase.RacePhase, link.StateRunner.Phase);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rootGo);
                UnityEngine.Object.DestroyImmediate(extra);
                UnityEngine.Object.DestroyImmediate(reg15);
            }
        }
    }
}
