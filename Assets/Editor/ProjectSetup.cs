using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ironhorse.EditorTools
{
    /// <summary>
    /// One-time project configuration so a fresh clone opens ready to play and build:
    /// creates the main scene, adds it to Build Settings, and applies iOS player settings.
    /// Runs automatically on editor load (once) and from the Ironhorse menu.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string BundleId = "com.rushingtech.ironhorsefrontier";
        public const string ProductName = "Ironhorse Frontier";
        const string DoneKey = "Ironhorse.ProjectSetup.v2"; // bump to re-run setup after upgrades

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                if (File.Exists(ScenePath) && EditorPrefs.GetBool(DoneKey + Application.dataPath, false)) return;
                Run();
                EditorPrefs.SetBool(DoneKey + Application.dataPath, true);
            };
        }

        [MenuItem("Ironhorse/Set Up Project")]
        public static void Run()
        {
            EnsureScene();
            ApplyPlayerSettings();
#if IRONHORSE_URP
            UrpSetup.Run();
#endif
            AppIcon.Generate();
            AssetDatabase.SaveAssets();
            Debug.Log("[Ironhorse] Project set up. Open " + ScenePath + " and press Play.");
        }

        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                // Empty scene: GameRoot builds the entire world at runtime.
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        /// <summary>The marketing version (CFBundleShortVersionString). It must match the App Store version in App Store
        /// Connect, or the build can't be submitted; bump both together.</summary>
        public const string AppVersion = "1.4.1";

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Rushing Technologies";
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.bundleVersion = AppVersion;
            // Linear lighting for URP; the world shader converts sRGB vertex colors itself.
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.iOSUrlSchemes = new[] { Ironhorse.Game.UIRoot.LinkScheme }; // deep links (UIRoot.Links.cs)
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Low);
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false; // our own loading screen takes over immediately
            // iOS launch screen: the same key art as the in-game loading screen, so launch feels seamless.
            var launch = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/UI/LoadingArt.jpg");
            if (launch != null)
            {
                PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
                PlayerSettings.iOS.SetiPadLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhoneLandscapeImage);
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPadImage);
            }
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.23f, 0.15f, 0.09f);
            ApplyAndroidSettings();
        }

        /// <summary>Google Play: same package name as the iOS bundle id (it can never change once uploaded), 64-bit
        /// IL2CPP (Play rejects 32-bit-only and Mono builds), the API level Play requires for new apps and updates.</summary>
        public const int AndroidTargetApi = 36, AndroidMinApi = 24;

        public static void ApplyAndroidSettings()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)AndroidMinApi;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)AndroidTargetApi;
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.Android.androidIsGame = true;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.Android.minAspectRatio = 1f;
            PlayerSettings.Android.resizeableActivity = true; // tablets, foldables, Android 16's large-screen rules
            PlayerSettings.Android.defaultWindowWidth = 1920; PlayerSettings.Android.defaultWindowHeight = 1080;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity; // AdMob and RevenueCat expect the classic activity
            // Play allows 200 MB for the base module; the game's data goes into an install-time asset pack instead
            // (Play Asset Delivery: downloaded with the app, nothing changes for the player).
            PlayerSettings.Android.splitApplicationBinary = true;
            // Assets/Plugins/Android/AndroidManifest.xml adds the ironhorse:// deep link and POST_NOTIFICATIONS.
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var custom = so.FindProperty("useCustomMainManifest");
            if (custom != null && !custom.boolValue) { custom.boolValue = true; so.ApplyModifiedProperties(); }
            RegisterNotificationIcon();
        }

        /// <summary>The white locomotive silhouette Android shows in the status bar for reminders (Reminders.cs: "icon_0").</summary>
        public const string NotificationIcon = "Assets/Art/notification_small.png";

        static void RegisterNotificationIcon()
        {
            var imp = AssetImporter.GetAtPath(NotificationIcon) as TextureImporter;
            if (imp == null) return;
            if (!imp.isReadable || imp.textureCompression != TextureImporterCompression.Uncompressed || imp.mipmapEnabled)
            {
                imp.textureType = TextureImporterType.Default;
                imp.isReadable = true; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(NotificationIcon);
            Unity.Notifications.NotificationSettings.AndroidSettings.RemoveDrawableResource("icon_0");
            Unity.Notifications.NotificationSettings.AndroidSettings.AddDrawableResource("icon_0", tex, Unity.Notifications.NotificationIconType.Small);
        }
    }

    /// <summary>Paints a placeholder app icon (brass medallion with a locomotive) until real art exists.</summary>
    public static class AppIcon
    {
        public const string Path_ = "Assets/Art/AppIcon.png";

        public static void Generate()
        {
            if (!File.Exists(Path_))
            {
                const int n = 1024;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                Color wood = new Color(0.23f, 0.15f, 0.09f), brass = new Color(0.85f, 0.66f, 0.25f), sky = new Color(0.98f, 0.62f, 0.33f), red = new Color(0.66f, 0.2f, 0.15f), ink = new Color(0.12f, 0.08f, 0.05f);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                        Color c = wood * (0.85f + 0.15f * Mathf.PerlinNoise(u * 40, v * 3));
                        if (d < 0.44f) c = brass;
                        if (d < 0.40f) c = Color.Lerp(sky, new Color(0.98f, 0.85f, 0.5f), v);
                        if (d < 0.40f && v < 0.38f) c = new Color(0.72f, 0.4f, 0.24f); // mesa ground
                        if (d < 0.40f && v > 0.36f && v < 0.38f) c = ink; // rail
                        // locomotive silhouette
                        bool boiler = u > 0.3f && u < 0.62f && v > 0.43f && v < 0.53f;
                        bool cab = u > 0.56f && u < 0.7f && v > 0.43f && v < 0.62f;
                        bool stack = u > 0.34f && u < 0.4f && v > 0.53f && v < 0.63f;
                        bool cow = u > 0.24f && u < 0.31f && v > 0.39f && v < 0.45f && (v - 0.39f) < (u - 0.24f) * 0.9f;
                        bool wheel = Vector2.Distance(new Vector2(u, v), new Vector2(0.4f, 0.42f)) < 0.045f || Vector2.Distance(new Vector2(u, v), new Vector2(0.52f, 0.42f)) < 0.045f || Vector2.Distance(new Vector2(u, v), new Vector2(0.64f, 0.41f)) < 0.035f;
                        if (d < 0.40f && (boiler || cab || stack || cow)) c = cab ? red : ink;
                        if (d < 0.40f && wheel) c = ink;
                        px[y * n + x] = c;
                    }
                tex.SetPixels32(px);
                Directory.CreateDirectory(Path.GetDirectoryName(Path_));
                File.WriteAllBytes(Path_, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(Path_);
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Path_);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            if (icon != null) AndroidIcons(icon);
        }

        /// <summary>Android 8+ launchers mask "adaptive" icons into their own shape (a plain icon is shrunk onto a white
        /// disc): the key art is the background layer (the centre two thirds show), over it a transparent foreground.
        /// Round icons (Android 7.1) use the art as it is. Kinds are found by name so the Editor assembly needs no
        /// reference to the Android module.</summary>
        static void AndroidIcons(Texture2D art)
        {
            var target = NamedBuildTarget.Android;
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/AppIconForeground.png");
            foreach (var kind in PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android))
            {
                string name = kind.ToString(); // e.g. "Adaptive (API 26)", "Round (API 25)", "Legacy"
                bool adaptive = name.Contains("Adaptive");
                if (!adaptive && !name.Contains("Round") && !name.Contains("Legacy")) continue;
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var ic in icons)
                {
                    if (adaptive) { ic.SetTexture(art, 0); if (fg != null) ic.SetTexture(fg, 1); }
                    else ic.SetTexture(art, 0);
                }
                PlayerSettings.SetPlatformIcons(target, kind, icons);
                Debug.Log("[Ironhorse] Android icons: " + name + " x" + icons.Length);
            }
        }
    }
}
