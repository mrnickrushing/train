using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ironhorse.EditorTools
{
    /// <summary>
    /// Command-line build entry points (used by Codemagic):
    ///   Unity -batchmode -quit -projectPath . -executeMethod Ironhorse.EditorTools.BuildScript.BuildIos
    /// Produces an Xcode project in ./ios which is then signed and archived on the Mac build machine.
    /// You can also run it from the editor menu on Windows (needs the iOS Build Support module).
    /// </summary>
    public static class BuildScript
    {
        public const string IosOutput = "ios", AndroidOutput = "android/ironhorse.aab";

        [MenuItem("Ironhorse/Build iOS Xcode Project")]
        public static void BuildIos()
        {
            ProjectSetup.EnsureScene();
            ProjectSetup.ApplyPlayerSettings();
#if IRONHORSE_URP
            UrpSetup.Run();
#endif
            AppIcon.Generate();
#if UNITY_IOS
            IosCapabilities.ConfigureNotifications();
#endif

            var buildNumber = Environment.GetEnvironmentVariable("BUILD_NUMBER");
            if (!string.IsNullOrEmpty(buildNumber)) PlayerSettings.iOS.buildNumber = buildNumber;
            var version = Environment.GetEnvironmentVariable("APP_VERSION");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;
            // On CI, Codemagic applies the fetched App Store profile (xcode-project use-profiles);
            // the project only needs the team.
            var team = Environment.GetEnvironmentVariable("APPLE_TEAM_ID");
            if (!string.IsNullOrEmpty(team)) PlayerSettings.iOS.appleDeveloperTeamID = team;

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = IosOutput,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Ironhorse] iOS build " + report.summary.result + " in " + report.summary.totalTime + ", " + report.summary.totalErrors + " errors");
            // A post-process failure (e.g. a platform module installed while the Editor was open) can still
            // report Succeeded, so errors count as a failure too.
            bool ok = report.summary.result == BuildResult.Succeeded && report.summary.totalErrors == 0;
            if (!ok) Debug.LogError("[Ironhorse] iOS build failed");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        /// <summary>
        /// Google Play: a signed App Bundle in android/ironhorse.aab (Tools/android-build.sh runs it in batch mode). The
        /// upload key never lives in the repo: ANDROID_KEYSTORE (path), ANDROID_KEYSTORE_PASSWORD and ANDROID_KEY_ALIAS
        /// come from the environment (the script reads ~/.android-keys/ironhorse-upload.properties). Play re-signs with
        /// the app signing key it keeps (Play App Signing). ANDROID_VERSION_CODE must grow with every upload.
        /// </summary>
        [MenuItem("Ironhorse/Build Android App Bundle")]
        public static void BuildAndroid()
        {
            ProjectSetup.EnsureScene();
            ProjectSetup.ApplyPlayerSettings();
#if IRONHORSE_URP
            UrpSetup.Run();
#endif
            AppIcon.Generate();

            var code = Environment.GetEnvironmentVariable("ANDROID_VERSION_CODE");
            int vc;
            if (!string.IsNullOrEmpty(code) && int.TryParse(code, out vc)) PlayerSettings.Android.bundleVersionCode = vc;
            var version = Environment.GetEnvironmentVariable("APP_VERSION");
            if (!string.IsNullOrEmpty(version)) PlayerSettings.bundleVersion = version;

            var keystore = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE");
            var pass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASSWORD");
            bool signed = !string.IsNullOrEmpty(keystore) && System.IO.File.Exists(keystore) && !string.IsNullOrEmpty(pass);
            PlayerSettings.Android.useCustomKeystore = signed;
            if (signed)
            {
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = pass;
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS") ?? "upload";
                PlayerSettings.Android.keyaliasPass = pass;
            }
            else Debug.LogWarning("[Ironhorse] Android build is signed with the debug key: Google Play will refuse it");

            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public; // symbols.zip for Play's crash reports
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(AndroidOutput));
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = AndroidOutput,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            // The passwords stay out of ProjectSettings.asset (Unity would otherwise keep the last ones it was given).
            PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasPass = "";
            PlayerSettings.Android.keystoreName = PlayerSettings.Android.keyaliasName = "";
            PlayerSettings.Android.useCustomKeystore = false;
            Debug.Log("[Ironhorse] Android build " + report.summary.result + " in " + report.summary.totalTime + ", " + report.summary.totalErrors + " errors, versionCode " + PlayerSettings.Android.bundleVersionCode);
            bool ok = report.summary.result == BuildResult.Succeeded && report.summary.totalErrors == 0;
            if (!ok) Debug.LogError("[Ironhorse] Android build failed");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }
    }
}
