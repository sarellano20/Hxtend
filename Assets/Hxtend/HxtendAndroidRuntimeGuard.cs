using UnityEngine;

public static class HxtendAndroidRuntimeGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyRuntimeSettings()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.targetFrameRate = 50;
        Application.runInBackground = false;
        QualitySettings.vSyncCount = 0;

        Debug.Log("[HxtendAndroidRuntimeGuard] XREAL runtime capped at 50 fps with background rendering disabled.");
    }
}
