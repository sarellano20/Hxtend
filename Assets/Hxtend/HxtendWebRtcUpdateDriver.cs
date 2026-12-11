using System.Collections;
using Unity.WebRTC;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Runs Unity WebRTC's end-of-frame texture updates once for all monitor streams.
/// </summary>
public sealed class HxtendWebRtcUpdateDriver : MonoBehaviour
{
    private static HxtendWebRtcUpdateDriver instance;

    public static void EnsureRunning()
    {
        if (!Application.isPlaying || instance != null)
            return;

        GameObject host = new GameObject("Hxtend WebRTC Update Driver");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<HxtendWebRtcUpdateDriver>();
    }

    public static void DeleteWhepSession(string sessionUrl)
    {
        if (instance != null && !string.IsNullOrWhiteSpace(sessionUrl))
            instance.StartCoroutine(DeleteSession(sessionUrl));
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        System.Type webRtcType = typeof(WebRTC);
        System.Reflection.FieldInfo syncContextField = webRtcType.GetField(
            "s_syncContext",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (syncContextField != null && syncContextField.GetValue(null) == null)
        {
            System.Reflection.MethodInfo initializeSyncContextMethod = webRtcType.GetMethod(
                "RuntimeInitializeOnLoadMethod",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (initializeSyncContextMethod == null)
            {
                Debug.LogError("[Hxtend WebRTC] Unity.WebRTC synchronization context initialization is unavailable.");
                return;
            }

            try
            {
                initializeSyncContextMethod.Invoke(null, null);
            }
            catch (System.Reflection.TargetInvocationException exception)
            {
                Debug.LogException(exception.InnerException != null ? exception.InnerException : exception);
                return;
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                return;
            }
        }

        System.Reflection.PropertyInfo contextProperty = webRtcType.GetProperty(
            "Context",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (contextProperty == null || contextProperty.GetValue(null, null) == null)
        {
            System.Reflection.MethodInfo initializeMethod = webRtcType.GetMethod(
                "InitializeInternal",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (initializeMethod == null)
            {
                Debug.LogError("[Hxtend WebRTC] Unity.WebRTC context initialization is unavailable.");
                return;
            }

            try
            {
                initializeMethod.Invoke(null, new object[] { true, false, NativeLoggingSeverity.Info });
            }
            catch (System.Reflection.TargetInvocationException exception)
            {
                Debug.LogException(exception.InnerException != null ? exception.InnerException : exception);
                return;
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                return;
            }
        }

        StartCoroutine(WebRTC.Update());
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private static IEnumerator DeleteSession(string sessionUrl)
    {
        using (UnityWebRequest request = UnityWebRequest.Delete(sessionUrl))
        {
            request.timeout = 2;
            yield return request.SendWebRequest();
        }
    }
}
