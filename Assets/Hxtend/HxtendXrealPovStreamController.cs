using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class HxtendXrealPovStreamController : MonoBehaviour
{
    [Header("Quest Pro Runtime")]
    [SerializeField] private bool keepVoiceCommandCompatibility = true;

    [Header("Dashboard Control")]
    [SerializeField] private bool pollDashboardSceneControl = true;
    [SerializeField] private string sceneControlUrl = "http://192.168.8.175:3000/api/hxtend/scene-control";
    [SerializeField] private float sceneControlPollInterval = 0.85f;

    private Coroutine sceneControlRoutine;
    private int lastSceneControlSeq;
    private bool streamRequested;
    private bool recordRequested;
    private static HxtendXrealPovStreamController activeSceneControlPoller;

    private void OnEnable()
    {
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
    }

    public void StartStream()
    {
        streamRequested = true;
        LogQuestCompatibility("stream start");
    }

    public void StopStream()
    {
        streamRequested = false;
        LogQuestCompatibility("stream stop");
    }

    public void ToggleStream()
    {
        if (streamRequested)
            StopStream();
        else
            StartStream();
    }

    public void StartRecord()
    {
        recordRequested = true;
        LogQuestCompatibility("record start");
    }

    public void StopRecord()
    {
        recordRequested = false;
        LogQuestCompatibility("record stop");
    }

    public void StopAllCapture()
    {
        StopStream();
        StopRecord();
    }

    private void LogQuestCompatibility(string command)
    {
        if (!keepVoiceCommandCompatibility)
            return;

        Debug.Log("[HxtendQuestProCaptureBridge] Voice/dashboard command received: " + command + ". Quest Pro passthrough does not expose the old POV stream; the app keeps the command route alive without loading the removed provider SDK.");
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
        if (!string.Equals(target, "xreal", System.StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(target, "quest", System.StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(target, "oculus", System.StringComparison.OrdinalIgnoreCase))
        {
            yield break;
        }

        lastSceneControlSeq = seq;
        ApplySceneControlAction(action);
        yield return AckSceneControl(seq);
    }

    private void ApplySceneControlAction(string action)
    {
        switch ((action ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "stream_start":
                StartStream();
                break;
            case "stream_stop":
                StopStream();
                break;
            case "record_start":
                StartRecord();
                break;
            case "record_stop":
                StopRecord();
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

        int startQuote = json.IndexOf('"', colonIndex + 1);
        if (startQuote < 0)
            return string.Empty;

        int endQuote = json.IndexOf('"', startQuote + 1);
        if (endQuote < 0)
            return string.Empty;

        return json.Substring(startQuote + 1, endQuote - startQuote - 1);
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

        int valueStart = colonIndex + 1;
        while (valueStart < json.Length && char.IsWhiteSpace(json[valueStart]))
            valueStart++;

        int valueEnd = valueStart;
        while (valueEnd < json.Length && (char.IsDigit(json[valueEnd]) || json[valueEnd] == '-'))
            valueEnd++;

        if (valueEnd <= valueStart)
            return 0;

        return int.TryParse(json.Substring(valueStart, valueEnd - valueStart), out int value) ? value : 0;
    }
}
