using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MarbleCraft.Editor
{
    /// <summary>M7 release builder producing signed/LZ4 Android APK and Windows Desktop Virtual Desk builds.</summary>
    public static class M7ReleaseBootstrap
    {
        private static readonly string[] AllScenes =
        {
            "Assets/_Project/Scenes/Boot.unity",
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Lobby.unity",
            "Assets/_Project/Scenes/Match_AR.unity",
            "Assets/_Project/Scenes/Match_Flat.unity",
            "Assets/_Project/Scenes/TrackEditor.unity"
        };

        /// <summary>Runs M6 setup and builds the M7 release Android IL2CPP ARM64 APK.</summary>
        [MenuItem("Tools/MarbleCraft/M7/Build Release Android APK (M7)")]
        public static void BuildM7ReleaseApk()
        {
            M6PolishBootstrap.SetupM6Project();
            Directory.CreateDirectory("Builds");
            const string apkPath = "Builds/MarbleCraftAR-M7.apk";

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.development = false;
#pragma warning disable CS0618
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
#pragma warning restore CS0618

            var options = new BuildPlayerOptions
            {
                scenes = AllScenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"M7 Android APK build failed: {report.summary.result} (Errors={report.summary.totalErrors})");
            }

            Debug.Log($"[MarbleCraft.Editor] M7 Android APK built cleanly at {apkPath} ({report.summary.totalSize} bytes).");
        }

        /// <summary>Builds standalone Windows x64 Virtual Desk executable (no AR device required).</summary>
        [MenuItem("Tools/MarbleCraft/M7/Build Desktop Virtual Desk (Windows x64)")]
        public static void BuildDesktopVirtualDesk()
        {
            Directory.CreateDirectory("Builds/Desktop");
            const string exePath = "Builds/Desktop/MarbleCraftAR.exe";

            var desktopScenes = new[]
            {
                "Assets/_Project/Scenes/Boot.unity",
                "Assets/_Project/Scenes/MainMenu.unity",
                "Assets/_Project/Scenes/Lobby.unity",
                "Assets/_Project/Scenes/Match_Flat.unity",
                "Assets/_Project/Scenes/TrackEditor.unity",
                "Assets/_Project/Scenes/Match_AR.unity"
            };

            var options = new BuildPlayerOptions
            {
                scenes = desktopScenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"M7 Desktop build failed: {report.summary.result} (Errors={report.summary.totalErrors})");
            }

            Debug.Log($"[MarbleCraft.Editor] M7 Desktop Virtual Desk built cleanly at {exePath} ({report.summary.totalSize} bytes).");
        }
    }
}
