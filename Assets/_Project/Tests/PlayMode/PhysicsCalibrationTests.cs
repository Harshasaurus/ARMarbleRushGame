using System.Collections;
using MarbleCraft.Data;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>Verifies M2 canonical 50 Hz physics calibration, loop clear/stall, failsafes, and zero-GC stepping.</summary>
    public sealed class PhysicsCalibrationTests
    {
        private PieceRegistrySO _registry;
        private HostPhysicsRunner _runner;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            Assert.IsNotNull(_registry, "PieceRegistry.asset must be generated via M2SceneBootstrap.");
            _runner = new HostPhysicsRunner(-14.0f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _runner?.Dispose();
            _runner = null;
            yield return null;
        }

        [Test]
        public void Loop360_ClearsWithBooster_ClearsWithTwoSteepDrops_AndStallsAtLowSpeed()
        {
            // Case A: Booster Pad (index 5) before Loop 360 (index 6) + exit Bridge (index 3)
            var boosterTrack = new[]
            {
                new PlacedPieceRecord(3, 4, 0, 4, 0, 1), // bridge x=4..5
                new PlacedPieceRecord(5, 6, 0, 4, 0, 1), // booster x=6
                new PlacedPieceRecord(6, 7, 0, 4, 0, 1), // loop x=7..8
                new PlacedPieceRecord(3, 9, 0, 4, 0, 1)  // exit bridge x=9..10
            };
            _runner.BakeTrack(_registry, boosterTrack, boosterTrack.Length);
            MarbleBody boostedMarble = _runner.SpawnTestMarble(0, 1, new Vector3(4.3f, 0.31f, 4.5f), new Vector3(3.0f, 0f, 0f));

            for (int step = 0; step < 180; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.Greater(boostedMarble.Body.position.x, 9.2f, $"Boosted marble should exit loop cleanly onto downstream bridge; stopped at pos={boostedMarble.Body.position}, vel={boostedMarble.Body.linearVelocity}.");

            // Case B: Slow entry (v = 3.0 u/s) directly into Loop 360 stalls cleanly
            var slowTrack = new[]
            {
                new PlacedPieceRecord(3, 4, 0, 4, 0, 1),
                new PlacedPieceRecord(6, 6, 0, 4, 0, 1),
                new PlacedPieceRecord(3, 8, 0, 4, 0, 1)
            };
            _runner.BakeTrack(_registry, slowTrack, slowTrack.Length);
            MarbleBody slowMarble = _runner.SpawnTestMarble(0, 1, new Vector3(5.6f, 0.31f, 4.5f), new Vector3(3.0f, 0f, 0f));

            for (int step = 0; step < 160; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.Less(slowMarble.Body.position.x, 8.2f, $"Slow marble at 3.0 u/s must stall instead of clearing loop; reached x={slowMarble.Body.position.x:F2}.");

            // Case C: Two stacked Steep Drops (index 1) accelerate marble enough to clear Loop 360 without booster
            var steepTrack = new[]
            {
                new PlacedPieceRecord(1, 3, 2, 4, 0, 1), // steep x=3, y=3.55 -> 2.05
                new PlacedPieceRecord(1, 4, 0, 4, 0, 1), // steep x=4, y=1.55 -> 0.05
                new PlacedPieceRecord(6, 5, 0, 4, 0, 1), // loop x=5..6
                new PlacedPieceRecord(3, 7, 0, 4, 0, 1)  // exit bridge x=7..8
            };
            _runner.BakeTrack(_registry, steepTrack, steepTrack.Length);
            MarbleBody steepMarble = _runner.SpawnTestMarble(0, 1, new Vector3(2.8f, 3.85f, 4.5f), new Vector3(2.2f, 0f, 0f));

            for (int step = 0; step < 220; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.Greater(steepMarble.Body.position.x, 7.2f, $"Marble from 2 stacked steep drops should clear loop_360; reached x={steepMarble.Body.position.x:F2}.");
        }

        [Test]
        public void TurnBanked90_RedirectsMarble_WithoutSpillingOffEdge()
        {
            var pieces = new[]
            {
                new PlacedPieceRecord(3, 4, 0, 4, 0, 1), // flat approach x=4..5
                new PlacedPieceRecord(2, 6, 0, 4, 0, 1), // banked turn -X -> +Z at x=6,z=4
                new PlacedPieceRecord(3, 6, 0, 5, 3, 1)  // bridge rotated 270 deg (+X -> +Z) along z=5..6
            };
            _runner.BakeTrack(_registry, pieces, pieces.Length);
            MarbleBody marble = _runner.SpawnTestMarble(0, 1, new Vector3(4.5f, 0.31f, 4.5f), new Vector3(5.5f, 0f, 0f));

            for (int step = 0; step < 120; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.Greater(marble.Body.position.z, 5.2f, $"Turn should redirect marble onto +Z lane; stopped at {marble.Body.position}.");
            Assert.Greater(marble.Body.position.y, 0.1f, "Marble must stay supported on track deck.");
        }

        [Test]
        public void ContinuousSpeculative_PreventsTunneling_And_FailsafesRespawnAfterStallOrFall()
        {
            // 1. Tunneling guard: double booster directly onto flat bridge + perpendicular end wall (rotated turn/bridge)
            var tunnelTrack = new[]
            {
                new PlacedPieceRecord(5, 3, 0, 4, 0, 1),
                new PlacedPieceRecord(5, 4, 0, 4, 0, 1),
                new PlacedPieceRecord(3, 5, 0, 4, 0, 1),
                new PlacedPieceRecord(1, 7, 0, 4, 2, 1) // ramp_steep rotated 180 deg as tall backstop wall at x=7..8
            };
            _runner.BakeTrack(_registry, tunnelTrack, tunnelTrack.Length);
            MarbleBody fastMarble = _runner.SpawnTestMarble(0, 1, new Vector3(3.2f, 0.31f, 4.5f), new Vector3(4.0f, 0f, 0f));

            for (int step = 0; step < 60; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.Less(fastMarble.Body.position.x, 8.2f, $"High-speed boosted marble must not tunnel through solid backstop at 50 Hz; reached x={fastMarble.Body.position.x:F2}.");

            // 2. Stuck-marble stall failsafe (2.5s stall -> 1.5s respawn flash -> re-drop)
            var flatTrack = new[] { new PlacedPieceRecord(3, 4, 0, 4, 0, 1) };
            _runner.BakeTrack(_registry, flatTrack, flatTrack.Length);
            MarbleBody stalledMarble = _runner.SpawnTestMarble(0, 1, new Vector3(5.0f, 0.315f, 4.5f), Vector3.zero);

            for (int step = 0; step < 160; step++) // 3.20s gives settling + full 2.50s stall window
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
                if (step % 40 == 0)
                {
                    Debug.Log($"[StallTest step={step}] pos={stalledMarble.Body.position} vel={stalledMarble.Body.linearVelocity} respawns={stalledMarble.RespawnCount}");
                }
            }

            Assert.GreaterOrEqual(stalledMarble.RespawnCount, 1, $"Stalled marble must trigger failsafe respawn after 2.5s; final pos={stalledMarble.Body.position}, vel={stalledMarble.Body.linearVelocity}.");

            // 3. Floor fall failsafe (y < -0.25 -> respawn after 1.5s)
            _runner.BakeTrack(_registry, System.Array.Empty<PlacedPieceRecord>(), 0);
            MarbleBody fallingMarble = _runner.SpawnTestMarble(0, 1, new Vector3(4.0f, 1.0f, 4.0f), Vector3.zero);

            for (int step = 0; step < 140; step++)
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
            }

            Assert.GreaterOrEqual(fallingMarble.RespawnCount, 1, "Marble falling off track must trigger floor failsafe respawn.");
        }

        [Test]
        public void PhysicsStep_And_SnapshotCopy_AllocateZeroGcBytes()
        {
            var track = new[] { new PlacedPieceRecord(3, 4, 0, 4, 0, 1) };
            _runner.BakeTrack(_registry, track, track.Length);
            _runner.SpawnTestMarble(0, 1, new Vector3(4.5f, 0.31f, 4.5f), new Vector3(3.0f, 0f, 0f));

            var snapshotBuffer = new MarbleSnapshot[4];
            _runner.Step(HostPhysicsRunner.FixedStepDt);
            _runner.CopySnapshotsTo(snapshotBuffer);

            Assert.That(() =>
            {
                _runner.Step(HostPhysicsRunner.FixedStepDt);
                _runner.CopySnapshotsTo(snapshotBuffer);
            }, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
