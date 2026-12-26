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
    /// 锁定工程设置，搭建启动场景和随包关卡目录，并导出模拟器包。
    /// </summary>
    public static class ProjectSetup
    {
        const string BootScenePath = "Assets/MakeupSort/Scenes/Boot.unity";
        const string CatalogPath = "Assets/MakeupSort/Config/LevelCatalog.asset";
        const string ShadeTablePath = "Assets/MakeupSort/Config/shade_table.json";
        const string SkinPath = "Assets/MakeupSort/Config/GameSkin.asset";
        const string ArtFolder = "Assets/MakeupSort/Art";
        const string FontFolder = "Assets/MakeupSort/Fonts";
        const string AudioFolder = "Assets/MakeupSort/Audio";

        // 与 tools/placeholder-assets/generate.py 的 SCALE 对应：画布 1 pt 等于贴图 3 像素。
        const float ArtPixelsPerPoint = 3f;
        const string BundleId = "com.makeupsort.beautypuzzle";

        /// <summary>从头重建设置、关卡目录和启动场景。会覆盖 Boot 场景里的手工改动。</summary>
        public static void Apply()
        {
            EnsureFolders();
            ApplyPlayerSettings();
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
        public static void BuildIosSimulator()
        {
            LevelLibrary.ValidateAll();
            ApplyPlayerSettings();

            var output = Path.GetFullPath("Builds/iOS-Simulator");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            Directory.CreateDirectory(output);

            var previousSdk = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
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
                    throw new BuildFailedException("iOS simulator build failed: " + report.summary.result);
                }
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = previousSdk;
                AssetDatabase.SaveAssets();
            }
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
            PlayerSettings.bundleVersion = "0.1.0";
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
            PlayerSettings.iOS.appleDeveloperTeamID = "34LLWPK5D2";

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);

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
                AssetDatabase.LoadAssetAtPath<TextAsset>(ShadeTablePath),
                LevelCurve.All.Select(spec => AssetDatabase.LoadAssetAtPath<TextAsset>(LevelLibrary.GetLevelPath(spec.LevelId))).ToArray());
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

            return artName == "rounded" ? Vector4.one * 17f : Vector4.zero;
        }

        static Sprite LoadArt(string name) => LoadRequired<Sprite>($"{ArtFolder}/{name}.png");

        static AudioClip LoadAudio(string name) => LoadRequired<AudioClip>($"{AudioFolder}/{name}.wav");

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

            skin.lipsticks = LevelLibrary.LoadShadeTable().Shades.Select(shade => new GameSkin.Lipstick
            {
                patternId = shade.PatternId,
                sprite = LoadArt(shade.PatternId.Replace("pattern_", "lipstick_"))
            }).ToArray();
            skin.lipstickMask = LoadArt("lipstick_mask");
            skin.itemShadow = LoadArt("item_shadow");
            skin.boxBack = LoadArt("box_back");
            skin.boxFront = LoadArt("box_front");
            skin.boxRing = LoadArt("box_ring");
            skin.boxGlow = LoadArt("box_glow");
            skin.sweep = LoadArt("sweep");
            skin.sparkle = LoadArt("sparkle");
            skin.rounded = LoadArt("rounded");
            skin.bodyFont = LoadRequired<Font>($"{FontFolder}/Montserrat-Medium.ttf");
            skin.titleFont = LoadRequired<Font>($"{FontFolder}/Montserrat-SemiBold.ttf");
            skin.pickup = LoadAudio("pickup");
            skin.land = LoadAudio("land");
            skin.boxComplete = LoadAudio("box_complete");
            skin.reject = LoadAudio("reject");
            skin.levelComplete = LoadAudio("level_complete");
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssetIfDirty(skin);
            return skin;
        }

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

            var pageObject = new GameObject("LevelPage", typeof(RectTransform));
            pageObject.transform.SetParent(safeObject.transform, false);
            var pageRect = (RectTransform)pageObject.transform;
            pageRect.anchorMin = Vector2.zero;
            pageRect.anchorMax = Vector2.one;
            pageRect.offsetMin = Vector2.zero;
            pageRect.offsetMax = Vector2.zero;
            var page = new SerializedObject(pageObject.AddComponent<LevelPage>());
            // 必须在新建场景之后加载：NewScene 会卸载此前没有被引用的资源。
            page.FindProperty("catalog").objectReferenceValue = CreateCatalog();
            page.FindProperty("skin").objectReferenceValue = CreateSkin();
            page.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.SaveScene(scene, BootScenePath);
        }
    }
}
