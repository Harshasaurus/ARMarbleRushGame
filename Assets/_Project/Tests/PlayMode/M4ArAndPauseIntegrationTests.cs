using System.Collections;
using MarbleCraft.App;
using MarbleCraft.AR;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Physics;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>Verifies M4 AR pause/recovery without marble shift, walk-around raycast calibration, ShadowCatcher shader, and Match_AR scene wiring.</summary>
    public sealed class M4ArAndPauseIntegrationTests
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
        public void LocalMatchLink_FiveSecondTrackingLossPause_HoldsMarblePositionZeroShiftAndRecovers()
        {
            var trackerGo = new GameObject("ArPauseMonitorTest");
            try
            {
                TrackingMonitor monitor = trackerGo.AddComponent<TrackingMonitor>();
                using var link = new LocalMatchLink(_registry, _config);
                monitor.PauseThresholdReached += () => link.SetTrackingPaused(true);
                monitor.TrackingRecovered += () => link.SetTrackingPaused(false);

                link.StartCalibrationMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
                Assert.AreEqual(MatchPhase.Calibration, link.StateRunner.Phase);

                link.ConfirmArOriginLocked();
                Assert.AreEqual(MatchPhase.BuildPhase, link.StateRunner.Phase);

                link.SendReadyToggle(1, true);
                for (int i = 0; i < 160; i++)
                {
                    link.Tick(0.02f);
                }

                Assert.AreEqual(MatchPhase.RacePhase, link.StateRunner.Phase);
                for (int i = 0; i < 20; i++)
                {
                    link.Tick(0.02f);
                }

                var snaps = new MarbleSnapshot[4];
                link.PhysicsRunner.CopySnapshotsTo(snaps);
                Vector3 posBeforePause = snaps[0].Position;
                Vector3 velBeforePause = snaps[0].Velocity;

                // Simulate camera cover >= 5s -> triggers MatchPhase.Paused
                for (int i = 0; i < 6; i++)
                {
                    monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.InsufficientLight, 1, false, 1.0f);
                }

                Assert.AreEqual(MatchPhase.Paused, link.StateRunner.Phase);
                for (int i = 0; i < 100; i++)
                {
                    link.Tick(0.02f);
                }

                link.PhysicsRunner.CopySnapshotsTo(snaps);
                Assert.AreEqual(posBeforePause.x, snaps[0].Position.x, 0.0001f);
                Assert.AreEqual(posBeforePause.y, snaps[0].Position.y, 0.0001f);
                Assert.AreEqual(posBeforePause.z, snaps[0].Position.z, 0.0001f);
                Assert.AreEqual(velBeforePause.magnitude, snaps[0].Velocity.magnitude, 0.0001f);

                // Relocalize tracking -> RacePhase resumes smoothly
                monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.None, 1, false, 0.1f);
                Assert.AreEqual(MatchPhase.RacePhase, link.StateRunner.Phase);
                link.Tick(0.10f);
                link.PhysicsRunner.CopySnapshotsTo(snaps);
                Assert.Greater(Vector3.Distance(posBeforePause, snaps[0].Position), 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(trackerGo);
            }
        }

        [Test]
        public void CalibrationOriginLock_SupportsWalkAround360CameraRaycastOntoGrid()
        {
            var arenaGo = new GameObject("ArenaWalkAroundTest");
            var camGo = new GameObject("WalkCamTest");
            try
            {
                arenaGo.transform.SetPositionAndRotation(new Vector3(0.4f, 0.8f, 0.6f), Quaternion.Euler(0f, 35f, 0f));
                PlaneTapOrigin origin = arenaGo.AddComponent<PlaneTapOrigin>();
                origin.Initialize(null, null, null, arenaGo.transform);
                origin.SetScale(0.05f);
                origin.SetCandidatePose(new Pose(arenaGo.transform.position, arenaGo.transform.rotation));
                origin.ConfirmCandidate();
                Assert.AreEqual(OriginState.Locked, origin.State);

                var mapper = new ArenaMapper(arenaGo.transform, 0.05f);
                Camera cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.02f;
                cam.farClipPlane = 8.0f;

                // Walk 360 degrees around the anchored table at 4 cardinal angles and verify grid cell (8, 0, 5) aim hits cleanly
                Vector3 centerWorld = arenaGo.transform.position;
                int hits = 0;
                for (int deg = 0; deg < 360; deg += 90)
                {
                    float rad = deg * Mathf.Deg2Rad;
                    camGo.transform.position = centerWorld + new Vector3(Mathf.Cos(rad) * 0.6f, 0.5f, Mathf.Sin(rad) * 0.6f);
                    camGo.transform.LookAt(centerWorld);

                    Ray centerRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                    if (mapper.TryRaycastLayerPlane(centerRay, 0, out GridCoord cell))
                    {
                        Assert.IsTrue(cell.IsInBounds(), $"Walk-around angle {deg} hit out of bounds: {cell}");
                        hits++;
                    }
                }

                Assert.AreEqual(4, hits, "360-degree walk-around crosshair aim must hit arena plane from every angle.");
            }
            finally
            {
                Object.DestroyImmediate(arenaGo);
                Object.DestroyImmediate(camGo);
            }
        }

        [UnityTest]
        public IEnumerator MatchArScene_ContainsFullArCalibrationAndShadowCatcherSetup()
        {
            Material shadowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M4_ShadowCatcher.mat");
            Assert.IsNotNull(shadowMat, "M4_ShadowCatcher.mat must exist via M4SceneBootstrap.");
            Assert.AreEqual("MarbleCraft/URP/ShadowCatcher", shadowMat.shader.name);

            AsyncOperation op = EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/Match_AR.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            while (!op.isDone)
            {
                yield return null;
            }

            Assert.IsNotNull(Object.FindFirstObjectByType<MatchInstaller>());
            Assert.IsNotNull(Object.FindFirstObjectByType<PlaneTapOrigin>());
            Assert.IsNotNull(Object.FindFirstObjectByType<MarkerSharedOrigin>());
            Assert.IsNotNull(Object.FindFirstObjectByType<TrackingMonitor>());
            Assert.IsNotNull(Object.FindFirstObjectByType<MarbleCraft.AR.LightEstimation>());
            Assert.IsNotNull(Object.FindFirstObjectByType<OcclusionController>());
            Assert.IsNotNull(Object.FindFirstObjectByType<ArenaWireBoxVisualizer>());
            Assert.IsNotNull(GameObject.Find("ShadowCatcherPlane"));
            UIDocument[] docs = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(docs.Length, 2);
            for (int i = 0; i < docs.Length; i++)
            {
                Assert.IsNotNull(docs[i].panelSettings, $"UIDocument '{docs[i].name}' must have serialized PanelSettings.");
            }
        }
    }
}
