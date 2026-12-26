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
        const string BundleId = "com.makeupsort.beautypuzzle";

        /// <summary>从头重建设置、关卡目录和启动场景。会覆盖 Boot 场景里的手工改动。</summary>
        public static void Apply()
        {
            EnsureFolders();
            ApplyPlayerSettings();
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
            page.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.SaveScene(scene, BootScenePath);
        }
    }
}
