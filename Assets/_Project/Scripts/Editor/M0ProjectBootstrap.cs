using System.IO;
using MarbleCraft.AR;
using MarbleCraft.App;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace MarbleCraft.Editor
{
    /// <summary>M0 Editor bootstrapper generating Boot, MainMenu, Match_AR scenes, URP+ARCore config, and Android APK builds.</summary>
    [InitializeOnLoad]
    public static class M0ProjectBootstrap
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string ArtFolder = "Assets/_Project/Art";
        private const string PanelSettingsPath = "Assets/_Project/UI/MarbleCraftPanelSettings.asset";
        private const string UrpAssetPath = "Assets/_Project/Art/MarbleCraft_URP_Mobile.asset";
        private const string UrpRendererPath = "Assets/_Project/Art/MarbleCraft_URP_Renderer.asset";
        private const string MainMenuUxmlPath = "Assets/_Project/UI/Views/MainMenu.uxml";
        private const string ArSpikeUxmlPath = "Assets/_Project/UI/Views/ARSpikeOverlay.uxml";

        static M0ProjectBootstrap()
        {
            EditorApplication.delayCall += EnsureInitializedOnce;
        }

        private static void EnsureInitializedOnce()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (!File.Exists($"{ScenesFolder}/Boot.unity"))
            {
                SetupM0Project();
            }
        }

        /// <summary>Creates M0 scenes, URP mobile asset with ARBackgroundRendererFeature, XR ARCore loader, and Android settings.</summary>
        [MenuItem("Tools/MarbleCraft/M0/Setup Project, Scenes & Android Settings")]
        public static void SetupM0Project()
        {
            EnsureDirectory(ScenesFolder);
            EnsureDirectory(ArtFolder);

            ConfigureUrpWithARPassthrough();
            ConfigureAndroidXRLoader();

            PanelSettings panelSettings = EnsurePanelSettings();
            string bootPath = CreateBootScene();
            string menuPath = CreateMainMenuScene(panelSettings);
            string arPath = CreateMatchARScene(panelSettings);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(bootPath, true),
                new EditorBuildSettingsScene(menuPath, true),
                new EditorBuildSettingsScene(arPath, true)
            };

            ConfigureAndroidPlayerSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarbleCraft.Editor] M0 project setup complete: URP+ARCore, Boot, MainMenu, Match_AR + Android IL2CPP ARM64.");
        }

        /// <summary>Builds a development Android IL2CPP ARM64 APK to verify M0 device packaging.</summary>
        [MenuItem("Tools/MarbleCraft/M0/Build Android IL2CPP ARM64 APK")]
        public static void BuildAndroidDevApk()
        {
            SetupM0Project();
            Directory.CreateDirectory("Builds");
            string apkPath = "Builds/MarbleCraftAR-M0.apk";

            var scenes = new[]
            {
                $"{ScenesFolder}/Boot.unity",
                $"{ScenesFolder}/MainMenu.unity",
                $"{ScenesFolder}/Match_AR.unity"
            };

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"Android build failed: {report.summary.result} (Errors={report.summary.totalErrors})");
            }

            Debug.Log($"[MarbleCraft.Editor] Android APK built successfully at {apkPath} ({report.summary.totalSize} bytes).");
        }

        private static void ConfigureUrpWithARPassthrough()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                if (ppData != null)
                {
                    rendererData.postProcessData = ppData;
                }

                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
                AssetDatabase.SaveAssets();
            }

            if (rendererData != null)
            {
                bool hasArFeature = false;
                for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
                {
                    if (rendererData.rendererFeatures[i] is ARBackgroundRendererFeature)
                    {
                        hasArFeature = true;
                        break;
                    }
                }

                if (!hasArFeature)
                {
                    var arFeature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                    arFeature.name = "ARBackgroundRendererFeature";
                    AssetDatabase.AddObjectToAsset(arFeature, rendererData);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(arFeature, out _, out long localId);

                    var so = new SerializedObject(rendererData);
                    SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
                    SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");
                    featuresProp.arraySize++;
                    featuresProp.GetArrayElementAtIndex(featuresProp.arraySize - 1).objectReferenceValue = arFeature;
                    mapProp.arraySize++;
                    mapProp.GetArrayElementAtIndex(mapProp.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(rendererData);
                }
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                urpAsset.shadowCascadeCount = 1;
                urpAsset.supportsHDR = false;
                urpAsset.msaaSampleCount = 2;
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
        }

        private static void ConfigureAndroidXRLoader()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                string[] assets = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
                if (assets.Length > 0)
                {
                    string path = AssetDatabase.GUIDToAssetPath(assets[0]);
                    perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                }

                if (perTarget == null)
                {
                    EnsureDirectory("Assets/XR");
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                    AssetDatabase.SaveAssets();
                }

                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
            {
                perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            }

            XRGeneralSettings androidSettings = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            if (androidSettings != null)
            {
                androidSettings.InitManagerOnStart = true;
                EditorUtility.SetDirty(androidSettings);
            }

            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
            {
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            }

            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            if (manager != null)
            {
                bool assigned = XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android);
                Debug.Log($"[MarbleCraft.Editor] Assigned ARCoreLoader for Android: {assigned}");
                EditorUtility.SetDirty(manager);
            }

            EditorUtility.SetDirty(perTarget);
        }

        private static PanelSettings EnsurePanelSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (existing != null)
            {
                return existing;
            }

            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.match = 0.5f;
            AssetDatabase.CreateAsset(ps, PanelSettingsPath);
            return ps;
        }

        private static string CreateBootScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootGo = new GameObject("Boot");
            bootGo.AddComponent<Boot>();
            string path = $"{ScenesFolder}/Boot.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static string CreateMainMenuScene(PanelSettings panelSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var uiGo = new GameObject("MainMenuUI");
            UIDocument doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath) ?? panelSettings;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MainMenuUxmlPath);

            var installerGo = new GameObject("MainMenuInstaller");
            MainMenuInstaller installer = installerGo.AddComponent<MainMenuInstaller>();
            SerializedObject so = new SerializedObject(installer);
            so.FindProperty("_uiDocument").objectReferenceValue = doc;
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{ScenesFolder}/MainMenu.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static string CreateMatchARScene(PanelSettings panelSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var sessionGo = new GameObject("AR Session");
            sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();

            var xrOriginGo = new GameObject("XR Origin");
            XROrigin xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            ARPlaneManager planeManager = xrOriginGo.AddComponent<ARPlaneManager>();
            planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            ARRaycastManager raycastManager = xrOriginGo.AddComponent<ARRaycastManager>();
            ARAnchorManager anchorManager = xrOriginGo.AddComponent<ARAnchorManager>();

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
            arCamGo.AddComponent<ARCameraManager>();
            arCamGo.AddComponent<ARCameraBackground>();

            xrOrigin.Camera = cam;
            xrOrigin.CameraFloorOffsetObject = camOffsetGo;

            var arenaRootGo = new GameObject("ArenaRoot");
            PlaneTapOrigin planeOrigin = arenaRootGo.AddComponent<PlaneTapOrigin>();
            ArenaWireBoxVisualizer wireBox = arenaRootGo.AddComponent<ArenaWireBoxVisualizer>();

            var uiGo = new GameObject("ARSpikeUI");
            UIDocument doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath) ?? panelSettings;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ArSpikeUxmlPath);

            var installerGo = new GameObject("ARSpikeInstaller");
            ARSpikeInstaller installer = installerGo.AddComponent<ARSpikeInstaller>();
            SerializedObject so = new SerializedObject(installer);
            so.FindProperty("_planeManager").objectReferenceValue = planeManager;
            so.FindProperty("_raycastManager").objectReferenceValue = raycastManager;
            so.FindProperty("_anchorManager").objectReferenceValue = anchorManager;
            so.FindProperty("_planeTapOrigin").objectReferenceValue = planeOrigin;
            so.FindProperty("_arenaRoot").objectReferenceValue = arenaRootGo.transform;
            so.FindProperty("_wireBoxVisualizer").objectReferenceValue = wireBox;
            so.FindProperty("_uiDocument").objectReferenceValue = doc;
            so.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{ScenesFolder}/Match_AR.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static void ConfigureAndroidPlayerSettings()
        {
            PlayerSettings.companyName = "MarbleCraft";
            PlayerSettings.productName = "MarbleCraft AR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.marblecraft.ar");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
        }

        private static void EnsureDirectory(string assetFolder)
        {
            if (!AssetDatabase.IsValidFolder(assetFolder))
            {
                Directory.CreateDirectory(assetFolder);
                AssetDatabase.Refresh();
            }
        }
    }
}
