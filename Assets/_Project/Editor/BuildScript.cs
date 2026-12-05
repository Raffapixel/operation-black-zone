using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BlackZone.EditorTools
{
    /// <summary>
    /// Creates the prototype scene and builds the Android APK. Used by the GitHub Actions workflow
    /// (game-ci/unity-builder, buildMethod) and from the editor menu "Black Zone".
    /// </summary>
    public static class BuildScript
    {
        const string ScenePath = "Assets/_Project/Scenes/Prototype.unity";
        const string MaterialPath = "Assets/_Project/Resources/BZ_Sprite.mat";
        const string DefaultApkPath = "Build/Android/OperationBlackZone.apk";

        [MenuItem("Black Zone/Create Prototype Scene")]
        public static void CreatePrototypeScene()
        {
            EnsureSpriteMaterial();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Bootstrap");
            go.AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[BlackZone] Prototype scene created at " + ScenePath);
        }

        /// <summary>
        /// A material asset in Resources guarantees the "Sprites/Default" shader ships in the build
        /// (ProceduralArt loads it by name).
        /// </summary>
        static void EnsureSpriteMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) throw new Exception("Shader 'Sprites/Default' not found");
            AssetDatabase.CreateAsset(new Material(shader), MaterialPath);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Black Zone/Build Android APK")]
        public static void BuildAndroid()
        {
            try
            {
                CreatePrototypeScene();
                ConfigureAndroid();

                string path = GetArg("-customBuildPath") ?? DefaultApkPath;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                });

                Debug.Log($"[BlackZone] Build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, errors {report.summary.totalErrors}");
                if (report.summary.result != BuildResult.Succeeded) Fail("Build failed");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(e.Message);
            }
        }

        static void ConfigureAndroid()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Raffapixel";
            PlayerSettings.productName = "Operation Black Zone";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(android, "com.raffapixel.operationblackzone");

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // ARM64 is required by Google Play and by 64-bit-only phones; it needs IL2CPP.
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            EditorUserBuildSettings.buildAppBundle = false; // plain APK for sideloading
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        static void Fail(string message)
        {
            Debug.LogError("[BlackZone] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
