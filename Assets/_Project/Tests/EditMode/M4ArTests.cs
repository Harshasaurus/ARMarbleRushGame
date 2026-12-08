using MarbleCraft.AR;
using MarbleCraft.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M4 AR components: TrackingMonitor 5s pause/recovery, LightEstimation, OcclusionController, Origins, and CalibrationOverlay.</summary>
    public sealed class M4ArTests
    {
        [Test]
        public void TrackingMonitor_LossFor5Seconds_TriggersPauseAndRecoversCleanly()
        {
            var go = new GameObject("TrackingMonitorTest");
            try
            {
                TrackingMonitor monitor = go.AddComponent<TrackingMonitor>();
                bool pausedTriggered = false;
                bool recovered = false;
                monitor.PauseThresholdReached += () => pausedTriggered = true;
                monitor.TrackingRecovered += () => recovered = true;

                // Good baseline
                monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.None, 1, false, 0.5f);
                Assert.AreEqual(TrackingQuality.Good, monitor.Quality);

                // Covered camera (< 5s): keeps running without pause
                for (int i = 0; i < 4; i++)
                {
                    monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.InsufficientLight, 1, false, 1.0f);
                }

                Assert.AreEqual(TrackingQuality.Lost, monitor.Quality);
                Assert.AreEqual(TrackingHint.TooDark, monitor.Hint);
                Assert.IsFalse(pausedTriggered, "Pause must wait until >= 5.0s continuous loss.");

                // Reaches 5.0s threshold -> pause signaled
                monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.InsufficientLight, 1, false, 1.1f);
                Assert.IsTrue(pausedTriggered);
                Assert.IsTrue(monitor.IsPausedForTrackingLoss);

                // Relocalizes cleanly
                monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.None, 1, false, 0.2f);
                Assert.IsTrue(recovered);
                Assert.IsFalse(monitor.IsPausedForTrackingLoss);
                Assert.AreEqual(TrackingQuality.Good, monitor.Quality);
                Assert.AreEqual(0f, monitor.LostDurationSec, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TrackingMonitor_UnsupportedAndNoPlane15s_EmitExpectedFallbacks()
        {
            var go = new GameObject("TrackingMonitorFallbackTest");
            try
            {
                TrackingMonitor monitor = go.AddComponent<TrackingMonitor>();
                bool noPlaneFired = false;
                bool unsupportedFired = false;
                monitor.NoPlaneCoachingTriggered += () => noPlaneFired = true;
                monitor.UnsupportedDetected += () => unsupportedFired = true;

                for (int i = 0; i < 16; i++)
                {
                    monitor.StepEvaluation(ARSessionState.SessionTracking, NotTrackingReason.None, 0, isCalibrating: true, 1.0f);
                }

                Assert.IsTrue(noPlaneFired);

                monitor.StepEvaluation(ARSessionState.Unsupported, NotTrackingReason.None, 0, isCalibrating: true, 0.1f);
                Assert.IsTrue(unsupportedFired);
                Assert.IsTrue(monitor.IsArUnsupported);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LightEstimation_ClampsBrightnessAndUpdatesDirectionalLight()
        {
            var go = new GameObject("LightEstTest");
            var lightGo = new GameObject("DirLightTest");
            try
            {
                Light light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                MarbleCraft.AR.LightEstimation est = go.AddComponent<MarbleCraft.AR.LightEstimation>();
                est.Initialize(null, light);

                est.ApplyLightSample(averageBrightness: 0.05f, colorCorrection: new Color(1f, 0.8f, 0.6f), immediate: true);
                Assert.GreaterOrEqual(light.intensity, 0.55f);
                Assert.AreEqual(0.8f, light.color.g, 0.01f);

                est.ApplyLightSample(averageBrightness: 5.0f, colorCorrection: Color.cyan, immediate: true);
                Assert.LessOrEqual(light.intensity, 2.0f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(lightGo);
            }
        }

        [Test]
        public void OcclusionController_AutoDisablesWhenSustainedFpsDropsBelow28()
        {
            var go = new GameObject("OcclusionCtrlTest");
            try
            {
                OcclusionController ctrl = go.AddComponent<OcclusionController>();
                bool autoDisabled = false;
                ctrl.AutoDisabledOnLowFps += () => autoDisabled = true;

                ctrl.SetOcclusionEnabled(true);
                Assert.IsTrue(ctrl.IsOcclusionEnabled);

                // Step at 15 FPS (dt = 1/15) across > 2.5s until smoothed FPS dips < 28 for 2s
                for (int i = 0; i < 65 && !autoDisabled; i++)
                {
                    ctrl.StepPerformanceGuard(1.0f / 15.0f);
                }

                Assert.IsTrue(autoDisabled);
                Assert.IsFalse(ctrl.IsOcclusionEnabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PlaneTapOrigin_And_MarkerSharedOrigin_ScaleAndLockCleanly()
        {
            var rootGo = new GameObject("ArenaRootTest");
            var wireGo = new GameObject("WireBoxTest");
            try
            {
                PlaneTapOrigin planeOrigin = rootGo.AddComponent<PlaneTapOrigin>();
                planeOrigin.Initialize(null, null, null, rootGo.transform);
                planeOrigin.BeginSearch();
                Assert.AreEqual(OriginState.Searching, planeOrigin.State);

                planeOrigin.SetScale(0.01f);
                Assert.AreEqual(0.035f, planeOrigin.RenderScale, 0.0001f);
                planeOrigin.SetScale(0.09f);
                Assert.AreEqual(0.065f, planeOrigin.RenderScale, 0.0001f);
                planeOrigin.SetScale(0.05f);

                planeOrigin.SetCandidatePose(new Pose(new Vector3(0.2f, 0.75f, 0.4f), Quaternion.identity));
                Assert.AreEqual(OriginState.Candidate, planeOrigin.State);
                planeOrigin.RotateCandidateYaw(90f);
                planeOrigin.ConfirmCandidate();
                Assert.AreEqual(OriginState.Locked, planeOrigin.State);

                ArenaWireBoxVisualizer wire = wireGo.AddComponent<ArenaWireBoxVisualizer>();
                wire.ApplyRenderScale(0.060f);

                MarkerSharedOrigin marker = rootGo.AddComponent<MarkerSharedOrigin>();
                marker.Initialize(null, null, rootGo.transform);
                marker.BeginSearch();
                marker.ProcessTrackedImageObservation("TableMarker", new Pose(Vector3.one, Quaternion.identity), TrackingState.Tracking);
                Assert.AreEqual(OriginState.Candidate, marker.State);
                marker.ConfirmCandidate();
                Assert.AreEqual(OriginState.Locked, marker.State);
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
                Object.DestroyImmediate(wireGo);
            }
        }

        [Test]
        public void CalibrationOverlayPresenter_ValidatesStepsAndScaleReadout()
        {
            VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/CalibrationOverlay.uxml");
            Assert.IsNotNull(uxml);

            TemplateContainer root = uxml.CloneTree();
            using var presenter = new CalibrationOverlayPresenter(root);

            Button lockBtn = root.Q<Button>("btn-calib-lock");
            Label scaleLbl = root.Q<Label>("lbl-calib-scale");
            Assert.IsFalse(lockBtn.enabledSelf, "Lock button must start disabled while searching.");

            presenter.UpdateOriginStatus(hasCandidate: true, isLocked: false);
            Assert.IsTrue(lockBtn.enabledSelf, "Lock button must enable when Candidate is previewed.");

            presenter.SetScaleReadout(0.060f);
            Assert.That(scaleLbl.text, Does.Contain("0.060m").And.Contain("0.96m x 0.60m"));
        }
    }
}
