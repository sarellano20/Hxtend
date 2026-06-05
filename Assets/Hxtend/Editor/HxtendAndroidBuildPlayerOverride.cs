using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class HxtendAndroidBuildPlayerOverride
{
    static HxtendAndroidBuildPlayerOverride()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(BuildPlayer);
    }

    private static void BuildPlayer(BuildPlayerOptions options)
    {
        if (options.target == BuildTarget.Android || EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
        {
            HxtendAndroidBuildIntegrityGuard.ApplyXrealApkPackagingSettings();

            options.target = BuildTarget.Android;
            options.targetGroup = BuildTargetGroup.Android;
            options.options &= ~BuildOptions.CompressWithLz4HC;
            options.options &= ~BuildOptions.CompressWithLz4;

            Debug.Log("[HxtendAndroidBuildPlayerOverride] Android Build/Build And Run forced to default loose scene data packaging for Quest Pro.");
        }

        BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
    }
}
