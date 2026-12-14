using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[DefaultExecutionOrder(-45)]
public sealed class HxtendRuntimeCommandDashboardBridge : MonoBehaviour
{
    [SerializeField] private string dashboardBaseUrl = "http://192.168.8.237:3000";
    [SerializeField] private string[] fallbackDashboardBaseUrls = { "http://192.168.8.237:3000" };
    [SerializeField] private float pollIntervalSeconds = 4f;
    [SerializeField] private bool pollInEditor = false;
    [SerializeField] private float moveStep = 0.18f;
    [SerializeField] private float depthStep = 0.32f;
    [SerializeField] private string deviceIdOverride = "";

    private Coroutine pollingRoutine;
    private const int RecentCommandSequenceLimit = 128;
    private readonly HashSet<int> handledCommandSequences = new HashSet<int>();
    private readonly Queue<int> handledCommandSequenceOrder = new Queue<int>();
    private string sceneControlUrl;
    private string[] sceneControlUrls;
    private string runtimeDeviceId;
    private string runtimeSocketId;
    private jc_api monitorApi;
    private HxtendProcessorHandMenu processorMenu;
    private HxtendVoicePromptPlayer voicePrompts;
    private bool loggedMissingMonitorApi;
    private float nextNetworkWarningAt;

    [Serializable]
    private sealed class CommandPayload
    {
        public int inches;
        public int firstMonitor;
        public int secondMonitor;
        public string targetMonitorId;
        public string source;
        public bool forcePose;
        public string deviceId;
        public string deviceName;
        public string text;
        public string language;
    }

    [Serializable]
    private sealed class SceneControlCommand
    {
        public int seq;
        public string action;
        public string target;
        public string deviceId;
        public string deviceName;
        public CommandPayload payload;
        public string profileId;
        public DashboardXrLayout xrLayout;
    }

    [Serializable]
    private sealed class SceneControlResponse
    {
        public bool ok;
        public bool hasCommand;
        public int seq;
        public string action;
        public string target;
        public SceneControlCommand command;
    }

    private void Start()
    {
        if (!pollInEditor && Application.isEditor)
            return;

        monitorApi = GetComponent<jc_api>();
        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);

        runtimeDeviceId = ResolveRuntimeDeviceId();
        runtimeSocketId = ResolveRuntimeSocketId();
        sceneControlUrls = ResolveSceneControlUrls();
        sceneControlUrl = sceneControlUrls.Length > 0 ? sceneControlUrls[0] : "";
        Debug.Log("[HXTEND Runtime] Runtime voice bridge listening at " + string.Join(" | ", sceneControlUrls) +
                  " | monitorApi=" + (monitorApi != null ? "ready" : "not found") +
                  " | deviceId=" + runtimeDeviceId +
                  " | socketId=" + runtimeSocketId);
        pollingRoutine = StartCoroutine(PollSceneControl());
    }

    private void OnDisable()
    {
        if (pollingRoutine != null)
        {
            StopCoroutine(pollingRoutine);
            pollingRoutine = null;
        }
    }

    private string[] ResolveSceneControlUrls()
    {
        List<string> urls = new List<string>();
        AddSceneControlUrl(urls, dashboardBaseUrl);

        // The bridge has its own explicit LAN endpoint. Do not let an old
        // PlayerPrefs value (for example localhost or a previous Wi-Fi IP)
        // silently override the address saved in the runtime scene.
        if (string.IsNullOrWhiteSpace(dashboardBaseUrl) && monitorApi != null)
        {
            string resolvedBaseUrl = monitorApi.ResolveDashboardBaseUrl();
            if (!string.IsNullOrWhiteSpace(resolvedBaseUrl))
                AddSceneControlUrl(urls, resolvedBaseUrl);
        }

        if (fallbackDashboardBaseUrls != null)
        {
            for (int i = 0; i < fallbackDashboardBaseUrls.Length; i++)
                AddSceneControlUrl(urls, fallbackDashboardBaseUrls[i]);
        }

        return urls.ToArray();
    }

    private void AddSceneControlUrl(List<string> urls, string configuredBaseUrl)
    {
        if (urls == null || string.IsNullOrWhiteSpace(configuredBaseUrl))
            return;

        string baseUrl = configuredBaseUrl.Trim().TrimEnd('/');
        string deviceQuery = string.IsNullOrWhiteSpace(runtimeDeviceId)
            ? ""
            : "&deviceId=" + UnityWebRequest.EscapeURL(runtimeDeviceId);
        string socketQuery = string.IsNullOrWhiteSpace(runtimeSocketId)
            ? ""
            : "&socketId=" + UnityWebRequest.EscapeURL(runtimeSocketId);
        string url = baseUrl + "/api/hxtend/scene-control?channel=runtime" + deviceQuery + socketQuery;

        if (!urls.Contains(url))
            urls.Add(url);
    }

    private string ResolveRuntimeDeviceId()
    {
        if (!string.IsNullOrWhiteSpace(deviceIdOverride))
            return deviceIdOverride.Trim();

        // jc_api publishes the logical profile id and its socket alias. The
        // bridge queries both so commands remain targeted with several Beams.
        return HxtendXrealDeviceProfile.ResolveDeviceId(SystemInfo.deviceUniqueIdentifier);
    }

    private string ResolveRuntimeSocketId()
    {
        if (!string.IsNullOrWhiteSpace(deviceIdOverride))
            return HxtendXrealDeviceProfile.ResolveSocketId(deviceIdOverride.Trim());

        return HxtendXrealDeviceProfile.ResolveSocketId(SystemInfo.deviceUniqueIdentifier);
    }

    private IEnumerator PollSceneControl()
    {
        yield return new WaitForSecondsRealtime(0.5f);

        while (isActiveAndEnabled)
        {
            yield return ReadNextCommand();
            // Retain a short compatibility fallback until the updated realtime
            // service confirms this runtime's WebSocket registration.
            float fallbackInterval = monitorApi != null && monitorApi.IsRuntimeSocketRegistered
                ? Mathf.Clamp(pollIntervalSeconds, 3f, 10f)
                : 0.5f;
            yield return new WaitForSecondsRealtime(fallbackInterval);
        }
    }

    private IEnumerator ReadNextCommand()
    {
        if (sceneControlUrls == null || sceneControlUrls.Length == 0)
            yield break;

        for (int i = 0; i < sceneControlUrls.Length; i++)
        {
            yield return ReadNextCommandAtUrl(sceneControlUrls[i]);
            if (commandHandledThisPoll)
                yield break;
        }
    }

    private bool commandHandledThisPoll;

    private IEnumerator ReadNextCommandAtUrl(string endpoint)
    {
        commandHandledThisPoll = false;
        sceneControlUrl = endpoint;

        if (monitorApi == null)
        {
            monitorApi = GetComponent<jc_api>();
            if (monitorApi == null)
                monitorApi = FindObjectOfType<jc_api>(true);
        }

        using (UnityWebRequest request = UnityWebRequest.Get(sceneControlUrl))
        {
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (Time.realtimeSinceStartup >= nextNetworkWarningAt)
                {
                    nextNetworkWarningAt = Time.realtimeSinceStartup + 5f;
                    Debug.LogWarning("[HXTEND Runtime] Scene-control request failed at " + request.url + ": " + request.error);
                }

                yield break;
            }

            if (string.IsNullOrWhiteSpace(request.downloadHandler.text))
                yield break;

            SceneControlResponse response;
            try
            {
                response = JsonUtility.FromJson<SceneControlResponse>(request.downloadHandler.text);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[HXTEND Runtime] Invalid scene-control response: " + error.Message);
                yield break;
            }

            if (response == null || !response.hasCommand)
                yield break;

            SceneControlCommand command = response.command ?? new SceneControlCommand
            {
                seq = response.seq,
                action = response.action,
                target = response.target,
            };

            if (!TryHandleCommand(command))
                yield break;

            yield return AcknowledgeCommand(command.seq);
            commandHandledThisPoll = true;
        }
    }

    public void ReceiveRealtimeCommand(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        SceneControlCommand command;
        try
        {
            command = JsonUtility.FromJson<SceneControlCommand>(json);
        }
        catch (Exception error)
        {
            Debug.LogWarning("[HXTEND Runtime] Invalid realtime scene command: " + error.Message);
            return;
        }

        if (TryHandleCommand(command))
            StartCoroutine(AcknowledgeCommand(command.seq));
    }

    private bool TryHandleCommand(SceneControlCommand command)
    {
        if (command == null || command.seq <= 0 || !IsRuntimeCommand(command))
            return false;

        if (handledCommandSequences.Contains(command.seq))
            return false;

        bool voiceCommand = IsVoiceCommand(command);
        if (monitorApi == null && !voiceCommand)
        {
            if (!loggedMissingMonitorApi)
            {
                Debug.LogWarning("[HXTEND Runtime] A scene command was received, but jc_api is not available yet. Voice commands remain enabled.");
                loggedMissingMonitorApi = true;
            }

            return false;
        }

        handledCommandSequences.Add(command.seq);
        handledCommandSequenceOrder.Enqueue(command.seq);
        while (handledCommandSequenceOrder.Count > RecentCommandSequenceLimit)
            handledCommandSequences.Remove(handledCommandSequenceOrder.Dequeue());

        Debug.Log("[HXTEND Runtime] Realtime command received: #" + command.seq + " " + command.action +
                  (voiceCommand ? " (voice)" : ""));

        try
        {
            ApplyCommand(monitorApi, command);
        }
        catch (Exception error)
        {
            Debug.LogError("[HXTEND Runtime] Dashboard command failed: " + error.Message);
        }

        return true;
    }

    private static bool IsRuntimeCommand(SceneControlCommand command)
    {
        if (command == null || string.IsNullOrWhiteSpace(command.action))
            return false;

        switch (command.action.ToLowerInvariant())
        {
            case "scale_grow":
            case "scale_shrink":
            case "layout_1":
            case "layout_2":
            case "move_left":
            case "move_right":
            case "move_up":
            case "move_down":
            case "move_forward":
            case "move_backward":
            case "dashboard_move_monitor":
            case "dashboard_set_monitor_size":
            case "dashboard_reset_monitor":
            case "dashboard_reset_monitors":
            case "refresh_monitor_layout":
            case "apply_profile_layout":
            case "reset_all":
            case "recenter_objects":
            case "swap_monitors":
            case "show_aitrol":
            case "close_aitrol":
            case "show_control_panel":
            case "hide_control_panel":
            case "stop_follow_me_all_monitors":
            case "speak_patient_answer":
            case "stop_patient_audio":
                return true;
            default:
                return command.action.StartsWith("monitor_", StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool IsVoiceCommand(SceneControlCommand command)
    {
        if (command == null || string.IsNullOrWhiteSpace(command.action))
            return false;

        switch (command.action.ToLowerInvariant())
        {
            case "speak_patient_answer":
            case "stop_patient_audio":
                return true;
            default:
                return false;
        }
    }

    private void ApplyCommand(jc_api monitorApi, SceneControlCommand command)
    {
        string action = command.action.ToLowerInvariant();
        int monitorIndex = ParseMonitorIndex(command.target);

        switch (action)
        {
            case "move_left":
                monitorApi.DashboardMoveMonitor(monitorIndex, -moveStep, 0f, 0f);
                break;
            case "move_right":
                monitorApi.DashboardMoveMonitor(monitorIndex, moveStep, 0f, 0f);
                break;
            case "move_up":
                monitorApi.DashboardMoveMonitor(monitorIndex, 0f, moveStep, 0f);
                break;
            case "move_down":
                monitorApi.DashboardMoveMonitor(monitorIndex, 0f, -moveStep, 0f);
                break;
            case "move_forward":
                monitorApi.DashboardMoveMonitor(monitorIndex, 0f, 0f, -depthStep);
                break;
            case "move_backward":
                monitorApi.DashboardMoveMonitor(monitorIndex, 0f, 0f, depthStep);
                break;
            case "scale_grow":
                monitorApi.DashboardGrowMonitor(monitorIndex);
                break;
            case "scale_shrink":
                monitorApi.DashboardShrinkMonitor(monitorIndex);
                break;
            case "dashboard_set_monitor_size":
                monitorApi.DashboardSetMonitorInches(monitorIndex, command.payload != null ? command.payload.inches : 43);
                break;
            case "dashboard_reset_monitor":
                monitorApi.DashboardResetMonitor(monitorIndex);
                break;
            case "dashboard_reset_monitors":
            case "reset_all":
                monitorApi.ResetRuntimeSceneStartPosition();
                break;
            case "refresh_monitor_layout":
                monitorApi.ForceSyncDashboardMonitorLayout();
                break;
            case "apply_profile_layout":
                if (command.xrLayout != null)
                {
                    string source = command.payload != null && !string.IsNullOrWhiteSpace(command.payload.source)
                        ? command.payload.source
                        : "dashboard_layout";
                    bool forcePose = command.payload == null ||
                        command.payload.forcePose ||
                        string.Equals(source, "dashboard_layout", StringComparison.OrdinalIgnoreCase);
                    monitorApi.ApplyDashboardLiveXrLayout(command.xrLayout, command.profileId, forcePose, source);
                }

                // Drag/control pose patches already contain everything needed
                // for the headset. Avoid a REST layout fetch for each mouse
                // movement; stream/layout changes use refresh_monitor_layout.
                bool poseOnlySource = command.payload != null &&
                    (string.Equals(command.payload.source, "dashboard_map", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(command.payload.source, "dashboard_controls", StringComparison.OrdinalIgnoreCase));
                if (!poseOnlySource)
                    monitorApi.ForceSyncDashboardMonitorLayout();
                break;
            case "recenter_objects":
                monitorApi.RecenterObjectsToCurrentCamera();
                break;
            case "swap_monitors":
                monitorApi.DashboardSwapMonitors(
                    monitorIndex,
                    ParseSecondMonitorIndex(command, monitorIndex));
                break;
            case "layout_1":
                monitorApi.SetLayoutOne();
                break;
            case "layout_2":
                monitorApi.SetLayoutTwo();
                break;
            case "show_aitrol":
                monitorApi.ShowAitrol();
                break;
            case "close_aitrol":
                monitorApi.CloseAitrol();
                break;
            case "show_control_panel":
            case "hide_control_panel":
                if (processorMenu == null)
                    processorMenu = FindObjectOfType<HxtendProcessorHandMenu>(true);

                processorMenu?.SetEyeMaxPanelVisibleFromDashboard(
                    string.Equals(action, "show_control_panel", StringComparison.OrdinalIgnoreCase));
                break;
            case "stop_follow_me_all_monitors":
                monitorApi.StopAllFollowForVoiceCommand();
                break;
            case "speak_patient_answer":
                if (command.payload != null && !string.IsNullOrWhiteSpace(command.payload.text))
                {
                    if (voicePrompts == null)
                        voicePrompts = HxtendVoicePromptPlayer.EnsureInstance();

                    bool started = voicePrompts.SpeakRuntimeText(command.payload.text, command.payload.language);
                    if (!started)
                        Debug.LogError("[HXTEND Runtime] The voice command was received, but the runtime audio engine did not start.");
                }
                break;
            case "stop_patient_audio":
                if (voicePrompts == null)
                    voicePrompts = HxtendVoicePromptPlayer.EnsureInstance();

                voicePrompts.StopRuntimeSpeech();
                break;
            default:
                if (action.StartsWith("monitor_", StringComparison.OrdinalIgnoreCase))
                    monitorApi.DashboardShowMonitor(monitorIndex);
                break;
        }

    }

    private static int ParseMonitorIndex(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return 1;

        int result = 0;
        for (int i = 0; i < target.Length; i++)
        {
            char character = target[i];
            if (character < '0' || character > '9')
                continue;

            result = result * 10 + character - '0';
        }

        return Mathf.Clamp(result <= 0 ? 1 : result, 1, 10);
    }

    private static int ParseSecondMonitorIndex(SceneControlCommand command, int firstMonitorIndex)
    {
        if (command != null && command.payload != null)
        {
            if (command.payload.secondMonitor > 0)
                return Mathf.Clamp(command.payload.secondMonitor, 1, 10);

            if (!string.IsNullOrWhiteSpace(command.payload.targetMonitorId))
                return ParseMonitorIndex(command.payload.targetMonitorId);
        }

        int parsedTarget = ParseMonitorIndex(command != null ? command.target : "");
        if (parsedTarget != firstMonitorIndex)
            return parsedTarget;

        return firstMonitorIndex == 1 ? 2 : 1;
    }

    private IEnumerator AcknowledgeCommand(int sequence)
    {
        string payload = "{\"type\":\"ack\",\"seq\":" + sequence +
                         ",\"deviceId\":\"" + EscapeJson(runtimeDeviceId) +
                         "\",\"socketId\":\"" + EscapeJson(runtimeSocketId) + "\"}";
        using (UnityWebRequest request = new UnityWebRequest(sceneControlUrl, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                Debug.LogWarning("[HXTEND Runtime] Could not acknowledge dashboard command: " + request.error);
        }
    }

    private static string EscapeJson(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
