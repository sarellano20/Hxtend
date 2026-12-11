using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

public sealed class HxtendAndroidDataSplitNoCompress : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 10000;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        PatchBuildGradle(Path.Combine(path, "build.gradle"));
        PatchUnityActivityHardwareAcceleration(path);

        string gradleRoot = Directory.GetParent(path)?.FullName;
        if (!string.IsNullOrEmpty(gradleRoot))
        {
            PatchBuildGradle(Path.Combine(gradleRoot, "launcher", "build.gradle"));
        }
    }

    private static void PatchBuildGradle(string buildGradlePath)
    {
        if (!File.Exists(buildGradlePath))
        {
            return;
        }

        string text = File.ReadAllText(buildGradlePath);
        if (text.Contains("'level0'") && text.Contains("'.split0'"))
        {
            return;
        }

        string unityDataNoCompressEntries = BuildUnityDataNoCompressList();
        string needle = "['.unity3d', '.ress', '.resource', '.obb', '.bundle', '.unityexp']";
        string replacement = "['.unity3d', '.ress', '.resource', '.obb', '.bundle', '.unityexp', " + unityDataNoCompressEntries + "]";

        if (!text.Contains(needle))
        {
            Debug.LogWarning("[HxtendAndroidDataSplitNoCompress] Could not find noCompress block in " + buildGradlePath);
            return;
        }

        File.WriteAllText(buildGradlePath, text.Replace(needle, replacement));
        Debug.Log("[HxtendAndroidDataSplitNoCompress] Added Unity data noCompress entries to " + buildGradlePath);
    }

    private static void PatchUnityActivityHardwareAcceleration(string unityLibraryPath)
    {
        string manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifestPath))
            return;

        string text = File.ReadAllText(manifestPath);
        const string disabled = "android:hardwareAccelerated=\"false\"";
        const string enabled = "android:hardwareAccelerated=\"true\"";
        if (text.Contains(disabled))
        {
            File.WriteAllText(manifestPath, text.Replace(disabled, enabled));
            Debug.Log("[HxtendAndroidDataSplitNoCompress] Enabled Android hardware acceleration for the native RTSP TextureView.");
        }
    }

    private static string BuildUnityDataNoCompressList()
    {
        string[] fixedEntries =
        {
            "'level0'",
            "'level1'",
            "'level2'",
            "'level3'",
            "'level4'",
            "'level5'",
            "'globalgamemanagers'",
            "'globalgamemanagers.assets'",
            "'.assets'",
            "'.resS'",
            "'.resource'"
        };

        string[] entries = new string[fixedEntries.Length + 128];
        Array.Copy(fixedEntries, entries, fixedEntries.Length);

        for (int i = 0; i < 128; i++)
        {
            entries[fixedEntries.Length + i] = "'.split" + i + "'";
        }

        return string.Join(", ", entries);
    }
}
