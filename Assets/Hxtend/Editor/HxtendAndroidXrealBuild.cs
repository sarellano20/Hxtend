using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class HxtendAndroidXrealBuild
{
    public static void BuildApk()
    {
        HxtendAndroidQuestProBuild.BuildApk();
    }

    public static void BuildApkWithExpansionFile()
    {
        HxtendAndroidQuestProBuild.BuildApkWithExpansionFile();
    }
}

public static class HxtendAndroidQuestProBuild
{
    private static readonly string[] DefaultScenes =
    {
        "Assets/Hxtend/HxtendBootstrap.unity",
        "Assets/Hxtend/HxtendXR_Flow.unity",
        "Assets/Hxtend/HxtendXR_Runtime.unity"
    };

    public static void BuildApk()
    {
        Build(false);
    }

    public static void BuildApkWithExpansionFile()
    {
        Build(true);
    }

    private static void Build(bool useExpansionFile)
    {
        string outputPath = GetArgument("-buildOutput", useExpansionFile
            ? "builds/HxtendXR-questpro-expansion.apk"
            : "builds/HxtendXR-questpro.apk");
        string[] scenes = GetArgument("-sceneList", string.Join(",", DefaultScenes))
            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < scenes.Length; i++)
        {
            scenes[i] = scenes[i].Trim();
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");

        bool previousExpansionSetting = PlayerSettings.Android.useAPKExpansionFiles;
        try
        {
            ApplyQuestProBuildSettings();
            PlayerSettings.Android.useAPKExpansionFiles = useExpansionFile;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool success = report != null && report.summary.result == BuildResult.Succeeded;
            Debug.Log("[HxtendAndroidQuestProBuild] Build finished. Success? " + success + ". Output: " + outputPath);
            EditorApplication.Exit(success ? 0 : 1);
        }
        catch (Exception exception)
        {
            Debug.LogError("[HxtendAndroidQuestProBuild] Build failed: " + exception);
            EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.Android.useAPKExpansionFiles = previousExpansionSetting;
        }
    }

    private static void ApplyQuestProBuildSettings()
    {
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
    }

    private static string GetArgument(string name, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }

        return fallback;
    }
}
