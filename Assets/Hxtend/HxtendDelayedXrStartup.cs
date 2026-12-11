using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

public sealed class HxtendDelayedXrStartup : MonoBehaviour
{
    private const float InitialDelaySeconds = 1.25f;
    private const float RetryDelaySeconds = 2.0f;
    private const int MaxAttempts = 4;

    private bool isStarting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (ShouldSkipXrStartupForCurrentPlatform())
        {
            return;
        }

        if (FindObjectOfType<HxtendDelayedXrStartup>() != null)
        {
            return;
        }

        GameObject runner = new GameObject("Hxtend Delayed XR Startup");
        DontDestroyOnLoad(runner);
        runner.AddComponent<HxtendDelayedXrStartup>();
    }

    private IEnumerator Start()
    {
        if (ShouldSkipXrStartupForCurrentPlatform())
        {
            yield break;
        }

        yield return new WaitForSeconds(InitialDelaySeconds);
        yield return StartCoroutine(StartXrWhenReady());
    }

    private IEnumerator StartXrWhenReady()
    {
        if (ShouldSkipXrStartupForCurrentPlatform())
        {
            yield break;
        }

        if (isStarting)
        {
            yield break;
        }

        isStarting = true;

        XRManagerSettings manager = XRGeneralSettings.Instance != null
            ? XRGeneralSettings.Instance.Manager
            : null;

        if (manager == null)
        {
            Debug.LogWarning("[HxtendDelayedXrStartup] XR manager is not available.");
            isStarting = false;
            yield break;
        }

        if (IsXrDisplayRunning())
        {
            Debug.Log("[HxtendDelayedXrStartup] XR display is already running.");
            isStarting = false;
            yield break;
        }

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (manager.activeLoader == null)
            {
                Debug.Log("[HxtendDelayedXrStartup] Initializing XR loader. Attempt " + attempt + "/" + MaxAttempts);

                try
                {
                    manager.InitializeLoaderSync();
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[HxtendDelayedXrStartup] XR loader initialization failed: " + exception.Message);
                }
            }

            if (manager.activeLoader != null)
            {
                try
                {
                    manager.StartSubsystems();
                    Debug.Log("[HxtendDelayedXrStartup] XR subsystems started.");
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[HxtendDelayedXrStartup] XR subsystem start failed: " + exception.Message);
                }

                isStarting = false;
                yield break;
            }

            yield return new WaitForSeconds(RetryDelaySeconds);
        }

        Debug.LogWarning("[HxtendDelayedXrStartup] XR did not start. HxtendXR will keep running and retry on next launch.");
        isStarting = false;
    }

    private static bool IsXrDisplayRunning()
    {
        List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        SubsystemManager.GetInstances(displays);

        for (int i = 0; i < displays.Count; i++)
        {
            if (displays[i] != null && displays[i].running)
                return true;
        }

        return false;
    }

    private static bool ShouldSkipXrStartupForCurrentPlatform()
    {
#if UNITY_EDITOR
        return true;
#elif !UNITY_ANDROID
        return true;
#else
        return false;
#endif
    }
}
