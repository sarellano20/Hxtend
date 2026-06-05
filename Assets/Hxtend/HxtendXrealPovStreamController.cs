using System.Reflection;
using System.Text;
using Unity.XR.XREAL.Samples;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class HxtendXrealPovStreamController : MonoBehaviour
{
    [SerializeField] private FirstPersonStreammingCast streammingCast;
    [SerializeField] private bool autoCreateCast = true;
    [SerializeField] private FirstPersonStreammingCast.ResolutionLevel resolutionLevel = FirstPersonStreammingCast.ResolutionLevel.Middle;
    [SerializeField] private LayerMask cullingMask = -1;
    [SerializeField] private string bridgeIpFallback = "192.168.8.175";
    [SerializeField] private float directBridgeFallbackDelay = 3.8f;
    [Header("Dashboard Control")]
    [SerializeField] private bool pollDashboardSceneControl = true;
    [SerializeField] private string sceneControlUrl = "http://192.168.8.175:3000/api/hxtend/scene-control";
    [SerializeField] private float sceneControlPollInterval = 0.85f;

    private MethodInfo onStreamMethod;
    private MethodInfo onRecordMethod;
    private MethodInfo createAndStartMethod;
    private MethodInfo refreshUiMethod;
    private FieldInfo streamStartedField;
    private FieldInfo recordStartedField;
    private FieldInfo streamLockField;
    private FieldInfo serverIpField;
    private FieldInfo netWorkerField;
    private Coroutine streamFallbackRoutine;
    private Coroutine sceneControlRoutine;
    private int lastSceneControlSeq;
    private static HxtendXrealPovStreamController activeSceneControlPoller;

    private void Awake()
    {
        EnsureCast();
        CacheReflection();
    }

    private void OnEnable()
    {
        EnsureCast();
        CacheReflection();
        StartSceneControlPolling();
    }

    private void OnDisable()
    {
        if (activeSceneControlPoller == this)
            activeSceneControlPoller = null;

        if (sceneControlRoutine != null)
        {
            StopCoroutine(sceneControlRoutine);
            sceneControlRoutine = null;
        }

        if (streamFallbackRoutine != null)
        {
            StopCoroutine(streamFallbackRoutine);
            streamFallbackRoutine = null;
        }
    }

    public void StartStream()
    {
        jc_api api = FindObjectOfType<jc_api>(true);
        api?.EnsureXrealPresenceAnnounced(this);

        EnsureCast();
        CacheReflection();

        if (IsStreaming())
            return;

        InvokePrivate(onStreamMethod);
        StartDirectFallbackIfNeeded();
    }

    public void StopStream()
    {
        EnsureCast();
        CacheReflection();

        if (IsStreaming())
            InvokePrivate(onStreamMethod);

        if (streamFallbackRoutine != null)
        {
            StopCoroutine(streamFallbackRoutine);
            streamFallbackRoutine = null;
        }
    }

    public void ToggleStream()
    {
        if (IsStreaming())
            StopStream();
        else
            StartStream();
    }

    public void StartRecord()
    {
        EnsureCast();
        CacheReflection();

        if (IsRecording())
            return;

        InvokePrivate(onRecordMethod);
    }

    public void StopRecord()
    {
        EnsureCast();
        CacheReflection();

        if (IsRecording())
            InvokePrivate(onRecordMethod);
    }

    public void ToggleRecord()
    {
        if (IsRecording())
            StopRecord();
        else
            StartRecord();
    }

    public void StopAllCapture()
    {
        StopStream();
        StopRecord();
    }

    private void EnsureCast()
    {
        if (streammingCast == null)
            streammingCast = GetComponent<FirstPersonStreammingCast>();

        if (streammingCast == null)
            streammingCast = FindObjectOfType<FirstPersonStreammingCast>(true);

        if (streammingCast == null && autoCreateCast)
            streammingCast = gameObject.AddComponent<FirstPersonStreammingCast>();

        if (streammingCast == null)
            return;

        streammingCast.m_ResolutionLevel = resolutionLevel;
        streammingCast.m_CullingMask = cullingMask;

        EnsureSampleUiFields();
    }

    private void EnsureSampleUiFields()
    {
        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        SetPrivateFieldIfNull("m_StreamBtn", CreateHiddenButton("XREAL_StreamButton"));
        SetPrivateFieldIfNull("m_RecordBtn", CreateHiddenButton("XREAL_RecordButton"));
        SetPrivateFieldIfNull("m_StreamText", CreateHiddenText("XREAL_StreamText"));
        SetPrivateFieldIfNull("m_RecordText", CreateHiddenText("XREAL_RecordText"));

        void SetPrivateFieldIfNull(string fieldName, Object value)
        {
            FieldInfo field = typeof(FirstPersonStreammingCast).GetField(fieldName, flags);
            if (field == null || field.GetValue(streammingCast) != null)
                return;

            field.SetValue(streammingCast, value);
        }
    }

    private Button CreateHiddenButton(string objectName)
    {
        Transform existing = transform.Find(objectName);
        if (existing != null && existing.TryGetComponent(out Button existingButton))
            return existingButton;

        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);
        go.SetActive(false);
        return go.GetComponent<Button>();
    }

    private Text CreateHiddenText(string objectName)
    {
        Transform existing = transform.Find(objectName);
        if (existing != null && existing.TryGetComponent(out Text existingText))
            return existingText;

        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(transform, false);
        go.SetActive(false);
        Text text = go.GetComponent<Text>();
        text.text = string.Empty;
        return text;
    }

    private void CacheReflection()
    {
        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        onStreamMethod = typeof(FirstPersonStreammingCast).GetMethod("OnStream", flags);
        onRecordMethod = typeof(FirstPersonStreammingCast).GetMethod("OnRecord", flags);
        createAndStartMethod = typeof(FirstPersonStreammingCast).GetMethod("CreateAndStart", flags);
        refreshUiMethod = typeof(FirstPersonStreammingCast).GetMethod("RefreshUI", flags);
        streamStartedField = typeof(FirstPersonStreammingCast).GetField("m_IsStreamStarted", flags);
        recordStartedField = typeof(FirstPersonStreammingCast).GetField("m_IsRecordStarted", flags);
        streamLockField = typeof(FirstPersonStreammingCast).GetField("m_IsStreamLock", flags);
        serverIpField = typeof(FirstPersonStreammingCast).GetField("m_ServerIP", flags);
        netWorkerField = typeof(FirstPersonStreammingCast).GetField("m_NetWorker", flags);
    }

    private bool IsStreaming()
    {
        EnsureCast();
        CacheReflection();
        return streammingCast != null && streamStartedField != null && (bool)streamStartedField.GetValue(streammingCast);
    }

    private bool IsRecording()
    {
        EnsureCast();
        CacheReflection();
        return streammingCast != null && recordStartedField != null && (bool)recordStartedField.GetValue(streammingCast);
    }

    private void InvokePrivate(MethodInfo method)
    {
        if (streammingCast == null || method == null)
        {
            Debug.LogWarning("[HxtendXrealPovStreamController] FirstPersonStreammingCast is not ready.");
            return;
        }

        try
        {
            method.Invoke(streammingCast, null);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[HxtendXrealPovStreamController] XREAL POV command failed: " + ex.Message);
        }
    }

    private void StartDirectFallbackIfNeeded()
    {
        if (!Application.isPlaying || string.IsNullOrWhiteSpace(bridgeIpFallback))
            return;

        if (streamFallbackRoutine != null)
            StopCoroutine(streamFallbackRoutine);

        streamFallbackRoutine = StartCoroutine(DirectFallbackRoutine());
    }

    private System.Collections.IEnumerator DirectFallbackRoutine()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, directBridgeFallbackDelay));

        if (IsStreaming())
        {
            streamFallbackRoutine = null;
            yield break;
        }

        DirectStartStream();
        streamFallbackRoutine = null;
    }

    private void DirectStartStream()
    {
        EnsureCast();
        CacheReflection();

        if (streammingCast == null || createAndStartMethod == null || streamStartedField == null || serverIpField == null)
        {
            Debug.LogWarning("[HxtendXrealPovStreamController] Direct XREAL bridge fallback is not ready.");
            return;
        }

        try
        {
            serverIpField.SetValue(streammingCast, bridgeIpFallback);
            streamStartedField.SetValue(streammingCast, true);
            streamLockField?.SetValue(streammingCast, false);
            netWorkerField?.SetValue(streammingCast, null);
            createAndStartMethod.Invoke(streammingCast, null);
            refreshUiMethod?.Invoke(streammingCast, null);
            Debug.Log("[HxtendXrealPovStreamController] XREAL POV stream started through direct bridge fallback: " + bridgeIpFallback);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[HxtendXrealPovStreamController] Direct XREAL bridge fallback failed: " + ex.Message);
        }
    }

    private void StartSceneControlPolling()
    {
        if (!Application.isPlaying || !pollDashboardSceneControl || string.IsNullOrWhiteSpace(sceneControlUrl))
            return;

        if (activeSceneControlPoller != null && activeSceneControlPoller != this)
            return;

        activeSceneControlPoller = this;

        if (sceneControlRoutine != null)
            return;

        sceneControlRoutine = StartCoroutine(SceneControlRoutine());
    }

    private System.Collections.IEnumerator SceneControlRoutine()
    {
        WaitForSecondsRealtime delay = new WaitForSecondsRealtime(Mathf.Max(0.3f, sceneControlPollInterval));

        while (enabled)
        {
            yield return PollSceneControlOnce();
            yield return delay;
        }

        sceneControlRoutine = null;
    }

    private System.Collections.IEnumerator PollSceneControlOnce()
    {
        using UnityWebRequest request = UnityWebRequest.Get(sceneControlUrl);
        request.timeout = 2;
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
            yield break;

        string json = request.downloadHandler.text;
        if (string.IsNullOrEmpty(json) || !json.Contains("\"hasCommand\":true"))
            yield break;

        int seq = ExtractJsonInt(json, "seq");
        if (seq <= 0 || seq == lastSceneControlSeq)
            yield break;

        string action = ExtractJsonString(json, "action");
        string target = ExtractJsonString(json, "target");
        if (!string.Equals(target, "xreal", System.StringComparison.OrdinalIgnoreCase))
            yield break;

        lastSceneControlSeq = seq;
        ApplySceneControlAction(action);
        yield return AckSceneControl(seq);
    }

    private void ApplySceneControlAction(string action)
    {
        switch ((action ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "stream_start":
                Debug.Log("[HxtendXrealPovStreamController] Dashboard requested XREAL POV stream start.");
                StartStream();
                break;
            case "stream_stop":
                Debug.Log("[HxtendXrealPovStreamController] Dashboard requested XREAL POV stream stop.");
                StopStream();
                break;
        }
    }

    private System.Collections.IEnumerator AckSceneControl(int seq)
    {
        string payload = "{\"type\":\"ack\",\"seq\":" + seq + "}";
        byte[] bytes = Encoding.UTF8.GetBytes(payload);

        using UnityWebRequest request = new UnityWebRequest(sceneControlUrl, UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(bytes);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = 2;
        yield return request.SendWebRequest();
    }

    private static string ExtractJsonString(string json, string key)
    {
        string token = "\"" + key + "\"";
        int keyIndex = json.IndexOf(token, System.StringComparison.Ordinal);
        if (keyIndex < 0)
            return string.Empty;

        int colonIndex = json.IndexOf(':', keyIndex + token.Length);
        if (colonIndex < 0)
            return string.Empty;

        int firstQuote = json.IndexOf('"', colonIndex + 1);
        if (firstQuote < 0)
            return string.Empty;

        int secondQuote = json.IndexOf('"', firstQuote + 1);
        if (secondQuote < 0)
            return string.Empty;

        return json.Substring(firstQuote + 1, secondQuote - firstQuote - 1);
    }

    private static int ExtractJsonInt(string json, string key)
    {
        string token = "\"" + key + "\"";
        int keyIndex = json.IndexOf(token, System.StringComparison.Ordinal);
        if (keyIndex < 0)
            return 0;

        int colonIndex = json.IndexOf(':', keyIndex + token.Length);
        if (colonIndex < 0)
            return 0;

        int start = colonIndex + 1;
        while (start < json.Length && char.IsWhiteSpace(json[start]))
            start++;

        int end = start;
        while (end < json.Length && char.IsDigit(json[end]))
            end++;

        if (end <= start)
            return 0;

        return int.TryParse(json.Substring(start, end - start), out int value) ? value : 0;
    }
}
