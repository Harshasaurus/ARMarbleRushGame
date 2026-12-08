using System.Collections.Generic;
using MarbleCraft.App;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MarbleCraft.Editor
{
    /// <summary>M2 Editor bootstrap generating Match_Flat scene, starter prefabs, and InputSystem configuration.</summary>
    public static class M2SceneBootstrap
    {
        private const string MatchFlatScenePath = "Assets/_Project/Scenes/Match_Flat.unity";
        private const string MatchHudUxmlPath = "Assets/_Project/UI/Views/MatchHud.uxml";
        private const string PanelSettingsPath = "Assets/_Project/UI/MarbleCraftPanelSettings.asset";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";

        /// <summary>Upgrades starter 6 prefabs, configures InputSystem, builds Match_Flat.unity, and registers scenes.</summary>
        [MenuItem("Tools/MarbleCraft/M2/Setup Match_Flat Scene & Starter Prefabs")]
        public static void SetupM2Project()
        {
            ConfigureActiveInputHandler();
            M1DataBootstrap.GenerateCanonicalDataAssets();

            PieceRegistrySO registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>(M1DataBootstrap.RegistryAssetPath);
            MatchConfigSO matchConfig = AssetDatabase.LoadAssetAtPath<MatchConfigSO>(M1DataBootstrap.MatchConfigAssetPath);
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);

            CreateMatchFlatScene(registry, matchConfig, panelSettings);
            EnsureBuildScenesIncludeMatchFlat();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarbleCraft.Editor] M2 setup complete: Starter 6 prefabs, InputSystem, and Match_Flat.unity.");
        }

        private static void ConfigureActiveInputHandler()
        {
            Object[] settingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settingsAssets == null || settingsAssets.Length == 0)
            {
                return;
            }

            var so = new SerializedObject(settingsAssets[0]);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 2)
            {
                prop.intValue = 2; // 2 = Both old & UnityEngine.InputSystem active
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void CreateMatchFlatScene(PieceRegistrySO registry, MatchConfigSO config, PanelSettings panelSettings)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.25f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.13f, 0.20f, 1f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 20.0f;
            camGo.AddComponent<OrbitCameraRig>();

            var arenaRoot = new GameObject("ArenaRoot");
            arenaRoot.transform.localScale = Vector3.one * SimConstants.DefaultRenderScale;

            // Stylized Studio Tabletop Surface beneath canonical 16x10 board (scaled by ArenaRoot)
            Material tableMat = EnsureMaterial("M2_StudioTabletop", new Color(0.11f, 0.21f, 0.31f, 1f));
            Material haloMat = EnsureMaterial("M2_HaloZone", new Color(0.14f, 0.72f, 0.85f, 1f));
            Material finishMat = EnsureMaterial("M2_FinishGate", new Color(0.96f, 0.65f, 0.16f, 1f));

            GameObject deck = CreateStaticBox("StudioTableDeck", arenaRoot.transform, new Vector3(0f, -0.15f, 0f), new Vector3(17.2f, 0.30f, 11.2f), tableMat);
            CreateStaticBox("StartAMarker", deck.transform.parent, new Vector3(0.5f - 8f, 6.0f, 2.5f - 5f), new Vector3(0.75f, 0.18f, 0.75f), haloMat);
            CreateStaticBox("FinishGateArch", arenaRoot.transform, new Vector3(15.0f - 8f, 0.9f, 4.5f - 5f), new Vector3(0.24f, 1.8f, 2.0f), finishMat);

            var uiGo = new GameObject("MatchFlatUI");
            UIDocument doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MatchHudUxmlPath);

            var installerGo = new GameObject("MatchFlatInstaller");
            MatchFlatInstaller installer = installerGo.AddComponent<MatchFlatInstaller>();
            var so = new SerializedObject(installer);
            so.FindProperty("_registry").objectReferenceValue = registry;
            so.FindProperty("_matchConfig").objectReferenceValue = config;
            so.FindProperty("_arenaRoot").objectReferenceValue = arenaRoot.transform;
            so.FindProperty("_mainCamera").objectReferenceValue = cam;
            so.FindProperty("_uiDocument").objectReferenceValue = doc;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MatchFlatScenePath);
        }

        private static GameObject CreateStaticBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material EnsureMaterial(string key, Color color)
        {
            string path = $"{MaterialsFolder}/{key}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureBuildScenesIncludeMatchFlat()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool hasFlat = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == MatchFlatScenePath)
                {
                    hasFlat = true;
                    break;
                }
            }

            if (!hasFlat)
            {
                scenes.Add(new EditorBuildSettingsScene(MatchFlatScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
