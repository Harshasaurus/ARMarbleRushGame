using System.Collections.Generic;
using System.IO;
using MarbleCraft.App;
using MarbleCraft.Data;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MarbleCraft.Editor
{
    /// <summary>M5 Editor bootstrapper configuring Android Internet permission, generating Lobby.unity, and building M5 APKs.</summary>
    public static class M5SceneBootstrap
    {
        private const string LobbyScenePath = "Assets/_Project/Scenes/Lobby.unity";
        private const string LobbyUxmlPath = "Assets/_Project/UI/Views/Lobby.uxml";
        private const string PanelSettingsPath = "Assets/_Project/UI/MarbleCraftPanelSettings.asset";

        /// <summary>Configures Android Internet permission, updates M0-M4 assets, creates Lobby.unity, and updates BuildSettings.</summary>
        [MenuItem("Tools/MarbleCraft/M5/Setup Lobby & Multiplayer NGO2")]
        public static void SetupM5Project()
        {
            PlayerSettings.Android.forceInternetPermission = true;
            M4SceneBootstrap.SetupM4Project();

            CreateLobbyScene();
            EnsureSceneListed(LobbyScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarbleCraft.Editor] M5 setup complete: Android Internet permission enabled, Lobby.unity created & registered.");
        }

        /// <summary>Builds the full M5 Android IL2CPP ARM64 APK containing all 6 scenes (including Lobby.unity).</summary>
        [MenuItem("Tools/MarbleCraft/M5/Build Android APK (M5)")]
        public static void BuildM5AndroidApk()
        {
            SetupM5Project();
            Directory.CreateDirectory("Builds");
            const string apkPath = "Builds/MarbleCraftAR-M5.apk";

            var scenes = new[]
            {
                "Assets/_Project/Scenes/Boot.unity",
                "Assets/_Project/Scenes/MainMenu.unity",
                "Assets/_Project/Scenes/Lobby.unity",
                "Assets/_Project/Scenes/Match_AR.unity",
                "Assets/_Project/Scenes/Match_Flat.unity",
                "Assets/_Project/Scenes/TrackEditor.unity"
            };

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.development = false;
#pragma warning disable CS0618
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
#pragma warning restore CS0618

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
                throw new System.Exception($"M5 Android APK build failed: {report.summary.result} (Errors={report.summary.totalErrors})");
            }

            Debug.Log($"[MarbleCraft.Editor] M5 Android APK built cleanly at {apkPath} ({report.summary.totalSize} bytes).");
        }

        private static void CreateLobbyScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PieceRegistrySO registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>(M1DataBootstrap.RegistryAssetPath);
            MatchConfigSO matchConfig = AssetDatabase.LoadAssetAtPath<MatchConfigSO>(M1DataBootstrap.MatchConfigAssetPath);
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            VisualTreeAsset lobbyUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LobbyUxmlPath);

            var lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.12f, 0.19f, 1f);

            var uiGo = new GameObject("UI");
            UIDocument uiDoc = uiGo.AddComponent<UIDocument>();
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = lobbyUxml;

            var installerGo = new GameObject("[LobbyInstaller]");
            LobbyInstaller installer = installerGo.AddComponent<LobbyInstaller>();
            var so = new SerializedObject(installer);
            so.FindProperty("_uiDocument").objectReferenceValue = uiDoc;
            so.FindProperty("_registry").objectReferenceValue = registry;
            so.FindProperty("_matchConfig").objectReferenceValue = matchConfig;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, LobbyScenePath);
        }

        private static void EnsureSceneListed(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == path)
                {
                    if (!scenes[i].enabled)
                    {
                        scenes[i].enabled = true;
                        EditorBuildSettings.scenes = scenes.ToArray();
                    }

                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
