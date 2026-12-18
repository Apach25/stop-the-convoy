using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using StopConvoy;
using StopConvoy.Editor;

// Batch-mode entry points (see run_sim.sh and Tools/ci_build.sh):
//   -executeMethod BuildScript.BuildIOSSimulator | BuildIOSDevice | BuildAndroidApk | BuildMacDev
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string BundleId = "com.stopconvoy.game";

    [MenuItem("Stop the Convoy/Setup Scene")]
    public static void SetupScene()
    {
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        ProjectSetup.Apply();
        ConfigAssets.EnsureCreated();
        AudioSetup.Ensure();
        ModelSetup.Ensure();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // Load after NewScene: Single mode unloads unused assets, which would kill an earlier reference.
        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigAssets.GameConfigPath);
        var game = new GameObject("Game").AddComponent<GameBootstrap>();
        var so = new SerializedObject(game);
        so.FindProperty("config").objectReferenceValue = config;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (game.GetComponent<GameBootstrap>() == null || so.FindProperty("config").objectReferenceValue == null)
            throw new System.Exception("[StopConvoy] GameConfig reference was not set on the scene");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    static void ConfigurePlayer(bool simulator)
    {
        PlayerSettings.companyName = "StopConvoy";
        PlayerSettings.productName = "Stop the Convoy";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.statusBarHidden = true;
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.iOS.sdkVersion = simulator ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
    }

    [MenuItem("Stop the Convoy/Build iOS Simulator")]
    public static void BuildIOSSimulator() => Build(true);

    public static void BuildIOSDevice() => Build(false);

    static void Build(bool simulator)
    {
        AssetDatabase.ImportAsset("Assets/Resources/Sprites", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        SetupScene();
        ConfigurePlayer(simulator);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/iOS",
            target = BuildTarget.iOS,
            targetGroup = BuildTargetGroup.iOS,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[StopConvoy] Build result: {report.summary.result}, errors: {report.summary.totalErrors}");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    [MenuItem("Stop the Convoy/Build Android APK")]
    public static void BuildAndroidApk()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        SetupScene();
        ConfigurePlayer(true);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        EditorUserBuildSettings.buildAppBundle = false;
        System.IO.Directory.CreateDirectory("Builds/Android");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Android/StopConvoy.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        });
        Debug.Log($"[StopConvoy] Android build: {report.summary.result}, errors: {report.summary.totalErrors}");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // Development desktop player for headless soak / GC tests: "StopConvoy.app/Contents/MacOS/Stop the Convoy" -batchmode -autoplay -logFile -
    [MenuItem("Stop the Convoy/Build macOS (dev)")]
    public static void BuildMacDev()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        SetupScene();
        ConfigurePlayer(true);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Mac/StopConvoy.app",
            target = BuildTarget.StandaloneOSX,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.Development,
        });
        Debug.Log($"[StopConvoy] macOS build: {report.summary.result}, errors: {report.summary.totalErrors}");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
