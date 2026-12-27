using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeupSort.Core;
using MakeupSort.LevelTools;
using MakeupSort.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MakeupSort.Editor
{
    /// <summary>
    /// 锁定工程设置，搭建启动场景和随包数据目录，并导出 Xcode 工程。
    /// </summary>
    public static class ProjectSetup
    {
        const string BootScenePath = "Assets/MakeupSort/Scenes/Boot.unity";
        const string CatalogPath = "Assets/MakeupSort/Config/LevelCatalog.asset";
        const string ShadeTablePath = "Assets/MakeupSort/Config/shade_table.json";
        const string EconomyPath = "Assets/MakeupSort/Config/economy.json";
        const string StringsPath = "Assets/MakeupSort/Config/strings.json";
        const string SkinPath = "Assets/MakeupSort/Config/GameSkin.asset";
        const string ArtFolder = "Assets/MakeupSort/Art";
        const string FontFolder = "Assets/MakeupSort/Fonts";
        const string AudioFolder = "Assets/MakeupSort/Audio";

        static readonly Color LaunchColor = new Color32(0xD3, 0xCD, 0xC5, 0xFF);

        // 与 tools/placeholder-assets/generate.py 的 SCALE 对应：画布 1 pt 等于贴图 3 像素。
        const float ArtPixelsPerPoint = 3f;
        const string BundleId = "com.makeupsort.beautypuzzle";
        const string IconPath = "Assets/MakeupSort/AppIcon/app_icon.png";
        const string LaunchScreenPath = "Assets/MakeupSort/Editor/LaunchScreen.storyboard";
        const string EditorVersion = "6000.7.1f1";

        // 同一个版本号每上传一次 App Store Connect，构建号都要加一。
        const string Version = "1.0.0";
        const string BuildNumber = "1";

        /// <summary>从头重建设置、关卡目录和启动场景。会覆盖 Boot 场景里的手工改动。</summary>
        public static void Apply()
        {
            EnsureFolders();
            ApplyPlayerSettings();
            ApplyIconAndLaunchScreen();
            ApplyLowLatencyAudio();
            ImportArtAndAudio();
            CreateBootScene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("Project setup applied.");
        }

        /// <summary>用当前场景导出模拟器包。关卡审核不通过会抛异常，不会继续出包。</summary>
        public static void BuildIosSimulator() => BuildIos("Builds/iOS-Simulator", iOSSdkVersion.SimulatorSDK);

        /// <summary>用当前场景导出真机用的 Xcode 工程，签名和安装在 Xcode 里完成。</summary>
        public static void BuildIosDevice() => BuildIos("Builds/iOS-Device", iOSSdkVersion.DeviceSDK);

        static void BuildIos(string folder, iOSSdkVersion sdk)
        {
            CheckRelease();
            ApplyPlayerSettings();
            ApplyIconAndLaunchScreen();

            var output = Path.GetFullPath(folder);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            Directory.CreateDirectory(output);

            var previousSdk = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = sdk;
            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { BootScenePath },
                    locationPathName = output,
                    target = BuildTarget.iOS,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new BuildFailedException($"iOS build failed ({sdk}): " + report.summary.result);
                }
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = previousSdk;
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>技术文档第 12.1 节的出包前检查。有一项不对就抛异常，不出包。</summary>
        static void CheckRelease()
        {
            LevelLibrary.ValidateAll();
            if (Application.unityVersion != EditorVersion)
            {
                throw new BuildFailedException($"Unity 版本应为 {EditorVersion}，现在是 {Application.unityVersion}。");
            }

            if (AdPlacements.All.Any(Ads.IsEnabled))
            {
                throw new BuildFailedException("第一版不能打开广告。");
            }

            var texts = GameJson.Parse<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(StringsPath));
            var missing = texts.SelectMany(entry => StringTable.ShippedLanguages
                .Where(language => !entry.Value.TryGetValue(language, out var text) || string.IsNullOrWhiteSpace(text))
                .Select(language => $"{entry.Key}（{language}）")).ToArray();
            if (missing.Length > 0)
            {
                throw new BuildFailedException("文案缺译：" + string.Join("，", missing));
            }
        }

        static void ApplyIconAndLaunchScreen()
        {
            AssetDatabase.ImportAsset(IconPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { LoadRequired<Texture2D>(IconPath) }, IconKind.Any);

            // 系统启动画面和引擎首帧都用主背景色，接到游戏自己的启动页时不闪。改颜色时两处一起改。
            // Unity 自带的几种启动画面在没有图片时会显示成深色，所以用自己的文件。
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = LaunchColor;
            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.CustomStoryboard);
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            settings.FindProperty("iOSLaunchScreenCustomStoryboardPath").stringValue = LaunchScreenPath;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/MakeupSort/Scripts/Core",
                "Assets/MakeupSort/Scripts/Runtime",
                "Assets/MakeupSort/Scripts/Commerce",
                "Assets/MakeupSort/Scripts/Analytics",
                "Assets/MakeupSort/Scripts/Config",
                "Assets/MakeupSort/Editor",
                "Assets/MakeupSort/Levels",
                "Assets/MakeupSort/Config",
                "Assets/MakeupSort/Art",
                "Assets/MakeupSort/Audio",
                "Assets/MakeupSort/Scenes",
                "Assets/MakeupSort/Prefabs"
            };

            foreach (var folder in folders)
            {
                Directory.CreateDirectory(folder);
            }

            AssetDatabase.Refresh();
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Makeup Sort";
            PlayerSettings.productName = "Makeup Sort: Beauty Puzzle";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.iOS.buildNumber = BuildNumber;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.statusBarHidden = true;

            PlayerSettings.iOS.targetOSVersionString = "17.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.appleDeveloperTeamID = "2K6U55SE85";

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);

            // 应用不做跟踪，让内购组件不编入读取广告标识符的代码。
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.iOS, "IAP_DISABLE_IDFA");

            EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.iOS, BuildTarget.iOS);
        }

        static LevelCatalog CreateCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LevelCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetSources(
                LoadRequired<TextAsset>(ShadeTablePath),
                LoadRequired<TextAsset>(EconomyPath),
                LoadRequired<TextAsset>(StringsPath),
                LevelCurve.All.Select(spec => LoadRequired<TextAsset>(LevelLibrary.GetLevelPath(spec.LevelId))).ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            return catalog;
        }

        /// <summary>默认缓冲会让落入声明显晚于画面，改用 Best Latency 对应的 256 采样。</summary>
        static void ApplyLowLatencyAudio()
        {
            var audio = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            audio.FindProperty("m_DSPBufferSize").intValue = 256;
            audio.FindProperty("m_RequestedDSPBufferSize").intValue = 256;
            audio.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ImportArtAndAudio()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f * ArtPixelsPerPoint;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.spriteBorder = GetBorder(Path.GetFileNameWithoutExtension(importer.assetPath)) * ArtPixelsPerPoint;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        /// <summary>九宫格边距，单位 pt。盒子贴图含 12 pt 外边和 14 pt 圆角。</summary>
        static Vector4 GetBorder(string artName)
        {
            if (artName.StartsWith("box_"))
            {
                return Vector4.one * 30f;
            }

            return artName switch
            {
                "rounded" or "rounded_ring" => Vector4.one * 17f,
                "soft_shadow" => Vector4.one * 31f,
                _ => Vector4.zero
            };
        }

        static Sprite LoadArt(string name) => LoadRequired<Sprite>($"{ArtFolder}/{name}.png");

        static AudioClip LoadAudio(string name) => LoadRequired<AudioClip>($"{AudioFolder}/{name}.wav");

        static GameSkin.LanguageFonts LoadFonts(string language, string suffix) => new GameSkin.LanguageFonts
        {
            language = language,
            body = LoadRequired<Font>($"{FontFolder}/MakeupSortSans{suffix}-Medium.ttf"),
            title = LoadRequired<Font>($"{FontFolder}/MakeupSortSans{suffix}-SemiBold.ttf")
        };

        static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException($"缺少资源 {path}。贴图和音频由 tools/placeholder-assets/generate.py 导出。");
        }

        static GameSkin CreateSkin()
        {
            var skin = AssetDatabase.LoadAssetAtPath<GameSkin>(SkinPath);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<GameSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }

            skin.themes = new[] { LevelThemes.Lipstick, LevelThemes.Eyeshadow, LevelThemes.Foundation }.Select(LoadTheme).ToArray();
            skin.collectorLipstick = LoadItem("pattern_heart", "lipstick_collector");
            skin.cosmetics = Cosmetic.All.Select(LoadCosmetic).ToArray();
            skin.milestones = new[]
            {
                LoadMilestone(Milestones.CollectorLipstick, "lipstick", "land"),
                LoadMilestone(Milestones.BrushHolder, "brush_holder", "brush_holder"),
                LoadMilestone(Milestones.Eyeshadow, "eyeshadow", "eyeshadow_land"),
                LoadMilestone(Milestones.Foundation, "foundation", "foundation_land")
            };
            skin.lipstickHidden = LoadArt("lipstick_hidden");
            skin.itemShadow = LoadArt("item_shadow");
            skin.boxRing = LoadArt("box_ring");
            skin.boxGlow = LoadArt("box_glow");
            skin.sweep = LoadArt("sweep");
            skin.sparkle = LoadArt("sparkle");
            skin.halo = LoadArt("halo");
            skin.rounded = LoadArt("rounded");
            skin.roundedRing = LoadArt("rounded_ring");
            skin.softShadow = LoadArt("soft_shadow");
            skin.iconBack = LoadArt("icon_back");
            skin.iconSettings = LoadArt("icon_settings");
            skin.iconRestart = LoadArt("icon_restart");
            skin.iconUndo = LoadArt("icon_undo");
            skin.iconHint = LoadArt("icon_hint");
            skin.iconLock = LoadArt("icon_lock");
            skin.iconCheck = LoadArt("icon_check");
            skin.iconGift = LoadArt("icon_gift");
            skin.iconVanity = LoadArt("icon_vanity");
            skin.iconShop = LoadArt("icon_shop");
            skin.iconPlus = LoadArt("icon_plus");
            skin.iconCoin = LoadArt("icon_coin");
            skin.coinPacks = new[] { LoadArt("coins_1"), LoadArt("coins_2"), LoadArt("coins_3") };
            skin.guides = new[] { LoadArt("guide_1"), LoadArt("guide_2"), LoadArt("guide_3") };
            skin.displayFont = LoadRequired<Font>($"{FontFolder}/PlayfairDisplay-SemiBold.ttf");
            skin.bodyFont = LoadRequired<Font>($"{FontFolder}/Montserrat-Medium.ttf");
            skin.titleFont = LoadRequired<Font>($"{FontFolder}/Montserrat-SemiBold.ttf");
            skin.languageFonts = new[] { LoadFonts("zh-Hans", "SC"), LoadFonts("ja", "JP") };
            skin.reject = LoadAudio("reject");
            skin.levelComplete = LoadAudio("level_complete");
            skin.click = LoadAudio("click");
            skin.reveal = LoadAudio("reveal");
            skin.undo = LoadAudio("undo");
            skin.addBox = LoadAudio("add_box");
            skin.coins = LoadAudio("coins");
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssetIfDirty(skin);
            return skin;
        }

        static GameSkin.ItemTheme LoadTheme(string theme)
        {
            // 口红的声音最早入库，文件名没有前缀。
            var prefix = theme == LevelThemes.Lipstick ? "" : theme + "_";
            return new GameSkin.ItemTheme
            {
                id = theme,
                items = LevelLibrary.LoadShadeTable().Shades
                    .Select(shade => LoadItem(shade.PatternId, shade.PatternId.Replace("pattern_", theme + "_"))).ToArray(),
                mask = LoadArt(theme + "_mask"),
                pickup = LoadAudio(prefix + "pickup"),
                land = LoadAudio(prefix + "land"),
                boxComplete = LoadAudio(prefix + "box_complete")
            };
        }

        static GameSkin.ItemArt LoadItem(string patternId, string artName) => new GameSkin.ItemArt
        {
            patternId = patternId,
            sprite = LoadArt(artName),
            softSprite = LoadArt(artName + "_soft")
        };

        static GameSkin.CosmeticArt LoadCosmetic(Cosmetic cosmetic)
        {
            var art = new GameSkin.CosmeticArt { id = cosmetic.Id };
            if (cosmetic.Slot == Cosmetic.BoxSlot)
            {
                // 金边两款只换盒框，盒身与默认款相同。
                art.sprite = LoadArt(cosmetic.Id == "box_clear" ? "box_back_clear" : "box_back");
                art.frontSprite = LoadArt(cosmetic.IsDefault ? "box_front" : cosmetic.Id.Replace("box_", "box_front_"));
            }
            else if (cosmetic.Id != "tray_none")
            {
                art.sprite = LoadArt(cosmetic.Id);
            }

            if (cosmetic.Slot == Cosmetic.BoxSlot || !cosmetic.IsDefault)
            {
                art.thumb = LoadArt("style_" + cosmetic.Id);
            }

            return art;
        }

        static GameSkin.MilestoneArt LoadMilestone(int levelId, string artName, string soundName) => new GameSkin.MilestoneArt
        {
            levelId = levelId,
            sprite = LoadArt("vanity_" + artName),
            shape = LoadArt($"vanity_{artName}_shape"),
            sound = LoadAudio(soundName)
        };

        static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.9608f, 0.9608f, 0.9412f, 1f);
            camera.orthographic = true;
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390f, 844f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var background = new GameObject("Background", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            background.transform.SetParent(canvasObject.transform, false);
            var backgroundImage = background.GetComponent<Image>();
            backgroundImage.sprite = LoadArt("background");
            backgroundImage.raycastTarget = false;
            var fitter = background.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = backgroundImage.sprite.rect.width / backgroundImage.sprite.rect.height;

            var safeObject = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            safeObject.transform.SetParent(canvasObject.transform, false);

            var appObject = new GameObject("App", typeof(RectTransform));
            appObject.transform.SetParent(safeObject.transform, false);
            var appRect = (RectTransform)appObject.transform;
            appRect.anchorMin = Vector2.zero;
            appRect.anchorMax = Vector2.one;
            appRect.offsetMin = Vector2.zero;
            appRect.offsetMax = Vector2.zero;
            var app = new SerializedObject(appObject.AddComponent<GameApp>());
            // 必须在新建场景之后加载：NewScene 会卸载此前没有被引用的资源。
            app.FindProperty("catalog").objectReferenceValue = CreateCatalog();
            app.FindProperty("skin").objectReferenceValue = CreateSkin();
            app.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.SaveScene(scene, BootScenePath);
        }
    }
}
