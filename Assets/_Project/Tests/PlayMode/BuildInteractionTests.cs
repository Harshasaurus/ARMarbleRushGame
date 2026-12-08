using System.Collections;
using MarbleCraft.App;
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
    /// <summary>Verifies 2-finger camera touch gating, stack-on-piece raycast resolution, multi-cell ghost, and preset clear.</summary>
    public sealed class BuildInteractionTests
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
        public void BuildTouchInput_RejectsTwoFingerRotateAndDrag_CommitsCleanSingleTap()
        {
            var touchInput = new BuildTouchInput();
            var tapPos = new Vector2(400f, 300f);

            // 1. Clean single-finger press + hold + release commits once on release
            Assert.IsTrue(touchInput.StepTouchState(1.00f, 24f, 1, 1, tapPos, true, false, null, out Vector2 aim, out bool commit));
            Assert.IsFalse(commit, "Must not place immediately on finger down in case 2nd finger arrives.");
            Assert.AreEqual(tapPos, aim);

            Assert.IsTrue(touchInput.StepTouchState(1.05f, 24f, 0, -1, Vector2.zero, false, false, null, out Vector2 releaseAim, out bool releaseCommit));
            Assert.IsTrue(releaseCommit, "Clean single-finger tap must commit on release.");
            Assert.AreEqual(tapPos, releaseAim);

            // 2. 1-finger press followed by 2nd finger orbit -> staggered release must NEVER place
            Assert.IsTrue(touchInput.StepTouchState(2.00f, 24f, 1, 1, tapPos, true, false, null, out _, out bool commitPreRotate));
            Assert.IsFalse(commitPreRotate);

            Assert.IsFalse(touchInput.StepTouchState(2.02f, 24f, 2, 1, tapPos, false, true, null, out _, out bool commitDuringRotate));
            Assert.IsFalse(commitDuringRotate);

            Assert.IsFalse(touchInput.StepTouchState(2.30f, 24f, 1, 1, tapPos, false, false, null, out _, out bool commitOneLeft));
            Assert.IsFalse(commitOneLeft);

            Assert.IsFalse(touchInput.StepTouchState(2.50f, 24f, 0, -1, Vector2.zero, false, false, null, out _, out bool commitAfterTwoFinger));
            Assert.IsFalse(commitAfterTwoFinger, "Staggered release after 2-finger gesture must not place a piece.");

            // 3. Single-finger drag past tap slop must not place on release
            Assert.IsTrue(touchInput.StepTouchState(3.00f, 24f, 1, 2, tapPos, true, false, null, out _, out _));
            Assert.IsFalse(touchInput.StepTouchState(3.05f, 24f, 1, 2, tapPos + new Vector2(40f, 0f), false, false, null, out _, out _));
            Assert.IsFalse(touchInput.StepTouchState(3.10f, 24f, 0, -1, Vector2.zero, false, false, null, out _, out bool dragCommit));
            Assert.IsFalse(dragCommit, "Dragged touch must not place on release.");
        }

        [Test]
        public void TryResolveBuildTarget_TappingPlacedPieceStacksOnTop_AndErasesDirectly()
        {
            var arenaGo = new GameObject("ArenaStackTest");
            try
            {
                var mapper = new ArenaMapper(arenaGo.transform, 0.05f);
                var pool = new PieceViewPool(mapper, arenaGo.transform);
                pool.Initialize(_registry, prewarmPerPiece: 1);

                using var link = new LocalMatchLink(_registry, _config);
                link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: false);
                link.SetUnlimitedBudget(true);

                // Place a 2-cell-tall ramp_steep (index 1) at (6, 0, 4) -> occupies Y=0 and Y=1
                link.SendPlacePiece(new PlacePieceCommand(1, 6, 0, 4, 0, 1));
                // Place a riser_pillar (index 4) at (8, 0, 4) -> occupies Y=0
                link.SendPlacePiece(new PlacePieceCommand(4, 8, 0, 4, 0, 1));

                var scratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
                pool.SyncFromGrid(link.World, scratch);

                // Ray straight down onto top of riser_pillar at (8, 0, 4) while activeLayerY is still 0
                Vector3 pillarTopWorld = mapper.SimToWorld(new Vector3(8.5f, 0.96f, 4.5f));
                var rayAtPillar = new Ray(pillarTopWorld + Vector3.up * 0.6f, Vector3.down);
                bool resolvedPillar = BuildPlacementHelper.TryResolveBuildTarget(
                    rayAtPillar, mapper, pool, link.World, link.Specs,
                    activeLayerY: 0, eraseMode: false,
                    out GridCoord stackCell, out bool hitPiece, out bool stackOob);

                Assert.IsTrue(resolvedPillar);
                Assert.IsTrue(hitPiece);
                Assert.IsFalse(stackOob);
                Assert.AreEqual(new GridCoord(8, 1, 4), stackCell, "Tapping riser_pillar at Y=0 must build on top at Y=1.");

                // Ray onto ramp_steep (Y=0..1) -> stacks at top Y=2
                Vector3 steepWorld = mapper.SimToWorld(new Vector3(6.5f, 1.0f, 4.5f));
                var rayAtSteep = new Ray(steepWorld + Vector3.up * 0.8f, Vector3.down);
                bool resolvedSteep = BuildPlacementHelper.TryResolveBuildTarget(
                    rayAtSteep, mapper, pool, link.World, link.Specs,
                    activeLayerY: 0, eraseMode: false,
                    out GridCoord steepStackCell, out bool hitSteep, out _);

                Assert.IsTrue(resolvedSteep);
                Assert.IsTrue(hitSteep);
                Assert.AreEqual(new GridCoord(6, 2, 4), steepStackCell, "Tapping 2-tall ramp_steep must build on top at Y=2.");

                // Erase mode raycast directly hits the occupied cell of the placed piece instead of stacking
                bool resolvedErase = BuildPlacementHelper.TryResolveBuildTarget(
                    rayAtSteep, mapper, pool, link.World, link.Specs,
                    activeLayerY: 0, eraseMode: true,
                    out GridCoord eraseCell, out bool hitErase, out _);

                Assert.IsTrue(resolvedErase);
                Assert.IsTrue(hitErase);
                Assert.IsTrue(link.World.IsOccupied(eraseCell), "Erase mode must resolve directly to an occupied cell of the tapped piece.");

                // Ghost preview supports multi-cell Loop 360 cleanly without throwing
                var ghost = new GhostPreview(mapper, arenaGo.transform);
                ghost.SetPose(link.Specs[6], new GridCoord(10, 0, 4), 0, visible: true, GhostState.CyanValidStandalone);

                // ClearBoard removes OwnerSlot == 0 preset starter pieces cleanly
                link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
                Assert.Greater(link.World.TotalPieceCount, 0);
                link.SendClearBoard();
                Assert.AreEqual(0, link.World.TotalPieceCount, "SendClearBoard must clear starter OwnerSlot == 0 pieces too.");
            }
            finally
            {
                Object.DestroyImmediate(arenaGo);
            }
        }

        [Test]
        public void ExtensionController_SpawnsShadowsAtOpenEnds_RaycastsAndChainsCleanly()
        {
            var arenaGo = new GameObject("ArenaExtendTest");
            try
            {
                var mapper = new ArenaMapper(arenaGo.transform, 0.05f);
                using var link = new LocalMatchLink(_registry, _config);
                link.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: false);
                link.SetUnlimitedBudget(true);

                var ext = new ExtensionController(mapper, arenaGo.transform, _registry);

                // Place bridge_flat_2 at (4, 0, 4) -> forward extension candidate at (6, 0, 4)
                var first = new PlacedPieceRecord(3, 4, 0, 4, 0, 1);
                link.SendPlacePiece(new PlacePieceCommand(first.PaletteIndex, first.X, first.Y, first.Z, first.RotStepsY, 1));
                ext.SetAnchor(first, link, null, allowVisible: true);

                Assert.GreaterOrEqual(ext.CandidateCount, 1);

                // Raycast straight down onto forward shadow preview cell (6, 0, 4)
                Vector3 shadowCenterWorld = mapper.SimToWorld(new Vector3(6.5f, 0.025f, 4.5f));
                var shadowRay = new Ray(shadowCenterWorld + Vector3.up * 0.5f, Vector3.down);
                bool hit = ext.TryRaycastShadow(shadowRay, out ExtensionCandidate cand, out int hitIdx, out _);
                Assert.IsTrue(hit, "Extension shadow at open exit must be raycast-hittable.");
                Assert.GreaterOrEqual(hitIdx, 0);
                Assert.AreEqual(new GridCoord(6, 0, 4), cand.Origin);

                // Commit tapped shadow -> extends board to 2 pieces & shifts next shadow forward to (8, 0, 4)
                Assert.IsTrue(ext.PlaceCandidate(cand, link, null, allowVisible: true));
                Assert.AreEqual(2, link.World.TotalPieceCount);
                Assert.IsTrue(link.World.IsOccupied(new GridCoord(6, 0, 4)));
                Assert.IsTrue(link.World.IsOccupied(new GridCoord(7, 0, 4)));
                Assert.GreaterOrEqual(ext.CandidateCount, 1);
                Assert.AreEqual(new GridCoord(6, 0, 4), ext.AnchorRecord.Origin);
                Assert.IsTrue(ext.TryExtendPrimary(link, null, allowVisible: true));
                Assert.IsTrue(link.World.IsOccupied(new GridCoord(8, 0, 4)));

                // Switching selected piece type refreshes shadow preview to the newly selected piece (turn_banked_90 = index 2)
                ext.Refresh(link, null, allowVisible: true, targetPaletteOverride: 2);
                Assert.GreaterOrEqual(ext.CandidateCount, 1);
                Vector3 nextTurnWorld = mapper.SimToWorld(new Vector3(10.5f, 0.025f, 4.5f));
                var turnShadowRay = new Ray(nextTurnWorld + Vector3.up * 0.5f, Vector3.down);
                Assert.IsTrue(ext.TryRaycastShadow(turnShadowRay, out ExtensionCandidate turnCand, out _, out _));
                Assert.AreEqual(2, turnCand.PaletteIndex, "Changed piece type must appear as extension shadow preview.");
                Assert.IsTrue(ext.PlaceCandidate(turnCand, link, null, allowVisible: true));
                Assert.IsTrue(link.World.IsOccupied(new GridCoord(10, 0, 4)));
            }
            finally
            {
                Object.DestroyImmediate(arenaGo);
            }
        }

        [Test]
        public void OrbitCameraRig_SupportsDiagonalScreenPanningAndClampsToBoard()
        {
            var camGo = new GameObject("PanRigTest");
            try
            {
                OrbitCameraRig rig = camGo.AddComponent<OrbitCameraRig>();
                Vector3 initialFocus = rig.FocusPoint;

                // Diagonal swipe (X and Y simultaneously) shifts focus cleanly along camera plane
                rig.PanByScreenDelta(new Vector2(80f, 60f));
                Vector3 afterDiag = rig.FocusPoint;
                Assert.AreNotEqual(initialFocus.x, afterDiag.x);
                Assert.AreNotEqual(initialFocus.y, afterDiag.y);
                Assert.AreNotEqual(initialFocus.z, afterDiag.z);

                // Extreme swipe clamps smoothly inside board pan limits
                rig.PanByScreenDelta(new Vector2(-10000f, -10000f));
                Assert.LessOrEqual(rig.FocusPoint.x, 0.501f);
                Assert.LessOrEqual(rig.FocusPoint.y, 0.451f);
                Assert.LessOrEqual(rig.FocusPoint.z, 0.351f);
            }
            finally
            {
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
