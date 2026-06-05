using UnityEngine;

public static class HxtendAndroidRuntimeGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyRuntimeSettings()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.targetFrameRate = 60;

        Debug.Log("[HxtendAndroidRuntimeGuard] Screen sleep disabled and target frame rate set for XREAL runtime.");
    }
}
