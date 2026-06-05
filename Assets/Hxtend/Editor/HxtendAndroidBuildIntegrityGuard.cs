using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class HxtendAndroidBuildIntegrityGuard : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    public int callbackOrder => -10000;

    [MenuItem("Hxtend/Android/Force Quest Pro APK Packaging")]
    public static void ForceXrealApkPackaging()
    {
        ApplyXrealApkPackagingSettings();
        Debug.Log("[HxtendAndroidBuildIntegrityGuard] Quest Pro Android APK packaging settings applied.");
    }

    public static void ForceClassicApkPackaging()
    {
        ForceXrealApkPackaging();
    }

    [MenuItem("Hxtend/Android/Dump Compression API")]
    public static void DumpCompressionApi()
    {
        Assembly editorAssembly = typeof(EditorUserBuildSettings).Assembly;
        foreach (Type type in editorAssembly.GetTypes())
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            {
                if (method.Name.IndexOf("Compression", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                Debug.Log("[HxtendAndroidBuildIntegrityGuard] Compression API: " + type.FullName + "." + method.Name + "(" + string.Join(", ", Array.ConvertAll(method.GetParameters(), p => p.ParameterType.FullName + " " + p.Name)) + ") -> " + method.ReturnType.FullName);
            }
        }
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android)
            return;

        ApplyXrealApkPackagingSettings();

        Debug.Log("[HxtendAndroidBuildIntegrityGuard] Android APK build forced to single APK/no expansion/no app bundle/default loose data for Quest Pro runtime stability.");
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android)
            return;

        string apkPath = report.summary.outputPath;
        if (string.IsNullOrWhiteSpace(apkPath) || !File.Exists(apkPath) || !apkPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            return;

        using (ZipArchive archive = ZipFile.OpenRead(apkPath))
        {
            ZipArchiveEntry level0 = archive.GetEntry("assets/bin/Data/level0");
            ZipArchiveEntry level0Split = archive.GetEntry("assets/bin/Data/level0.split0");
            ZipArchiveEntry packedData = archive.GetEntry("assets/bin/Data/data.unity3d");

            if (level0 == null && level0Split == null && packedData != null)
            {
                throw new BuildFailedException(
                    "HxtendXR Android build generated assets/bin/Data/data.unity3d instead of assets/bin/Data/level0. " +
                    "This package crashes on device with 'level0 is corrupted / Position out of bounds'. " +
                    "Set Build Settings > Compression Method to Default, then build again.");
            }

            if (level0 != null && level0.CompressedLength != level0.Length)
            {
                throw new BuildFailedException(
                    "HxtendXR Android build compressed assets/bin/Data/level0 inside the APK. " +
                    "Quest Pro/Unity preload can crash on device with 'level0 is corrupted / Position out of bounds'. " +
                    "The Gradle noCompress list must include Unity level files before building.");
            }
        }
    }

    public static void ApplyXrealApkPackagingSettings()
    {
        PlayerSettings.Android.useAPKExpansionFiles = false;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        // Quest Pro builds keep Unity's loose scene data files
        // (level0 or level0.split0). Unity's packed data.unity3d variant
        // can crash during preload on device.
        SetAndroidPlatformSetting("compressionType", "0");
        SetAndroidPlatformSetting("CompressionType", "0");
        SetAndroidPlatformSetting("compressionMethod", "Default");
        SetAndroidPlatformSetting("CompressionMethod", "Default");
        SetAndroidPlatformSetting("BuildCompression", "Default");
        SetAndroidPlatformSetting("selectedCompressionType", "0");
        SetAndroidPlatformSetting("m_SelectedCompressionType", "0");

        SetCompressionTypeInternal(0);
    }

    private static void SetAndroidPlatformSetting(string key, string value)
    {
        try
        {
            EditorUserBuildSettings.SetPlatformSettings("Android", key, value);
        }
        catch
        {
            // Some Unity versions do not expose all platform keys.
        }
    }

    private static void SetCompressionTypeInternal(int value)
    {
        try
        {
            Type type = typeof(EditorUserBuildSettings);
            MethodInfo getMethod = type.GetMethod("GetCompressionTypeInternal", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo setMethod = type.GetMethod("SetCompressionTypeInternal", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (setMethod == null)
            {
                Debug.LogWarning("[HxtendAndroidBuildIntegrityGuard] Could not find EditorUserBuildSettings.SetCompressionTypeInternal.");
                return;
            }

            object before = getMethod != null ? getMethod.Invoke(null, new object[] { BuildTargetGroup.Android }) : "?";
            setMethod.Invoke(null, new object[] { BuildTargetGroup.Android, value });
            object after = getMethod != null ? getMethod.Invoke(null, new object[] { BuildTargetGroup.Android }) : "?";
            Debug.Log("[HxtendAndroidBuildIntegrityGuard] Internal Android compression type " + before + " -> " + after + ".");
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[HxtendAndroidBuildIntegrityGuard] Could not set internal Android compression type: " + exception.Message);
        }
    }
}
