using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class SkyborneBuild
{
    private const string ScenePath = "Assets/Scenes/Skyborne.unity";

    [MenuItem("Skyborne/Build Quest Release APK")]
    public static void BuildQuest()
    {
        var keystore = Path.GetFullPath(RequiredSetting("SKYBORNE_RELEASE_KEYSTORE"));
        if (!File.Exists(keystore)) throw new BuildFailedException("The configured Skyborne release keystore is missing.");
        var alias = RequiredSetting("SKYBORNE_RELEASE_ALIAS");
        RequiredSetting("SKYBORNE_RELEASE_STORE_PASSWORD");
        RequiredSetting("SKYBORNE_RELEASE_KEY_PASSWORD");
        var fingerprint = RequiredSetting("SKYBORNE_RELEASE_CERT_SHA256").Replace(":", "").Trim();
        if (!Regex.IsMatch(fingerprint, @"\A[0-9a-fA-F]{64}\z"))
            throw new BuildFailedException("SKYBORNE_RELEASE_CERT_SHA256 must identify the release certificate by SHA-256.");

        const string output = "Builds/Skyborne.apk";
        var staging = Directory.CreateDirectory(Path.Combine("Builds", ".release-" + Guid.NewGuid().ToString("N")));
        try
        {
            var player = Path.Combine(staging.FullName, "player.apk");
            var signed = Path.Combine(staging.FullName, "Skyborne.apk");
            if (!BuildPlayer(player)) return;
            RunApkSigner("sign", "--ks", keystore, "--ks-key-alias", alias,
                "--ks-pass", "env:SKYBORNE_RELEASE_STORE_PASSWORD", "--key-pass", "env:SKYBORNE_RELEASE_KEY_PASSWORD",
                "--v4-signing-enabled", "false", "--out", signed, player);
            var report = RunApkSigner("verify", "--print-certs", signed);
            var signers = Regex.Matches(report, @"(?m)^Signer #\d+ certificate SHA-256 digest: ([0-9a-fA-F]+)\r?$");
            if (signers.Count != 1 || !fingerprint.Equals(signers[0].Groups[1].Value, StringComparison.OrdinalIgnoreCase)
                || Regex.IsMatch(report, @"(?im)^Signer #\d+ certificate DN: .*\bCN=Android Debug(?:,|\r?$)"))
                throw new BuildFailedException("APK certificate does not match the configured release identity or is an Android debug certificate.");

            if (File.Exists(output)) File.Replace(signed, output, null);
            else File.Move(signed, output);
            Debug.Log($"Built and verified {Path.GetFullPath(output)}");
        }
        finally { staging.Delete(true); }
    }

    [MenuItem("Skyborne/Build Quest QA APK")]
    public static void BuildQuestQA()
    {
        const string output = "Builds/QA/Skyborne.apk";
        if (BuildPlayer(output)) Debug.Log($"Built headset test APK at {Path.GetFullPath(output)}");
    }

    static string RequiredSetting(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrEmpty(value)) throw new BuildFailedException($"Set {name} for the release build.");
        return value;
    }

    static string RunApkSigner(params string[] arguments)
    {
        var androidTools = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None);
        var sdk = Path.Combine(androidTools, "SDK");
        var jdk = Path.Combine(androidTools, "OpenJDK");
#if UNITY_ANDROID
        sdk = UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath;
        jdk = UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath;
#endif
        var buildTools = Path.Combine(sdk, "build-tools");
        var jar = Directory.EnumerateDirectories(buildTools)
            .OrderByDescending(dir => Version.TryParse(Path.GetFileName(dir), out var version) ? version : new Version())
            .Select(dir => Path.Combine(dir, "lib", "apksigner.jar")).FirstOrDefault(File.Exists);
        if (jar == null) throw new BuildFailedException("Android SDK build-tools must include apksigner.");
        var java = Application.platform == RuntimePlatform.WindowsEditor ? "java.exe" : "java";
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(jdk, "bin", java)) {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add("-jar");
        start.ArgumentList.Add(jar);
        foreach (var arg in arguments) start.ArgumentList.Add(arg);
        using var process = System.Diagnostics.Process.Start(start);
        var error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new BuildFailedException("apksigner failed. " + error.GetAwaiter().GetResult());
        return output;
    }

    static bool BuildPlayer(string output)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Android build support is required.");
        }

        PlayerSettings.companyName = "Skyborne";
        PlayerSettings.productName = "Skyborne";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.skyborne.flock");
        PlayerSettings.bundleVersion = "1.25.0";
        PlayerSettings.Android.bundleVersionCode = 28;
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/SkyborneIcon.png");
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        EditorUserBuildSettings.buildAppBundle = false;
        QualitySettings.antiAliasing = 2;

        if (!File.Exists(ScenePath))
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var options = new BuildPlayerOptions
        {
            target = BuildTarget.Android,
            scenes = new[] { ScenePath },
            locationPathName = output
        };
        bool customKeystore = PlayerSettings.Android.useCustomKeystore;
        try
        {
            // QA uses the workstation signer. Release credentials are only read by apksigner.
            PlayerSettings.Android.useCustomKeystore = false;
            var result = BuildPipeline.BuildPlayer(options);
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Skyborne build {result.summary.result}. See the Unity editor log.");
            return true;
        }
        finally { PlayerSettings.Android.useCustomKeystore = customKeystore; }
    }
}

#if UNITY_ANDROID
// OpenXR 1.15 adds eye tracking whenever Quest Pro is supported. Skyborne uses head pose.
public sealed class SkyborneQuestManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
    {
        var path = Path.Combine(unityLibraryPath, "xrmanifest.androidlib", "AndroidManifest.xml");
        if (!File.Exists(path)) return;
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var manifest = XDocument.Load(path);
        var eyeTracking = manifest.Root.Elements().Where(element =>
            element.Name == "uses-feature" && (string)element.Attribute(android + "name") == "oculus.software.eye_tracking" ||
            element.Name == "uses-permission" && (string)element.Attribute(android + "name") == "com.oculus.permission.EYE_TRACKING"
        ).ToList();
        if (eyeTracking.Count == 0) return;
        foreach (var element in eyeTracking) element.Remove();
        manifest.Save(path);
    }
}
#endif
