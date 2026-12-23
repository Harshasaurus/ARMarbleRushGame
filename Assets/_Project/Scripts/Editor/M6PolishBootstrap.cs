using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MarbleCraft.Editor
{
    /// <summary>M6 Editor bootstrapper adding TrackPieceLit shader, upgrading piece materials, refreshing scenes, and building M6 APK.</summary>
    public static class M6PolishBootstrap
    {
        private const string TrackPieceLitShaderName = "MarbleCraft/URP/TrackPieceLit";

        /// <summary>Ensures TrackPieceLit is always included, upgrades M2 piece materials, and runs M5 scene setup.</summary>
        [MenuItem("Tools/MarbleCraft/M6/Setup Game Feel, Shaders & Polish")]
        public static void SetupM6Project()
        {
            EnsureShaderAlwaysIncluded(TrackPieceLitShaderName);
            UpgradeTrackPieceMaterials();
            M5SceneBootstrap.SetupM5Project();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarbleCraft.Editor] M6 setup complete: TrackPieceLit shader registered & M2 piece materials upgraded.");
        }

        /// <summary>Builds the full M6 Android IL2CPP ARM64 APK containing all 6 polished scenes.</summary>
        [MenuItem("Tools/MarbleCraft/M6/Build Android APK (M6)")]
        public static void BuildM6AndroidApk()
        {
            SetupM6Project();
            Directory.CreateDirectory("Builds");
            const string apkPath = "Builds/MarbleCraftAR-M6.apk";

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
                throw new System.Exception($"M6 Android APK build failed: {report.summary.result} (Errors={report.summary.totalErrors})");
            }

            Debug.Log($"[MarbleCraft.Editor] M6 Android APK built cleanly at {apkPath} ({report.summary.totalSize} bytes).");
        }

        private static void UpgradeTrackPieceMaterials()
        {
            Shader trackShader = Shader.Find(TrackPieceLitShaderName);
            if (trackShader == null)
            {
                Debug.LogWarning($"[MarbleCraft.Editor] Shader '{TrackPieceLitShaderName}' not found.");
                return;
            }

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project/Art/Materials" });
            int upgraded = 0;
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                if (path.EndsWith("ShadowCatcher.mat") || path.EndsWith("StudioTabletop.mat") || path.EndsWith("HaloZone.mat"))
                {
                    continue;
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                Color preserved = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                mat.shader = trackShader;
                mat.SetColor("_BaseColor", preserved);
                mat.SetFloat("_GhostMode", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetShaderPassEnabled("ShadowCaster", true);
                mat.renderQueue = -1;

                // Material-specific acrylic / oak / metal polish tuning
                if (path.Contains("riser_pillar"))
                {
                    mat.SetFloat("_Smoothness", 0.34f);
                    mat.SetFloat("_Metallic", 0.05f);
                    mat.SetFloat("_RimIntensity", 0.20f);
                }
                else if (path.Contains("booster") || path.Contains("bumper") || path.Contains("FinishGate"))
                {
                    mat.SetFloat("_Smoothness", 0.88f);
                    mat.SetFloat("_Metallic", 0.65f);
                    mat.SetFloat("_RimIntensity", 0.58f);
                }
                else if (path.Contains("gel_slow"))
                {
                    mat.SetFloat("_Smoothness", 0.90f);
                    mat.SetFloat("_Metallic", 0.02f);
                    mat.SetFloat("_RimIntensity", 0.52f);
                }
                else
                {
                    mat.SetFloat("_Smoothness", 0.78f);
                    mat.SetFloat("_Metallic", 0.14f);
                    mat.SetFloat("_RimIntensity", 0.38f);
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            Debug.Log($"[MarbleCraft.Editor] Upgraded {upgraded} track materials to '{TrackPieceLitShaderName}'.");
        }

        private static void EnsureShaderAlwaysIncluded(string shaderName)
        {
            Object[] gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxAssets == null || gfxAssets.Length == 0) return;

            Shader sh = Shader.Find(shaderName);
            if (sh == null) return;

            var so = new SerializedObject(gfxAssets[0]);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;

            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                {
                    return;
                }
            }

            int idx = arr.arraySize;
            arr.InsertArrayElementAtIndex(idx);
            arr.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
