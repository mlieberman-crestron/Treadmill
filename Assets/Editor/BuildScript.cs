using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Treadmill.EditorTools
{
    /// <summary>
    /// Command-line and menu builds. The app builds its world from code, so the
    /// build only needs one empty scene, which is created here if it is missing.
    ///
    /// Options come from command-line arguments (or environment variables of
    /// the same meaning), so CI needs nothing checked in:
    ///   -bundleId    / IOS_BUNDLE_ID   bundle identifier (default com.example.treadmillhike)
    ///   -teamId      / APPLE_TEAM_ID   Apple Developer team id
    ///   -buildNumber / BUILD_NUMBER    build number shown in TestFlight
    ///   -appVersion  / APP_VERSION     marketing version (default 0.1.0)
    /// </summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string IconPath = "Assets/Icon/AppIcon.png";
        const string DefaultBundleId = "com.example.treadmillhike";

        [MenuItem("Treadmill/Apply project settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "Treadmill";
            PlayerSettings.productName = "Treadmill Hike";
            PlayerSettings.bundleVersion = Option("-appVersion", "APP_VERSION", "0.1.0");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null)
            {
                // One 1024 px default icon; Unity scales it into every iOS icon slot,
                // including the App Store one that TestFlight uploads require.
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }
            else Debug.LogWarning("App icon not found at " + IconPath);

            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, Option("-bundleId", "IOS_BUNDLE_ID", DefaultBundleId));
            PlayerSettings.iOS.buildNumber = Option("-buildNumber", "BUILD_NUMBER", "1");
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            string team = Option("-teamId", "APPLE_TEAM_ID", "");
            if (team.Length > 0) PlayerSettings.iOS.appleDeveloperTeamID = team;
        }

        [MenuItem("Treadmill/Create empty main scene")]
        public static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }

        /// <summary>Entry point for CI: -executeMethod Treadmill.EditorTools.BuildScript.BuildIOS</summary>
        public static void BuildIOS()
        {
            try
            {
                ApplyProjectSettings();
                EnsureScene();
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

                string output = Arg("-customBuildPath");
                if (string.IsNullOrEmpty(output)) output = "build/iOS/iOS";
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = output,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log("iOS build result: " + summary.result + ", " + summary.totalErrors + " errors, output " + summary.outputPath);
                if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        static string Option(string argName, string envName, string fallback)
        {
            string v = Arg(argName);
            if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(envName);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }
    }
}
