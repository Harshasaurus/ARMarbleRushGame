using System.Collections.Generic;
using MarbleCraft.App;
using MarbleCraft.AR;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace MarbleCraft.Editor
{
    /// <summary>M4 Editor bootstrapper creating ShadowCatcher material, URP shadows config, and full Match_AR.unity scene.</summary>
    public static class M4SceneBootstrap
    {
        private const string MatchArScenePath = "Assets/_Project/Scenes/Match_AR.unity";
        private const string CalibrationUxmlPath = "Assets/_Project/UI/Views/CalibrationOverlay.uxml";
        private const string MatchHudUxmlPath = "Assets/_Project/UI/Views/MatchHud.uxml";
        private const string PanelSettingsPath = "Assets/_Project/UI/MarbleCraftPanelSettings.asset";
        private const string UrpAssetPath = "Assets/_Project/Data/MarbleCraft_URP_Mobile.asset";
        private const string ShadowMaterialPath = "Assets/_Project/Art/Materials/M4_ShadowCatcher.mat";

        /// <summary>Configures URP shadows, builds ShadowCatcher material, generates Match_AR.unity, and saves assets.</summary>
        [MenuItem("Tools/MarbleCraft/M4/Setup Match_AR Scene & Shaders")]
        public static void SetupM4Project()
        {
            M2SceneBootstrap.SetupM3Project();
            ConfigureUrpShadows();
            EnsureShadowCatcherMaterial();
            EnsureMainMenuPanelSettings();

            CreateFullMatchArScene();
            EnsureSceneListed(MatchArScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarbleCraft.Editor] M4 setup complete: ShadowCatcher, URP Soft Shadows, and Match_AR.unity wired via MatchInstaller.");
        }

        private static void EnsureMainMenuPanelSettings()
        {
            const string mainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";
            Scene menuScene = EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Single);
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            UIDocument[] docs = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None);
            bool dirty = false;
            for (int i = 0; i < docs.Length; i++)
            {
                if (docs[i].panelSettings == null && panelSettings != null)
                {
                    docs[i].panelSettings = panelSettings;
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorSceneManager.SaveScene(menuScene, mainMenuPath);
            }
        }

        private static void ConfigureUrpShadows()
        {
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                return;
            }

            urpAsset.shadowDistance = 6.0f;
            urpAsset.shadowCascadeCount = 1;
            var so = new SerializedObject(urpAsset);
            SetIntProp(so, "m_MainLightRenderingMode", 1);
            SetIntProp(so, "m_MainLightShadowmapResolution", 1024);
            SerializedProperty softProp = so.FindProperty("m_SoftShadowsSupported");
            if (softProp != null) softProp.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);
        }

        private static Material EnsureShadowCatcherMaterial()
        {
            Shader shader = Shader.Find("MarbleCraft/URP/ShadowCatcher");
            if (shader == null)
            {
                Debug.LogWarning("[MarbleCraft.Editor] MarbleCraft/URP/ShadowCatcher shader not found; falling back to Universal Render Pipeline/Lit.");
                shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ShadowMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, ShadowMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_ShadowStrength"))
            {
                mat.SetFloat("_ShadowStrength", 0.50f);
            }

            if (mat.HasProperty("_ShadowColor"))
            {
                mat.SetColor("_ShadowColor", new Color(0.02f, 0.04f, 0.08f, 1.0f));
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateFullMatchArScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load ScriptableObject/Material assets AFTER NewScene (which triggers Resources.UnloadUnusedAssets).
            PieceRegistrySO registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>(M1DataBootstrap.RegistryAssetPath);
            MatchConfigSO matchConfig = AssetDatabase.LoadAssetAtPath<MatchConfigSO>(M1DataBootstrap.MatchConfigAssetPath);
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            Material shadowMat = AssetDatabase.LoadAssetAtPath<Material>(ShadowMaterialPath);

            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.72f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            var sessionGo = new GameObject("AR Session");
            sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();

            var xrOriginGo = new GameObject("XR Origin");
            XROrigin xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            ARPlaneManager planeManager = xrOriginGo.AddComponent<ARPlaneManager>();
            planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            ARRaycastManager raycastManager = xrOriginGo.AddComponent<ARRaycastManager>();
            ARAnchorManager anchorManager = xrOriginGo.AddComponent<ARAnchorManager>();
            ARTrackedImageManager imageManager = xrOriginGo.AddComponent<ARTrackedImageManager>();
            imageManager.enabled = false;

            var camOffsetGo = new GameObject("Camera Offset");
            camOffsetGo.transform.SetParent(xrOriginGo.transform, false);

            var arCamGo = new GameObject("Main Camera");
            arCamGo.tag = "MainCamera";
            arCamGo.transform.SetParent(camOffsetGo.transform, false);
            Camera cam = arCamGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 8.0f;

            ARCameraManager camManager = arCamGo.AddComponent<ARCameraManager>();
            camManager.requestedLightEstimation =
                UnityEngine.XR.ARFoundation.LightEstimation.AmbientIntensity |
                UnityEngine.XR.ARFoundation.LightEstimation.AmbientColor;
            arCamGo.AddComponent<ARCameraBackground>();
            AROcclusionManager occlusionManager = arCamGo.AddComponent<AROcclusionManager>();
            occlusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;

            xrOrigin.Camera = cam;
            xrOrigin.CameraFloorOffsetObject = camOffsetGo;

            var arenaRootGo = new GameObject("ArenaRoot");
            arenaRootGo.transform.localScale = Vector3.one * SimConstants.DefaultRenderScale;
            PlaneTapOrigin planeOrigin = arenaRootGo.AddComponent<PlaneTapOrigin>();
            MarkerSharedOrigin markerOrigin = arenaRootGo.AddComponent<MarkerSharedOrigin>();
            markerOrigin.enabled = false;

            // Grounded ShadowCatcher quad matching canonical 16x10 tabletop bounds without collider interference
            GameObject shadowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowQuad.name = "ShadowCatcherPlane";
            Object.DestroyImmediate(shadowQuad.GetComponent<Collider>());
            shadowQuad.transform.SetParent(arenaRootGo.transform, false);
            shadowQuad.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            shadowQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowQuad.transform.localScale = new Vector3(16f, 10f, 1f);
            Renderer shadowRenderer = shadowQuad.GetComponent<Renderer>();
            shadowRenderer.sharedMaterial = shadowMat;
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = true;

            // Unscaled wireframe visualizer synchronized in world space to ArenaRoot
            var wireGo = new GameObject("ArenaWireFrame");
            ArenaWireBoxVisualizer wireBox = wireGo.AddComponent<ArenaWireBoxVisualizer>();

            var calibUiGo = new GameObject("CalibrationUI");
            UIDocument calibDoc = calibUiGo.AddComponent<UIDocument>();
            calibDoc.panelSettings = panelSettings;
            calibDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(CalibrationUxmlPath);
            calibDoc.sortingOrder = 10f;

            var hudUiGo = new GameObject("MatchArUI");
            UIDocument hudDoc = hudUiGo.AddComponent<UIDocument>();
            hudDoc.panelSettings = panelSettings;
            hudDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MatchHudUxmlPath);
            hudDoc.sortingOrder = 5f;

            var installerGo = new GameObject("MatchInstaller");
            TrackingMonitor trackingMonitor = installerGo.AddComponent<TrackingMonitor>();
            MarbleCraft.AR.LightEstimation lightEst = installerGo.AddComponent<MarbleCraft.AR.LightEstimation>();
            OcclusionController occlusionCtrl = installerGo.AddComponent<OcclusionController>();
            MatchInstaller installer = installerGo.AddComponent<MatchInstaller>();

            var so = new SerializedObject(installer);
            so.FindProperty("_planeManager").objectReferenceValue = planeManager;
            so.FindProperty("_raycastManager").objectReferenceValue = raycastManager;
            so.FindProperty("_anchorManager").objectReferenceValue = anchorManager;
            so.FindProperty("_trackedImageManager").objectReferenceValue = imageManager;
            so.FindProperty("_cameraManager").objectReferenceValue = camManager;
            so.FindProperty("_occlusionManager").objectReferenceValue = occlusionManager;
            so.FindProperty("_directionalLight").objectReferenceValue = dirLight;
            so.FindProperty("_arCamera").objectReferenceValue = cam;
            so.FindProperty("_planeOrigin").objectReferenceValue = planeOrigin;
            so.FindProperty("_markerOrigin").objectReferenceValue = markerOrigin;
            so.FindProperty("_trackingMonitor").objectReferenceValue = trackingMonitor;
            so.FindProperty("_lightEstimation").objectReferenceValue = lightEst;
            so.FindProperty("_occlusionController").objectReferenceValue = occlusionCtrl;
            so.FindProperty("_wireBoxVisualizer").objectReferenceValue = wireBox;
            so.FindProperty("_registry").objectReferenceValue = registry;
            so.FindProperty("_matchConfig").objectReferenceValue = matchConfig;
            so.FindProperty("_arenaRoot").objectReferenceValue = arenaRootGo.transform;
            so.FindProperty("_wireFrameTransform").objectReferenceValue = wireGo.transform;
            so.FindProperty("_calibrationUiDocument").objectReferenceValue = calibDoc;
            so.FindProperty("_matchHudDocument").objectReferenceValue = hudDoc;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MatchArScenePath);
        }

        private static void EnsureSceneListed(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == path)
                {
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void SetIntProp(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.intValue = value;
            }
        }
    }
}
