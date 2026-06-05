using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif
using UnityEngine.XR;

public static class HxtendAndroidRuntimeGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyRuntimeSettings()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.targetFrameRate = 90;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = Mathf.Max(QualitySettings.antiAliasing, 4);

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            Permission.RequestUserPermission(Permission.Microphone);
#endif

        InputTracking.disablePositionalTracking = false;
        Debug.Log("[HxtendAndroidRuntimeGuard] Quest Pro runtime settings applied: sleep disabled, 90 FPS target, microphone permission requested, positional tracking enabled.");
    }
}
