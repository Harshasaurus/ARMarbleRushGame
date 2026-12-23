using System.Collections;
using MarbleCraft.App;
using MarbleCraft.Core;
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
    /// <summary>M6 tests verifying TrackPieceLit shader, pooled VFX, procedural audio/music, haptics, 5-step tutorial, and slow-mo.</summary>
    public sealed class M6PolishTests
    {
        private sealed class FakeSettings : ISettingsService
        {
            public float RenderScale { get; set; } = 0.05f;
            public QualityTier Quality { get; set; } = QualityTier.High;
            public bool HapticsEnabled { get; set; } = true;
            public bool AudioMuted { get; set; }
            public bool PreferVirtualDesk { get; set; }
            public bool TutorialCompleted { get; set; }
            public int SaveCount { get; private set; }
            public void Save() => SaveCount++;
        }

        [Test]
        public void TrackPieceLitShader_ExistsAndExposesRequiredM6Properties()
        {
            Shader sh = Shader.Find("MarbleCraft/URP/TrackPieceLit");
            Assert.IsNotNull(sh, "TrackPieceLit shader must compile and be discoverable.");
            var mat = new Material(sh);
            Assert.IsTrue(mat.HasProperty("_BaseColor"));
            Assert.IsTrue(mat.HasProperty("_TeamColor"));
            Assert.IsTrue(mat.HasProperty("_TeamTintStrength"));
            Assert.IsTrue(mat.HasProperty("_RimIntensity"));
            Assert.IsTrue(mat.HasProperty("_GhostMode"));
            Assert.IsTrue(mat.HasProperty("_GhostColor"));
            Object.DestroyImmediate(mat);
        }

        [Test]
        public void AccessibilityTrimMesh_BuildsNonEmptyHexAndDiamondGeometry()
        {
            Mesh hex = AccessibilityTrimMesh.GetHexPlateMesh();
            Mesh ring = AccessibilityTrimMesh.GetHexRingMesh();
            Mesh diamond = AccessibilityTrimMesh.GetDiamondMesh();
            Assert.Greater(hex.vertexCount, 0);
            Assert.Greater(hex.triangles.Length, 0);
            Assert.Greater(ring.vertexCount, 0);
            Assert.Greater(diamond.vertexCount, 0);
        }

        [UnityTest]
        public IEnumerator MatchVfxPool_SpawnsAndRecyclesRingsAndConfettiZeroLeak()
        {
            var root = new GameObject("VfxTestRoot");
            var mapper = new ArenaMapper(root.transform, 0.05f);
            using var vfx = new MatchVfxPool(mapper, root.transform);

            vfx.SpawnPlacePulse(new GridCoord(3, 0, 2));
            vfx.SpawnPortalWarp(new Vector3(4f, 1f, 3f));
            vfx.SpawnBumperSparks(new Vector3(5f, 1f, 3f));
            vfx.SpawnFinishConfetti(new Vector3(14f, 1f, 4.5f));
            Assert.GreaterOrEqual(vfx.ActiveRingCount, 4);
            Assert.Greater(vfx.ActiveParticleCount, 0);

            for (int i = 0; i < 40; i++)
            {
                vfx.Tick(0.06f);
                yield return null;
            }

            Assert.AreEqual(0, vfx.ActiveRingCount, "All rings must recycle after lifetime.");
            Assert.AreEqual(0, vfx.ActiveParticleCount, "All confetti/spark particles must recycle after lifetime.");
            Object.Destroy(root);
        }

        [Test]
        public void ProceduralAudioAndService_GeneratesValidClips_AndSupportsMute()
        {
            var root = new GameObject("AudioTestRoot");
            using var audio = new MatchAudioService(root.transform, startMuted: false);
            Assert.IsNotNull(audio.Bank.HoverTick);
            Assert.IsNotNull(audio.Bank.PlaceClack);
            Assert.IsNotNull(audio.Bank.RemoveWhoosh);
            Assert.IsNotNull(audio.Bank.RejectBuzz);
            Assert.IsNotNull(audio.Bank.BoostSweep);
            Assert.IsNotNull(audio.Bank.SpringBoing);
            Assert.IsNotNull(audio.Bank.PortalWarp);
            Assert.IsNotNull(audio.Bank.BumperPing);
            Assert.IsNotNull(audio.Bank.FinishChime);
            Assert.IsNotNull(audio.Bank.RollLoop);
            Assert.IsNotNull(audio.Bank.MusicBuildLoop);
            Assert.IsNotNull(audio.Bank.MusicRaceLoop);

            audio.Tick(0.1f, MatchPhase.RacePhase, 8.5f);
            audio.PlayHoverSnap(3);
            audio.PlayPlaced();
            audio.SetMuted(true);
            Assert.IsTrue(audio.IsMuted);
            audio.Tick(0.1f, MatchPhase.RacePhase, 10f);
            Object.DestroyImmediate(root);
        }

        [Test]
        public void TutorialController_ProgressesAll5Steps_AndPersistsCompletion()
        {
            VisualTreeAsset hudAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/MatchHud.uxml");
            Assert.IsNotNull(hudAsset);
            VisualElement root = hudAsset.CloneTree();
            Assert.IsNotNull(root.Q<Button>("btn-sfx"), "MatchHud must expose SFX toggle button.");
            Assert.IsNotNull(root.Q<VisualElement>("tutorial-banner"), "MatchHud must expose tutorial banner.");

            var settings = new FakeSettings { TutorialCompleted = false };
            using var tut = new TutorialController(root, settings);
            Assert.IsTrue(tut.IsActive);
            Assert.AreEqual(TutorialController.TutorialStep.SelectPiece, tut.CurrentStep);

            tut.NotifyPieceSelected();
            Assert.AreEqual(TutorialController.TutorialStep.PlacePiece, tut.CurrentStep);

            tut.NotifyPiecePlaced();
            Assert.AreEqual(TutorialController.TutorialStep.RotateOrLayer, tut.CurrentStep);

            tut.NotifyRotatedOrLayered();
            Assert.AreEqual(TutorialController.TutorialStep.PeekTrack, tut.CurrentStep);

            tut.NotifyPeeked();
            Assert.AreEqual(TutorialController.TutorialStep.StartRace, tut.CurrentStep);

            tut.NotifyRaceStarted();
            Assert.IsFalse(tut.IsActive);
            Assert.IsTrue(settings.TutorialCompleted);
            Assert.Greater(settings.SaveCount, 0);
        }

        [Test]
        public void PhotoFinishSlowMo_SlowsAndAlwaysRestoresTimeScale()
        {
            using (var slow = new PhotoFinishSlowMo())
            {
                slow.Trigger();
                Assert.IsTrue(slow.IsActive);
                Assert.Less(Time.timeScale, 0.5f);

                slow.Tick(1.0f);
                Assert.Less(Time.timeScale, 1.0f);

                slow.Tick(0.6f);
                Assert.IsFalse(slow.IsActive);
                Assert.AreEqual(1.0f, Time.timeScale, 0.001f);
            }

            Assert.AreEqual(1.0f, Time.timeScale, 0.001f);
        }

        [Test]
        public void MainMenu_WiresGuideAndQualitySettingsButtons()
        {
            VisualTreeAsset menuAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/MainMenu.uxml");
            Assert.IsNotNull(menuAsset);
            VisualElement root = menuAsset.CloneTree();
            var settings = new FakeSettings { Quality = QualityTier.Medium };
            using var presenter = new MainMenuPresenter(root, settings);

            Assert.AreEqual("MED", root.Q<Button>("btn-settings").text);
            presenter.UpdateQualityLabel(QualityTier.Low);
            Assert.AreEqual("LOW", root.Q<Button>("btn-settings").text);
            Assert.IsNotNull(root.Q<Button>("btn-guide"));
        }
    }
}
