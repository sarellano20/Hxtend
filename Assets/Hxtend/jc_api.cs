using SocketIOClient;
using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

public class jc_api : MonoBehaviour
{
    private const float RuntimeWebViewWidth = 1.54f;
    private const float RuntimeWebViewHeight = 0.84f;
    private static readonly Vector3 RuntimeWebViewAnchorPosition = new Vector3(0f, 0.405f, -0.205f);

    [Header("Server Settings")]
    [SerializeField] private string socketServerUrl = "http://192.168.60.103:9000";
    [SerializeField] private string mappingsApiUrl = "http://192.168.60.103:8000/mappings";
    [SerializeField] private string xrealStatusApiUrl = "";
    [SerializeField] private string monitorProceduresApiUrl = "";
    [SerializeField] private bool announceXrealOnStartup = true;
    [SerializeField] private float xrealHeartbeatSeconds = 3f;
    [SerializeField] private int realtimeServerPort = 8000;
    [SerializeField] private bool includeLocalhostRealtimeInEditor = true;
    [SerializeField] private string[] additionalRealtimeHosts = { "192.168.8.221" };

    [Header("MRTK3 Monitor Containers")]
    [Tooltip("Monitor 1 / Slate 1 / WebView Container 1")]
    [SerializeField] private GameObject monitorOne;

    [Tooltip("Monitor 2 / Slate 2 / WebView Container 2")]
    [SerializeField] private GameObject monitorTwo;

    [Tooltip("AITROL medical system web panel.")]
    [SerializeField] private GameObject aitrolSystem;

    [Header("MRTK3 Loader")]
    [Tooltip("Puede ser un IndeterminateLoader, ProgressIndicator o cualquier GameObject de carga.")]
    [SerializeField] private GameObject loadingIndicator;
    [SerializeField] private TextMeshProUGUI connectionStatusText;
    [SerializeField] private string waitingForMonitorsMessage = "WAITING CONNECTION\nPlease connect a processor";
    [SerializeField] private string monitorsConnectedMessage = "Monitors connected";
    [SerializeField] private float connectedMessageDuration = 2.25f;
    [SerializeField] private HxtendVoicePromptPlayer voicePrompts;

    [Header("Monitor Layout Slots")]
    [SerializeField] private bool useExplicitMonitorSlots = true;
    [SerializeField] private Transform singleMonitorSlot;
    [SerializeField] private Transform monitorOneDualSlot;
    [SerializeField] private Transform monitorTwoDualSlot;

    [Header("Camera / XR")]
    [Tooltip("Si está vacío, usará Camera.main.")]
    [SerializeField] private Transform xrCamera;

    [Tooltip("Hace que los monitores miren hacia la cámara al aplicar layout.")]
    [SerializeField] private bool faceCameraOnLayoutChange = true;

    [Header("Polling")]
    [SerializeField] private bool autoPolling = true;
    [SerializeField] private float pollingInterval = 2f;
    [SerializeField] private bool syncProcedureNames = true;
    [SerializeField] private float procedurePollingInterval = 0.75f;

    [Header("Animation")]
    [SerializeField] private float moveDuration = 0.35f;
    [SerializeField] private AnimationCurve easeCurve;

    [Header("Layout Guard")]
    [SerializeField] private bool repairLayoutAfterManipulation = true;
    [SerializeField] private float layoutRepairDelay = 0.12f;
    [SerializeField] private float minMonitorCameraSpaceSeparation = 0.54f;
    [SerializeField] private float maxMonitorDepthDelta = 0.34f;
    [SerializeField] private float monitorSnapPadding = 0.08f;
    [SerializeField] private float monitorSnapDepthBlend = 0.035f;

    [Header("Connection State")]
    [SerializeField] private bool useVisibleMonitorFallbackInEditor = false;

    [Header("Debug")]
    [SerializeField] private bool verboseLogs = true;
    [SerializeField] private bool autoActivateExperienceOnStart = false;
    [SerializeField] private float runtimeActivationDelaySeconds = 0.65f;
    [SerializeField] private int runtimeActivationWarmupFrames = 4;

    private SocketIOUnity socket;
    private Coroutine mappingCoroutine;
    private Coroutine procedureCoroutine;
    private Coroutine xrealHeartbeatCoroutine;
    private Coroutine animMonitorOne;
    private Coroutine animMonitorTwo;
    private Coroutine animAitrol;
    private Coroutine hideConnectionStatusRoutine;
    private Coroutine activationRoutine;

    private readonly ConcurrentQueue<Action> mainThreadActions = new ConcurrentQueue<Action>();

    private Vector3 slotOnePosition;
    private Quaternion slotOneRotation;
    private Vector3 slotOneScale;

    private Vector3 slotTwoPosition;
    private Quaternion slotTwoRotation;
    private Vector3 slotTwoScale;

    private bool slotsSaved;
    private bool isCheckingMappings;
    private bool isDestroyed;
    private bool connectProcessorPromptPlayed;
    private bool experienceActive;
    private bool monitorOneClosedByUser;
    private bool monitorTwoClosedByUser;
    private bool aitrolVisibleRequested;
    private bool lastConnectedOne;
    private bool lastConnectedTwo;
    private bool wasWaitingForConnection = true;
    private bool monitorLayoutRepairPending;
    private bool xrealHeartbeatActive;
    private bool waitingOverlayPlacementLocked;
    private bool runtimeLayoutAnchorCaptured;
    private float monitorLayoutRepairAt;
    private float aitrolLastShownAt = -10f;
    private float aitrolVisibilityRepairAt;
    private Vector3 runtimeLayoutAnchorPosition;
    private Vector3 runtimeLayoutAnchorForward = Vector3.forward;
    private Vector3 runtimeLayoutAnchorRight = Vector3.right;
    private MonitorLayout selectedMonitorLayout = MonitorLayout.LayoutOne;
    private string xrealClientId;
    private float xrealConnectedSince;
    private TextMeshProUGUI monitorOneTitleText;
    private TextMeshProUGUI monitorTwoTitleText;
    private string lastMonitorOneProcedure = "";
    private string lastMonitorTwoProcedure = "";
    private HxtendMenuBarController runtimeMenuBar;
    private HxtendVoiceCommandController runtimeVoiceCommands;
    private GameObject runtimeApplicationRoot;
    private GameObject waitingOverlayRoot;
    private Image[] waitingOverlaySegments;
    private RectTransform waitingLoaderOuterArc;
    private RectTransform waitingLoaderInnerArc;
    private Image waitingLoaderCore;
    private Transform runtimeWorldRoot;
    private static Sprite waitingTrackSprite;
    private static Sprite waitingOuterArcSprite;
    private static Sprite waitingInnerArcSprite;
    private static Sprite waitingCoreSprite;

    private LayoutMode currentMode = LayoutMode.Unknown;

    private enum LayoutMode
    {
        Unknown,
        None,
        BothNormal,
        OnlyOneNormal,
        OnlyTwoAsOne
    }

    private enum MonitorLayout
    {
        LayoutOne,
        LayoutTwo
    }

    public bool IsExperienceActive => experienceActive;

    private void Awake()
    {
        faceCameraOnLayoutChange = true;

        if (xrCamera == null && Camera.main != null)
            xrCamera = Camera.main.transform;

        if (voicePrompts == null)
            voicePrompts = HxtendVoicePromptPlayer.EnsureInstance();

        SaveOriginalSlots();
        BindMonitorManipulationEvents();
        SetMonitorVisible(monitorOne, false);
        SetMonitorVisible(monitorTwo, false);
        SetMonitorVisible(aitrolSystem, false);
        SetLoaderVisible(false);
        SetConnectionStatusVisible(false);
    }

    private void Start()
    {
        SetMonitorVisible(monitorOne, false);
        SetMonitorVisible(monitorTwo, false);
        SetMonitorVisible(aitrolSystem, false);
        SetConnectionWaiting(true);

        ConnectSocket();

        if (autoPolling)
            mappingCoroutine = StartCoroutine(AutoCheckDeviceMappings());

        if (syncProcedureNames)
            procedureCoroutine = StartCoroutine(AutoSyncMonitorProcedures());

        if (autoActivateExperienceOnStart)
            SetExperienceActive(true);
    }

    public void SetExperienceActive(bool active)
    {
        if (!active)
        {
            if (activationRoutine != null)
            {
                StopCoroutine(activationRoutine);
                activationRoutine = null;
            }

            experienceActive = false;
            SetMonitorVisible(monitorOne, false);
            SetMonitorVisible(monitorTwo, false);
            SetMonitorVisible(aitrolSystem, false);
            SetLoaderVisible(false);
            SetConnectionStatusVisible(false);
            SetWaitingOverlayVisible(false);
            SetRuntimeApplicationRootVisible(false);
            return;
        }

        experienceActive = true;

        if (Application.isPlaying && runtimeActivationDelaySeconds > 0f)
        {
            if (activationRoutine == null)
                activationRoutine = StartCoroutine(ActivateExperienceWhenStable());
            return;
        }

        ActivateExperienceNow();
    }

    private IEnumerator ActivateExperienceWhenStable()
    {
        SetRuntimeApplicationRootVisible(false);
        SetLoaderVisible(false);
        SetConnectionStatusVisible(false);
        SetWaitingOverlayVisible(false);

        int frames = Mathf.Clamp(runtimeActivationWarmupFrames, 0, 12);
        for (int i = 0; i < frames; i++)
            yield return null;

        if (runtimeActivationDelaySeconds > 0f)
            yield return new WaitForSeconds(runtimeActivationDelaySeconds);

        activationRoutine = null;

        if (!experienceActive)
            yield break;

        ActivateExperienceNow();
    }

    private void ActivateExperienceNow()
    {
        HxtendXrealConnectionReporter.EnsureReporter();
        ResolveRuntimeCamera();
        CaptureRuntimeLayoutAnchor(false);
        EnsureRuntimeMonitorsReady();
        EnsureRuntimeMenuBarReady();
        EnsureRuntimeVoiceCommandsReady();
        EnsureWaitingConnectionOverlay();
        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
        SetConnectionWaiting(!(connectedOne || connectedTwo));
    }

    public string ResolveDashboardBaseUrl()
    {
        string source = !string.IsNullOrWhiteSpace(mappingsApiUrl) ? mappingsApiUrl : xrealStatusApiUrl;

        if (string.IsNullOrWhiteSpace(source))
            return "";

        try
        {
            Uri uri = new Uri(source);
            return $"{uri.Scheme}://{uri.Host}:3000";
        }
        catch
        {
            return "";
        }
    }

    private string ResolveXrealStatusApiUrl(string path)
    {
        List<string> urls = ResolveXrealStatusApiUrls(path);
        return urls.Count > 0 ? urls[0] : "";
    }

    private List<string> ResolveXrealStatusApiUrls(string path)
    {
        List<string> urls = new List<string>();

        if (!string.IsNullOrWhiteSpace(xrealStatusApiUrl))
        {
            string trimmed = xrealStatusApiUrl.TrimEnd('/');
            if (trimmed.EndsWith("/xreal/connect", StringComparison.OrdinalIgnoreCase) ||
                trimmed.EndsWith("/xreal/status-update", StringComparison.OrdinalIgnoreCase))
            {
                int marker = trimmed.IndexOf("/xreal/", StringComparison.OrdinalIgnoreCase);
                if (marker > 0)
                    trimmed = trimmed.Substring(0, marker);
            }

            AddUniqueUrl(urls, trimmed + path);
        }

        AddRealtimeUrlFromSource(urls, mappingsApiUrl, path);
        AddRealtimeUrlFromSource(urls, socketServerUrl, path);
        AddRealtimeUrlsFromHosts(urls, path);

#if UNITY_EDITOR
        if (includeLocalhostRealtimeInEditor)
            AddUniqueUrl(urls, "http://127.0.0.1:" + realtimeServerPort + path);
#endif

        return urls;
    }

    private void AddRealtimeUrlFromSource(List<string> urls, string source, string path)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;

        try
        {
            Uri uri = new Uri(source);
            AddUniqueUrl(urls, uri.Scheme + "://" + uri.Host + ":" + realtimeServerPort + path);
        }
        catch
        {
        }
    }

    private void AddRealtimeUrlsFromHosts(List<string> urls, string path)
    {
        if (additionalRealtimeHosts == null)
            return;

        for (int i = 0; i < additionalRealtimeHosts.Length; i++)
        {
            string host = additionalRealtimeHosts[i];
            if (string.IsNullOrWhiteSpace(host))
                continue;

            host = host.Trim();
            if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Uri uri = new Uri(host);
                    AddUniqueUrl(urls, uri.Scheme + "://" + uri.Host + ":" + realtimeServerPort + path);
                }
                catch
                {
                }
            }
            else
            {
                AddUniqueUrl(urls, "http://" + host + ":" + realtimeServerPort + path);
            }
        }
    }

    private static void AddUniqueUrl(List<string> urls, string url)
    {
        if (urls == null || string.IsNullOrWhiteSpace(url))
            return;

        for (int i = 0; i < urls.Count; i++)
        {
            if (string.Equals(urls[i], url, StringComparison.OrdinalIgnoreCase))
                return;
        }

        urls.Add(url);
    }

    private void StartXrealHeartbeat()
    {
        if (!announceXrealOnStartup || xrealHeartbeatActive)
            return;

        xrealClientId = "unity-xreal-" + SystemInfo.deviceUniqueIdentifier;
        xrealConnectedSince = Time.realtimeSinceStartup;
        xrealHeartbeatActive = true;
        xrealHeartbeatCoroutine = StartCoroutine(XrealHeartbeatLoop());
    }

    public void EnsureXrealPresenceAnnounced()
    {
        StartXrealHeartbeat();
    }

    public void EnsureXrealPresenceAnnounced(MonoBehaviour activeRunner)
    {
        if (!announceXrealOnStartup || xrealHeartbeatActive)
            return;

        if (activeRunner == null || gameObject.activeInHierarchy)
        {
            StartXrealHeartbeat();
            return;
        }

        xrealClientId = "unity-xreal-" + SystemInfo.deviceUniqueIdentifier;
        xrealConnectedSince = Time.realtimeSinceStartup;
        xrealHeartbeatActive = true;
        activeRunner.StartCoroutine(XrealHeartbeatLoop());
    }

    private IEnumerator XrealHeartbeatLoop()
    {
        yield return SendXrealStatus("/xreal/connect");

        while (!isDestroyed)
        {
            yield return new WaitForSeconds(Mathf.Max(1f, xrealHeartbeatSeconds));
            yield return SendXrealStatus("/xreal/status-update");
        }
    }

    private IEnumerator SendXrealStatus(string path)
    {
        List<string> urls = ResolveXrealStatusApiUrls(path);
        if (urls.Count == 0)
            yield break;

        string deviceName = string.IsNullOrWhiteSpace(SystemInfo.deviceName) ? "HXTEND XREAL Ultra 2" : SystemInfo.deviceName;
        int connectedSeconds = Mathf.Max(0, Mathf.RoundToInt(Time.realtimeSinceStartup - xrealConnectedSince));
        string json = "{\"socketId\":\"" + EscapeJson(xrealClientId) + "\",\"deviceName\":\"" + EscapeJson(deviceName) + "\",\"connectedSeconds\":" + connectedSeconds + ",\"battery\":0}";

        for (int i = 0; i < urls.Count; i++)
        {
            using (UnityWebRequest request = new UnityWebRequest(urls[i], "POST"))
            {
                byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 2;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                    Log("XREAL heartbeat sent to " + urls[i]);
                else
                    LogWarning("XREAL heartbeat failed at " + urls[i] + ": " + request.error);
            }
        }
    }

    private static string EscapeJson(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    public void CloseMonitor(GameObject monitor)
    {
        if (monitor == null)
            return;

        if (monitor == monitorOne)
            monitorOneClosedByUser = true;
        else if (monitor == monitorTwo)
            monitorTwoClosedByUser = true;

        SetMonitorVisible(monitor, false);
    }

    public void RefreshMonitorLayout()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        SaveOriginalSlots();

        if (isActiveAndEnabled)
            StartCoroutine(CheckDeviceMappings());
    }

    public void SetLayoutOne()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        selectedMonitorLayout = MonitorLayout.LayoutOne;
        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        if (!experienceActive)
        {
            ApplyVisibilityForMode(currentMode);
            return;
        }

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

    public void SetLayoutTwo()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        selectedMonitorLayout = MonitorLayout.LayoutTwo;
        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        if (!experienceActive)
        {
            ApplyVisibilityForMode(currentMode);
            return;
        }

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

    public void ShowAitrol()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        if (!experienceActive)
        {
            aitrolVisibleRequested = false;
            ApplyVisibilityForMode(currentMode);
            return;
        }

        EnsureAitrolSystem();
        aitrolVisibleRequested = true;
        aitrolLastShownAt = Time.unscaledTime;
        SetMonitorVisible(aitrolSystem, true);
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

    public void CloseAitrol()
    {
        aitrolVisibleRequested = false;
        StopAnim(ref animAitrol);
        SetMonitorVisible(aitrolSystem, false);

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        if (!experienceActive)
        {
            ApplyVisibilityForMode(currentMode);
            return;
        }

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

    public void ToggleAitrol()
    {
        if (aitrolVisibleRequested && aitrolSystem != null && aitrolSystem.activeSelf && Time.unscaledTime - aitrolLastShownAt > 0.75f)
            CloseAitrol();
        else
            ShowAitrol();
    }

    public void ResetRuntimeSceneStartPosition()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        StopAnim(ref animMonitorOne);
        StopAnim(ref animMonitorTwo);
        StopAnim(ref animAitrol);

        selectedMonitorLayout = MonitorLayout.LayoutOne;
        aitrolVisibleRequested = false;
        monitorOneClosedByUser = false;
        monitorTwoClosedByUser = false;

        ResetRuntimeMonitorController(monitorOne);
        ResetRuntimeMonitorController(monitorTwo);
        ResetRuntimeMonitorController(aitrolSystem);
        SetMonitorVisible(aitrolSystem, false);

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
        ResetMenuBarToStartupFov();
    }

    public void RefreshMonitorLayoutSlots()
    {
        slotsSaved = false;
        SaveOriginalSlots();

        if (!experienceActive)
            return;

        ApplyVisibilityForMode(currentMode);

        if (isActiveAndEnabled)
            StartCoroutine(CheckDeviceMappings());
    }

    private void Update()
    {
        while (mainThreadActions.TryDequeue(out Action action))
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError("[MRTK3MonitorMappingController] Main thread action error: " + ex.Message);
            }
        }

        UpdateMonitorLayoutGuard();
        RepairAitrolVisibilityIfNeeded();
        UpdateWaitingOverlayVisuals();
    }

    private void ConnectSocket()
    {
        try
        {
            socket = new SocketIOUnity(socketServerUrl, new SocketIOOptions
            {
                Reconnection = true,
                ReconnectionAttempts = int.MaxValue,
                ReconnectionDelay = 1000,
                ReconnectionDelayMax = 5000
            });

            socket.OnConnected += (sender, e) =>
            {
                EnqueueMainThread(() =>
                {
                    Log("Socket conectado al servidor.");
                    StartCoroutine(CheckDeviceMappings());
                });
            };

            socket.OnDisconnected += (sender, reason) =>
            {
                EnqueueMainThread(() =>
                {
                    LogWarning("Socket desconectado: " + reason);
                });
            };

            socket.On("device-assigned", response =>
            {
                EnqueueMainThread(() =>
                {
                    Log("Evento recibido: device-assigned");
                    StartCoroutine(CheckDeviceMappings());
                });
            });

            socket.On("device-disconnected", response =>
            {
                EnqueueMainThread(() =>
                {
                    Log("Evento recibido: device-disconnected");
                    StartCoroutine(CheckDeviceMappings());
                });
            });

            socket.Connect();
        }
        catch (Exception ex)
        {
            Debug.LogError("[MRTK3MonitorMappingController] Error conectando Socket.IO: " + ex.Message);
        }
    }

    private IEnumerator AutoCheckDeviceMappings()
    {
        while (!isDestroyed)
        {
            yield return CheckDeviceMappings();
            yield return new WaitForSeconds(Mathf.Max(0.5f, pollingInterval));
        }
    }

    private IEnumerator AutoSyncMonitorProcedures()
    {
        yield return new WaitForSeconds(0.4f);

        while (!isDestroyed)
        {
            yield return SyncMonitorProcedures();
            yield return new WaitForSeconds(Mathf.Max(0.5f, procedurePollingInterval));
        }
    }

    private IEnumerator SyncMonitorProcedures()
    {
        string url = ResolveMonitorProceduresApiUrl();
        if (string.IsNullOrWhiteSpace(url))
            yield break;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 3;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                LogWarning("Monitor procedure sync failed: " + request.error);
                yield break;
            }

            ApplyMonitorProcedures(request.downloadHandler.text);
        }
    }

    private string ResolveMonitorProceduresApiUrl()
    {
        if (!string.IsNullOrWhiteSpace(monitorProceduresApiUrl))
            return monitorProceduresApiUrl;

        string baseUrl = ResolveDashboardBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        return baseUrl.TrimEnd('/') + "/api/hxtend/monitor-procedures";
    }

    private void ApplyMonitorProcedures(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            MonitorProceduresResponse response = JsonUtility.FromJson<MonitorProceduresResponse>(json);
            if (response == null || response.procedures == null)
                return;

            string monitorOneName = string.IsNullOrWhiteSpace(response.procedures.monitor_1)
                ? "Monitor 1"
                : response.procedures.monitor_1.Trim();
            string monitorTwoName = string.IsNullOrWhiteSpace(response.procedures.monitor_2)
                ? "Monitor 2"
                : response.procedures.monitor_2.Trim();

            if (monitorOneName != lastMonitorOneProcedure)
            {
                lastMonitorOneProcedure = monitorOneName;
                SetMonitorTitle(monitorOne, ref monitorOneTitleText, monitorOneName);
            }

            if (monitorTwoName != lastMonitorTwoProcedure)
            {
                lastMonitorTwoProcedure = monitorTwoName;
                SetMonitorTitle(monitorTwo, ref monitorTwoTitleText, monitorTwoName);
            }
        }
        catch (Exception ex)
        {
            LogWarning("Could not parse monitor procedures: " + ex.Message);
        }
    }

    private void SetMonitorTitle(GameObject monitor, ref TextMeshProUGUI cachedText, string title)
    {
        if (monitor == null || string.IsNullOrWhiteSpace(title))
            return;

        if (cachedText == null)
            cachedText = FindMonitorTitleText(monitor);

        if (cachedText != null)
            cachedText.text = title;
    }

    private static TextMeshProUGUI FindMonitorTitleText(GameObject monitor)
    {
        if (monitor == null)
            return null;

        TextMeshProUGUI[] texts = monitor.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].gameObject.name == "MonitorTitle")
                return texts[i];
        }

        return null;
    }

    private IEnumerator CheckDeviceMappings()
    {
        if (isCheckingMappings)
            yield break;

        isCheckingMappings = true;

        using (UnityWebRequest request = UnityWebRequest.Get(mappingsApiUrl))
        {
            request.timeout = 5;

            Log("Obteniendo mappings...");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[MRTK3MonitorMappingController] Error al obtener mappings: " + request.error);

                ApplyMonitorLayoutAnimated(false, false);
                SetConnectionWaiting(true);
            }
            else
            {
                string jsonResponse = request.downloadHandler.text;

                Log("Respuesta API: " + jsonResponse);

                ProcessMappings(jsonResponse);
            }
        }

        isCheckingMappings = false;
    }

    private void ProcessMappings(string jsonResponse)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(jsonResponse))
            {
                ApplyMonitorLayoutAnimated(false, false);
                SetConnectionWaiting(true);
                return;
            }

            MappingArray wrapper = JsonUtility.FromJson<MappingArray>("{\"items\":" + jsonResponse + "}");

            bool connectedOne = false;
            bool connectedTwo = false;

            if (wrapper != null && wrapper.items != null)
            {
                if (wrapper.items.Length > 0)
                    connectedOne = IsMappingConnected(wrapper.items[0]);

                if (wrapper.items.Length > 1)
                    connectedTwo = IsMappingConnected(wrapper.items[1]);
            }

            ApplyMonitorLayoutAnimated(connectedOne, connectedTwo);
            SetConnectionWaiting(!(connectedOne || connectedTwo));
        }
        catch (Exception ex)
        {
            Debug.LogError("[MRTK3MonitorMappingController] Error procesando JSON: " + ex.Message);

            ApplyMonitorLayoutAnimated(false, false);
            SetConnectionWaiting(true);
        }
    }

    private bool IsMappingConnected(Mapping mapping)
    {
        if (mapping == null)
            return false;

        return mapping.device != -1 && mapping.waiting_reconnection == 0;
    }

    private void ApplyMonitorLayoutAnimated(bool connectedOne, bool connectedTwo)
    {
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, false);
    }

    private void ApplyMonitorLayoutAnimated(bool connectedOne, bool connectedTwo, bool forceLayout)
    {
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        lastConnectedOne = connectedOne;
        lastConnectedTwo = connectedTwo;

        int count = 0;

        if (connectedOne) count++;
        if (connectedTwo) count++;

        LayoutMode newMode;

        if (count == 0)
            newMode = LayoutMode.None;
        else if (connectedOne && connectedTwo)
            newMode = LayoutMode.BothNormal;
        else if (connectedOne)
            newMode = LayoutMode.OnlyOneNormal;
        else
            newMode = LayoutMode.OnlyTwoAsOne;

        if (!connectedOne)
            monitorOneClosedByUser = false;

        if (!connectedTwo)
            monitorTwoClosedByUser = false;

        if (newMode == currentMode && !forceLayout)
        {
            ApplyVisibilityForMode(newMode);
            return;
        }

        currentMode = newMode;

        SaveOriginalSlots();
        ApplyVisibilityForMode(newMode);

        if (!experienceActive)
        {
            SetLoaderVisible(false);
            SetConnectionStatusVisible(false);
            return;
        }

        ApplyLayoutPositions(newMode);
    }

    private void ResolveEffectiveConnections(ref bool connectedOne, ref bool connectedTwo)
    {
        if (connectedOne || connectedTwo)
            return;

        if (!ShouldUseVisibleMonitorConnectionFallback())
            return;

        bool visibleOne = IsMonitorVisibleInScene(monitorOne);
        bool visibleTwo = IsMonitorVisibleInScene(monitorTwo);

        if (visibleOne || visibleTwo)
        {
            connectedOne = visibleOne;
            connectedTwo = visibleTwo;
            return;
        }

        if (!experienceActive)
            return;

        if (currentMode == LayoutMode.BothNormal)
        {
            connectedOne = true;
            connectedTwo = true;
        }
        else if (currentMode == LayoutMode.OnlyOneNormal)
        {
            connectedOne = true;
        }
        else if (currentMode == LayoutMode.OnlyTwoAsOne)
        {
            connectedTwo = true;
        }
    }

    private bool ShouldUseVisibleMonitorConnectionFallback()
    {
#if UNITY_EDITOR
        return useVisibleMonitorFallbackInEditor;
#else
        return false;
#endif
    }

    private static bool IsMonitorVisibleInScene(GameObject monitor)
    {
        return monitor != null && monitor.activeInHierarchy;
    }

    private void ReactivateExperienceIfVisible(bool connectedOne, bool connectedTwo)
    {
        SetLoaderVisible(false);
        SetConnectionStatusVisible(false);
    }

    private void ApplyLayoutPositions(LayoutMode newMode)
    {
        ParentRuntimeObjectToWorldRoot(monitorOne);
        ParentRuntimeObjectToWorldRoot(monitorTwo);
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        NormalizeRuntimeRootScales(newMode);

        if (aitrolVisibleRequested)
            EnsureAitrolSystem();

        switch (newMode)
        {
            case LayoutMode.None:
                StopAnim(ref animMonitorOne);
                StopAnim(ref animMonitorTwo);
                if (aitrolVisibleRequested)
                    AnimateAitrolIfRequested(CameraRelativePosition(0f, -0.05f, 2.18f));
                else
                    StopAnim(ref animAitrol);
                break;

            case LayoutMode.BothNormal:
                ApplyTwoMonitorLayout();
                break;

            case LayoutMode.OnlyOneNormal:
                ApplySingleMonitorLayout(monitorOne, ref animMonitorOne);
                AnimateToSlot(monitorTwo, slotTwoPosition, GetFinalRotation(slotTwoPosition, slotTwoRotation), ref animMonitorTwo);
                break;

            case LayoutMode.OnlyTwoAsOne:
                ApplySingleMonitorLayout(monitorTwo, ref animMonitorTwo);
                AnimateToSlot(monitorOne, slotOnePosition, GetFinalRotation(slotOnePosition, slotOneRotation), ref animMonitorOne);
                break;
        }
    }

    private void ApplyTwoMonitorLayout()
    {
        bool includeAitrol = aitrolVisibleRequested;
        float scaleExpansion = CurrentLayoutScaleExpansion();

        if (selectedMonitorLayout == MonitorLayout.LayoutTwo)
        {
            float monitorX = includeAitrol ? -0.36f : 0f;
            float depth = (includeAitrol ? 2.68f : 2.60f) + scaleExpansion * 0.35f;
            Vector3 monitorOnePosition = CameraRelativePosition(monitorX, 0.36f + scaleExpansion * 0.10f, depth);
            Vector3 monitorTwoPosition = CameraRelativePosition(monitorX, -0.27f - scaleExpansion * 0.10f, depth + 0.01f);
            Vector3 aitrolPosition = CameraRelativePosition(0.56f + scaleExpansion * 0.18f, -0.27f - scaleExpansion * 0.10f, depth + 0.01f);

            AnimateToSlot(monitorOne, monitorOnePosition, GetFinalRotation(monitorOnePosition, Quaternion.identity), ref animMonitorOne);
            AnimateToSlot(monitorTwo, monitorTwoPosition, GetFinalRotation(monitorTwoPosition, Quaternion.identity), ref animMonitorTwo);
            AnimateAitrolIfRequested(aitrolPosition);
            return;
        }

        float layoutOneDepth = (includeAitrol ? 2.66f : 2.58f) + scaleExpansion * (includeAitrol ? 0.44f : 0.36f);
        float sideOffset = (includeAitrol ? 0.62f : 0.46f) + scaleExpansion * (includeAitrol ? 0.22f : 0.26f);
        Vector3 monitorOneLayoutOne = CameraRelativePosition(-sideOffset, 0.03f, layoutOneDepth);
        Vector3 monitorTwoLayoutOne = CameraRelativePosition(includeAitrol ? 0f : sideOffset, 0.03f, layoutOneDepth);
        Vector3 aitrolLayoutOne = CameraRelativePosition(sideOffset, 0.03f, layoutOneDepth);

        AnimateToSlot(monitorOne, monitorOneLayoutOne, GetFinalRotation(monitorOneLayoutOne, Quaternion.identity), ref animMonitorOne);
        AnimateToSlot(monitorTwo, monitorTwoLayoutOne, GetFinalRotation(monitorTwoLayoutOne, Quaternion.identity), ref animMonitorTwo);
        AnimateAitrolIfRequested(aitrolLayoutOne);
    }

    private void ApplySingleMonitorLayout(GameObject visibleMonitor, ref Coroutine monitorRoutine)
    {
        bool includeAitrol = aitrolVisibleRequested;
        float scaleExpansion = CurrentLayoutScaleExpansion();
        Vector3 monitorPosition = CameraRelativePosition(includeAitrol ? -0.50f - scaleExpansion * 0.12f : 0f, 0.02f, (includeAitrol ? 2.58f : 2.46f) + scaleExpansion * 0.30f);
        Vector3 aitrolPosition = CameraRelativePosition(0.50f + scaleExpansion * 0.12f, 0.02f, 2.58f + scaleExpansion * 0.30f);

        if (visibleMonitor == null)
        {
            AnimateAitrolIfRequested(CameraRelativePosition(0f, -0.08f, 2.34f));
            return;
        }

        AnimateToSlot(visibleMonitor, monitorPosition, GetFinalRotation(monitorPosition, Quaternion.identity), ref monitorRoutine);
        AnimateAitrolIfRequested(aitrolPosition);
    }

    private float CurrentLayoutScaleExpansion()
    {
        float maxMultiplier = 1f;
        maxMultiplier = Mathf.Max(maxMultiplier, GetMonitorScaleMultiplier(monitorOne));
        maxMultiplier = Mathf.Max(maxMultiplier, GetMonitorScaleMultiplier(monitorTwo));
        return Mathf.Clamp01(maxMultiplier - 1f);
    }

    private static float GetMonitorScaleMultiplier(GameObject monitor)
    {
        if (monitor == null)
            return 1f;

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        return scale != null ? Mathf.Clamp(scale.CurrentInchesScaleMultiplier, 1f, 1.72f) : 1f;
    }

    private void ApplyPreviewLayoutFromVisibleMonitors()
    {
        ParentRuntimeObjectToWorldRoot(monitorOne);
        ParentRuntimeObjectToWorldRoot(monitorTwo);
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        NormalizeRuntimeRootScales(currentMode);

        bool oneVisible = monitorOne != null && monitorOne.activeInHierarchy;
        bool twoVisible = monitorTwo != null && monitorTwo.activeInHierarchy;
        bool includeAitrol = aitrolVisibleRequested;
        float scaleExpansion = CurrentLayoutScaleExpansion();
        if (includeAitrol)
            EnsureAitrolSystem();

        if (selectedMonitorLayout == MonitorLayout.LayoutTwo && oneVisible && twoVisible)
        {
            float monitorX = includeAitrol ? -0.36f : 0f;
            float depth = (includeAitrol ? 2.68f : 2.60f) + scaleExpansion * 0.35f;
            ApplyPreviewTransform(monitorOne, CameraRelativePosition(monitorX, 0.36f + scaleExpansion * 0.10f, depth));
            ApplyPreviewTransform(monitorTwo, CameraRelativePosition(monitorX, -0.27f - scaleExpansion * 0.10f, depth + 0.01f));
            if (includeAitrol)
                ApplyPreviewTransform(aitrolSystem, CameraRelativePosition(0.56f + scaleExpansion * 0.18f, -0.27f - scaleExpansion * 0.10f, depth + 0.01f));
        }
        else if (oneVisible && twoVisible)
        {
            float depth = (includeAitrol ? 2.66f : 2.58f) + scaleExpansion * (includeAitrol ? 0.44f : 0.36f);
            float sideOffset = (includeAitrol ? 0.62f : 0.46f) + scaleExpansion * (includeAitrol ? 0.22f : 0.26f);
            ApplyPreviewTransform(monitorOne, CameraRelativePosition(-sideOffset, 0.03f, depth));
            ApplyPreviewTransform(monitorTwo, CameraRelativePosition(includeAitrol ? 0f : sideOffset, 0.03f, depth));
            if (includeAitrol)
                ApplyPreviewTransform(aitrolSystem, CameraRelativePosition(sideOffset, 0.03f, depth));
        }
        else
        {
            GameObject visibleMonitor = oneVisible ? monitorOne : twoVisible ? monitorTwo : null;

            if (visibleMonitor != null)
                ApplyPreviewTransform(visibleMonitor, CameraRelativePosition(includeAitrol ? -0.50f - scaleExpansion * 0.12f : 0f, 0.02f, (includeAitrol ? 2.58f : 2.46f) + scaleExpansion * 0.30f));

            if (includeAitrol)
                ApplyPreviewTransform(aitrolSystem, CameraRelativePosition(0.50f + scaleExpansion * 0.12f, 0.02f, 2.58f + scaleExpansion * 0.30f));
        }

        SetMonitorVisible(aitrolSystem, includeAitrol);
    }

    private void ApplyPreviewTransform(GameObject targetObject, Vector3 position)
    {
        if (targetObject == null)
            return;

        targetObject.transform.position = position;
        targetObject.transform.rotation = GetFinalRotation(position, Quaternion.identity);
    }

    private void AnimateAitrolIfRequested(Vector3 position)
    {
        if (!experienceActive || !aitrolVisibleRequested || aitrolSystem == null)
        {
            SetMonitorVisible(aitrolSystem, false);
            return;
        }

        SetMonitorVisible(aitrolSystem, true);
        AnimateToSlot(aitrolSystem, position, GetFinalRotation(position, Quaternion.identity), ref animAitrol);
    }

    private void ApplyVisibilityForMode(LayoutMode mode)
    {
        if (!experienceActive)
        {
            SetMonitorVisible(monitorOne, false);
            SetMonitorVisible(monitorTwo, false);
            SetMonitorVisible(aitrolSystem, false);
            return;
        }

        switch (mode)
        {
            case LayoutMode.None:
                SetMonitorVisible(monitorOne, false);
                SetMonitorVisible(monitorTwo, false);
                SetMonitorVisible(aitrolSystem, false);
                break;

            case LayoutMode.BothNormal:
                SetMonitorVisible(monitorOne, !monitorOneClosedByUser);
                SetMonitorVisible(monitorTwo, !monitorTwoClosedByUser);
                SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
                break;

            case LayoutMode.OnlyOneNormal:
                SetMonitorVisible(monitorOne, !monitorOneClosedByUser);
                SetMonitorVisible(monitorTwo, false);
                SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
                break;

            case LayoutMode.OnlyTwoAsOne:
                SetMonitorVisible(monitorOne, false);
                SetMonitorVisible(monitorTwo, !monitorTwoClosedByUser);
                SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
                break;
        }
    }

    private Quaternion GetFinalRotation(Vector3 targetPosition, Quaternion originalRotation)
    {
        ResolveRuntimeCamera();
        Vector3 origin = runtimeLayoutAnchorCaptured ? runtimeLayoutAnchorPosition : xrCamera != null ? xrCamera.position : Vector3.zero;
        if (!runtimeLayoutAnchorCaptured && xrCamera == null)
            return originalRotation;

        Vector3 direction = targetPosition - origin;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            return originalRotation;

        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private Vector3 CameraRelativePosition(float x, float y, float z)
    {
        ResolveRuntimeCamera();
        if (runtimeLayoutAnchorCaptured)
            return runtimeLayoutAnchorPosition + runtimeLayoutAnchorRight * x + Vector3.up * y + runtimeLayoutAnchorForward * z;

        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
            return new Vector3(x, y, z);

        Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(anchor.rotation * Vector3.forward, Vector3.up);

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        return anchor.position + right * x + Vector3.up * y + forward * z;
    }

    private void CaptureRuntimeLayoutAnchor(bool force)
    {
        if (runtimeLayoutAnchorCaptured && !force)
            return;

        ResolveRuntimeCamera();
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(anchor.rotation * Vector3.forward, Vector3.up);

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        runtimeLayoutAnchorForward = forward.normalized;
        runtimeLayoutAnchorRight = Vector3.Cross(Vector3.up, runtimeLayoutAnchorForward).normalized;
        runtimeLayoutAnchorPosition = anchor.position;
        runtimeLayoutAnchorCaptured = true;
    }

    private void ResolveRuntimeCamera()
    {
        if (xrCamera != null && xrCamera.gameObject.activeInHierarchy)
            return;

        Camera main = Camera.main;
        if (main != null)
            xrCamera = main.transform;
    }

    private void ConfigureRuntimeScaleControllers()
    {
        ConfigureRuntimeScaleController(monitorOne);
        ConfigureRuntimeScaleController(monitorTwo);
        ConfigureRuntimeScaleController(aitrolSystem);
    }

    private void ConfigureRuntimeScaleController(GameObject targetObject)
    {
        ScaleXR scaleController = targetObject != null ? targetObject.GetComponent<ScaleXR>() : null;
        if (scaleController == null)
            return;

        SetPrivate(scaleController, "targetCamera", xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main);
        SetPrivate(scaleController, "fitToFovAfterScale", false);
        SetPrivate(scaleController, "fitToFovAfterMove", false);
        SetPrivate(scaleController, "separateOnCollision", false);
        SetPrivate(scaleController, "maxDistance", 4.60f);
        SetPrivate(scaleController, "distanceMultiplier", 1.0f);
        scaleController.SetRootScaleLocked(true);
        scaleController.ClearPendingFit();
    }

    private void NormalizeRuntimeWebViews()
    {
        HxtendStreamSurfaceUtility.ReplaceLegacyMonitorFeed(monitorOne, RuntimeWebViewWidth, RuntimeWebViewHeight);
        HxtendStreamSurfaceUtility.ReplaceLegacyMonitorFeed(monitorTwo, RuntimeWebViewWidth, RuntimeWebViewHeight);
        NormalizeMonitorStreamAnchors(monitorOne);
        NormalizeMonitorStreamAnchors(monitorTwo);
        NormalizeMonitorStreamAnchors(aitrolSystem);
    }

    private static void NormalizeMonitorStreamAnchors(GameObject monitorRoot)
    {
        if (monitorRoot == null)
            return;

        HxtendDeferredWebViewLoader[] loaders = monitorRoot.GetComponentsInChildren<HxtendDeferredWebViewLoader>(true);
        for (int i = 0; i < loaders.Length; i++)
        {
            if (loaders[i] != null)
            {
                NormalizeWebContentAnchor(loaders[i].transform);
                if (loaders[i].StretchFeedToViewport)
                    HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(loaders[i].transform, monitorRoot.name, loaders[i].InitialUrl, RuntimeWebViewWidth, RuntimeWebViewHeight);
            }
        }
    }

    private static void NormalizeWebContentAnchor(Transform anchor)
    {
        if (anchor == null)
            return;

        anchor.localPosition = RuntimeWebViewAnchorPosition;
        anchor.localRotation = Quaternion.Euler(0f, 180f, 0f);
        anchor.localScale = Vector3.one;
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        if (target == null)
            return;

        System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        if (field != null)
            field.SetValue(target, value);
    }

    private void AnimateToSlot(GameObject targetObject, Vector3 position, Quaternion rotation, ref Coroutine routine)
    {
        if (targetObject == null)
            return;

        ScaleXR scaleController = targetObject.GetComponent<ScaleXR>();
        if (scaleController != null)
            scaleController.ClearPendingFit();

        StopAnim(ref routine);
        routine = StartCoroutine(AnimateTransform(targetObject.transform, position, rotation, moveDuration));
    }

    private IEnumerator AnimateTransform(Transform target, Vector3 targetPosition, Quaternion targetRotation, float duration)
    {
        if (target == null)
            yield break;

        if (duration <= 0.001f)
        {
            target.position = targetPosition;
            target.rotation = targetRotation;
            yield break;
        }

        Vector3 startPosition = target.position;
        Quaternion startRotation = target.rotation;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float rawT = Mathf.Clamp01(elapsed / duration);
            float t = GetEase(rawT);

            target.position = Vector3.Lerp(startPosition, targetPosition, t);
            target.rotation = Quaternion.Slerp(startRotation, targetRotation, t);

            yield return null;
        }

        target.position = targetPosition;
        target.rotation = targetRotation;
    }

    private float GetEase(float t)
    {
        if (easeCurve != null && easeCurve.length > 0)
            return easeCurve.Evaluate(t);

        return Mathf.SmoothStep(0f, 1f, t);
    }

    private void SaveOriginalSlots()
    {
        if (slotsSaved)
            return;

        if (useExplicitMonitorSlots)
        {
            if (monitorOneDualSlot != null)
            {
                slotOnePosition = monitorOneDualSlot.position;
                slotOneRotation = monitorOneDualSlot.rotation;
                slotOneScale = monitorOneDualSlot.localScale;
            }
            else if (singleMonitorSlot != null)
            {
                slotOnePosition = singleMonitorSlot.position;
                slotOneRotation = singleMonitorSlot.rotation;
                slotOneScale = singleMonitorSlot.localScale;
            }

            if (monitorTwoDualSlot != null)
            {
                slotTwoPosition = monitorTwoDualSlot.position;
                slotTwoRotation = monitorTwoDualSlot.rotation;
                slotTwoScale = monitorTwoDualSlot.localScale;
            }
        }

        if (monitorOne != null)
        {
            if (!useExplicitMonitorSlots || (monitorOneDualSlot == null && singleMonitorSlot == null))
            {
                slotOnePosition = monitorOne.transform.position;
                slotOneRotation = monitorOne.transform.rotation;
                slotOneScale = monitorOne.transform.localScale;
            }
        }

        if (monitorTwo != null)
        {
            if (!useExplicitMonitorSlots || monitorTwoDualSlot == null)
            {
                slotTwoPosition = monitorTwo.transform.position;
                slotTwoRotation = monitorTwo.transform.rotation;
                slotTwoScale = monitorTwo.transform.localScale;
            }
        }

        slotsSaved = true;
    }

    private void EnsureAitrolSystem()
    {
        if (aitrolSystem != null)
        {
            ParentRuntimeObjectToWorldRoot(aitrolSystem);
            ConfigureRuntimeScaleController(aitrolSystem);
            NormalizeMonitorStreamAnchors(aitrolSystem);
            return;
        }

        HxtendAitrolSystemPanel existingPanel = FindObjectOfType<HxtendAitrolSystemPanel>(true);
        if (existingPanel != null)
        {
            existingPanel.SetOwner(this);
            aitrolSystem = existingPanel.Root;
            ParentRuntimeObjectToWorldRoot(aitrolSystem);
            ConfigureRuntimeScaleController(aitrolSystem);
            NormalizeMonitorStreamAnchors(aitrolSystem);
            return;
        }

        Camera camera = xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main;
        HxtendAitrolSystemPanel panel = HxtendAitrolSystemPanel.Create(camera);
        panel.SetOwner(this);
        aitrolSystem = panel.Root;
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        aitrolSystem.transform.position = CameraRelativePosition(0.72f, -0.04f, 2.68f);
        aitrolSystem.transform.rotation = GetFinalRotation(aitrolSystem.transform.position, Quaternion.identity);
        aitrolSystem.transform.localScale = Vector3.one * 0.40f;
        ConfigureRuntimeScaleController(aitrolSystem);
        NormalizeMonitorStreamAnchors(aitrolSystem);
    }

    private Vector3 GetSlotPosition(Transform slot, Vector3 fallback)
    {
        return slot != null ? slot.position : fallback;
    }

    private Quaternion GetSlotRotation(Transform slot, Quaternion fallback)
    {
        return slot != null ? slot.rotation : fallback;
    }

    private Vector3 GetSlotScale(Transform slot, Vector3 fallback)
    {
        return slot != null ? slot.localScale : fallback;
    }

    private void SetMonitorVisible(GameObject targetObject, bool visible)
    {
        if (targetObject == null)
            return;

        if (targetObject.activeSelf == visible)
            return;

        if (!visible)
            ClearMonitorStreams(targetObject);

        targetObject.SetActive(visible);

        Log(targetObject.name + " ahora está " + (visible ? "VISIBLE" : "OCULTO"));
    }

    private static void ClearMonitorStreams(GameObject targetObject)
    {
        // Native stream components stop themselves during GameObject deactivation.
    }

    private void SetLoaderVisible(bool visible)
    {
        EnsureRuntimeApplicationRoot();
        if (loadingIndicator == null)
            return;

        if (loadingIndicator.activeSelf != visible)
            loadingIndicator.SetActive(visible);
    }

    private void SetConnectionWaiting(bool waiting)
    {
        if (!experienceActive)
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);

            if (connectionStatusText != null)
                connectionStatusText.gameObject.SetActive(false);

            if (waitingOverlayRoot != null)
                waitingOverlayRoot.SetActive(false);

            if (runtimeApplicationRoot != null && runtimeApplicationRoot != gameObject && !transform.IsChildOf(runtimeApplicationRoot.transform))
                runtimeApplicationRoot.SetActive(false);

            return;
        }

        EnsureWaitingConnectionOverlay();
        UpdateWaitingOverlayPlacement();
        SetRuntimeApplicationRootVisible(false);
        SetLoaderVisible(waiting);

        if (waiting && !connectProcessorPromptPlayed)
        {
            StopConnectionStatusHide();
            voicePrompts?.PlayConnectProcessorPrompt();
            connectProcessorPromptPlayed = true;
        }
        else if (!waiting)
        {
            connectProcessorPromptPlayed = false;
        }

        if (connectionStatusText == null)
            return;

        if (!waiting)
        {
            if (!wasWaitingForConnection)
                return;

            wasWaitingForConnection = false;
            waitingOverlayPlacementLocked = false;
            StopConnectionStatusHide();
            SetConnectionStatusVisible(false);
            SetWaitingOverlayVisible(false);
            SetRuntimeApplicationRootVisible(false);
            return;
        }

        if (HxtendLanguageManager.Instance != null)
            connectionStatusText.text = HxtendLanguageManager.Instance.Translate(waiting ? waitingForMonitorsMessage : monitorsConnectedMessage);
        else
            connectionStatusText.text = waiting ? waitingForMonitorsMessage : monitorsConnectedMessage;
        SetConnectionStatusVisible(true);
        SetWaitingOverlayVisible(true);

        if (waiting)
        {
            wasWaitingForConnection = true;
        }
        else if (wasWaitingForConnection)
        {
            wasWaitingForConnection = false;
            StopConnectionStatusHide();
            hideConnectionStatusRoutine = StartCoroutine(HideConnectionStatusAfterDelay());
        }
    }

    private IEnumerator HideConnectionStatusAfterDelay()
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, Mathf.Min(connectedMessageDuration, 0.75f)));
        SetConnectionStatusVisible(false);
        hideConnectionStatusRoutine = null;
    }

    private void BindMonitorManipulationEvents()
    {
        BindMonitorManipulator(monitorOne);
        BindMonitorManipulator(monitorTwo);
        BindMonitorManipulator(aitrolSystem);
    }

    private void EnsureRuntimeMonitorsReady()
    {
        ResolveRuntimeCamera();
        EnsureRuntimeWorldRoot();
        EnsureRuntimeMonitors();
        ParentRuntimeObjectToWorldRoot(monitorOne);
        ParentRuntimeObjectToWorldRoot(monitorTwo);
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        NormalizeRuntimeRootScales();
        SaveOriginalSlots();
        BindMonitorManipulationEvents();
        ConfigureRuntimeScaleControllers();
        NormalizeRuntimeWebViews();
        ShowMonitorInchesLabels();
        BindRuntimeMonitorDependents();
    }

    private void EnsureRuntimeMenuBarReady()
    {
        Transform worldRoot = EnsureRuntimeWorldRoot();

        if (runtimeMenuBar == null)
            runtimeMenuBar = FindObjectOfType<HxtendMenuBarController>(true);

        if (runtimeMenuBar == null)
            runtimeMenuBar = HxtendMenuBarController.CreateRuntimeMenuBar();

        if (runtimeMenuBar != null && runtimeMenuBar.transform.parent != worldRoot)
            runtimeMenuBar.transform.SetParent(worldRoot, true);

        if (runtimeMenuBar != null && !runtimeMenuBar.gameObject.activeSelf)
            runtimeMenuBar.gameObject.SetActive(true);
    }

    private void EnsureRuntimeVoiceCommandsReady()
    {
        if (runtimeVoiceCommands == null)
            runtimeVoiceCommands = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (runtimeVoiceCommands == null)
            return;

        if (!runtimeVoiceCommands.gameObject.activeSelf)
            runtimeVoiceCommands.gameObject.SetActive(true);

        if (!runtimeVoiceCommands.enabled)
            runtimeVoiceCommands.enabled = true;

        runtimeVoiceCommands.ResumeRecognition();
    }

    private void EnsureRuntimeApplicationRoot()
    {
        if (runtimeApplicationRoot != null)
            return;

        runtimeApplicationRoot = FindObjectByNameInLoadedScenes("ApplicationRoot");
    }

    private Transform EnsureRuntimeWorldRoot()
    {
        if (runtimeWorldRoot != null)
        {
            runtimeWorldRoot.SetParent(null, true);
            runtimeWorldRoot.localScale = Vector3.one;
            return runtimeWorldRoot;
        }

        GameObject existing = FindObjectByNameInLoadedScenes("HxtendRuntimeWorldRoot");
        if (existing == null)
            existing = new GameObject("HxtendRuntimeWorldRoot");

        runtimeWorldRoot = existing.transform;
        runtimeWorldRoot.SetParent(null, true);
        runtimeWorldRoot.localPosition = Vector3.zero;
        runtimeWorldRoot.localRotation = Quaternion.identity;
        runtimeWorldRoot.localScale = Vector3.one;
        return runtimeWorldRoot;
    }

    private void ParentRuntimeObjectToWorldRoot(GameObject targetObject)
    {
        if (targetObject == null)
            return;

        Transform root = EnsureRuntimeWorldRoot();
        if (targetObject.transform.parent != root)
            targetObject.transform.SetParent(root, true);

        root.localScale = Vector3.one;
    }

    private void SetRuntimeApplicationRootVisible(bool visible)
    {
        EnsureRuntimeApplicationRoot();
        if (runtimeApplicationRoot == null)
            return;

        if (!visible && (runtimeApplicationRoot == gameObject || transform.IsChildOf(runtimeApplicationRoot.transform)))
            return;

        if (runtimeApplicationRoot.activeSelf != visible)
            runtimeApplicationRoot.SetActive(visible);
    }

    private static GameObject FindObjectByNameInLoadedScenes(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject found = FindChildByName(roots[r].transform, objectName);
                if (found != null)
                    return found;
            }
        }

        return null;
    }

    private static GameObject FindChildByName(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root.gameObject;

        for (int i = 0; i < root.childCount; i++)
        {
            GameObject found = FindChildByName(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private void EnsureRuntimeMonitors()
    {
        if (monitorOne == null)
            monitorOne = FindObjectByNameInLoadedScenes("Monitor_One");

        if (monitorTwo == null)
            monitorTwo = FindObjectByNameInLoadedScenes("Monitor_Two");

        Camera camera = xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main;
        Transform parent = EnsureRuntimeWorldRoot();

        if (monitorOne == null)
        {
            monitorOne = HxtendRuntimeMonitorFactory.Create("Monitor_One", "Monitor 1", "43 in", camera, this);
            monitorOne.transform.SetParent(parent, true);
        }

        if (monitorTwo == null)
        {
            monitorTwo = HxtendRuntimeMonitorFactory.Create("Monitor_Two", "Monitor 2", "43 in", camera, this);
            monitorTwo.transform.SetParent(parent, true);
        }
    }

    private void NormalizeRuntimeRootScales()
    {
        NormalizeRuntimeRootScale(monitorOne, 0.48f);
        NormalizeRuntimeRootScale(monitorTwo, 0.48f);
        NormalizeRuntimeRootScale(aitrolSystem, 0.42f);
    }

    private void NormalizeRuntimeRootScales(LayoutMode mode)
    {
        bool includeAitrol = aitrolVisibleRequested;

        switch (mode)
        {
            case LayoutMode.OnlyOneNormal:
                NormalizeRuntimeRootScale(monitorOne, includeAitrol ? 0.46f : 0.60f);
                NormalizeRuntimeRootScale(monitorTwo, 0.46f);
                break;

            case LayoutMode.OnlyTwoAsOne:
                NormalizeRuntimeRootScale(monitorOne, 0.46f);
                NormalizeRuntimeRootScale(monitorTwo, includeAitrol ? 0.46f : 0.60f);
                break;

            case LayoutMode.BothNormal:
                NormalizeRuntimeRootScale(monitorOne, includeAitrol ? 0.36f : 0.48f);
                NormalizeRuntimeRootScale(monitorTwo, includeAitrol ? 0.36f : 0.48f);
                break;

            default:
                NormalizeRuntimeRootScale(monitorOne, 0.50f);
                NormalizeRuntimeRootScale(monitorTwo, 0.50f);
                break;
        }

        NormalizeRuntimeRootScale(aitrolSystem, includeAitrol ? 0.36f : 0.42f);
    }

    private static void NormalizeRuntimeRootScale(GameObject root, float uniformScale)
    {
        if (root == null)
            return;

        ScaleXR scale = root.GetComponent<ScaleXR>();
        float inchMultiplier = scale != null ? Mathf.Clamp(scale.CurrentInchesScaleMultiplier, 1f, 1.72f) : 1f;
        Vector3 targetScale = Vector3.one * (uniformScale * inchMultiplier);
        if ((root.transform.localScale - targetScale).sqrMagnitude > 0.000001f)
            root.transform.localScale = targetScale;
    }

    private void BindRuntimeMonitorDependents()
    {
        HxtendMonitorControls[] controls = FindObjectsOfType<HxtendMonitorControls>(true);
        for (int i = 0; i < controls.Length; i++)
        {
            if (controls[i] == null)
                continue;

            System.Reflection.FieldInfo apiField = typeof(HxtendMonitorControls).GetField("monitorApi", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (apiField != null)
                apiField.SetValue(controls[i], this);
        }

        HxtendVoiceCommandController voiceCommandController = FindObjectOfType<HxtendVoiceCommandController>(true);
        if (voiceCommandController != null)
        {
            runtimeVoiceCommands = voiceCommandController;
            if (!voiceCommandController.gameObject.activeSelf)
                voiceCommandController.gameObject.SetActive(true);
            if (!voiceCommandController.enabled)
                voiceCommandController.enabled = true;
            voiceCommandController.SetMonitorTargets(
                monitorOne != null ? monitorOne.GetComponent<HxtendMonitorVoiceTarget>() : null,
                monitorTwo != null ? monitorTwo.GetComponent<HxtendMonitorVoiceTarget>() : null);
            voiceCommandController.ResumeRecognition();
        }

        HxtendMonitorVoiceTarget[] voiceTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
        for (int i = 0; i < voiceTargets.Length; i++)
        {
            if (voiceTargets[i] == null)
                continue;

            SetPrivate(voiceTargets[i], "showSelectedIndicator", true);
            voiceTargets[i].RefreshLanguage();
        }

        ResetSceneMRTK3 resetScene = FindObjectOfType<ResetSceneMRTK3>(true);
        if (resetScene != null)
            resetScene.RegisterRuntimeMonitors(monitorOne, monitorTwo);
    }

    private void HideVoiceSelectionBadges()
    {
        HideChildByName(monitorOne, "VoiceSelectionCanvas");
        HideChildByName(monitorTwo, "VoiceSelectionCanvas");
        HideChildByName(aitrolSystem, "VoiceSelectionCanvas");
    }

    private void ShowMonitorInchesLabels()
    {
        SetChildByNameVisible(monitorOne, "InchesLabel", true);
        SetChildByNameVisible(monitorTwo, "InchesLabel", true);
    }

    private static void HideChildByName(GameObject root, string childName)
    {
        SetChildByNameVisible(root, childName, false);
    }

    private static void SetChildByNameVisible(GameObject root, string childName, bool visible)
    {
        if (root == null)
            return;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != null && child.name == childName)
                child.gameObject.SetActive(visible);
        }
    }

    private void BindMonitorManipulator(GameObject monitor)
    {
        EnsureMonitorManipulatorComponents(monitor);

        ObjectManipulator manipulator = monitor != null ? monitor.GetComponent<ObjectManipulator>() : null;
        if (manipulator == null)
            return;

        manipulator.selectExited.RemoveListener(OnMonitorManipulationEnded);
        manipulator.selectExited.AddListener(OnMonitorManipulationEnded);
    }

    private void EnsureMonitorManipulatorComponents(GameObject monitor)
    {
        if (monitor == null)
            return;

        BoxCollider rootCollider = monitor.GetComponent<BoxCollider>();
        if (rootCollider == null)
            rootCollider = monitor.AddComponent<BoxCollider>();

        rootCollider.size = new Vector3(1.84f, 1.16f, 0.18f);
        rootCollider.center = new Vector3(0f, 0.02f, -0.16f);
        rootCollider.enabled = true;

        Rigidbody body = monitor.GetComponent<Rigidbody>();
        if (body == null)
            body = monitor.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;

        if (monitor.GetComponent<ConstraintManager>() == null)
            monitor.AddComponent<ConstraintManager>();

        ObjectManipulator manipulator = monitor.GetComponent<ObjectManipulator>();
        if (manipulator == null)
            manipulator = monitor.AddComponent<ObjectManipulator>();

        manipulator.interactionLayers = -1;
        manipulator.AllowedInteractionTypes = InteractionFlags.Near |
                                              InteractionFlags.Ray |
                                              InteractionFlags.Gaze |
                                              InteractionFlags.Generic;
        manipulator.SelectThreshold = 0.42f;
        manipulator.DeselectThreshold = 0.05f;
        manipulator.TriggerOnRelease = false;

        if (!manipulator.colliders.Contains(rootCollider))
            manipulator.colliders.Add(rootCollider);

        BoxCollider titleDragCollider = EnsureTitleDragCollider(monitor);
        if (titleDragCollider != null && !manipulator.colliders.Contains(titleDragCollider))
            manipulator.colliders.Add(titleDragCollider);

        EnsureMonitorGrabSurfaces(monitor, manipulator);

        BoundsControl bounds = monitor.GetComponent<BoundsControl>();
        if (bounds == null)
            bounds = monitor.AddComponent<BoundsControl>();

        bounds.HandlesActive = true;
        bounds.DragToggleThreshold = 0.015f;
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(manipulator);
    }

    private static BoxCollider EnsureTitleDragCollider(GameObject monitor)
    {
        Transform existing = monitor.transform.Find("MonitorTitleDragTarget");
        GameObject target = existing != null ? existing.gameObject : new GameObject("MonitorTitleDragTarget");
        target.transform.SetParent(monitor.transform, false);
        target.transform.localPosition = new Vector3(-0.08f, 0.545f, -0.235f);
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = Vector3.one;

        BoxCollider collider = target.GetComponent<BoxCollider>();
        if (collider == null)
            collider = target.AddComponent<BoxCollider>();

        collider.size = new Vector3(1.20f, 0.18f, 0.14f);
        collider.center = Vector3.zero;
        collider.enabled = true;
        return collider;
    }

    private static void EnsureMonitorGrabSurfaces(GameObject monitor, ObjectManipulator manipulator)
    {
        if (monitor == null || manipulator == null)
            return;

        AddManipulatorCollider(manipulator, EnsureGrabSurface(monitor.transform, "HxtendManipulationTitleSurface", new Vector3(-0.08f, 0.545f, -0.335f), new Vector3(1.24f, 0.22f, 0.085f)));
        AddManipulatorCollider(manipulator, EnsureGrabSurface(monitor.transform, "HxtendManipulationLeftRailSurface", new Vector3(-0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f)));
        AddManipulatorCollider(manipulator, EnsureGrabSurface(monitor.transform, "HxtendManipulationRightRailSurface", new Vector3(0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f)));
        AddManipulatorCollider(manipulator, EnsureGrabSurface(monitor.transform, "HxtendManipulationBottomSurface", new Vector3(0f, -0.455f, -0.335f), new Vector3(1.58f, 0.14f, 0.085f)));
    }

    private static BoxCollider EnsureGrabSurface(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        Transform existing = parent.Find(name);
        GameObject target = existing != null ? existing.gameObject : new GameObject(name);
        target.transform.SetParent(parent, false);
        target.transform.localPosition = localPosition;
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = Vector3.one;
        target.layer = 0;

        BoxCollider collider = target.GetComponent<BoxCollider>();
        if (collider == null)
            collider = target.AddComponent<BoxCollider>();

        collider.size = size;
        collider.center = Vector3.zero;
        collider.isTrigger = false;
        collider.enabled = true;
        return collider;
    }

    private static void AddManipulatorCollider(ObjectManipulator manipulator, Collider collider)
    {
        if (manipulator == null || collider == null)
            return;

        if (!manipulator.colliders.Contains(collider))
            manipulator.colliders.Add(collider);
    }

    private static void ResetRuntimeMonitorController(GameObject monitor)
    {
        if (monitor == null)
            return;

        Rigidbody body = monitor.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
        {
            scale.DisableFollowMe();
            scale.ResetFollowOffset();
            scale.ResetFollowDistanceFit();
            scale.ClearPendingFit();
            scale.ResetScale();
        }
    }

    private void ResetMenuBarToStartupFov()
    {
        if (runtimeMenuBar == null)
            runtimeMenuBar = FindObjectOfType<HxtendMenuBarController>(true);

        if (runtimeMenuBar == null)
            return;

        HxtendMenuBarFovController fov = runtimeMenuBar.GetComponent<HxtendMenuBarFovController>();
        if (fov == null)
            fov = runtimeMenuBar.gameObject.AddComponent<HxtendMenuBarFovController>();

        fov.SnapIntoFov(true);
    }

    private void OnMonitorManipulationEnded(SelectExitEventArgs args)
    {
        Transform manipulated = args.interactableObject != null ? args.interactableObject.transform : null;

        bool manipulatedMonitor = manipulated != null &&
                                  ((monitorOne != null && (manipulated == monitorOne.transform || manipulated.IsChildOf(monitorOne.transform))) ||
                                   (monitorTwo != null && (manipulated == monitorTwo.transform || manipulated.IsChildOf(monitorTwo.transform))));

        if (manipulatedMonitor && NeedsMonitorLayoutRepair())
            ScheduleMonitorLayoutRepair();
    }

    public void RequestMonitorSnapIfNeeded()
    {
        ScheduleMonitorLayoutRepair();
    }

    public void RestoreVoiceCommandMonitorLayout()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

    public void StopFollowForVoiceCommand(ScaleXR scale)
    {
        StopFollowController(scale);
        RestoreVoiceCommandMonitorLayout();
    }

    public void StopAllFollowForVoiceCommand()
    {
        StopFollowController(monitorOne);
        StopFollowController(monitorTwo);
        StopFollowController(aitrolSystem);
        RestoreVoiceCommandMonitorLayout();
    }

    private static void StopFollowController(GameObject monitor)
    {
        if (monitor == null)
            return;

        StopFollowController(monitor.GetComponent<ScaleXR>());
    }

    private static void StopFollowController(ScaleXR scale)
    {
        if (scale == null)
            return;

        scale.DisableFollowMe();
        scale.ResetFollowOffset();
        scale.ResetFollowDistanceFit();
        scale.ClearPendingFit();
    }

    private void ScheduleMonitorLayoutRepair()
    {
        if (!repairLayoutAfterManipulation || !experienceActive)
            return;

        monitorLayoutRepairPending = true;
        monitorLayoutRepairAt = Time.unscaledTime + Mathf.Max(0.02f, layoutRepairDelay);
    }

    private void UpdateMonitorLayoutGuard()
    {
        if (!repairLayoutAfterManipulation || !experienceActive)
            return;

        if (monitorOne == null || monitorTwo == null)
            return;

        bool anyVisible = (monitorOne != null && monitorOne.activeInHierarchy) ||
                          (monitorTwo != null && monitorTwo.activeInHierarchy) ||
                          (aitrolSystem != null && aitrolSystem.activeInHierarchy);
        if (!anyVisible)
        {
            monitorLayoutRepairPending = false;
            return;
        }

        if (!monitorLayoutRepairPending || Time.unscaledTime < monitorLayoutRepairAt)
            return;

        monitorLayoutRepairPending = false;
        SnapOverlappingMonitorsIfNeeded();
    }

    private void RepairAitrolVisibilityIfNeeded()
    {
        if (!experienceActive || !aitrolVisibleRequested)
            return;

        if (Time.unscaledTime < aitrolVisibilityRepairAt)
            return;

        aitrolVisibilityRepairAt = Time.unscaledTime + 1.25f;

        if (aitrolSystem == null)
            EnsureAitrolSystem();

        if (aitrolSystem != null && !aitrolSystem.activeSelf)
        {
            SetMonitorVisible(aitrolSystem, true);
        }
    }

    private bool NeedsMonitorLayoutRepair()
    {
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if ((!runtimeLayoutAnchorCaptured && anchor == null) || monitorOne == null || monitorTwo == null)
            return false;

        if (!monitorOne.activeInHierarchy || !monitorTwo.activeInHierarchy)
            return false;

        Vector3 one = RuntimeLayoutAnchorSpace(monitorOne.transform.position, anchor);
        Vector3 two = RuntimeLayoutAnchorSpace(monitorTwo.transform.position, anchor);

        float requiredSeparation = RequiredMonitorSeparation(anchor);
        float horizontalSeparation = Mathf.Abs(one.x - two.x);
        float depthDelta = Mathf.Abs(one.z - two.z);
        float verticalSeparation = Mathf.Abs(one.y - two.y);

        bool closeEnoughInDepth = depthDelta <= Mathf.Max(0.18f, maxMonitorDepthDelta);
        bool closeEnoughVertically = verticalSeparation < 0.52f;
        bool tooClose = horizontalSeparation < requiredSeparation && closeEnoughVertically && closeEnoughInDepth;

        return tooClose;
    }

    private void SnapOverlappingMonitorsIfNeeded()
    {
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if ((!runtimeLayoutAnchorCaptured && anchor == null) || monitorOne == null || monitorTwo == null)
            return;

        if (!monitorOne.activeInHierarchy || !monitorTwo.activeInHierarchy)
            return;

        Vector3 one = RuntimeLayoutAnchorSpace(monitorOne.transform.position, anchor);
        Vector3 two = RuntimeLayoutAnchorSpace(monitorTwo.transform.position, anchor);
        float requiredSeparation = RequiredMonitorSeparation(anchor);
        float currentSeparation = Mathf.Abs(one.x - two.x);
        float depthDelta = Mathf.Abs(one.z - two.z);
        float verticalSeparation = Mathf.Abs(one.y - two.y);

        if (currentSeparation >= requiredSeparation || depthDelta > Mathf.Max(0.18f, maxMonitorDepthDelta) || verticalSeparation > 0.52f)
            return;

        StopAnim(ref animMonitorOne);
        StopAnim(ref animMonitorTwo);

        Vector3 center = (one + two) * 0.5f;
        float halfSeparation = requiredSeparation * 0.5f;
        float y = center.y;
        float z = Mathf.Max(1.55f, center.z);

        Vector3 monitorOneAnchorPosition = new Vector3(center.x - halfSeparation, y, z - monitorSnapDepthBlend);
        Vector3 monitorTwoAnchorPosition = new Vector3(center.x + halfSeparation, y, z + monitorSnapDepthBlend);
        Vector3 monitorOneWorldPosition = RuntimeLayoutAnchorWorld(monitorOneAnchorPosition, anchor);
        Vector3 monitorTwoWorldPosition = RuntimeLayoutAnchorWorld(monitorTwoAnchorPosition, anchor);

        AnimateToSlot(monitorOne, monitorOneWorldPosition, GetFinalRotation(monitorOneWorldPosition, Quaternion.identity), ref animMonitorOne);
        AnimateToSlot(monitorTwo, monitorTwoWorldPosition, GetFinalRotation(monitorTwoWorldPosition, Quaternion.identity), ref animMonitorTwo);
    }

    private float RequiredMonitorSeparation(Transform fallbackAnchor)
    {
        float monitorOneHalfWidth = ProjectedHalfWidthOnLayoutRight(monitorOne, fallbackAnchor);
        float monitorTwoHalfWidth = ProjectedHalfWidthOnLayoutRight(monitorTwo, fallbackAnchor);
        float measuredSeparation = monitorOneHalfWidth + monitorTwoHalfWidth + Mathf.Max(0.02f, monitorSnapPadding);

        return Mathf.Max(minMonitorCameraSpaceSeparation, measuredSeparation);
    }

    private float ProjectedHalfWidthOnLayoutRight(GameObject monitor, Transform fallbackAnchor)
    {
        if (monitor == null)
            return 0.42f;

        Vector3 right = runtimeLayoutAnchorCaptured
            ? runtimeLayoutAnchorRight
            : fallbackAnchor != null ? fallbackAnchor.right : Vector3.right;

        Bounds bounds;
        bool hasBounds = TryGetCombinedBounds(monitor, out bounds);
        if (!hasBounds)
            return Mathf.Max(0.34f, monitor.transform.lossyScale.x * 0.92f);

        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;
        float max = 0f;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = center + new Vector3(extents.x * x, extents.y * y, extents.z * z);
                    max = Mathf.Max(max, Mathf.Abs(Vector3.Dot(corner - center, right)));
                }
            }
        }

        return Mathf.Clamp(max, 0.34f, 0.68f);
    }

    private static bool TryGetCombinedBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds(root != null ? root.transform.position : Vector3.zero, Vector3.zero);
        if (root == null)
            return false;

        bool hasBounds = false;
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null || !collider.enabled)
                continue;

            if (!hasBounds)
            {
                bounds = collider.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(collider.bounds);
            }
        }

        if (hasBounds)
            return true;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private Vector3 RuntimeLayoutAnchorSpace(Vector3 worldPosition, Transform fallbackAnchor)
    {
        if (!runtimeLayoutAnchorCaptured)
            return fallbackAnchor != null ? fallbackAnchor.InverseTransformPoint(worldPosition) : worldPosition;

        Vector3 delta = worldPosition - runtimeLayoutAnchorPosition;
        return new Vector3(
            Vector3.Dot(delta, runtimeLayoutAnchorRight),
            delta.y,
            Vector3.Dot(delta, runtimeLayoutAnchorForward));
    }

    private Vector3 RuntimeLayoutAnchorWorld(Vector3 anchorSpacePosition, Transform fallbackAnchor)
    {
        if (!runtimeLayoutAnchorCaptured)
            return fallbackAnchor != null ? fallbackAnchor.TransformPoint(anchorSpacePosition) : anchorSpacePosition;

        return runtimeLayoutAnchorPosition +
               runtimeLayoutAnchorRight * anchorSpacePosition.x +
               Vector3.up * anchorSpacePosition.y +
               runtimeLayoutAnchorForward * anchorSpacePosition.z;
    }

    private void StopConnectionStatusHide()
    {
        if (hideConnectionStatusRoutine == null)
            return;

        StopCoroutine(hideConnectionStatusRoutine);
        hideConnectionStatusRoutine = null;
    }

    private void SetConnectionStatusVisible(bool visible)
    {
        if (connectionStatusText != null && connectionStatusText.gameObject.activeSelf != visible)
            connectionStatusText.gameObject.SetActive(visible);
    }

    private void EnsureWaitingConnectionOverlay()
    {
        if (waitingOverlayRoot != null && connectionStatusText != null && loadingIndicator != null)
            return;

        if (waitingOverlayRoot == null)
        {
            waitingOverlayRoot = new GameObject("HxtendWaitingConnectionOverlay", typeof(RectTransform));

            Canvas canvas = waitingOverlayRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 26000;
            canvas.worldCamera = Camera.main;
            waitingOverlayRoot.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 14f;

            RectTransform rootRect = waitingOverlayRoot.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(640f, 260f);
            waitingOverlayRoot.transform.localScale = Vector3.one * 0.00105f;

            Image frame = waitingOverlayRoot.AddComponent<Image>();
            frame.color = new Color32(0, 0, 0, 0);
            frame.raycastTarget = false;

            Outline outline = waitingOverlayRoot.AddComponent<Outline>();
            outline.effectColor = new Color32(0, 0, 0, 0);
            outline.effectDistance = Vector2.zero;

            connectionStatusText = CreateOverlayText(waitingOverlayRoot.transform, "WaitingConnectionText", waitingForMonitorsMessage, new Vector2(0f, 72f), new Vector2(590f, 92f), 29f);

            GameObject loader = new GameObject("WaitingConnectionLoader", typeof(RectTransform));
            loader.transform.SetParent(waitingOverlayRoot.transform, false);
            RectTransform loaderRect = loader.GetComponent<RectTransform>();
            loaderRect.anchoredPosition = new Vector2(0f, -46f);
            loaderRect.sizeDelta = new Vector2(118f, 118f);
            loadingIndicator = loader;

            EnsureWaitingLoaderSprites();
            CreateWaitingLoaderImage(loader.transform, "OuterTrack", waitingTrackSprite, Vector2.zero, new Vector2(118f, 118f), new Color32(88, 234, 248, 58));
            waitingLoaderOuterArc = CreateWaitingLoaderImage(loader.transform, "OuterArc", waitingOuterArcSprite, Vector2.zero, new Vector2(118f, 118f), new Color32(94, 245, 255, 235)).rectTransform;
            CreateWaitingLoaderImage(loader.transform, "InnerTrack", waitingTrackSprite, Vector2.zero, new Vector2(78f, 78f), new Color32(88, 234, 248, 38));
            waitingLoaderInnerArc = CreateWaitingLoaderImage(loader.transform, "InnerArc", waitingInnerArcSprite, Vector2.zero, new Vector2(78f, 78f), new Color32(128, 255, 224, 220)).rectTransform;
            waitingLoaderCore = CreateWaitingLoaderImage(loader.transform, "CorePulse", waitingCoreSprite, Vector2.zero, new Vector2(15f, 15f), new Color32(148, 255, 236, 210));
            waitingOverlaySegments = Array.Empty<Image>();
        }

        SetWaitingOverlayVisible(false);
    }

    private static void EnsureWaitingLoaderSprites()
    {
        waitingTrackSprite ??= CreateRadialLoaderSprite(128, 0.455f, 0.49f, 0f, 360f, Color.white);
        waitingOuterArcSprite ??= CreateRadialLoaderSprite(128, 0.435f, 0.495f, -18f, 104f, Color.white);
        waitingInnerArcSprite ??= CreateRadialLoaderSprite(128, 0.405f, 0.485f, 168f, 248f, Color.white);
        waitingCoreSprite ??= CreateRadialLoaderSprite(64, 0f, 0.34f, 0f, 360f, Color.white);
    }

    private static Image CreateWaitingLoaderImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size, Color32 color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = imageObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    private static Sprite CreateRadialLoaderSprite(int size, float innerRadius, float outerRadius, float startDegrees, float endDegrees, Color color)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color clear = new Color(1f, 1f, 1f, 0f);
        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        float arcLength = Mathf.Abs(endDegrees - startDegrees);
        bool fullCircle = arcLength >= 359.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                bool inRadius = radius >= innerRadius && radius <= outerRadius;
                bool inAngle = fullCircle || IsAngleBetween(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, startDegrees, endDegrees);
                pixels[y * size + x] = inRadius && inAngle ? color : clear;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static bool IsAngleBetween(float angle, float start, float end)
    {
        angle = Mathf.Repeat(angle + 360f, 360f);
        start = Mathf.Repeat(start + 360f, 360f);
        end = Mathf.Repeat(end + 360f, 360f);
        if (start <= end)
            return angle >= start && angle <= end;

        return angle >= start || angle <= end;
    }

    private TextMeshProUGUI CreateOverlayText(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(177, 247, 255, 255);
        label.enableWordWrapping = true;
        return label;
    }

    private void UpdateWaitingOverlayPlacement()
    {
        if (waitingOverlayRoot == null)
            return;

        if (waitingOverlayPlacementLocked)
            return;

        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
            return;

        Canvas canvas = waitingOverlayRoot.GetComponent<Canvas>();
        if (canvas != null)
            canvas.worldCamera = anchor.GetComponent<Camera>() != null ? anchor.GetComponent<Camera>() : Camera.main;

        waitingOverlayRoot.transform.localScale = Vector3.one * 0.00105f;
        waitingOverlayRoot.transform.position = anchor.position + anchor.forward * 2.34f + anchor.up * -0.06f;
        Vector3 lookDirection = waitingOverlayRoot.transform.position - anchor.position;
        if (lookDirection.sqrMagnitude > 0.0001f)
            waitingOverlayRoot.transform.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);

        waitingOverlayPlacementLocked = true;
    }

    private void SetWaitingOverlayVisible(bool visible)
    {
        if (waitingOverlayRoot != null && waitingOverlayRoot.activeSelf != visible)
            waitingOverlayRoot.SetActive(visible);

        if (!visible)
            waitingOverlayPlacementLocked = false;
    }

    private void UpdateWaitingOverlayVisuals()
    {
        if (waitingOverlayRoot == null || !waitingOverlayRoot.activeInHierarchy)
            return;

        if (waitingLoaderOuterArc != null)
            waitingLoaderOuterArc.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 165f);

        if (waitingLoaderInnerArc != null)
            waitingLoaderInnerArc.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 118f);

        if (waitingLoaderCore != null)
        {
            float pulse = 0.5f + Mathf.Sin(Time.unscaledTime * 4.8f) * 0.5f;
            waitingLoaderCore.color = new Color(0.58f, 1f, 0.92f, Mathf.Lerp(0.48f, 0.92f, pulse));
            waitingLoaderCore.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.18f, pulse);
        }

        if (waitingOverlaySegments == null || waitingOverlaySegments.Length == 0)
            return;

        float time = Time.unscaledTime * 4.8f;
        for (int i = 0; i < waitingOverlaySegments.Length; i++)
        {
            Image segment = waitingOverlaySegments[i];
            if (segment == null)
                continue;

            RectTransform rect = segment.transform as RectTransform;
            if (rect != null)
            {
                float angle = i * (360f / waitingOverlaySegments.Length) - Time.unscaledTime * 145f;
                float radians = angle * Mathf.Deg2Rad;
                rect.anchoredPosition = new Vector2(Mathf.Sin(radians) * 48f, Mathf.Cos(radians) * 48f);
                rect.localRotation = Quaternion.Euler(0f, 0f, -angle);
            }

            float wave = Mathf.PingPong(time + i * 0.18f, 1f);
            Color color = segment.color;
            color.a = Mathf.Lerp(0.18f, 1f, wave);
            segment.color = color;

            if (rect != null)
                rect.localScale = new Vector3(Mathf.Lerp(0.72f, 1.08f, wave), Mathf.Lerp(0.75f, 1.28f, wave), 1f);
        }
    }

    private void StopAnim(ref Coroutine routine)
    {
        if (routine == null)
            return;

        StopCoroutine(routine);
        routine = null;
    }

    private void EnqueueMainThread(Action action)
    {
        if (action == null)
            return;

        mainThreadActions.Enqueue(action);
    }

    private void Log(string message)
    {
        if (verboseLogs)
            Debug.Log("[MRTK3MonitorMappingController] " + message);
    }

    private void LogWarning(string message)
    {
        if (verboseLogs)
            Debug.LogWarning("[MRTK3MonitorMappingController] " + message);
    }

    private void OnDestroy()
    {
        isDestroyed = true;

        if (mappingCoroutine != null)
        {
            StopCoroutine(mappingCoroutine);
            mappingCoroutine = null;
        }

        if (xrealHeartbeatCoroutine != null)
        {
            StopCoroutine(xrealHeartbeatCoroutine);
            xrealHeartbeatCoroutine = null;
        }

        if (procedureCoroutine != null)
        {
            StopCoroutine(procedureCoroutine);
            procedureCoroutine = null;
        }

        StopAnim(ref animMonitorOne);
        StopAnim(ref animMonitorTwo);
        StopConnectionStatusHide();

        if (socket != null)
        {
            try
            {
                socket.Disconnect();
                socket.Dispose();
            }
            catch
            {
                // Evita errores al cerrar escena/app.
            }

            socket = null;
        }
    }
}

[System.Serializable]
public class Mapping
{
    public int waiting_reconnection;
    public int device;
    public int screen;
}

[System.Serializable]
public class MappingArray
{
    public Mapping[] items;
}

[System.Serializable]
public class MonitorProceduresResponse
{
    public MonitorProcedureNames procedures;
}

[System.Serializable]
public class MonitorProcedureNames
{
    public string monitor_1;
    public string monitor_2;
}
