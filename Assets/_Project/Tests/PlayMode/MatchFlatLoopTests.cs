using System.Collections;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>Verifies M2 Match_Flat Build -> Race -> Result loop and ArenaMapper coordinate symmetry.</summary>
    public sealed class MatchFlatLoopTests
    {
        private PieceRegistrySO _registry;
        private MatchConfigSO _config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigSO>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(_registry);
            yield return null;
        }

        [Test]
        public void LocalMatchLink_RunsCompleteBuildToRaceToMatchEndedLoop()
        {
            using var link = new LocalMatchLink(_registry, _config);
            bool completed = false;
            byte winner = 0;

            link.EventReceived += evt =>
            {
                if (evt.Kind == MatchEventKind.MatchCompleted)
                {
                    completed = true;
                    winner = evt.WinnerSlot;
                }
            };

            link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: false);
            Assert.AreEqual(MatchPhase.BuildPhase, link.StateRunner.Phase);

            // Build clean Start A (0,6,2) -> high-elevation turn onto Z=5 -> cascade downhill -> boost -> Finish (82 KP total)
            Assert.IsTrue(link.StateRunner.Phase == MatchPhase.BuildPhase);
            PlaceWithRateTick(link, new PlacePieceCommand(0, 2, 5, 2, 0, 1)); // gentle x=2, y=5.55->5.05 (5 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(2, 3, 5, 2, 0, 1)); // turn -X -> +Z at (3,5,2) (6 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(3, 3, 5, 3, 3, 1)); // bridge z=3..4 at x=3, y=5 (8 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(2, 3, 5, 5, 2, 1)); // turn +Z -> +X at (3,5,5) (6 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(0, 4, 4, 5, 0, 1)); // gentle x=4, y=4.55->4.05 (5 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(0, 5, 3, 5, 0, 1)); // gentle x=5, y=3.55->3.05 (5 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(0, 6, 2, 5, 0, 1)); // gentle x=6, y=2.55->2.05 (5 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(1, 7, 0, 5, 0, 1)); // steep x=7, y=1.55->0.05 (8 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(5, 8, 0, 5, 0, 1)); // booster x=8, z=5 (18 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(3, 9, 0, 5, 0, 1)); // bridge x=9..10, z=5 (8 KP)
            PlaceWithRateTick(link, new PlacePieceCommand(3, 11, 0, 5, 0, 1)); // bridge x=11..12, z=5 (8 KP) -> 82 KP total
            Assert.AreEqual(11, link.World.TotalPieceCount, "All 11 track pieces should be accepted.");

            link.SendReadyToggle(1, true);
            Assert.AreEqual(MatchPhase.Countdown, link.StateRunner.Phase);

            // Step 3s countdown into RacePhase
            for (int i = 0; i < 160; i++)
            {
                link.Tick(0.02f);
            }

            Assert.AreEqual(MatchPhase.RacePhase, link.StateRunner.Phase);

            // Step race physics until Finish Plane crossed (< 20s canonical race time)
            for (int i = 0; i < 1000 && !completed; i++)
            {
                link.Tick(0.02f);
            }

            var snaps = new MarbleCraft.Physics.MarbleSnapshot[4];
            link.PhysicsRunner.CopySnapshotsTo(snaps);
            Assert.IsTrue(completed, $"Marble must cross Finish within 13s; pieces={link.World.TotalPieceCount}, pos={snaps[0].Position}, vel={snaps[0].Velocity}.");
            Assert.AreEqual(MatchPhase.MatchEnded, link.StateRunner.Phase);
            Assert.AreEqual(1, winner);
        }

        private static void PlaceWithRateTick(LocalMatchLink link, in PlacePieceCommand cmd)
        {
            link.Tick(0.25f);
            link.SendPlacePiece(cmd);
        }

        [Test]
        public void ArenaMapper_TransformsCanonicalSimAndWorldConsistently()
        {
            var rootGo = new GameObject("ArenaRootTest");
            try
            {
                var mapper = new ArenaMapper(rootGo.transform, 0.05f);
                Assert.AreEqual(new Vector3(0.05f, 0.05f, 0.05f), rootGo.transform.localScale);

                Vector3 world = mapper.SimToWorld(new Vector3(8.5f, 2.0f, 5.5f));
                Assert.AreEqual(0.5f * 0.05f, world.x, 0.0001f);
                Assert.AreEqual(2.0f * 0.05f, world.y, 0.0001f);
                Assert.AreEqual(0.5f * 0.05f, world.z, 0.0001f);

                GridCoord roundTrip = mapper.WorldToGridCell(world, 2);
                Assert.AreEqual(new GridCoord(8, 2, 5), roundTrip);
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
            }
        }
    }
}
