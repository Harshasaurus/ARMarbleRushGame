using System;
using System.Diagnostics;
using MarbleCraft.App;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>M7 automated release gates: 18-byte snapshot budget, 20-match soak (<10MB delta), physics step benchmark & quality tiers.</summary>
    public sealed class M7ReleaseVerificationTests
    {
        private PieceRegistrySO _registry;
        private MatchConfigSO _config;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigSO>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(_registry);
        }

        [Test]
        public void QuantizedSnapshotCodec_Packs18BytesPerMarble_Under2500BytesPerSecAt20Hz()
        {
            Assert.AreEqual(18, QuantizedSnapshotCodec.BytesPerMarble);
            int packetBytes4 = QuantizedSnapshotCodec.ComputePacketSize(4);
            Assert.AreEqual(77, packetBytes4);
            int bytesPerSec20Hz = packetBytes4 * 20;
            Assert.LessOrEqual(bytesPerSec20Hz, 2500, $"4 marbles @ 20 Hz must stay <= 2.5 KB/s (actual={bytesPerSec20Hz} B/s).");

            var input = new[]
            {
                new MarbleSnapshot(0, 1, new Vector3(2.345f, 5.123f, 2.001f), Quaternion.Euler(25f, 110f, -15f), new Vector3(7.5f, -1.2f, 0.4f), MarbleSnapshot.FlagBoosting, 0f),
                new MarbleSnapshot(1, 2, new Vector3(11.876f, 0.420f, 7.250f), Quaternion.Euler(-40f, 15f, 80f), new Vector3(14.2f, 0.3f, -2.1f), 0, 0f),
                new MarbleSnapshot(2, 1, new Vector3(8.000f, 2.500f, 4.500f), Quaternion.identity, Vector3.zero, MarbleSnapshot.FlagRespawning, 0f),
                new MarbleSnapshot(3, 2, new Vector3(14.999f, 0.250f, 4.999f), Quaternion.Euler(0f, 180f, 0f), new Vector3(-3.0f, 0.0f, 1.5f), MarbleSnapshot.FlagFinished, 0f)
            };

            FastBufferWriter writer = new FastBufferWriter(packetBytes4, Allocator.Temp);
            FastBufferReader reader = default;
            try
            {
                writer.WriteValueSafe(4.25f);
                writer.WriteValueSafe((byte)input.Length);
                for (int i = 0; i < input.Length; i++)
                {
                    QuantizedSnapshotCodec.WriteMarble(ref writer, in input[i]);
                }

                Assert.AreEqual(packetBytes4, writer.Length);
                Debug.Log($"[M7Perf] SnapshotPacket4={writer.Length}B @20Hz={bytesPerSec20Hz}B/s ({bytesPerSec20Hz / 1024f:0.00} KB/s)");

                reader = new FastBufferReader(writer, Allocator.Temp);
                reader.ReadValueSafe(out float elapsed);
                reader.ReadValueSafe(out byte count);
                Assert.AreEqual(4.25f, elapsed, 0.001f);
                Assert.AreEqual(4, count);

                for (int i = 0; i < count; i++)
                {
                    MarbleSnapshot outSnap = QuantizedSnapshotCodec.ReadMarble(ref reader);
                    Assert.AreEqual(input[i].MarbleId, outSnap.MarbleId);
                    Assert.AreEqual(input[i].OwnerSlot, outSnap.OwnerSlot);
                    Assert.AreEqual(input[i].StateFlags, outSnap.StateFlags);
                    Assert.LessOrEqual(Vector3.Distance(input[i].Position, outSnap.Position), 0.002f);
                    Assert.GreaterOrEqual(Mathf.Abs(Quaternion.Dot(input[i].Rotation, outSnap.Rotation)), 0.9999f);
                    Assert.LessOrEqual(Vector3.Distance(input[i].Velocity, outSnap.Velocity), 0.2f);
                }
            }
            finally
            {
                reader.Dispose();
                writer.Dispose();
            }
        }

        [Test]
        public void SoakTest_20ConsecutiveMatches_ZeroCrashes_LowMemoryDelta()
        {
            using var link = new LocalMatchLink(_registry, _config);
            int completed = 0;
            link.EventReceived += evt =>
            {
                if (evt.Kind == MatchEventKind.MatchCompleted) completed++;
            };

            // Warm-up match so first-time shader/physics allocations don't skew delta
            RunSingleMatch(link);
            completed = 0;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long memBefore = GC.GetTotalMemory(true);

            var sw = Stopwatch.StartNew();
            for (int m = 0; m < 20; m++)
            {
                RunSingleMatch(link);
            }

            sw.Stop();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long memAfter = GC.GetTotalMemory(true);
            long deltaBytes = memAfter - memBefore;
            float deltaMb = deltaBytes / (1024f * 1024f);

            Debug.Log($"[M7Perf] 20-match soak completed={completed}/20 time={sw.ElapsedMilliseconds}ms memBefore={memBefore}B memAfter={memAfter}B delta={deltaMb:0.000} MB");
            Assert.AreEqual(20, completed, "All 20 consecutive matches must finish cleanly.");
            Assert.Less(deltaBytes, 10L * 1024L * 1024L, $"Memory delta across 20 matches must stay < 10 MB (actual={deltaMb:0.000} MB).");
        }

        [Test]
        public void HostPhysicsBenchmark_Measures50HzStepCost()
        {
            using var link = new LocalMatchLink(_registry, _config);
            link.StartLocalMatch(GameMode.Duel, loadStarterRamp: true);
            link.SetUnlimitedBudget(true);
            link.SendReadyToggle(1, true);
            link.SendReadyToggle(2, true);
            for (int i = 0; i < 160; i++) link.Tick(0.02f); // Enter RacePhase

            const int steps = 250;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < steps; i++)
            {
                link.PhysicsRunner.Step(HostPhysicsRunner.FixedStepDt);
            }

            sw.Stop();
            double avgMs = sw.Elapsed.TotalMilliseconds / steps;
            Debug.Log($"[M7Perf] HostPhysicsRunner 50Hz avg={avgMs:0.000} ms/step over {steps} steps (budget <= 0.600 ms)");
            Assert.Less(avgMs, 5.0, "Physics step benchmark sanity bound.");
        }

        [Test]
        public void QualityTierController_AppliesHighMediumLowShadowSettings()
        {
            var go = new GameObject("QualityTestLight");
            Light dirLight = go.AddComponent<Light>();
            dirLight.type = LightType.Directional;

            try
            {
                QualityTierController.Apply(QualityTier.Low, dirLight);
                Assert.AreEqual(ShadowQuality.Disable, QualitySettings.shadows);
                Assert.AreEqual(LightShadows.None, dirLight.shadows);

                QualityTierController.Apply(QualityTier.Medium, dirLight);
                Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows);
                Assert.AreEqual(LightShadows.Hard, dirLight.shadows);

                QualityTierController.Apply(QualityTier.High, dirLight);
                Assert.AreEqual(ShadowQuality.All, QualitySettings.shadows);
                Assert.AreEqual(LightShadows.Soft, dirLight.shadows);
            }
            finally
            {
                QualityTierController.Apply(QualityTier.High);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PuzzleGauntlet_ValidatesAndLogsSampleMr1Code()
        {
            PieceSpec[] specs = DataBaker.BakePieces(_registry);
            PuzzleGauntletPreset[] presets = PuzzleGauntletCatalog.GetPresets(specs);
            Assert.GreaterOrEqual(presets.Length, 5);
            Assert.IsFalse(string.IsNullOrEmpty(presets[0].TrackCode));
            StringAssert.StartsWith("MR1-", presets[0].TrackCode);

            TrackDecodeResult decoded = TrackCodeCodec.Decode(presets[0].TrackCode, specs);
            Assert.IsTrue(decoded.Status == TrackDecodeStatus.Ok, $"Preset G1 code must decode cleanly: {decoded.Status} {decoded.Message}");
            Debug.Log($"[M7Sample] {presets[0].Id} ({presets[0].Title}) code={presets[0].TrackCode}");
        }

        private static void RunSingleMatch(LocalMatchLink link)
        {
            link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
            link.SetUnlimitedBudget(true);
            link.SendReadyToggle(1, true);
            for (int i = 0; i < 160; i++) link.Tick(0.02f); // 3s countdown -> RacePhase
            for (int i = 0; i < 1100 && link.StateRunner.Phase != MatchPhase.MatchEnded; i++)
            {
                link.Tick(0.02f);
            }

            if (link.StateRunner.Phase != MatchPhase.MatchEnded)
            {
                link.Tick(25f); // Complete timeout if starter ramp alone stops short
            }
        }
    }
}
