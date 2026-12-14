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
    private const int DashboardMonitorCount = 10;
    private const int DashboardWebPort = 3000;
    private const float RuntimeWebViewWidth = 2.06f;
    private const float RuntimeWebViewHeight = 1.16f;
    private const float DashboardArcBaseHalfWidth = 0.40f;
    private const float DashboardArcReferenceRootScale = 0.48f;
    // Keep the dashboard-owned layout in lockstep with the runtime restorer.
    // The previous spacing was smaller than the enlarged bezel, so the
    // dashboard pass could immediately place neighboring monitors on top of
    // one another after the runtime pass had separated them.
    private const float DashboardArcMinimumSpacing = 1.48f;
    private const float DashboardArcMonitorGap = 0.44f;
    private const float DashboardArcCenterDepth = 2.70f;
    private const float DashboardMonitorDepthOffset = 0.06f;
    private const float DashboardArcDepthCurve = 0.16f;
    private const float DashboardArcVertical = 0.18f;
    private const float DashboardArcVerticalDrop = 0.04f;
    private const float AitrolRightOffset = 0.24f;
    private const float SterisHeaderTitleCenterX = 0f;
    private const float SterisHeaderInchesFontSize = 184f;
    private const float SterisHeaderInchesMaxSize = 198f;
    private const float SterisHeaderInchesMinSize = 112f;
    private const float SterisHeaderTitleFontSize = 192f;
    private const float SterisHeaderTitleMaxSize = 208f;
    private const float SterisHeaderTitleMinSize = 112f;
    private const float SterisHeaderCloseFontSize = 184f;
    private const float SterisHeaderCloseMaxSize = 198f;
    private const float SterisHeaderCloseMinSize = 110f;
    private static readonly Vector3 RuntimeWebViewAnchorPosition = new Vector3(0f, 0.405f, -0.205f);
    // An explicit non-arc preset owns the monitor poses until the user
    // performs a manual action or presses Reset. Feed refreshes must not
    // silently reapply the automatic arc over that layout.
    private bool dashboardExplicitLayoutActive;
    private bool dashboardMonitorSourceStatusesKnown;

    [Header("Server Settings")]
    [SerializeField] private string socketServerUrl = "http://192.168.8.237:18000";
    [SerializeField] private string mappingsApiUrl = "http://192.168.8.237:8000/mappings";
    [SerializeField] private string dashboardBaseUrl = "http://192.168.8.237:3000";
    [SerializeField] private string xrealStatusApiUrl = "";
    [SerializeField] private string monitorProceduresApiUrl = "";
    [SerializeField] private string monitorLayoutApiUrl = "";
    [SerializeField] private string dashboardProfileConfigApiUrl = "";
    [SerializeField] private bool announceXrealOnStartup = true;
    [SerializeField] private float xrealHeartbeatSeconds = 3f;
    [SerializeField] private int realtimeServerPort = 18000;
    [SerializeField] private bool includeLocalhostRealtimeInEditor = true;
    [SerializeField] private string[] additionalRealtimeHosts = { "192.168.8.237" };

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
    [SerializeField] private float pollingInterval = 3f;
    [SerializeField] private bool syncProcedureNames = true;
    [SerializeField] private float procedurePollingInterval = 6f;
    [SerializeField] private bool syncMonitorLayoutFromDashboard = true;
    [SerializeField] private float monitorLayoutPollingInterval = 5f;
    [SerializeField] private bool syncProfileLayoutFromDashboard = true;

    [Header("Animation")]
    [SerializeField] private float moveDuration = 0.35f;
    [SerializeField] private AnimationCurve easeCurve;

    [Header("Layout Guard")]
    [SerializeField] private bool repairLayoutAfterManipulation = false;
    [SerializeField] private float layoutRepairDelay = 0.12f;
    [SerializeField] private float minMonitorCameraSpaceSeparation = 0.66f;
    [SerializeField] private float maxMonitorDepthDelta = 3.0f;
    [SerializeField] private float monitorSnapPadding = 0.18f;
    [SerializeField] private float monitorSnapDepthBlend = 0.035f;

    [Header("Connection State")]
    [SerializeField] private bool useVisibleMonitorFallbackInEditor = false;

    [Header("Debug")]
    [SerializeField] private bool verboseLogs = true;
    [SerializeField] private bool autoActivateExperienceOnStart = false;
    [SerializeField] private float runtimeActivationDelaySeconds = 0.65f;
    [SerializeField] private int runtimeActivationWarmupFrames = 4;

    private SocketIOUnity socket;
    private bool runtimeSocketRegistered;
    public bool IsRuntimeSocketRegistered => runtimeSocketRegistered;
    private Coroutine mappingCoroutine;
    private Coroutine procedureCoroutine;
    private Coroutine monitorLayoutCoroutine;
    private Coroutine xrealHeartbeatCoroutine;
    private Coroutine xrealStatusPushCoroutine;
    private bool xrealStatusPushQueued;
    private Coroutine animMonitorOne;
    private Coroutine animMonitorTwo;
    private Coroutine animAitrol;
    private Coroutine exactSwapPoseRoutine;
    private Coroutine hideConnectionStatusRoutine;
    private Coroutine activationRoutine;
    private Coroutine startupPresentationRoutine;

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
    private bool aitrolManuallyPositioned;
    private bool lastConnectedOne;
    private bool lastConnectedTwo;
    private bool wasWaitingForConnection = true;
    private bool monitorLayoutRepairPending;
    private bool xrealHeartbeatActive;
    private bool dashboardMonitorManipulationActive;
    private bool waitingOverlayPlacementLocked;
    private bool runtimeLayoutAnchorCaptured;
    private float nextMonitorImagePresentationRefreshAt;
    private LayoutMode monitorImagePresentationMode = LayoutMode.Unknown;
    private float monitorLayoutRepairAt;
    private float nextDashboardManipulationStatusAt;
    private float aitrolLastShownAt = -10f;
    private float aitrolVisibilityRepairAt;
    private Vector3 runtimeLayoutAnchorPosition;
    private Vector3 runtimeLayoutAnchorForward = Vector3.forward;
    private Vector3 runtimeLayoutAnchorRight = Vector3.right;
    private MonitorLayout selectedMonitorLayout = MonitorLayout.LayoutOne;
    private string xrealClientId;
    private float xrealConnectedSince;
    private TMP_Text monitorOneTitleText;
    private TMP_Text monitorTwoTitleText;
    private string lastMonitorOneProcedure = "";
    private string lastMonitorTwoProcedure = "";
    private string lastDeviceMappingsResponse = "";
    private bool deviceMappingsStateKnown;
    private bool lastMappedOneConnected;
    private bool lastMappedTwoConnected;
    private string lastMonitorLayoutSignature = "";
    private string lastSuccessfulMonitorLayoutApiUrl = "";
    private string selectedDashboardProfileId = "";
    private DashboardXrLayout activeDashboardXrLayout;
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
    private readonly Dictionary<int, GameObject> dashboardExtraMonitors = new Dictionary<int, GameObject>();
    private readonly Dictionary<int, bool> dashboardExtraClosedByUser = new Dictionary<int, bool>();
    private readonly Dictionary<int, TMP_Text> dashboardExtraTitleTexts = new Dictionary<int, TMP_Text>();
    private readonly Dictionary<int, string> dashboardExtraProcedureNames = new Dictionary<int, string>();
    private readonly Dictionary<int, Coroutine> dashboardExtraAnimations = new Dictionary<int, Coroutine>();
    private static readonly Dictionary<int, string> lastAppliedDashboardTitles = new Dictionary<int, string>();
    private readonly Dictionary<int, string> lastConfiguredMonitorStreams = new Dictionary<int, string>();
    private readonly Dictionary<int, int> dashboardMonitorSourceStatuses = new Dictionary<int, int>();
    private readonly Dictionary<int, MonitorImageVisualState> monitorImageVisualStates = new Dictionary<int, MonitorImageVisualState>();
    private readonly HashSet<int> dashboardAutoPlacedMonitors = new HashSet<int>();
    private readonly HashSet<int> dashboardManuallyPositionedMonitors = new HashSet<int>();
    private string lastAutomaticDashboardArcPreset = string.Empty;
    private readonly HashSet<int> dashboardLayoutEnabledMonitors = new HashSet<int>();
    // Dashboard titles are authoritative once a live slot has been supplied.
    // Procedure polling must not overwrite them with legacy labels.
    private readonly HashSet<int> dashboardTitleControlledMonitors = new HashSet<int>();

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

    private sealed class MonitorImageVisualState
    {
        public readonly Dictionary<Renderer, bool> RendererEnabledStates = new Dictionary<Renderer, bool>();
        public readonly Dictionary<Canvas, bool> CanvasEnabledStates = new Dictionary<Canvas, bool>();
        public bool IsHidden;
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

        if (syncMonitorLayoutFromDashboard)
            monitorLayoutCoroutine = StartCoroutine(AutoSyncDashboardMonitorLayout());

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
        EnsureRuntimeDashboardBridges();
        EnsureRuntimeMenuBarReady();
        ResetMenuBarToStartupFov();
        HxtendRuntimeFeatureRestorer.RefreshRuntimeAuxiliaryPose();
        EnsureRuntimeVoiceCommandsReady();
        EnsureWaitingConnectionOverlay();
        dashboardExplicitLayoutActive = false;
        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
        ApplyDashboardArcLayoutForVisibleMonitors(true);
        SendDashboardStatusSoon();
        SetConnectionWaiting(!HasAnyDashboardMonitorVisible());

        if (syncProfileLayoutFromDashboard && isActiveAndEnabled)
            StartCoroutine(SyncDashboardProfileLayout(false));

        if (startupPresentationRoutine != null)
            StopCoroutine(startupPresentationRoutine);
        startupPresentationRoutine = StartCoroutine(EnsureStartupPresentationRoutine());
    }

    private IEnumerator EnsureStartupPresentationRoutine()
    {
        // Mapping and dashboard stream discovery finish asynchronously. Keep a
        // short startup window to apply the same stable arc after those objects
        // become visible, without touching an explicit dashboard preset.
        for (int pass = 0; pass < 12 && !isDestroyed && experienceActive; pass++)
        {
            if (!dashboardExplicitLayoutActive)
                ApplyDashboardArcLayoutForVisibleMonitors(true);

            if (pass > 0)
                yield return new WaitForSecondsRealtime(0.2f);
            else
                yield return null;
        }

        startupPresentationRoutine = null;
    }

    public string ResolveDashboardBaseUrl()
    {
        string storedDashboardBaseUrl = PlayerPrefs.GetString("HxtendDashboardBaseUrl", "");
        if (!string.IsNullOrWhiteSpace(storedDashboardBaseUrl))
            return storedDashboardBaseUrl.Trim().TrimEnd('/');

        if (!string.IsNullOrWhiteSpace(dashboardBaseUrl))
            return dashboardBaseUrl.Trim().TrimEnd('/');

        string source = !string.IsNullOrWhiteSpace(xrealStatusApiUrl) ? xrealStatusApiUrl : mappingsApiUrl;

        if (string.IsNullOrWhiteSpace(source))
            return "";

        try
        {
            Uri uri = new Uri(source);
            return $"{uri.Scheme}://{uri.Host}:{DashboardWebPort}";
        }
        catch
        {
            return "";
        }
    }

    public string ResolvePlatformDashboardStreamUrl(int monitorIndex, string configuredUrl)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (monitorIndex >= 1 && monitorIndex <= 2 &&
            !string.IsNullOrWhiteSpace(configuredUrl) &&
            (configuredUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             configuredUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            int fixedPort = FixedDashboardMonitorPort(monitorIndex);
            DashboardMonitorLayoutItem item = new DashboardMonitorLayoutItem
            {
                id = "monitor-" + monitorIndex,
                unityUrl = configuredUrl,
                feedUrl = configuredUrl,
                enabled = true
            };
            string rtspUrl = BuildDashboardRtspRelayUrl(item, fixedPort, null);
            if (!string.IsNullOrWhiteSpace(rtspUrl))
                return rtspUrl;
        }
#endif
        return configuredUrl;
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

        if (!string.IsNullOrWhiteSpace(dashboardBaseUrl))
        {
            AddDashboardApiUrlFromBase(urls, dashboardBaseUrl, path);
        }
        else
        {
            AddRealtimeUrlFromSource(urls, mappingsApiUrl, path);
            AddRealtimeUrlFromSource(urls, socketServerUrl, path);
        }

        AddRealtimeUrlsFromHosts(urls, path);

#if UNITY_EDITOR
        if (includeLocalhostRealtimeInEditor)
            AddUniqueUrl(urls, "http://127.0.0.1:" + realtimeServerPort + path);
#endif

        return urls;
    }

    private void AddDashboardApiUrlFromBase(List<string> urls, string source, string path)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;

        string safePath = string.IsNullOrWhiteSpace(path) ? "" : path.Trim();
        if (!safePath.StartsWith("/", StringComparison.Ordinal))
            safePath = "/" + safePath;

        if (!safePath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            safePath = "/api" + safePath;

        AddUniqueUrl(urls, source.Trim().TrimEnd('/') + safePath);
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

        xrealClientId = HxtendXrealDeviceProfile.ResolveSocketId(SystemInfo.deviceUniqueIdentifier);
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

        xrealClientId = HxtendXrealDeviceProfile.ResolveSocketId(SystemInfo.deviceUniqueIdentifier);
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

        string deviceName = PlayerPrefs.GetString(
            HxtendQrPairingClient.DeviceNameKey,
            string.IsNullOrWhiteSpace(SystemInfo.deviceName) ? "HXTEND Glasses" : SystemInfo.deviceName);
        deviceName = HxtendXrealDeviceProfile.ResolveDeviceName(deviceName);
        string deviceId = HxtendXrealDeviceProfile.ResolveDeviceId(SystemInfo.deviceUniqueIdentifier);
        int connectedSeconds = Mathf.Max(0, Mathf.RoundToInt(Time.realtimeSinceStartup - xrealConnectedSince));
        string monitorLayoutJson = BuildRealtimeMonitorLayoutJson();
        string json = "{\"socketId\":\"" + EscapeJson(xrealClientId) + "\",\"deviceId\":\"" + EscapeJson(deviceId) + "\",\"deviceName\":\"" + EscapeJson(deviceName) + "\",\"connectedSeconds\":" + connectedSeconds + ",\"battery\":0,\"monitorLayout\":" + monitorLayoutJson + "}";

        if (path.EndsWith("/xreal/status-update", StringComparison.OrdinalIgnoreCase) &&
            socket != null && socket.Connected && runtimeSocketRegistered)
        {
            socket.EmitStringAsJSON("runtime_status_update", json);
            yield break;
        }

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
                {
                    Log("HXTEND heartbeat sent to " + urls[i]);
                    break;
                }
                else
                    LogWarning("HXTEND heartbeat failed at " + urls[i] + ": " + request.error);
            }
        }
    }

    private void SendDashboardStatusSoon()
    {
        if (!announceXrealOnStartup || isDestroyed || !isActiveAndEnabled)
            return;

        if (!xrealHeartbeatActive)
            StartXrealHeartbeat();

        if (xrealStatusPushCoroutine != null)
        {
            xrealStatusPushQueued = true;
            return;
        }

        xrealStatusPushCoroutine = StartCoroutine(SendDashboardStatusSoonRoutine());
    }

    private void UpdateDashboardManualManipulationStatus()
    {
        if (!dashboardMonitorManipulationActive || Time.unscaledTime < nextDashboardManipulationStatusAt)
            return;

        nextDashboardManipulationStatusAt = Time.unscaledTime + 0.35f;
        SendDashboardStatusSoon();
    }

    private IEnumerator SendDashboardStatusSoonRoutine()
    {
        do
        {
            xrealStatusPushQueued = false;
            yield return null;
            yield return SendXrealStatus("/xreal/status-update");
        }
        while (xrealStatusPushQueued && !isDestroyed && isActiveAndEnabled);

        xrealStatusPushCoroutine = null;
    }

    private static string EscapeJson(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private string BuildRealtimeMonitorLayoutJson()
    {
        List<GameObject> monitors = GetVisibleDashboardMonitors();
        if (monitors.Count == 0)
            return "{\"preset\":\"live\",\"monitors\":[]}";

        monitors.Sort((a, b) => DashboardMonitorIndex(a).CompareTo(DashboardMonitorIndex(b)));
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        System.Text.StringBuilder builder = new System.Text.StringBuilder(384);
        builder.Append("{\"preset\":\"live\",\"monitors\":[");

        bool wroteAny = false;
        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            int monitorIndex = DashboardMonitorIndex(monitor);
            if (monitorIndex <= 0)
                continue;

            Vector3 anchorSpace = RuntimeLayoutAnchorSpace(monitor.transform.position, anchor);
            ScaleXR scale = monitor.GetComponent<ScaleXR>();
            int inches = scale != null ? scale.CurrentInches : 43;
            DashboardXrMonitor layoutItem = FindDashboardXrMonitor("monitor-" + monitorIndex);
            // Layout z is the pre-fit camera-space coordinate. Unity applies
            // the monitor-size depth fit when rendering, so subtract it here
            // before publishing the pose back to the dashboard. This makes a
            // dashboard round trip lossless, including after a monitor swap.
            anchorSpace.z -= DashboardDepthFitOffsetForInches(inches);
            string title = CurrentDashboardMonitorTitle(monitorIndex, monitor);

            if (wroteAny)
                builder.Append(",");

            builder.Append("{\"id\":\"monitor-");
            builder.Append(monitorIndex);
            builder.Append("\",\"x\":");
            builder.Append(anchorSpace.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"y\":");
            builder.Append(anchorSpace.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"z\":");
            builder.Append(anchorSpace.z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"inches\":");
            builder.Append(Mathf.Clamp(inches, 43, 150));
            builder.Append(",\"rotation\":");
            builder.Append((layoutItem != null ? layoutItem.rotation : 0f).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"orientation\":\"");
            builder.Append(EscapeJson(layoutItem != null && !string.IsNullOrWhiteSpace(layoutItem.orientation) ? layoutItem.orientation : "landscape"));
            builder.Append("\"");
            builder.Append(",\"title\":\"");
            builder.Append(EscapeJson(title));
            builder.Append("\"}");
            wroteAny = true;
        }

        builder.Append("]}");
        return builder.ToString();
    }

    private string CurrentDashboardMonitorTitle(int monitorIndex, GameObject monitor)
    {
        string storedTitle = StoredDashboardMonitorTitle(monitorIndex, "");
        if (!string.IsNullOrWhiteSpace(storedTitle))
            return storedTitle.Trim();

        TMP_Text title = FindMonitorTitleText(monitor);
        string visibleTitle = title != null ? (title.text ?? string.Empty).Trim() : string.Empty;
        if (!string.IsNullOrWhiteSpace(visibleTitle) &&
            !visibleTitle.StartsWith("Monitor ", StringComparison.OrdinalIgnoreCase))
        {
            return visibleTitle;
        }

        return DefaultDashboardMonitorTitle(monitorIndex);
    }

    public void CloseMonitor(GameObject monitor)
    {
        if (monitor == null)
            return;

        int monitorIndex = DashboardMonitorIndex(monitor);
        if (monitorIndex <= 0)
            return;

        if (monitorIndex == 1)
        {
            lastConnectedOne = false;
            monitorOneClosedByUser = true;
        }
        else if (monitorIndex == 2)
        {
            lastConnectedTwo = false;
            monitorTwoClosedByUser = true;
        }
        else
            dashboardExtraClosedByUser[monitorIndex] = true;

        dashboardLayoutEnabledMonitors.Remove(monitorIndex);
        dashboardTitleControlledMonitors.Remove(monitorIndex);
        dashboardManuallyPositionedMonitors.Remove(monitorIndex);
        dashboardAutoPlacedMonitors.Remove(monitorIndex);
        HxtendQrPairingClient.SetStoredFeedUrl(monitorIndex, "");
        ClearDashboardMonitorTitle(monitorIndex, monitor);
        StopDashboardMonitorAnimation(monitor);
        SetMonitorVisible(monitor, false);
        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;
        // Removing a display must close the gap immediately. The remaining
        // automatic monitors are re-slotted into the same camera-facing arc;
        // manually positioned monitors remain authoritative inside the pass.
        ApplyDashboardArcLayoutForVisibleMonitors(true);
        SendDashboardStatusSoon();
    }

    public void DashboardShowMonitor(int monitorIndex)
    {
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        ClearDashboardManualPlacement(clampedIndex);
        GameObject monitor = PrepareDashboardMonitorControl(clampedIndex, true, false);
        if (monitor == null)
            return;

        StopDashboardMonitorAnimation(monitor);
        StopFollowController(monitor);
        ApplyDashboardArcLayoutForVisibleMonitors(true);
        CaptureVisibleDashboardFreeMoveSentinels();
        SendDashboardStatusSoon();
    }

    private void ScheduleExactSwapPoseCorrection(
        GameObject first,
        Vector3 firstPosition,
        Quaternion firstRotation,
        GameObject second,
        Vector3 secondPosition,
        Quaternion secondRotation)
    {
        if (exactSwapPoseRoutine != null)
            StopCoroutine(exactSwapPoseRoutine);

        exactSwapPoseRoutine = StartCoroutine(ExactSwapPoseCorrectionRoutine(
            first,
            firstPosition,
            firstRotation,
            second,
            secondPosition,
            secondRotation));
    }

    private IEnumerator ExactSwapPoseCorrectionRoutine(
        GameObject first,
        Vector3 firstPosition,
        Quaternion firstRotation,
        GameObject second,
        Vector3 secondPosition,
        Quaternion secondRotation)
    {
        // Let parenting and MRTK interaction state settle, then write the
        // captured world poses once more. No FOV fit or layout calculation is
        // allowed to alter an explicit swap destination.
        yield return null;

        if (first != null && second != null)
        {
            StopDashboardMonitorAnimation(first);
            StopDashboardMonitorAnimation(second);
            first.transform.SetPositionAndRotation(secondPosition, secondRotation);
            second.transform.SetPositionAndRotation(firstPosition, firstRotation);
            CaptureDashboardFreeMoveSentinel(first);
            CaptureDashboardFreeMoveSentinel(second);
            SendDashboardStatusSoon();
        }

        exactSwapPoseRoutine = null;
    }

    public void RefreshMonitorLayout()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        SaveOriginalSlots();

        if (isActiveAndEnabled)
            StartCoroutine(CheckDeviceMappings());
    }

    public void ForceSyncDashboardMonitorLayout()
    {
        if (!isActiveAndEnabled)
            return;

        lastDeviceMappingsResponse = "";
        deviceMappingsStateKnown = false;
        lastMonitorLayoutSignature = "";
        lastAppliedDashboardTitles.Clear();
        lastConfiguredMonitorStreams.Clear();
        StartCoroutine(SyncDashboardMonitorLayout());
    }

    public void SetDashboardProfileId(string profileId)
    {
        selectedDashboardProfileId = string.IsNullOrWhiteSpace(profileId) ? "" : profileId.Trim();
        PersistSelectedDashboardProfileIdIfChanged();

        if (syncProfileLayoutFromDashboard && isActiveAndEnabled)
            StartCoroutine(SyncDashboardProfileLayout(false));
    }

    public void ApplyDashboardProfileLayoutNow()
    {
        if (syncProfileLayoutFromDashboard && isActiveAndEnabled)
            StartCoroutine(SyncDashboardProfileLayout(false));
    }

    public void ApplyDashboardProfileLayout(DashboardXrLayout layout, string profileId, bool forceCameraAnchor)
    {
        selectedDashboardProfileId = string.IsNullOrWhiteSpace(profileId) ? selectedDashboardProfileId : profileId.Trim();
        PersistSelectedDashboardProfileIdIfChanged();

        if (layout != null && layout.monitors != null && layout.monitors.Length > 0)
        {
            ApplyDashboardXrLayout(layout, true);
            return;
        }

        ApplyDashboardProfileLayoutNow();
    }

    public void ApplyDashboardLiveXrLayout(DashboardXrLayout layout, string profileId)
    {
        ApplyDashboardLiveXrLayout(layout, profileId, true, "");
    }

    public void ApplyDashboardLiveXrLayout(DashboardXrLayout layout, string profileId, bool forcePose)
    {
        ApplyDashboardLiveXrLayout(layout, profileId, forcePose, "");
    }

    public void ApplyDashboardLiveXrLayout(DashboardXrLayout layout, string profileId, bool forcePose, string source)
    {
        selectedDashboardProfileId = string.IsNullOrWhiteSpace(profileId) ? selectedDashboardProfileId : profileId.Trim();
        PersistSelectedDashboardProfileIdIfChanged();

        if (layout == null || layout.monitors == null)
            return;

        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        if (!runtimeLayoutAnchorCaptured)
            CaptureRuntimeLayoutAnchor(false);

        dashboardExplicitLayoutActive =
            !IsPartialDashboardPoseSource(source) &&
            !IsAutomaticDashboardArcLayout(layout);
        if (!IsPartialDashboardPoseSource(source))
            ApplyDashboardAuxiliaryPanelLayout(layout);
        ApplyDashboardXrMonitorItems(layout, false, forcePose, source);
        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;
    }

    private void PersistSelectedDashboardProfileIdIfChanged()
    {
        if (string.IsNullOrWhiteSpace(selectedDashboardProfileId))
            return;

        const string key = "SelectedDashboardProfileId";
        if (string.Equals(PlayerPrefs.GetString(key, ""), selectedDashboardProfileId, StringComparison.Ordinal))
            return;

        PlayerPrefs.SetString(key, selectedDashboardProfileId);
        PlayerPrefs.Save();
    }

    public void NotifyDashboardMonitorPoseChangedByUser(int monitorIndex)
    {
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        GameObject monitor = GetExistingDashboardMonitorObject(clampedIndex);
        if (monitor == null || !monitor.activeInHierarchy)
            return;

        MarkDashboardMonitorAsManual(clampedIndex);
        StopDashboardMonitorAnimation(monitor);
        StopFollowController(monitor);

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
        {
            scale.DisableFollowMe();
            scale.ClearPendingFit();
        }

        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;
        SendDashboardStatusSoon();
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

        // AITROL is an independent monitor. Showing it must not re-run the
        // normal monitor layout and move screens the user already placed.
        PositionAitrolWithoutReflow(true);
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
        activeDashboardXrLayout = null;
        ClearDashboardManualPlacements();
        monitorLayoutRepairPending = false;
        monitorOneClosedByUser = false;
        monitorTwoClosedByUser = false;
        aitrolManuallyPositioned = false;

        ResetRuntimeMonitorController(monitorOne);
        ResetRuntimeMonitorController(monitorTwo);
        ResetRuntimeMonitorController(aitrolSystem);
        CaptureRuntimeLayoutAnchor(true);

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
        ResetVisibleDashboardMonitorsIntoSharedArc();
        ScheduleDashboardSeparationPass();
        ResetMenuBarToStartupFov();
    }

    public void RecenterObjectsToCurrentCamera()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        StopFollowController(monitorOne);
        StopFollowController(monitorTwo);
        StopFollowController(aitrolSystem);
        StopAnim(ref animMonitorOne);
        StopAnim(ref animMonitorTwo);
        StopAnim(ref animAitrol);

        activeDashboardXrLayout = null;
        ClearDashboardManualPlacements();
        monitorLayoutRepairPending = false;
        monitorOneClosedByUser = false;
        monitorTwoClosedByUser = false;
        CaptureRuntimeLayoutAnchor(true);

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);

        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
        ScheduleDashboardSeparationPass();
        ResetMenuBarToStartupFov();
    }

    public void DashboardMoveMonitor(int monitorIndex, float dx, float dy, float dz)
    {
        GameObject monitor = PrepareDashboardMonitorControl(monitorIndex, false, true);
        if (monitor == null)
            return;

        MarkDashboardMonitorAsManual(monitorIndex);
        Quaternion layoutRotation = monitor.transform.rotation;
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
        {
            scale.PrepareForFreeMove();
            scale.MoveCameraSpace(new Vector3(dx, dy, dz));
            scale.ClearPendingFit();
        }
        else
        {
            monitor.transform.position += DashboardCameraSpaceDelta(dx, dy, dz);
        }

        // Preserve the orientation supplied by an explicit dashboard layout.
        // The directional command changes only the selected monitor's pose;
        // it must not flatten a curved/grid layout by forcing it to face the
        // camera. The automatic arc keeps its camera-facing orientation.
        if (dashboardExplicitLayoutActive)
            monitor.transform.rotation = layoutRotation;
        else
            FaceDashboardMonitorAtCamera(monitor);
        CaptureDashboardFreeMoveSentinel(monitor);
        SendDashboardStatusSoon();
    }

    private static int NextDashboardMonitorInches(int currentInches, bool grow)
    {
        int[] steps = { 43, 50, 60, 70, 80, 90, 120, 150 };
        int current = Mathf.Clamp(currentInches, steps[0], steps[steps.Length - 1]);

        if (grow)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                if (current < steps[i])
                    return steps[i];
            }
        }
        else
        {
            for (int i = steps.Length - 1; i >= 0; i--)
            {
                if (current > steps[i])
                    return steps[i];
            }
        }

        return current;
    }

    public void DashboardGrowMonitor(int monitorIndex)
    {
        GameObject monitor = PrepareDashboardMonitorControl(monitorIndex, false, true);
        if (monitor == null)
            return;

        MarkDashboardMonitorAsManual(monitorIndex);
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            scale.SetInchesPreservingPose(NextDashboardMonitorInches(scale.CurrentInches, true));

        if (scale != null)
            ApplyMonitorInchesToKnownLabels(monitor, scale.CurrentInches);
        FitDashboardMonitorToFov(monitor, dashboardExplicitLayoutActive);
        CaptureDashboardFreeMoveSentinel(monitor);
        SendDashboardStatusSoon();
    }

    public void DashboardShrinkMonitor(int monitorIndex)
    {
        GameObject monitor = PrepareDashboardMonitorControl(monitorIndex, false, true);
        if (monitor == null)
            return;

        MarkDashboardMonitorAsManual(monitorIndex);
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            scale.SetInchesPreservingPose(NextDashboardMonitorInches(scale.CurrentInches, false));

        if (scale != null)
            ApplyMonitorInchesToKnownLabels(monitor, scale.CurrentInches);
        FitDashboardMonitorToFov(monitor, dashboardExplicitLayoutActive);
        CaptureDashboardFreeMoveSentinel(monitor);
        SendDashboardStatusSoon();
    }

    public void DashboardSetMonitorInches(int monitorIndex, int inches)
    {
        GameObject monitor = PrepareDashboardMonitorControl(monitorIndex, false, true);
        if (monitor == null)
            return;

        MarkDashboardMonitorAsManual(monitorIndex);
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            scale.SetInchesPreservingPose(inches);

        ApplyMonitorInchesToKnownLabels(monitor, inches);
        FitDashboardMonitorToFov(monitor, dashboardExplicitLayoutActive);
        CaptureDashboardFreeMoveSentinel(monitor);
        SendDashboardStatusSoon();
    }

    public void DashboardResetMonitor(int monitorIndex)
    {
        ClearDashboardManualPlacement(monitorIndex);
        GameObject monitor = PrepareDashboardMonitorControl(monitorIndex, false, true);
        if (monitor == null)
            return;

        // A reset is an explicit pose command, but it must not turn the
        // current head pose into a new layout origin. The runtime anchor is
        // captured once when the experience starts and remains stable while
        // the user moves their head.
        CaptureRuntimeLayoutAnchor(false);
        // Reset is an explicit request for the canonical runtime presentation:
        // all visible monitors share one size and one camera-facing arc. This
        // also prevents monitor 1/2 from taking the legacy two-monitor path
        // while monitor 3+ takes a different automatic path.
        ResetVisibleDashboardMonitorsIntoSharedArc();
        SendDashboardStatusSoon();
    }

    private void ResetVisibleDashboardMonitorsIntoSharedArc()
    {
        if (!experienceActive)
            return;

        List<GameObject> monitors = GetVisibleDashboardMonitors();
        if (monitors.Count == 0)
            return;

        // Reset every visible controller before measuring the shared frame
        // width. This removes stale scale/follow state from extra monitors.
        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            ResetRuntimeMonitorController(monitor);
            StopDashboardMonitorAnimation(monitor);
            StopFollowController(monitor);
        }

        int sharedInches = 43;
        ScaleXR referenceScale = monitorOne != null
            ? monitorOne.GetComponent<ScaleXR>()
            : null;
        if (referenceScale == null && monitorTwo != null)
            referenceScale = monitorTwo.GetComponent<ScaleXR>();
        if (referenceScale != null)
            sharedInches = Mathf.Clamp(referenceScale.CurrentInches, 43, 150);

        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
            if (scale != null && scale.CurrentInches != sharedInches)
                scale.SetInches(sharedInches);

            ApplyMonitorInchesToKnownLabels(monitor, sharedInches);
        }

        dashboardManuallyPositionedMonitors.Clear();
        dashboardAutoPlacedMonitors.Clear();
        dashboardExplicitLayoutActive = false;
        HxtendRuntimeFeatureRestorer.SetDashboardAuxiliaryLayoutOffset(0f);
        HxtendRuntimeFeatureRestorer.ClearManualMonitorPlacements();
        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;

        // This is the only authoritative reset placement. It sorts every
        // visible monitor by index, uses the stable runtime anchor, and gives
        // every slot the same spacing/depth curve so no display sits behind
        // or on top of another one.
        ApplyDashboardArcLayoutForVisibleMonitors(true);
        CaptureVisibleDashboardFreeMoveSentinels();
    }

    public void DashboardSwapMonitors(int firstMonitorIndex, int secondMonitorIndex)
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        // Snapshot the current world poses before any preparation can touch
        // parenting, scale state, or a lazily-created runtime monitor. The
        // swap is always an exchange of the last visible poses, never of the
        // original dashboard layout positions.
        GameObject firstSnapshot = GetExistingDashboardMonitorObject(firstMonitorIndex);
        GameObject secondSnapshot = GetExistingDashboardMonitorObject(secondMonitorIndex);
        if (firstSnapshot == null || secondSnapshot == null || firstSnapshot == secondSnapshot)
            return;

        Vector3 firstPosition = firstSnapshot.transform.position;
        Quaternion firstRotation = firstSnapshot.transform.rotation;
        Vector3 secondPosition = secondSnapshot.transform.position;
        Quaternion secondRotation = secondSnapshot.transform.rotation;

        GameObject first = PrepareDashboardMonitorControl(firstMonitorIndex, false, true);
        GameObject second = PrepareDashboardMonitorControl(secondMonitorIndex, false, true);
        if (first == null || second == null || first == second)
            return;

        if (!first.activeInHierarchy || !second.activeInHierarchy)
            return;

        MarkDashboardMonitorAsManual(firstMonitorIndex);
        MarkDashboardMonitorAsManual(secondMonitorIndex);

        first.transform.SetPositionAndRotation(secondPosition, secondRotation);
        second.transform.SetPositionAndRotation(firstPosition, firstRotation);

        ScaleXR firstScaleController = first.GetComponent<ScaleXR>();
        ScaleXR secondScaleController = second.GetComponent<ScaleXR>();
        if (firstScaleController != null)
        {
            firstScaleController.PrepareForFreeMove();
            firstScaleController.ClearPendingFit();
        }
        if (secondScaleController != null)
        {
            secondScaleController.PrepareForFreeMove();
            secondScaleController.ClearPendingFit();
        }

        CaptureVisibleDashboardFreeMoveSentinels();
        ScheduleExactSwapPoseCorrection(
            first,
            firstPosition,
            firstRotation,
            second,
            secondPosition,
            secondRotation);
        SendDashboardStatusSoon();
    }

    private GameObject PrepareDashboardMonitorControl(int monitorIndex, bool makeVisible)
    {
        return PrepareDashboardMonitorControl(monitorIndex, makeVisible, false);
    }

    private GameObject PrepareDashboardMonitorControl(int monitorIndex, bool makeVisible, bool requireVisible)
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;

        GameObject monitor = requireVisible
            ? GetExistingDashboardMonitorObject(monitorIndex)
            : GetDashboardMonitorObject(monitorIndex);
        if (monitor == null)
            return null;

        if (requireVisible && !monitor.activeInHierarchy)
            return null;

        HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(
            monitor,
            monitorIndex,
            StoredDashboardMonitorTitle(monitorIndex, ""));

        StopDashboardMonitorAnimation(monitor);
        StopFollowController(monitor);
        BindDashboardFreeMoveSentinel(monitor, monitorIndex);

        if (makeVisible)
        {
            if (monitor == monitorOne)
            {
                monitorOneClosedByUser = false;
                lastConnectedOne = true;
            }
            else if (monitor == monitorTwo)
            {
                monitorTwoClosedByUser = false;
                lastConnectedTwo = true;
            }
            else
            {
                int index = DashboardMonitorIndex(monitor);
                if (index >= 3)
                    dashboardExtraClosedByUser[index] = false;
            }

            SetMonitorVisible(monitor, true);
        }

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
        {
            scale.PrepareForFreeMove();
            scale.ClearPendingFit();
            SetPrivate(scale, "targetCamera", xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main);
        }

        return monitor;
    }

    private GameObject GetExistingDashboardMonitorObject(int monitorIndex)
    {
        switch (Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount))
        {
            case 2:
                return monitorTwo;
            case 3:
            case 4:
            case 5:
            case 6:
            case 7:
            case 8:
            case 9:
            case 10:
                return FindExistingDashboardExtraMonitor(Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount));
            default:
                return monitorOne;
        }
    }

    private GameObject GetDashboardMonitorObject(int monitorIndex)
    {
        switch (Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount))
        {
            case 2:
                return monitorTwo;
            case 3:
            case 4:
            case 5:
            case 6:
            case 7:
            case 8:
            case 9:
            case 10:
                return EnsureDashboardExtraMonitor(Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount), false);
            default:
                return monitorOne;
        }
    }

    private GameObject EnsureDashboardBaseMonitor(int monitorIndex)
    {
        if (monitorIndex < 1 || monitorIndex > 2)
            return null;

        GameObject monitor = monitorIndex == 1 ? monitorOne : monitorTwo;
        if (monitor == null)
            monitor = FindObjectByNameInLoadedScenes(RuntimeMonitorObjectName(monitorIndex));

        if (monitor == null)
        {
            Camera camera = xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main;
            monitor = HxtendRuntimeMonitorFactory.Create(
                RuntimeMonitorObjectName(monitorIndex),
                StoredDashboardMonitorTitle(monitorIndex, DefaultDashboardMonitorTitle(monitorIndex)),
                "43 in",
                camera,
                this);
            monitor.transform.SetParent(EnsureRuntimeWorldRoot(), true);
        }
        else
        {
            monitor.transform.SetParent(EnsureRuntimeWorldRoot(), true);
        }

        monitor.SetActive(false);
        ConfigureRuntimeScaleController(monitor);
        BindMonitorManipulator(monitor);
        BindDashboardFreeMoveSentinel(monitor, monitorIndex);
        HideChildByName(monitor, "VoiceSelectionCanvas");
        HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(
            monitor,
            monitorIndex,
            StoredDashboardMonitorTitle(monitorIndex, DefaultDashboardMonitorTitle(monitorIndex)));

        if (monitorIndex == 1)
            monitorOne = monitor;
        else
            monitorTwo = monitor;

        return monitor;
    }

    private GameObject FindExistingDashboardExtraMonitor(int monitorIndex)
    {
        if (monitorIndex < 3 || monitorIndex > DashboardMonitorCount)
            return null;

        if (dashboardExtraMonitors.TryGetValue(monitorIndex, out GameObject monitor) && monitor != null)
            return monitor;

        return FindObjectByNameInLoadedScenes(RuntimeMonitorObjectName(monitorIndex));
    }

    private static string DefaultDashboardMonitorTitle(int monitorIndex)
    {
        return "Monitor " + Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
    }

    private static int HeaderMonitorIndex(GameObject monitor)
    {
        if (monitor == null)
            return 1;

        HxtendMonitorVoiceTarget target = monitor.GetComponent<HxtendMonitorVoiceTarget>();
        if (target != null && target.MonitorIndex > 0)
            return Mathf.Clamp(target.MonitorIndex, 1, DashboardMonitorCount);

        string name = monitor.name != null ? monitor.name.ToLowerInvariant() : string.Empty;
        if (name.Contains("monitor ten") || name.Contains("monitor_ten") || name.Contains("monitorten")) return 10;
        if (name.Contains("monitor nine") || name.Contains("monitor_nine") || name.Contains("monitornine")) return 9;
        if (name.Contains("monitor 10") || name.Contains("monitor_10") || name.Contains("monitor10")) return 10;
        if (name.Contains("monitor 9") || name.Contains("monitor_9") || name.Contains("monitor9")) return 9;
        if (name.Contains("monitor 8") || name.Contains("monitor_8") || name.Contains("monitor8")) return 8;
        if (name.Contains("monitor 7") || name.Contains("monitor_7") || name.Contains("monitor7")) return 7;
        if (name.Contains("monitor 6") || name.Contains("monitor_6") || name.Contains("monitor6")) return 6;
        if (name.Contains("monitor 5") || name.Contains("monitor_5") || name.Contains("monitor5")) return 5;
        if (name.Contains("monitor 4") || name.Contains("monitor_4") || name.Contains("monitor4")) return 4;
        if (name.Contains("monitor 3") || name.Contains("monitor_3") || name.Contains("monitor3")) return 3;
        if (name.Contains("monitor 2") || name.Contains("monitor_2") || name.Contains("monitor2")) return 2;
        return 1;
    }

    private static string RuntimeMonitorObjectName(int monitorIndex)
    {
        switch (Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount))
        {
            case 10:
                return "Monitor_Ten";
            case 9:
                return "Monitor_Nine";
            case 8:
                return "Monitor_Eight";
            case 7:
                return "Monitor_Seven";
            case 6:
                return "Monitor_Six";
            case 5:
                return "Monitor_Five";
            case 4:
                return "Monitor_Four";
            case 3:
                return "Monitor_Three";
            case 2:
                return "Monitor_Two";
            default:
                return "Monitor_One";
        }
    }

    private GameObject EnsureDashboardExtraMonitor(int monitorIndex, bool makeVisible)
    {
        if (monitorIndex < 3 || monitorIndex > DashboardMonitorCount)
            return null;

        GameObject monitor;
        if (dashboardExtraMonitors.TryGetValue(monitorIndex, out monitor) && monitor != null)
        {
            bool wasInactive = !monitor.activeSelf;
            if (makeVisible)
            {
                dashboardExtraClosedByUser[monitorIndex] = false;
                monitor.SetActive(true);
                if (wasInactive)
                    dashboardManuallyPositionedMonitors.Remove(monitorIndex);
                dashboardAutoPlacedMonitors.Add(monitorIndex);
            }

            HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(
                monitor,
                monitorIndex,
                StoredDashboardMonitorTitle(monitorIndex, ""));
            BindDashboardFreeMoveSentinel(monitor, monitorIndex);

            if (makeVisible && wasInactive && !dashboardManuallyPositionedMonitors.Contains(monitorIndex))
                ApplyDashboardArcLayoutForVisibleMonitors(true);

            return monitor;
        }

        string objectName = RuntimeMonitorObjectName(monitorIndex);
        monitor = FindObjectByNameInLoadedScenes(objectName);

        Camera camera = xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main;
        Transform parent = EnsureRuntimeWorldRoot();
        if (monitor == null)
        {
            monitor = HxtendRuntimeMonitorFactory.Create(
                objectName,
                StoredDashboardMonitorTitle(monitorIndex, string.Empty),
                "43 in",
                camera,
                this);
            monitor.transform.SetParent(parent, true);
            if (makeVisible)
                dashboardAutoPlacedMonitors.Add(monitorIndex);
            monitor.SetActive(makeVisible);
        }
        else
        {
            monitor.transform.SetParent(parent, true);
            if (makeVisible)
                monitor.SetActive(true);
        }

        HxtendMonitorVoiceTarget voiceTarget = monitor.GetComponent<HxtendMonitorVoiceTarget>();
        if (voiceTarget != null)
            SetPrivate(voiceTarget, "monitorIndex", monitorIndex);

        HxtendMonitorControls controls = monitor.GetComponent<HxtendMonitorControls>();
        if (controls != null)
        {
            SetPrivate(controls, "monitorRoot", monitor);
            SetPrivate(controls, "monitorApi", this);
        }

        ConfigureRuntimeScaleController(monitor);
        BindMonitorManipulator(monitor);
        BindDashboardFreeMoveSentinel(monitor, monitorIndex);
        HideChildByName(monitor, "VoiceSelectionCanvas");
        dashboardExtraMonitors[monitorIndex] = monitor;
        if (makeVisible && !dashboardManuallyPositionedMonitors.Contains(monitorIndex))
            ApplyDashboardArcLayoutForVisibleMonitors(true);

        return monitor;
    }

    private void PlaceDashboardMonitorInArcIfAutomatic(GameObject monitor, int monitorIndex)
    {
        if (monitor == null)
            return;

        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        if (clampedIndex < 3)
            return;

        // Re-adding a monitor starts a new automatic placement cycle. Do not
        // let a stale drag flag leave it outside the shared U layout.
        dashboardManuallyPositionedMonitors.Remove(clampedIndex);
        HxtendRuntimeFeatureRestorer.ClearManualMonitorPlacement(clampedIndex);

        StopDashboardMonitorAnimation(monitor);
        StopFollowController(monitor);
        ApplyDashboardArcLayoutForVisibleMonitors(true);
        dashboardAutoPlacedMonitors.Add(clampedIndex);
    }

    private void MarkDashboardMonitorAsManual(int monitorIndex)
    {
        // A manual command changes only the selected monitor. Keep an explicit
        // dashboard layout authoritative so a later sync cannot re-arc every monitor.
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        dashboardManuallyPositionedMonitors.Add(clampedIndex);
        dashboardAutoPlacedMonitors.Remove(clampedIndex);
        HxtendRuntimeFeatureRestorer.MarkMonitorManuallyPositioned(clampedIndex);
        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;
    }

    public void RegisterDashboardMonitorManualPose(int monitorIndex)
    {
        // Preserve the active layout while recording the selected monitor's pose.
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        dashboardManuallyPositionedMonitors.Add(clampedIndex);
        dashboardAutoPlacedMonitors.Remove(clampedIndex);
        HxtendRuntimeFeatureRestorer.MarkMonitorManuallyPositioned(clampedIndex);
        activeDashboardXrLayout = null;
        monitorLayoutRepairPending = false;
    }

    private void ClearDashboardManualPlacement(int monitorIndex)
    {
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        dashboardManuallyPositionedMonitors.Remove(clampedIndex);
        dashboardAutoPlacedMonitors.Remove(clampedIndex);
        HxtendRuntimeFeatureRestorer.ClearManualMonitorPlacement(clampedIndex);
    }

    private void ClearDashboardManualPlacements()
    {
        dashboardManuallyPositionedMonitors.Clear();
        dashboardAutoPlacedMonitors.Clear();
        HxtendRuntimeFeatureRestorer.ClearManualMonitorPlacements();
    }

    private int DashboardMonitorIndex(GameObject monitor)
    {
        if (monitor == null)
            return 0;

        if (monitor == monitorOne)
            return 1;

        if (monitor == monitorTwo)
            return 2;

        foreach (KeyValuePair<int, GameObject> pair in dashboardExtraMonitors)
        {
            if (pair.Value == monitor)
                return pair.Key;
        }

        HxtendMonitorVoiceTarget target = monitor.GetComponent<HxtendMonitorVoiceTarget>();
        return target != null ? Mathf.Clamp(target.MonitorIndex, 1, DashboardMonitorCount) : 0;
    }

    private void StopDashboardMonitorAnimation(GameObject monitor)
    {
        if (monitor == monitorOne)
            StopAnim(ref animMonitorOne);
        else if (monitor == monitorTwo)
            StopAnim(ref animMonitorTwo);
        else if (monitor == aitrolSystem)
            StopAnim(ref animAitrol);
        else
        {
            int index = DashboardMonitorIndex(monitor);
            if (index >= 3 && dashboardExtraAnimations.TryGetValue(index, out Coroutine routine) && routine != null)
            {
                StopCoroutine(routine);
                dashboardExtraAnimations[index] = null;
            }
        }
    }

    private Vector3 DashboardCameraSpaceDelta(float dx, float dy, float dz)
    {
        ResolveRuntimeCamera();
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
            return new Vector3(dx, dy, dz);

        Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        return right * dx + Vector3.up * dy + forward * dz;
    }

    private void FitDashboardMonitorToFov(GameObject monitor, bool preserveRotation = false)
    {
        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        int inches = scale != null ? scale.CurrentInches : 43;
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        Quaternion originalRotation = monitor != null ? monitor.transform.rotation : Quaternion.identity;
        if (monitor != null && anchor != null)
        {
            Vector3 local = RuntimeLayoutAnchorSpace(monitor.transform.position, anchor);
            float requiredDepth = 3.04f + Mathf.Clamp01(DashboardInchesScaleMultiplier(inches) - 1f) * 1.34f;
            if (local.z < requiredDepth)
            {
                local.z = requiredDepth;
                monitor.transform.position = RuntimeLayoutAnchorWorld(local, anchor);
            }
        }

        if (preserveRotation)
            monitor.transform.rotation = originalRotation;
        else
            FaceDashboardMonitorAtCamera(monitor);
        CaptureDashboardFreeMoveSentinel(monitor, 0.2f);
    }

    private void FaceDashboardMonitorAtCamera(GameObject monitor)
    {
        if (monitor == null)
            return;

        ResolveRuntimeCamera();
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
        {
            monitor.transform.rotation = GetFinalRotation(monitor.transform.position, monitor.transform.rotation);
            return;
        }

        Vector3 direction = monitor.transform.position - anchor.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);

        if (direction.sqrMagnitude < 0.0001f)
            return;

        monitor.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private void SeparateDashboardRuntimeMonitors(bool allowManualMonitors = false)
    {
        if (!experienceActive)
            return;

        List<GameObject> visibleMonitors = GetVisibleDashboardMonitors();
        if (visibleMonitors.Count > 2)
        {
            // Manual poses remain the source of truth. A size change is the
            // one exception: it may add only the minimum horizontal clearance
            // needed to keep larger frames from intersecting.
            EnforceVisibleMonitorSpacing(visibleMonitors, allowManualMonitors);
            return;
        }

        if (allowManualMonitors)
            EnforceVisibleMonitorSpacing(visibleMonitors, true);
        else
            SnapOverlappingMonitorsIfNeeded();
    }

    private List<GameObject> GetVisibleDashboardMonitors()
    {
        List<GameObject> monitors = new List<GameObject>(DashboardMonitorCount);
        AddVisibleDashboardMonitor(monitors, monitorOne);
        AddVisibleDashboardMonitor(monitors, monitorTwo);
        for (int monitorIndex = 3; monitorIndex <= DashboardMonitorCount; monitorIndex++)
            AddVisibleDashboardMonitor(monitors, FindExistingDashboardExtraMonitor(monitorIndex));
        return monitors;
    }

    private void AddVisibleDashboardMonitor(List<GameObject> monitors, GameObject monitor)
    {
        if (monitor == null || !monitor.activeInHierarchy || monitors.Contains(monitor))
            return;

        int monitorIndex = DashboardMonitorIndex(monitor);
        if (monitorIndex > 0 && HasActiveDashboardMonitorFeed(monitorIndex) && !HasMonitorReceivedImage(monitor))
            return;

        if (monitorIndex == 1 &&
            !lastConnectedOne &&
            !HasActiveDashboardMonitorFeed(1))
        {
            return;
        }

        if (monitorIndex == 2 &&
            !lastConnectedTwo &&
            !HasActiveDashboardMonitorFeed(2))
        {
            return;
        }

        if (monitorIndex >= 3 &&
            !HasActiveDashboardMonitorFeed(monitorIndex))
        {
            return;
        }

        monitors.Add(monitor);
    }

    private bool DashboardMonitorCanAcceptDashboardLayout(int monitorIndex)
    {
        if (monitorIndex < 1 || monitorIndex > DashboardMonitorCount)
            return false;

        GameObject existing = monitorIndex >= 3
            ? FindExistingDashboardExtraMonitor(monitorIndex)
            : GetExistingDashboardMonitorObject(monitorIndex);
        if (monitorIndex == 1 && lastConnectedOne)
            return true;

        if (monitorIndex == 2 && lastConnectedTwo)
            return true;

        return HasActiveDashboardMonitorFeed(monitorIndex);
    }

    private static int FixedDashboardMonitorPort(int monitorIndex)
    {
        if (monitorIndex == 1)
            return 8001;
        if (monitorIndex == 2)
            return 8002;
        return 0;
    }

    private static bool HasUsableStoredDashboardFeed(int monitorIndex)
    {
        string storedFeed = HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
        if (string.IsNullOrWhiteSpace(storedFeed))
            return false;

        int fixedPort = FixedDashboardMonitorPort(monitorIndex);
        return fixedPort <= 0 || !IsLegacyFixedMonitorFeedUrl(storedFeed, fixedPort);
    }

    private bool HasActiveDashboardMonitorFeed(int monitorIndex)
    {
        return dashboardLayoutEnabledMonitors.Contains(Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount)) &&
               HasUsableStoredDashboardFeed(monitorIndex);
    }

    private static bool IsFixedBaseMonitor(int monitorIndex)
    {
        return monitorIndex == 1 || monitorIndex == 2;
    }

    private void ApplyDashboardArcLayoutForVisibleMonitors(bool immediate)
    {
        if (!experienceActive || dashboardExplicitLayoutActive)
            return;

        ClearStaleDashboardManualPlacements();
        CaptureRuntimeLayoutAnchor(false);
        List<GameObject> monitors = GetVisibleDashboardMonitors();
        if (monitors.Count == 0)
            return;

        monitors.Sort((a, b) => DashboardMonitorIndex(a).CompareTo(DashboardMonitorIndex(b)));
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        float largestHalfWidth = DashboardArcLargestHalfWidth(monitors, anchor);
        float spacing = Mathf.Max(DashboardArcMinimumSpacing, largestHalfWidth * 2f + DashboardArcMonitorGap);
        float centerOffset = (monitors.Count - 1) * 0.5f;

        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            int monitorIndex = DashboardMonitorIndex(monitor);
            if (dashboardManuallyPositionedMonitors.Contains(monitorIndex))
            {
                StopDashboardMonitorAnimation(monitor);
                StopFollowController(monitor);
                CaptureDashboardFreeMoveSentinel(monitor, 0.25f);
                continue;
            }

            float slot = i - centerOffset;
            float x = slot * spacing;
            // Keep every bezel on the same horizontal datum. The arc is
            // expressed by X plus camera-relative depth; changing Y per slot
            // makes one monitor visibly float above its neighbors.
            float y = DashboardArcVertical;
            float z = DashboardArcDepth(slot, largestHalfWidth);
            Vector3 position = DashboardArcWorldPosition(x, y, z);
            Quaternion rotation = GetFinalRotation(position, Quaternion.identity);

            if (immediate)
                monitor.transform.SetPositionAndRotation(position, rotation);
            else
                AnimateDashboardMonitor(monitor, position, rotation);

            FaceDashboardMonitorAtCamera(monitor);
            dashboardAutoPlacedMonitors.Add(monitorIndex);
            CaptureDashboardFreeMoveSentinel(monitor, immediate ? 0.25f : Mathf.Max(0.25f, moveDuration + 0.1f));
        }

        // The slot spacing is the source of truth for the automatic U. Running
        // the projected-width pass here a second time widens the arc every time
        // a monitor is added and can push the outer screens away from the camera.
        // Collision separation remains available for explicit size/swap actions.
        if (aitrolVisibleRequested)
            AlignAitrolWithDashboardArc(monitors, anchor, immediate);
    }

    private void AlignAitrolWithDashboardArc(List<GameObject> monitors, Transform anchor, bool immediate)
    {
        if (!aitrolVisibleRequested || monitors == null)
            return;

        EnsureAitrolSystem();
        if (aitrolSystem == null)
            return;

        if (aitrolManuallyPositioned && aitrolSystem.activeInHierarchy)
        {
            StopAnim(ref animAitrol);
            FaceDashboardMonitorAtCamera(aitrolSystem);
            return;
        }

        // The dashboard arc is authoritative for dashboard monitors. Do not
        // include AITROL in this measurement or its appearance would widen
        // and move every existing monitor.
        float largestHalfWidth = DashboardArcLargestHalfWidth(monitors, anchor);
        float spacing = Mathf.Max(DashboardArcMinimumSpacing, largestHalfWidth * 2f + DashboardArcMonitorGap);

        // AITROL is a separate dashboard action, but it occupies the next
        // camera-facing slot instead of falling below the monitor arc.
        float slot = monitors.Count * 0.5f;
        Vector3 position = DashboardArcWorldPosition(
            slot * spacing,
            DashboardArcVertical,
            DashboardArcDepth(slot, largestHalfWidth));
        position += (anchor != null ? anchor.right : runtimeLayoutAnchorRight) * AitrolRightOffset;
        Quaternion rotation = GetFinalRotation(position, Quaternion.identity);

        if (immediate)
        {
            StopAnim(ref animAitrol);
            aitrolSystem.transform.SetPositionAndRotation(position, rotation);
        }
        else
        {
            AnimateAitrolIfRequested(position);
        }

        FaceDashboardMonitorAtCamera(aitrolSystem);
    }

    private void PositionAitrolWithoutReflow(bool immediate)
    {
        if (!aitrolVisibleRequested)
        {
            StopAnim(ref animAitrol);
            return;
        }

        EnsureAitrolSystem();
        if (aitrolSystem == null)
            return;

        if (aitrolManuallyPositioned && aitrolSystem.activeInHierarchy)
        {
            StopAnim(ref animAitrol);
            FaceDashboardMonitorAtCamera(aitrolSystem);
            return;
        }

        CaptureRuntimeLayoutAnchor(false);
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        List<GameObject> monitors = GetVisibleDashboardMonitors();

        if (!dashboardExplicitLayoutActive)
        {
            AlignAitrolWithDashboardArc(monitors, anchor, immediate);
            return;
        }

        // An explicit dashboard layout owns every dashboard monitor pose.
        // Place AITROL beside the rightmost current pose and never rewrite
        // those poses just because this auxiliary monitor was shown.
        if (!immediate && aitrolSystem.activeInHierarchy)
            return;

        Vector3 targetPosition;
        if (monitors.Count == 0)
        {
            targetPosition = DashboardArcWorldPosition(0f, DashboardArcVertical, DashboardArcCenterDepth);
            targetPosition += (anchor != null ? anchor.right : runtimeLayoutAnchorRight) * AitrolRightOffset;
        }
        else
        {
            GameObject rightmostMonitor = null;
            Vector3 rightmostSpace = Vector3.zero;
            float rightmostEdge = float.NegativeInfinity;
            for (int i = 0; i < monitors.Count; i++)
            {
                GameObject monitor = monitors[i];
                if (monitor == null)
                    continue;

                Vector3 monitorSpace = RuntimeLayoutAnchorSpace(monitor.transform.position, anchor);
                float monitorEdge = monitorSpace.x + ProjectedHalfWidthOnLayoutRight(monitor, anchor);
                if (rightmostMonitor == null || monitorEdge > rightmostEdge)
                {
                    rightmostMonitor = monitor;
                    rightmostSpace = monitorSpace;
                    rightmostEdge = monitorEdge;
                }
            }

            if (rightmostMonitor == null)
            {
                targetPosition = DashboardArcWorldPosition(0f, DashboardArcVertical, DashboardArcCenterDepth);
                targetPosition += (anchor != null ? anchor.right : runtimeLayoutAnchorRight) * AitrolRightOffset;
            }
            else
            {
                float aitrolHalfWidth = DashboardArcMonitorHalfWidth(aitrolSystem);
                float gap = Mathf.Max(0.22f, DashboardArcMonitorGap * 0.72f);
                float targetX = rightmostEdge + gap + aitrolHalfWidth + AitrolRightOffset;
                targetPosition = RuntimeLayoutAnchorWorld(
                    new Vector3(targetX, rightmostSpace.y, rightmostSpace.z),
                    anchor);
            }
        }

        Quaternion targetRotation = GetFinalRotation(targetPosition, Quaternion.identity);
        if (immediate)
        {
            StopAnim(ref animAitrol);
            aitrolSystem.transform.SetPositionAndRotation(targetPosition, targetRotation);
        }
        else
        {
            AnimateAitrolIfRequested(targetPosition);
        }

        FaceDashboardMonitorAtCamera(aitrolSystem);
    }

    private static void ApplyDashboardAuxiliaryPanelLayout(DashboardXrLayout layout)
    {
        if (layout == null || IsAutomaticDashboardArcLayout(layout) || layout.monitors == null)
        {
            HxtendRuntimeFeatureRestorer.SetDashboardAuxiliaryLayoutOffset(0f);
            return;
        }

        float minimumY = float.PositiveInfinity;
        for (int i = 0; i < layout.monitors.Length; i++)
        {
            DashboardXrMonitor monitor = layout.monitors[i];
            if (monitor != null)
                minimumY = Mathf.Min(minimumY, monitor.y);
        }

        // Presets with a lower row need more clearance below the monitors.
        // Keep the menu in its normal FOV for single-row and arc presets.
        float offset = minimumY < -0.05f ? -0.34f : 0f;
        HxtendRuntimeFeatureRestorer.SetDashboardAuxiliaryLayoutOffset(offset);
    }

    private void ClearStaleDashboardManualPlacements()
    {
        if (dashboardManuallyPositionedMonitors.Count == 0)
            return;

        List<int> stale = null;
        foreach (int index in dashboardManuallyPositionedMonitors)
        {
            GameObject monitor = GetExistingDashboardMonitorObject(index);
            if (monitor != null && monitor.activeInHierarchy)
                continue;

            if (stale == null)
                stale = new List<int>();
            stale.Add(index);
        }

        if (stale == null)
            return;

        for (int i = 0; i < stale.Count; i++)
            dashboardManuallyPositionedMonitors.Remove(stale[i]);
    }

    private void PlaceDashboardMonitorInArcSlot(GameObject monitor, int monitorIndex, int totalSlots)
    {
        if (monitor == null)
            return;

        CaptureRuntimeLayoutAnchor(false);
        List<GameObject> visibleMonitors = GetVisibleDashboardMonitors();
        if (!visibleMonitors.Contains(monitor))
            visibleMonitors.Add(monitor);

        visibleMonitors.Sort((a, b) => DashboardMonitorIndex(a).CompareTo(DashboardMonitorIndex(b)));
        int slotIndex = Mathf.Max(0, visibleMonitors.IndexOf(monitor));
        int slotCount = Mathf.Max(1, visibleMonitors.Count);
        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        float largestHalfWidth = DashboardArcLargestHalfWidth(visibleMonitors, anchor);
            float spacing = Mathf.Max(DashboardArcMinimumSpacing, largestHalfWidth * 2f + DashboardArcMonitorGap);
        float slot = slotIndex - (slotCount - 1) * 0.5f;
        Vector3 position = DashboardArcWorldPosition(
            slot * spacing,
            DashboardArcVertical,
            DashboardArcDepth(slot, largestHalfWidth));
        monitor.transform.SetPositionAndRotation(position, GetFinalRotation(position, Quaternion.identity));
        CaptureDashboardFreeMoveSentinel(monitor, 0.25f);
    }

    private float DashboardArcSpacing(List<GameObject> monitors, Transform anchor)
    {
        if (monitors == null || monitors.Count <= 1)
            return 0f;

        float largestHalfWidth = DashboardArcLargestHalfWidth(monitors, anchor);
        return Mathf.Max(DashboardArcMinimumSpacing, largestHalfWidth * 2f + DashboardArcMonitorGap);
    }

    private float DashboardArcLargestHalfWidth(List<GameObject> monitors, Transform anchor)
    {
        float largestHalfWidth = DashboardArcBaseHalfWidth;
        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            if (monitor != null)
            {
                largestHalfWidth = Mathf.Max(
                    largestHalfWidth,
                    DashboardArcMonitorHalfWidth(monitor));
            }
        }

        return largestHalfWidth;
    }

    private static float DashboardArcMonitorHalfWidth(GameObject monitor)
    {
        if (monitor == null)
            return DashboardArcBaseHalfWidth;

        float sizeMultiplier = 1f;
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            sizeMultiplier = Mathf.Max(sizeMultiplier, scale.CurrentInchesScaleMultiplier);

        float rootScale = Mathf.Abs(monitor.transform.localScale.x);
        if (rootScale > 0.0001f)
            sizeMultiplier = Mathf.Max(sizeMultiplier, rootScale / DashboardArcReferenceRootScale);

        return DashboardArcBaseHalfWidth * sizeMultiplier;
    }

    private static float DashboardArcDepth(float slot, float largestHalfWidth)
    {
        // Keep the center closest to the camera and push both sides back. The
        // angular guard keeps the complete U in front of the camera instead of
        // turning the outer monitors into off-screen pointer cards.
        float distanceFromCenter = Mathf.Abs(slot);
        float sizeDepthOffset = Mathf.Max(0f, largestHalfWidth - 0.52f) * 1.55f;
        return DashboardArcCenterDepth +
               distanceFromCenter * DashboardArcDepthCurve +
               slot * slot * 0.015f +
               sizeDepthOffset;
    }

    private Vector3 DashboardArcWorldPosition(float x, float y, float z)
    {
        if (runtimeLayoutAnchorCaptured)
            return RuntimeLayoutAnchorWorld(new Vector3(x, y, z), xrCamera);

        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if (anchor == null)
            return RuntimeLayoutAnchorWorld(new Vector3(x, y, z), xrCamera);

        // The fallback is only used before the runtime anchor is available.
        return anchor.position +
               anchor.right * x +
               anchor.up * y +
               anchor.forward * z;
    }

    private void AnimateDashboardMonitor(GameObject monitor, Vector3 position, Quaternion rotation)
    {
        if (monitor == null)
            return;

        if (monitor == monitorOne)
            AnimateToSlot(monitorOne, position, rotation, ref animMonitorOne);
        else if (monitor == monitorTwo)
            AnimateToSlot(monitorTwo, position, rotation, ref animMonitorTwo);
        else
        {
            int index = DashboardMonitorIndex(monitor);
            if (index >= 3)
            {
                Coroutine routine = null;
                dashboardExtraAnimations.TryGetValue(index, out routine);
                if (routine != null)
                    StopCoroutine(routine);

                routine = StartCoroutine(AnimateTransform(monitor.transform, position, rotation, moveDuration));
                dashboardExtraAnimations[index] = routine;
            }
        }
    }

    private void EnforceVisibleMonitorSpacing(List<GameObject> monitors, bool allowManualMonitors)
    {
        if (monitors == null || monitors.Count < 2)
            return;

        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        monitors.Sort((a, b) =>
            RuntimeLayoutAnchorSpace(a.transform.position, anchor).x.CompareTo(
                RuntimeLayoutAnchorSpace(b.transform.position, anchor).x));

        // Keep a visible physical gap after dashboard poses, swaps and size
        // changes. This pass never replaces the selected pose; it only pushes
        // intersecting frames apart along the camera's horizontal axis.
        float minPadding = Mathf.Clamp(monitorSnapPadding, 0.12f, 0.18f);
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 1; i < monitors.Count; i++)
            {
                GameObject left = monitors[i - 1];
                GameObject right = monitors[i];
                if (!allowManualMonitors &&
                    (dashboardManuallyPositionedMonitors.Contains(DashboardMonitorIndex(left)) ||
                     dashboardManuallyPositionedMonitors.Contains(DashboardMonitorIndex(right))))
                {
                    continue;
                }

                Vector3 leftSpace = RuntimeLayoutAnchorSpace(left.transform.position, anchor);
                Vector3 rightSpace = RuntimeLayoutAnchorSpace(right.transform.position, anchor);
                float required = ProjectedHalfWidthOnLayoutRight(left, anchor) +
                                 ProjectedHalfWidthOnLayoutRight(right, anchor) +
                                 minPadding;
                float current = rightSpace.x - leftSpace.x;
                if (current >= required)
                    continue;

                float push = (required - current) * 0.5f;
                leftSpace.x -= push;
                rightSpace.x += push;
                left.transform.position = RuntimeLayoutAnchorWorld(leftSpace, anchor);
                right.transform.position = RuntimeLayoutAnchorWorld(rightSpace, anchor);
                FaceDashboardMonitorAtCamera(left);
                FaceDashboardMonitorAtCamera(right);
                CaptureDashboardFreeMoveSentinel(left, 0.2f);
                CaptureDashboardFreeMoveSentinel(right, 0.2f);
            }
        }
    }

    private void ScheduleDashboardSeparationPass()
    {
        if (!isActiveAndEnabled || !experienceActive)
            return;

        StartCoroutine(DashboardSeparationPassRoutine());
    }

    private IEnumerator DashboardSeparationPassRoutine()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.06f, moveDuration + 0.05f));
        SeparateDashboardRuntimeMonitors();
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
        UpdateDashboardManualManipulationStatus();
        RepairAitrolVisibilityIfNeeded();
        UpdateWaitingOverlayVisuals();

        if (experienceActive && Time.unscaledTime >= nextMonitorImagePresentationRefreshAt)
        {
            nextMonitorImagePresentationRefreshAt = Time.unscaledTime + 0.5f;
            RefreshMonitorImagePresentation();
        }
    }

    private void RefreshMonitorImagePresentation()
    {
        bool keepMonitorOneActive =
            (HasActiveDashboardMonitorFeed(1) || lastConnectedOne) && !monitorOneClosedByUser;
        bool keepMonitorTwoActive =
            (HasActiveDashboardMonitorFeed(2) || lastConnectedTwo) && !monitorTwoClosedByUser;

        if (monitorOne != null && monitorOne.activeSelf != keepMonitorOneActive)
            SetMonitorVisible(monitorOne, keepMonitorOneActive);
        if (monitorTwo != null && monitorTwo.activeSelf != keepMonitorTwoActive)
            SetMonitorVisible(monitorTwo, keepMonitorTwoActive);

        bool monitorOneHasImage = keepMonitorOneActive && HasMonitorReceivedImage(monitorOne);
        bool monitorTwoHasImage = keepMonitorTwoActive && HasMonitorReceivedImage(monitorTwo);
        SetMonitorImageVisuals(monitorOne, monitorOneHasImage);
        SetMonitorImageVisuals(monitorTwo, monitorTwoHasImage);

        LayoutMode imageLayout = monitorOneHasImage
            ? (monitorTwoHasImage ? LayoutMode.BothNormal : LayoutMode.OnlyOneNormal)
            : (monitorTwoHasImage ? LayoutMode.OnlyTwoAsOne : LayoutMode.None);

        if (imageLayout != monitorImagePresentationMode)
        {
            monitorImagePresentationMode = imageLayout;
            if (imageLayout == LayoutMode.None)
            {
                StopAnim(ref animMonitorOne);
                StopAnim(ref animMonitorTwo);
            }
            else
            {
                SaveOriginalSlots();
                ApplyLayoutPositions(imageLayout, false);
                if (!dashboardExplicitLayoutActive)
                    ApplyDashboardArcLayoutForVisibleMonitors(true);
            }
        }

        SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
    }

    private bool HasMonitorReceivedImage(GameObject monitor)
    {
        if (monitor == null)
            return false;

        HxtendBeamMjpegStreamView[] mjpegViews = monitor.GetComponentsInChildren<HxtendBeamMjpegStreamView>(true);
        for (int i = 0; i < mjpegViews.Length; i++)
        {
            HxtendBeamMjpegStreamView view = mjpegViews[i];
            if (view != null && view.isActiveAndEnabled && view.HasRecentFrame)
                return true;
        }

        HxtendVlcStreamView[] vlcViews = monitor.GetComponentsInChildren<HxtendVlcStreamView>(true);
        for (int i = 0; i < vlcViews.Length; i++)
        {
            HxtendVlcStreamView view = vlcViews[i];
            if (view != null && view.isActiveAndEnabled && view.HasReceivedFrame)
                return true;
        }

        HxtendRtspVideoPlayerStreamView[] rtspViews = monitor.GetComponentsInChildren<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
        {
            HxtendRtspVideoPlayerStreamView view = rtspViews[i];
            if (view != null && view.isActiveAndEnabled && view.HasReceivedFrame)
                return true;
        }

        HxtendWhepVideoStreamView[] whepViews = monitor.GetComponentsInChildren<HxtendWhepVideoStreamView>(true);
        for (int i = 0; i < whepViews.Length; i++)
        {
            HxtendWhepVideoStreamView view = whepViews[i];
            if (view != null && view.isActiveAndEnabled && view.HasRecentFrame)
                return true;
        }

        return false;
    }

    private void SetMonitorImageVisuals(GameObject monitor, bool hasImage)
    {
        if (monitor == null)
            return;

        int stateKey = monitor.GetInstanceID();
        if (!monitorImageVisualStates.TryGetValue(stateKey, out MonitorImageVisualState state))
        {
            state = new MonitorImageVisualState();
            monitorImageVisualStates[stateKey] = state;
        }

        if (hasImage)
        {
            if (state.IsHidden)
            {
                foreach (KeyValuePair<Renderer, bool> entry in state.RendererEnabledStates)
                {
                    if (entry.Key == null)
                        continue;

                    bool enabled = entry.Value;
                    if (IsMonitorStreamRenderer(entry.Key, monitor) &&
                        !IsNativeAndroidStreamRenderer(entry.Key, monitor))
                    {
                        enabled = true;
                    }

                    entry.Key.enabled = enabled;
                }

                foreach (KeyValuePair<Canvas, bool> entry in state.CanvasEnabledStates)
                {
                    if (entry.Key != null)
                        entry.Key.enabled = entry.Value;
                }

                state.RendererEnabledStates.Clear();
                state.CanvasEnabledStates.Clear();
                state.IsHidden = false;
            }

            SetMonitorStreamsPresentationVisible(monitor, true);
            return;
        }

        Renderer[] renderers = monitor.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            if (!state.RendererEnabledStates.ContainsKey(renderer))
                state.RendererEnabledStates.Add(renderer, renderer.enabled);
            renderer.enabled = false;
        }

        Canvas[] canvases = monitor.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null)
                continue;

            if (!state.CanvasEnabledStates.ContainsKey(canvas))
                state.CanvasEnabledStates.Add(canvas, canvas.enabled);
            canvas.enabled = false;
        }

        state.IsHidden = true;
        SetMonitorStreamsPresentationVisible(monitor, false);
    }

    private static bool IsMonitorStreamRenderer(Renderer renderer, GameObject monitor)
    {
        if (renderer == null || monitor == null)
            return false;

        HxtendBeamMjpegStreamView[] mjpegViews = monitor.GetComponentsInChildren<HxtendBeamMjpegStreamView>(true);
        for (int i = 0; i < mjpegViews.Length; i++)
            if (mjpegViews[i] != null && mjpegViews[i].TargetRenderer == renderer)
                return true;

        HxtendRtspVideoPlayerStreamView[] rtspViews = monitor.GetComponentsInChildren<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
            if (rtspViews[i] != null && rtspViews[i].TargetRenderer == renderer)
                return true;

        HxtendWhepVideoStreamView[] whepViews = monitor.GetComponentsInChildren<HxtendWhepVideoStreamView>(true);
        for (int i = 0; i < whepViews.Length; i++)
            if (whepViews[i] != null && whepViews[i].TargetRenderer == renderer)
                return true;

        return false;
    }

    private static bool IsNativeAndroidStreamRenderer(Renderer renderer, GameObject monitor)
    {
        if (renderer == null || monitor == null)
            return false;

        HxtendRtspVideoPlayerStreamView[] rtspViews = monitor.GetComponentsInChildren<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
            if (rtspViews[i] != null && rtspViews[i].TargetRenderer == renderer && rtspViews[i].UsesNativeAndroidSurface)
                return true;

        return false;
    }

    private static void SetMonitorStreamsPresentationVisible(GameObject monitor, bool visible)
    {
        if (monitor == null)
            return;

        HxtendBeamMjpegStreamView[] mjpegViews = monitor.GetComponentsInChildren<HxtendBeamMjpegStreamView>(true);
        for (int i = 0; i < mjpegViews.Length; i++)
            if (mjpegViews[i] != null)
                mjpegViews[i].SetPresentationVisible(visible);

        HxtendRtspVideoPlayerStreamView[] rtspViews = monitor.GetComponentsInChildren<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
            if (rtspViews[i] != null)
                rtspViews[i].SetPresentationVisible(visible);

        HxtendWhepVideoStreamView[] whepViews = monitor.GetComponentsInChildren<HxtendWhepVideoStreamView>(true);
        for (int i = 0; i < whepViews.Length; i++)
            if (whepViews[i] != null)
                whepViews[i].SetPresentationVisible(visible);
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
                ReconnectionDelayMax = 5000,
                Transport = SocketIOClient.Transport.TransportProtocol.WebSocket
            });

            socket.OnConnected += (sender, e) =>
            {
                EnqueueMainThread(() =>
                {
                    Log("Socket conectado al servidor.");
                    runtimeSocketRegistered = false;
                    SendRuntimeSocketRegistration();
                    StartCoroutine(CheckDeviceMappings());
                });
            };

            socket.OnDisconnected += (sender, reason) =>
            {
                EnqueueMainThread(() =>
                {
                    runtimeSocketRegistered = false;
                    LogWarning("Socket desconectado: " + reason);
                });
            };

            socket.On("runtime_register_ack", response =>
            {
                EnqueueMainThread(() => runtimeSocketRegistered = true);
            });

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

            socket.On("scene-control-command", response =>
            {
                string commandJson = response != null && response.Count > 0
                    ? response.GetValue().GetRawText()
                    : "";
                EnqueueMainThread(() =>
                {
                    HxtendRuntimeCommandDashboardBridge bridge =
                        FindObjectOfType<HxtendRuntimeCommandDashboardBridge>(true);
                    if (bridge != null)
                        bridge.ReceiveRealtimeCommand(commandJson);
                });
            });

            socket.Connect();
        }
        catch (Exception ex)
        {
            Debug.LogError("[MRTK3MonitorMappingController] Error conectando Socket.IO: " + ex.Message);
        }
    }

    private void SendRuntimeSocketRegistration()
    {
        if (socket == null || !socket.Connected)
            return;

        string deviceId = HxtendXrealDeviceProfile.ResolveDeviceId(SystemInfo.deviceUniqueIdentifier);
        string runtimeSocketId = HxtendXrealDeviceProfile.ResolveSocketId(SystemInfo.deviceUniqueIdentifier);
        string deviceName = HxtendXrealDeviceProfile.ResolveDeviceName(
            string.IsNullOrWhiteSpace(SystemInfo.deviceName) ? "HXTEND Glasses" : SystemInfo.deviceName);
        string payload = "{\"deviceId\":\"" + EscapeJson(deviceId) +
                         "\",\"targetDeviceId\":\"" + EscapeJson(deviceId) +
                         "\",\"socketId\":\"" + EscapeJson(runtimeSocketId) +
                         "\",\"deviceName\":\"" + EscapeJson(deviceName) + "\"}";
        socket.EmitStringAsJSON("runtime_register", payload);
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

    private IEnumerator AutoSyncDashboardMonitorLayout()
    {
        yield return new WaitForSeconds(0.7f);

        while (!isDestroyed)
        {
            yield return SyncDashboardMonitorLayout();
            // Live map/control poses arrive through scene-control. This poll is
            // only the low-frequency profile/title fallback and must not compete
            // with stream decoding on the main thread.
            yield return new WaitForSeconds(Mathf.Clamp(monitorLayoutPollingInterval, 3f, 10f));
        }
    }

    private IEnumerator SyncMonitorProcedures()
    {
        List<string> urls = ResolveMonitorProceduresApiUrls();
        if (urls.Count == 0)
            yield break;

        string lastError = "";
        for (int i = 0; i < urls.Count; i++)
        {
            string url = urls[i];
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 5;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    ApplyMonitorProcedures(request.downloadHandler.text);
                    yield break;
                }

                lastError = request.error;
            }
        }

        LogWarning("Monitor procedure sync failed: " + lastError);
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

    private List<string> ResolveMonitorProceduresApiUrls()
    {
        return ResolveDashboardApiUrls(monitorProceduresApiUrl, "/api/hxtend/monitor-procedures");
    }

    private IEnumerator SyncDashboardMonitorLayout()
    {
        List<string> urls = ResolveMonitorLayoutApiUrls();
        if (urls.Count == 0)
            yield break;

        string lastError = "";
        for (int i = 0; i < urls.Count; i++)
        {
            string url = urls[i];
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 2;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    lastSuccessfulMonitorLayoutApiUrl = url;
                    ApplyDashboardMonitorLayout(request.downloadHandler.text);
                    yield break;
                }

                lastError = request.error;
            }
        }

        LogWarning("Dashboard monitor layout sync failed: " + lastError);
    }

    private string ResolveMonitorLayoutApiUrl()
    {
        if (!string.IsNullOrWhiteSpace(monitorLayoutApiUrl))
            return monitorLayoutApiUrl;

        string baseUrl = ResolveDashboardBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        return baseUrl.TrimEnd('/') + "/api/hxtend/monitor-layout";
    }

    private List<string> ResolveMonitorLayoutApiUrls()
    {
        return ResolveDashboardApiUrls(monitorLayoutApiUrl, "/api/hxtend/monitor-layout");
    }

    private List<string> ResolveDashboardApiUrls(string explicitUrl, string apiPath)
    {
        List<string> urls = new List<string>();
        string safePath = string.IsNullOrWhiteSpace(apiPath) ? "" : apiPath.Trim();
        if (!safePath.StartsWith("/", StringComparison.Ordinal))
            safePath = "/" + safePath;

#if UNITY_EDITOR
        if (includeLocalhostRealtimeInEditor)
            AddUniqueUrl(urls, "http://127.0.0.1:" + DashboardWebPort + safePath);
#endif

        if (!string.IsNullOrWhiteSpace(explicitUrl))
            AddUniqueUrl(urls, explicitUrl.Trim());

        string baseUrl = ResolveDashboardBaseUrl();
        if (!string.IsNullOrWhiteSpace(baseUrl))
            AddUniqueUrl(urls, NormalizeDashboardWebBaseUrl(baseUrl).TrimEnd('/') + safePath);

        AddDashboardApiUrlFromNetworkSource(urls, xrealStatusApiUrl, safePath);
        AddDashboardApiUrlFromNetworkSource(urls, mappingsApiUrl, safePath);
        AddDashboardApiUrlFromNetworkSource(urls, socketServerUrl, safePath);

        if (additionalRealtimeHosts != null)
        {
            for (int i = 0; i < additionalRealtimeHosts.Length; i++)
                AddDashboardApiUrlFromHost(urls, additionalRealtimeHosts[i], safePath);
        }

        return urls;
    }

    private void AddDashboardApiUrlFromNetworkSource(List<string> urls, string source, string safePath)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;

        try
        {
            Uri uri = new Uri(source.Trim());
            int port = uri.IsDefaultPort ? realtimeServerPort : uri.Port;
            AddUniqueUrl(urls, uri.Scheme + "://" + uri.Host + ":" + DashboardWebPort + safePath);
            AddUniqueUrl(urls, uri.Scheme + "://" + uri.Host + ":" + port + safePath);
        }
        catch
        {
        }
    }

    private void AddDashboardApiUrlFromHost(List<string> urls, string host, string safePath)
    {
        if (string.IsNullOrWhiteSpace(host))
            return;

        string value = host.Trim();
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            AddDashboardApiUrlFromNetworkSource(urls, value, safePath);
            return;
        }

        value = value.TrimEnd('/');
        if (value.Contains(":"))
        {
            AddUniqueUrl(urls, "http://" + value + safePath);
            int colon = value.LastIndexOf(':');
            if (colon > 0)
                AddUniqueUrl(urls, "http://" + value.Substring(0, colon) + ":" + DashboardWebPort + safePath);
        }
        else
        {
            AddUniqueUrl(urls, "http://" + value + ":" + DashboardWebPort + safePath);
            AddUniqueUrl(urls, "http://" + value + ":" + realtimeServerPort + safePath);
        }
    }

    private void ApplyDashboardMonitorLayout(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            DashboardMonitorLayoutResponse response = JsonUtility.FromJson<DashboardMonitorLayoutResponse>(json);
            if (response == null || response.layout == null || response.layout.Length == 0)
                return;

            UpdateDashboardLayoutEnabledMonitors(response.layout);
            UpdateDashboardMonitorSourceStatuses(response.layout);

            string signature = "";
            bool newlyVisibleDashboardMonitor = false;
            for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
            {
                DashboardMonitorLayoutItem item = FindMonitorLayoutItem(response.layout, "monitor-" + monitorIndex);
                string url = ResolveUnityFeedUrl(item, 8000 + monitorIndex);
                string title = item != null && item.title != null ? item.title.Trim() : "";
                int sourceStatus = item != null ? item.sourceStatus : 0;
                signature += monitorIndex + "|" + (item != null && item.enabled ? "1" : "0") + "|" + sourceStatus + "|" + title + "|" + url + ";";
            }

            if (string.Equals(signature, lastMonitorLayoutSignature, StringComparison.Ordinal))
            {
                // The image/waiting state is refreshed by Update. Reapplying all
                // stream surfaces on every fallback poll needlessly scans the
                // entire monitor hierarchy and can stall the XR main thread.
                return;
            }

            lastMonitorLayoutSignature = signature;
            for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
            {
                DashboardMonitorLayoutItem item = FindMonitorLayoutItem(response.layout, "monitor-" + monitorIndex);
                string url = ResolveUnityFeedUrl(item, 8000 + monitorIndex);
                string title = item != null && item.title != null ? item.title.Trim() : "";
                if (item == null || !item.enabled || string.IsNullOrWhiteSpace(url))
                {
                    dashboardTitleControlledMonitors.Remove(monitorIndex);
                    HideDashboardMonitorWithoutFeed(monitorIndex);
                    continue;
                }

                GameObject monitor = GetDashboardMonitorObject(monitorIndex);
                if (monitor == null && monitorIndex <= 2)
                    monitor = EnsureDashboardBaseMonitor(monitorIndex);
                if (monitor == null)
                    continue;

                if (item != null)
                {
                    dashboardTitleControlledMonitors.Add(monitorIndex);
                    SetDashboardMonitorTitle(monitorIndex, monitor, title);
                }

                HxtendQrPairingClient.SetStoredFeedUrl(monitorIndex, url);
                ConfigureMonitorStreamUrl(monitor, url);
                if (IsFixedBaseMonitor(monitorIndex))
                    SetMonitorVisible(monitor, true);
                if (monitorIndex >= 3)
                {
                    bool wasVisible = monitor.activeInHierarchy;
                    dashboardExtraClosedByUser[monitorIndex] = false;
                    SetMonitorVisible(monitor, true);
                    if (!wasVisible)
                    {
                        PlaceDashboardMonitorInArcIfAutomatic(monitor, monitorIndex);
                        newlyVisibleDashboardMonitor = true;
                    }
                }
            }

            if (newlyVisibleDashboardMonitor)
                ApplyDashboardArcLayoutForVisibleMonitors(true);

            RefreshDashboardMonitorStreams(response.layout);
            RefreshWaitingStateForDashboardMonitors();
        }
        catch (Exception ex)
        {
            LogWarning("Could not parse dashboard monitor layout: " + ex.Message);
        }
    }

    private void UpdateDashboardLayoutEnabledMonitors(DashboardMonitorLayoutItem[] layout)
    {
        dashboardLayoutEnabledMonitors.Clear();
        if (layout == null)
            return;

        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            DashboardMonitorLayoutItem item = FindMonitorLayoutItem(layout, "monitor-" + monitorIndex);
            string url = ResolveUnityFeedUrl(item, 8000 + monitorIndex);
            if (item != null && item.enabled &&
                !string.IsNullOrWhiteSpace(url))
                dashboardLayoutEnabledMonitors.Add(monitorIndex);
        }
    }

    private void UpdateDashboardMonitorSourceStatuses(DashboardMonitorLayoutItem[] layout)
    {
        dashboardMonitorSourceStatuses.Clear();
        if (layout == null)
            return;

        dashboardMonitorSourceStatusesKnown = true;

        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            DashboardMonitorLayoutItem item = FindMonitorLayoutItem(layout, "monitor-" + monitorIndex);
            if (item != null)
                dashboardMonitorSourceStatuses[monitorIndex] = item.sourceStatus;
        }
    }

    private void RefreshDashboardMonitorTitles(DashboardMonitorLayoutItem[] layout)
    {
        if (layout == null)
            return;

        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            DashboardMonitorLayoutItem item = FindMonitorLayoutItem(layout, "monitor-" + monitorIndex);
            if (item == null || (!IsFixedBaseMonitor(monitorIndex) && !item.enabled))
                continue;

            if (!DashboardMonitorCanAcceptDashboardLayout(monitorIndex))
                continue;

            dashboardTitleControlledMonitors.Add(monitorIndex);

            GameObject monitor = monitorIndex >= 3
                ? FindExistingDashboardExtraMonitor(monitorIndex)
                : GetExistingDashboardMonitorObject(monitorIndex);

            if (monitor != null)
                SetDashboardMonitorTitle(monitorIndex, monitor, item.title ?? "");
        }
    }

    private DashboardMonitorLayoutItem FindMonitorLayoutItem(DashboardMonitorLayoutItem[] layout, string monitorId)
    {
        if (layout == null || string.IsNullOrWhiteSpace(monitorId))
            return null;

        for (int i = 0; i < layout.Length; i++)
        {
            DashboardMonitorLayoutItem item = layout[i];
            if (item != null && DashboardMonitorIdsMatch(item.id, monitorId))
                return item;
        }

        return null;
    }

    private static bool DashboardMonitorIdsMatch(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
            return false;

        string a = NormalizeDashboardMonitorId(first);
        string b = NormalizeDashboardMonitorId(second);
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            return true;

        return DashboardMonitorIdNumber(a) == DashboardMonitorIdNumber(b) &&
               DashboardMonitorIdNumber(a) > 0;
    }

    private static string NormalizeDashboardMonitorId(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? ""
            : value.Trim().Replace("_", "-").ToLowerInvariant();
    }

    private static int DashboardMonitorIdNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        int number = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c < '0' || c > '9')
                continue;

            number = number * 10 + (c - '0');
        }

        return number;
    }

    private void RefreshDashboardMonitorStreams(DashboardMonitorLayoutItem[] layout)
    {
        if (layout == null)
            return;

        bool hasActiveDashboardMonitor = false;
        bool needsInitialArcPlacement = false;
        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            DashboardMonitorLayoutItem item = FindMonitorLayoutItem(layout, "monitor-" + monitorIndex);
            string url = ResolveUnityFeedUrl(item, 8000 + monitorIndex);

            if (string.IsNullOrWhiteSpace(url))
            {
                dashboardTitleControlledMonitors.Remove(monitorIndex);
                HideDashboardMonitorWithoutFeed(monitorIndex);
                continue;
            }

            GameObject monitor = GetDashboardMonitorObject(monitorIndex);
            if (monitor == null && monitorIndex <= 2)
                monitor = EnsureDashboardBaseMonitor(monitorIndex);
            if (monitor == null)
                continue;

            if (item != null)
            {
                string title = item.title != null ? item.title.Trim() : "";
                dashboardTitleControlledMonitors.Add(monitorIndex);
                SetDashboardMonitorTitle(monitorIndex, monitor, title);
            }

            if (!string.Equals(HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, ""), url, StringComparison.Ordinal))
                HxtendQrPairingClient.SetStoredFeedUrl(monitorIndex, url);
            ConfigureMonitorStreamUrl(monitor, url);

            if (monitorIndex == 1)
            {
                lastConnectedOne = true;
                monitorOneClosedByUser = false;
                SetMonitorVisible(monitor, true);
            }
            else if (monitorIndex == 2)
            {
                lastConnectedTwo = true;
                monitorTwoClosedByUser = false;
                SetMonitorVisible(monitor, true);
            }

            if (monitorIndex >= 3)
            {
                bool wasVisible = monitor.activeInHierarchy;
                dashboardExtraClosedByUser[monitorIndex] = false;
                SetMonitorVisible(monitor, true);
                if (!wasVisible)
                {
                    PlaceDashboardMonitorInArcIfAutomatic(monitor, monitorIndex);
                }
            }

            hasActiveDashboardMonitor = true;
            int activeMonitorIndex = DashboardMonitorIndex(monitor);
            if (activeMonitorIndex > 0 &&
                !dashboardManuallyPositionedMonitors.Contains(activeMonitorIndex) &&
                !dashboardAutoPlacedMonitors.Contains(activeMonitorIndex))
            {
                needsInitialArcPlacement = true;
            }
        }

        if (hasActiveDashboardMonitor)
        {
            // Stream/title refreshes happen repeatedly. Only the first
            // placement of a newly visible automatic monitor may touch its
            // transform; later polls must leave the runtime scene static.
            if (needsInitialArcPlacement)
                ApplyDashboardArcLayoutForVisibleMonitors(true);

            SendDashboardStatusSoon();

            SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
        }
    }

    private string ResolveUnityFeedUrl(DashboardMonitorLayoutItem item, int fixedMonitorPort)
    {
        if (item == null || !item.enabled)
            return "";

        // Keep enabled base monitors visible while the publisher is starting.
        // The stream surface can show its waiting frame until a live image arrives.


        if (!string.IsNullOrWhiteSpace(item.rtspUrl))
        {
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
            if (UseMjpegForDashboardMonitor(fixedMonitorPort) &&
                HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(item.unityUrl, out string configuredMjpegUrl))
                return NormalizeRuntimeDashboardStreamUrl(configuredMjpegUrl);
#endif
            return BuildDashboardMonitorStreamUrl(item, fixedMonitorPort, null);
        }

        string[] explicitUrls = { item.unityUrl, item.feedUrl };
        for (int i = 0; i < explicitUrls.Length; i++)
        {
            string candidate = explicitUrls[i] == null ? "" : explicitUrls[i].Trim();
            if (string.IsNullOrWhiteSpace(candidate) || IsLegacyDashboardFeedUrl(candidate))
                continue;

            if (candidate.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
                return BuildDashboardMonitorStreamUrl(item, fixedMonitorPort, candidate);

            if (TryConvertTeradekWebUrlToRtsp(candidate, out string webRtspUrl))
                return BuildDashboardMonitorStreamUrl(item, fixedMonitorPort, webRtspUrl);

            // The dashboard's relay is HTTP by design. Accept only an
            // explicit URL, never a sourcePort fallback or a legacy /feed URL.
            if (candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                // Monitor 1/2 sources are MJPEG only at the camera server.
                // The dashboard PC republishes them as low-latency H.264 RTSP
                // so Android decodes with MediaCodec instead of Unity/JPEG.
                if (fixedMonitorPort >= 8001 && fixedMonitorPort <= 8002)
                    return BuildDashboardMonitorStreamUrl(item, fixedMonitorPort, null);
#endif
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
                if (UseMjpegForDashboardMonitor(fixedMonitorPort) &&
                    HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(candidate, out string dashboardMjpegUrl))
                    return NormalizeRuntimeDashboardStreamUrl(dashboardMjpegUrl);
#endif
                return NormalizeRuntimeDashboardStreamUrl(candidate);
            }
        }

        return "";
    }

    private string BuildDashboardMonitorStreamUrl(
        DashboardMonitorLayoutItem item,
        int fixedMonitorPort,
        string rtspUrlOverride)
    {
        string rtspRelayUrl = BuildDashboardRtspRelayUrl(item, fixedMonitorPort, rtspUrlOverride);
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
        if (UseMjpegForDashboardMonitor(fixedMonitorPort) &&
            HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(rtspRelayUrl, out string dashboardMjpegUrl))
            return NormalizeRuntimeDashboardStreamUrl(dashboardMjpegUrl);
#endif
        return rtspRelayUrl;
    }

    private static bool UseMjpegForDashboardMonitor(int fixedMonitorPort)
    {
#if UNITY_EDITOR
        int monitorNumber = fixedMonitorPort - 8000;
        return monitorNumber >= 3 && monitorNumber <= 10;
#else
        return false;
#endif
    }

    private static bool IsLegacyDashboardFeedUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        string normalized = url.Trim();
        for (int port = 8001; port <= 8010; port++)
        {
            if (normalized.IndexOf("/api/hxtend/feed?port=" + port, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        // Direct :8001/feed and :8002/feed URLs are now the active sources for
        // the first two monitors, so they must not be classified as legacy.
        return false;
    }

    private static bool IsLegacyFixedMonitorFeedUrl(string url, int fixedMonitorPort)
    {
        if (string.IsNullOrWhiteSpace(url) || fixedMonitorPort <= 0)
            return false;

        string normalized = url.Trim();
        return normalized.IndexOf("/api/hxtend/feed?port=" + fixedMonitorPort,
                                 StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void HideDashboardMonitorWithoutFeed(int monitorIndex)
    {
        if (monitorIndex < 1 || monitorIndex > DashboardMonitorCount)
            return;

        GameObject monitor = monitorIndex >= 3
            ? FindExistingDashboardExtraMonitor(monitorIndex)
            : GetExistingDashboardMonitorObject(monitorIndex);

        if (monitorIndex == 1)
        {
            lastConnectedOne = false;
            monitorOneClosedByUser = true;
        }
        else if (monitorIndex == 2)
        {
            lastConnectedTwo = false;
            monitorTwoClosedByUser = true;
        }
        else
        {
            dashboardExtraClosedByUser[monitorIndex] = true;
        }

        HxtendQrPairingClient.SetStoredFeedUrl(monitorIndex, "");
        dashboardLayoutEnabledMonitors.Remove(monitorIndex);
        dashboardTitleControlledMonitors.Remove(monitorIndex);
        dashboardManuallyPositionedMonitors.Remove(monitorIndex);
        dashboardAutoPlacedMonitors.Remove(monitorIndex);
        if (monitor != null)
        {
            ClearDashboardMonitorTitle(monitorIndex, monitor);
            StopDashboardMonitorAnimation(monitor);
            SetMonitorVisible(monitor, false);
        }

        ApplyDashboardArcLayoutForVisibleMonitors(true);
    }

    private string BuildDashboardRtspRelayUrl(DashboardMonitorLayoutItem item, int fixedMonitorPort)
    {
        return BuildDashboardRtspRelayUrl(item, fixedMonitorPort, null);
    }

    private string BuildDashboardRtspRelayUrl(
        DashboardMonitorLayoutItem item,
        int fixedMonitorPort,
        string rtspUrlOverride)
    {
        if (item == null || fixedMonitorPort < 8001 || fixedMonitorPort > 8010)
            return "";

        // The relay is consumed by the glasses, so it must never use the
        // editor-only loopback address. Localhost remains available for API
        // polling, but video URLs must use the reachable dashboard host.
        string baseUrl = ResolveDashboardBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = ExtractDashboardBaseUrl(lastSuccessfulMonitorLayoutApiUrl);
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = ExtractDashboardBaseUrl(item.unityUrl);

        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        baseUrl = NormalizeRuntimeDashboardStreamUrl(NormalizeDashboardWebBaseUrl(baseUrl));

        string monitorId = string.IsNullOrWhiteSpace(item.id)
            ? "monitor-" + (fixedMonitorPort - 8000)
            : item.id.Trim();

        // The glasses consume the dedicated H.264 RTSP output published by
        // MediaMTX on Windows. Android's native player can select RTP/UDP and
        // fall back to RTSP/TCP, while the server keeps the camera-side
        // connection and NVENC transcode private.
        string host;
        try
        {
            Uri dashboardUri = new Uri(baseUrl);
            host = dashboardUri.Host;
        }
        catch
        {
            host = "";
        }

        if (string.IsNullOrWhiteSpace(host))
            return "";

        string formattedHost = host.IndexOf(':') >= 0 ? "[" + host + "]" : host;
        int monitorNumber = fixedMonitorPort - 8000;
        if (monitorNumber < 1 || monitorNumber > 6)
            monitorNumber = GetMonitorNumberFromId(monitorId);

        return "rtsp://" + formattedHost + ":8554/monitor-" + monitorNumber;
    }

    private static int GetMonitorNumberFromId(string monitorId)
    {
        if (string.IsNullOrWhiteSpace(monitorId))
            return 0;

        int separator = monitorId.LastIndexOf('-');
        if (separator < 0 || separator >= monitorId.Length - 1)
            return 0;

        return int.TryParse(monitorId.Substring(separator + 1), out int number) ? number : 0;
    }

    private static bool TryConvertTeradekWebUrlToRtsp(string value, out string rtspUrl)
    {
        rtspUrl = "";
        if (string.IsNullOrWhiteSpace(value) ||
            !value.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            Uri uri = new Uri(value.Trim());
            bool isRootPath = string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/";
            bool isDefaultHttpPort = uri.IsDefaultPort || uri.Port == 80 || uri.Port == 443;
            if (!isRootPath || !isDefaultHttpPort || string.IsNullOrWhiteSpace(uri.Host))
                return false;

            rtspUrl = "rtsp://" + uri.Host + ":554/stream";
            return true;
        }
        catch
        {
            return false;
        }
    }

private string NormalizeRuntimeDashboardStreamUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "";

        try
        {
            Uri source = new Uri(url.Trim());
            bool usesLegacyServerHost =
                string.Equals(source.Host, "192.168.8.221", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(source.Host, "192.168.8.22", StringComparison.OrdinalIgnoreCase);
            bool needsReachableHost = IsLoopbackDashboardHost(source.Host) || usesLegacyServerHost;
            if (!needsReachableHost)
                return url.Trim();

            string reachableBase = dashboardBaseUrl;
            if (string.IsNullOrWhiteSpace(reachableBase) || IsLoopbackDashboardUrl(reachableBase))
            {
                reachableBase = "";
                if (additionalRealtimeHosts != null)
                {
                    for (int i = 0; i < additionalRealtimeHosts.Length; i++)
                    {
                        string host = additionalRealtimeHosts[i];
                        if (string.IsNullOrWhiteSpace(host))
                            continue;

                        string candidate = host.Trim();
                        if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                            !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            candidate = "http://" + candidate;

                        if (!IsLoopbackDashboardUrl(candidate))
                        {
                            reachableBase = candidate;
                            break;
                        }
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(reachableBase) || IsLoopbackDashboardUrl(reachableBase))
                return url.Trim();

            Uri reachable = new Uri(NormalizeDashboardWebBaseUrl(reachableBase));
            UriBuilder builder = new UriBuilder(source)
            {
                Host = reachable.Host
            };
            return builder.Uri.ToString();
        }
        catch
        {
            return url.Trim();
        }
    }

    private static bool IsLoopbackDashboardUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return true;

        try
        {
            return IsLoopbackDashboardHost(new Uri(url.Trim()).Host);
        }
        catch
        {
            return true;
        }
    }

    private static bool IsLoopbackDashboardHost(string host)
    {
        string normalized = (host ?? "").Trim().ToLowerInvariant();
        return normalized == "localhost" ||
               normalized == "127.0.0.1" ||
               normalized == "::1" ||
               normalized == "0.0.0.0";
    }

    private static string NormalizeDashboardWebBaseUrl(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        try
        {
            Uri uri = new Uri(baseUrl.Trim());
            UriBuilder builder = new UriBuilder(uri)
            {
                Port = DashboardWebPort,
                Path = string.Empty,
                Query = string.Empty,
                Fragment = string.Empty
            };
            return builder.Uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }
        catch
        {
            return baseUrl.Trim().TrimEnd('/');
        }
    }

    private static string ExtractDashboardBaseUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "";

        string trimmed = url.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        try
        {
            Uri uri = new Uri(trimmed);
            return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }
        catch
        {
            return "";
        }
    }

    private void RefreshWaitingStateForDashboardMonitors()
    {
        if (!experienceActive)
            return;

        SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
    }

    private bool HasAnyDashboardMonitorVisible()
    {
        if (IsMonitorVisibleInScene(monitorOne) && HasMonitorReceivedImage(monitorOne))
            return true;

        if (IsMonitorVisibleInScene(monitorTwo) && HasMonitorReceivedImage(monitorTwo))
            return true;

        foreach (GameObject monitor in dashboardExtraMonitors.Values)
        {
            if (IsMonitorVisibleInScene(monitor) && HasMonitorReceivedImage(monitor))
                return true;
        }

        for (int monitorIndex = 3; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            GameObject monitor = FindExistingDashboardExtraMonitor(monitorIndex);
            if (IsMonitorVisibleInScene(monitor) && HasMonitorReceivedImage(monitor))
                return true;
        }

        return false;
    }

    private void ConfigureMonitorStreamUrl(GameObject monitor, string url)
    {
        if (monitor == null || string.IsNullOrWhiteSpace(url))
            return;

        int monitorIndex = DashboardMonitorIndex(monitor);
        url = ResolvePlatformDashboardStreamUrl(monitorIndex, url);
        bool alreadyConfigured = monitorIndex > 0 &&
            lastConfiguredMonitorStreams.TryGetValue(monitorIndex, out string previousUrl) &&
            string.Equals(previousUrl, url, StringComparison.Ordinal);
        bool hasStreamSurface = monitor.GetComponentInChildren<HxtendBeamMjpegStreamView>(true) != null ||
            monitor.GetComponentInChildren<HxtendRtspVideoPlayerStreamView>(true) != null ||
            monitor.GetComponentInChildren<HxtendWhepVideoStreamView>(true) != null;
        if (alreadyConfigured && hasStreamSurface)
            return;

        if (monitorIndex > 0)
            lastConfiguredMonitorStreams[monitorIndex] = url;

        Log("Applying stream to " + monitor.name + ": " + url);
        HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(monitor.transform, monitor.name, url, RuntimeWebViewWidth, RuntimeWebViewHeight);
        SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
    }

    private IEnumerator SyncDashboardProfileLayout(bool forceCameraAnchor)
    {
        string profileId = !string.IsNullOrWhiteSpace(selectedDashboardProfileId)
            ? selectedDashboardProfileId
            : PlayerPrefs.GetString("SelectedDashboardProfileId", string.Empty);

        if (string.IsNullOrWhiteSpace(profileId))
            yield break;

        string url = ResolveDashboardProfileConfigApiUrl(profileId);
        if (string.IsNullOrWhiteSpace(url))
            yield break;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 4;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                LogWarning("Dashboard profile layout sync failed: " + request.error);
                yield break;
            }

            ApplyDashboardProfileConfig(request.downloadHandler.text, forceCameraAnchor);
        }
    }

    private string ResolveDashboardProfileConfigApiUrl(string profileId)
    {
        if (!string.IsNullOrWhiteSpace(dashboardProfileConfigApiUrl))
            return dashboardProfileConfigApiUrl.Replace("{user_id}", UnityWebRequest.EscapeURL(profileId));

        string baseUrl = ResolveDashboardBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        return baseUrl.TrimEnd('/') + "/api/user/dashboard-config?userId=" + UnityWebRequest.EscapeURL(profileId);
    }

    private void ApplyDashboardProfileConfig(string json, bool forceCameraAnchor)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            DashboardProfileConfigResponse response = JsonUtility.FromJson<DashboardProfileConfigResponse>(json);
            if (response == null || response.config == null || response.config.xrLayout == null)
                return;

            ApplyDashboardXrLayout(response.config.xrLayout, forceCameraAnchor);
        }
        catch (Exception ex)
        {
            LogWarning("Could not parse dashboard profile layout: " + ex.Message);
        }
    }

    private void ApplyDashboardXrLayout(DashboardXrLayout layout, bool forceCameraAnchor)
    {
        if (layout == null || layout.monitors == null || layout.monitors.Length == 0)
            return;

        activeDashboardXrLayout = layout;
        dashboardExplicitLayoutActive = !IsAutomaticDashboardArcLayout(layout);
        ApplyDashboardAuxiliaryPanelLayout(layout);

        if (string.Equals(layout.preset, "stacked", StringComparison.OrdinalIgnoreCase))
            selectedMonitorLayout = MonitorLayout.LayoutTwo;
        else
            selectedMonitorLayout = MonitorLayout.LayoutOne;

        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        if (!runtimeLayoutAnchorCaptured)
            CaptureRuntimeLayoutAnchor(false);

        if (ApplyDashboardXrMonitorItems(layout, true, forceCameraAnchor, "dashboard_layout"))
            return;

        ApplyDashboardMonitorSize(monitorOne, FindDashboardXrMonitor("monitor-1"));
        ApplyDashboardMonitorSize(monitorTwo, FindDashboardXrMonitor("monitor-2"));

        bool connectedOne = lastConnectedOne;
        bool connectedTwo = lastConnectedTwo;
        ResolveEffectiveConnections(ref connectedOne, ref connectedTwo);
        ApplyMonitorLayoutAnimated(connectedOne, connectedTwo, true);
    }

	    private bool ApplyDashboardXrMonitorItems(DashboardXrLayout layout, bool animate, bool forcePose, string source = "")
	    {
	        if (!experienceActive || layout == null || layout.monitors == null)
	            return false;

	        bool allowPartialPoseUpdate = IsPartialDashboardPoseSource(source);
	        bool hiddenInactiveFeeds = allowPartialPoseUpdate
	            ? false
	            : HideDashboardMonitorsWithoutActiveFeeds();
	        HashSet<int> requestedMonitorIndices = new HashSet<int>();
	        for (int i = 0; i < layout.monitors.Length; i++)
	        {
            int requestedIndex = DashboardMonitorIdToIndex(layout.monitors[i] != null ? layout.monitors[i].id : null);
            if (requestedIndex > 0)
                requestedMonitorIndices.Add(requestedIndex);
        }

        int currentlyVisibleCount = CountActiveDashboardMonitors();
        bool explicitLayoutApply = string.Equals(source, "dashboard_layout", StringComparison.OrdinalIgnoreCase);
        bool hasExtraMonitorItem = false;
        for (int i = 0; i < layout.monitors.Length; i++)
        {
            int requestedIndex = DashboardMonitorIdToIndex(layout.monitors[i] != null ? layout.monitors[i].id : null);
            if (requestedIndex >= 3)
            {
                hasExtraMonitorItem = true;
                break;
            }
        }
        bool automaticArcLayout = IsAutomaticDashboardArcLayout(layout) ||
            (!explicitLayoutApply && !allowPartialPoseUpdate && hasExtraMonitorItem);
        if (explicitLayoutApply && automaticArcLayout)
        {
            string automaticPreset = layout.preset ?? string.Empty;
            bool resetAutomaticArc = forcePose ||
                !string.Equals(lastAutomaticDashboardArcPreset, automaticPreset, StringComparison.OrdinalIgnoreCase);
            if (resetAutomaticArc)
            {
                dashboardManuallyPositionedMonitors.Clear();
                lastAutomaticDashboardArcPreset = automaticPreset;
            }
        }
        bool liveManualPoseCommand = forcePose && allowPartialPoseUpdate;
        bool exactSwapPoseCommand = liveManualPoseCommand &&
            layout.monitors.Length == 2 &&
            string.Equals(source, "dashboard_map", StringComparison.OrdinalIgnoreCase);
        // A map/control event carries the authoritative camera-space pose. Do
        // not run the automatic U pass afterward or it immediately erases the
        // position the user just selected on the dashboard.
        if (liveManualPoseCommand)
            automaticArcLayout = false;
        bool partialPoseUpdate = forcePose &&
            allowPartialPoseUpdate &&
            layout.monitors.Length > 0 &&
            layout.monitors.Length < currentlyVisibleCount;
        bool hiddenMissingMonitors = forcePose &&
            !allowPartialPoseUpdate &&
            !partialPoseUpdate &&
            HideDashboardMonitorsMissingFromLiveLayout(requestedMonitorIndices);

	        if (layout.monitors.Length == 0)
	        {
	            if (hiddenMissingMonitors || hiddenInactiveFeeds)
	                SendDashboardStatusSoon();
	            return hiddenMissingMonitors || hiddenInactiveFeeds;
	        }

        bool appliedAny = false;
        for (int i = 0; i < layout.monitors.Length; i++)
        {
            DashboardXrMonitor item = layout.monitors[i];
            int monitorIndex = DashboardMonitorIdToIndex(item != null ? item.id : null);
            if (monitorIndex <= 0)
                continue;

            GameObject monitor = monitorIndex >= 3
                ? FindExistingDashboardExtraMonitor(monitorIndex)
                : GetExistingDashboardMonitorObject(monitorIndex);
            bool explicitDashboardItem = allowPartialPoseUpdate ||
                HasActiveDashboardMonitorFeed(monitorIndex) ||
                (item != null &&
                 !string.IsNullOrWhiteSpace(item.title) &&
                 !string.Equals(
                     item.title.Trim(),
                     DefaultDashboardMonitorTitle(monitorIndex),
                     StringComparison.OrdinalIgnoreCase));
            if (monitor == null && monitorIndex >= 3)
            {
                string storedFeed = HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
                if (!string.IsNullOrWhiteSpace(storedFeed) || explicitDashboardItem)
                    monitor = EnsureDashboardExtraMonitor(monitorIndex, true);
            }

            if (monitor == null)
                continue;

            bool canUseActivePoseMonitor = allowPartialPoseUpdate && monitor.activeInHierarchy;
            if (!DashboardMonitorCanAcceptDashboardLayout(monitorIndex) &&
                !canUseActivePoseMonitor &&
                !explicitDashboardItem)
            {
                HideDashboardMonitorWithoutFeed(monitorIndex);
                continue;
            }

            if (forcePose && !monitor.activeInHierarchy)
                continue;

            if (monitorIndex >= 3 &&
                !monitor.activeSelf &&
                string.IsNullOrWhiteSpace(HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "")) &&
                !explicitDashboardItem)
            {
                continue;
            }

            bool wasInactiveBeforeActivation = !monitor.activeSelf;
            if (wasInactiveBeforeActivation)
            {
                SetMonitorVisible(monitor, true);
                dashboardManuallyPositionedMonitors.Remove(monitorIndex);
            }

            bool preserveManualPose = dashboardManuallyPositionedMonitors.Contains(monitorIndex) &&
                !liveManualPoseCommand &&
                (!explicitLayoutApply || automaticArcLayout);
            if (forcePose)
            {
                if (liveManualPoseCommand)
                {
                    MarkDashboardMonitorAsManual(monitorIndex);
                }
                else if ((explicitLayoutApply && !automaticArcLayout) || !preserveManualPose)
                {
                    if (explicitLayoutApply && !automaticArcLayout)
                        ClearDashboardManualPlacement(monitorIndex);
                    dashboardAutoPlacedMonitors.Add(monitorIndex);
                }
            }
            else if (!preserveManualPose)
            {
                dashboardAutoPlacedMonitors.Add(monitorIndex);
            }

            monitorLayoutRepairPending = false;

            dashboardTitleControlledMonitors.Add(monitorIndex);

            if (!preserveManualPose)
                StopDashboardMonitorAnimation(monitor);

            StopFollowController(monitor);
            ApplyDashboardMonitorSize(monitor, item);
            string dashboardTitle = !string.IsNullOrWhiteSpace(item.title)
                ? item.title.Trim()
                : StoredDashboardMonitorTitle(monitorIndex, DefaultDashboardMonitorTitle(monitorIndex));
            SetDashboardMonitorTitle(monitorIndex, monitor, dashboardTitle);

            Vector3 position = CameraRelativePosition(item.x, item.y, item.z + DashboardDepthFitOffset(item));
            Quaternion rotation = GetDashboardMonitorRotation(position, item);

            if (exactSwapPoseCommand)
            {
                // The dashboard already exchanged the two camera-space poses.
                // Apply the complete destination pose without a facing or
                // separation pass. Each monitor keeps its own size.
                ScaleXR exactPoseScale = monitor.GetComponent<ScaleXR>();
                if (exactPoseScale != null)
                {
                    exactPoseScale.PrepareForFreeMove();
                    exactPoseScale.ClearPendingFit();
                }
                monitor.transform.SetPositionAndRotation(position, rotation);
            }
            else if (!preserveManualPose && !automaticArcLayout)
            {
                if (animate)
                    AnimateDashboardMonitor(monitor, position, rotation);
                else
                    monitor.transform.SetPositionAndRotation(position, rotation);
            }

            if (!exactSwapPoseCommand && !preserveManualPose)
                monitor.transform.rotation = rotation;
            CaptureDashboardFreeMoveSentinel(monitor, animate ? Mathf.Max(0.25f, moveDuration + 0.1f) : 0.2f);
            appliedAny = true;
        }

        if (automaticArcLayout)
            ApplyDashboardArcLayoutForVisibleMonitors(!animate);

	        if (appliedAny || hiddenMissingMonitors || hiddenInactiveFeeds)
	            SendDashboardStatusSoon();

	        return appliedAny || hiddenMissingMonitors || hiddenInactiveFeeds;
	    }

    private static bool IsPartialDashboardPoseSource(string source)
    {
        return string.Equals(source, "dashboard_map", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(source, "dashboard_controls", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAutomaticDashboardArcLayout(DashboardXrLayout layout)
    {
        if (layout == null)
            return true;

        string preset = layout.preset ?? string.Empty;
        return string.IsNullOrWhiteSpace(preset) ||
               string.Equals(preset, "live", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(preset, "default", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(preset, "arc", StringComparison.OrdinalIgnoreCase) ||
               (preset.StartsWith("layout-", StringComparison.OrdinalIgnoreCase) &&
                preset.EndsWith("-a", StringComparison.OrdinalIgnoreCase));
    }

	    private bool HideDashboardMonitorsMissingFromLiveLayout(HashSet<int> requestedMonitorIndices)
	    {
        if (requestedMonitorIndices == null)
            return false;

        bool hiddenAny = false;
        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            if (requestedMonitorIndices.Contains(monitorIndex))
                continue;

            GameObject monitor = monitorIndex >= 3
                ? FindExistingDashboardExtraMonitor(monitorIndex)
                : GetExistingDashboardMonitorObject(monitorIndex);

            bool wasVisible = monitor != null && monitor.activeSelf;
            if (monitor != null)
            {
                StopDashboardMonitorAnimation(monitor);
                ClearDashboardMonitorTitle(monitorIndex, monitor);
                SetMonitorVisible(monitor, false);
            }
            HxtendQrPairingClient.SetStoredFeedUrl(monitorIndex, "");
            dashboardLayoutEnabledMonitors.Remove(monitorIndex);
            dashboardTitleControlledMonitors.Remove(monitorIndex);
            if (monitorIndex == 1)
            {
                lastConnectedOne = false;
                monitorOneClosedByUser = true;
            }
            else if (monitorIndex == 2)
            {
                lastConnectedTwo = false;
                monitorTwoClosedByUser = true;
            }
            else if (monitorIndex >= 3)
            {
                dashboardExtraClosedByUser[monitorIndex] = true;
            }
            dashboardManuallyPositionedMonitors.Remove(monitorIndex);
            dashboardAutoPlacedMonitors.Remove(monitorIndex);
            hiddenAny = hiddenAny || wasVisible || monitor != null;
        }

	        return hiddenAny;
	    }

    private bool HideDashboardMonitorsWithoutActiveFeeds()
    {
        bool hiddenAny = false;
        for (int monitorIndex = 1; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            if ((monitorIndex == 1 && lastConnectedOne) ||
                (monitorIndex == 2 && lastConnectedTwo))
            {
                continue;
            }

            if (HasActiveDashboardMonitorFeed(monitorIndex))
                continue;

            GameObject monitor = monitorIndex >= 3
                ? FindExistingDashboardExtraMonitor(monitorIndex)
                : GetExistingDashboardMonitorObject(monitorIndex);

            if (monitor == null || !monitor.activeSelf)
                continue;

	            StopDashboardMonitorAnimation(monitor);
	            SetMonitorVisible(monitor, false);
	            dashboardTitleControlledMonitors.Remove(monitorIndex);
	            dashboardManuallyPositionedMonitors.Remove(monitorIndex);
	            dashboardAutoPlacedMonitors.Remove(monitorIndex);

	            if (monitorIndex == 1)
	            {
	                lastConnectedOne = false;
	                monitorOneClosedByUser = true;
	            }
	            else if (monitorIndex == 2)
	            {
	                lastConnectedTwo = false;
	                monitorTwoClosedByUser = true;
	            }
	            else
	            {
	                dashboardExtraClosedByUser[monitorIndex] = true;
	            }

	            hiddenAny = true;
	        }

	        return hiddenAny;
	    }

	    private int CountActiveDashboardMonitors()
    {
        return GetVisibleDashboardMonitors().Count;
    }

    private static int DashboardMonitorIdToIndex(string monitorId)
    {
        if (string.IsNullOrWhiteSpace(monitorId))
            return 0;

        string trimmed = monitorId.Trim().ToLowerInvariant();
        if (trimmed.StartsWith("monitor-"))
            trimmed = trimmed.Substring("monitor-".Length);

        if (int.TryParse(trimmed, out int index))
            return Mathf.Clamp(index, 1, DashboardMonitorCount);

        return 0;
    }

    private void ApplyDashboardMonitorSize(GameObject monitor, DashboardXrMonitor item)
    {
        if (monitor == null || item == null || item.inches <= 0)
            return;

        int requestedInches = Mathf.Clamp(item.inches, 43, 150);
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null && scale.CurrentInches != requestedInches)
            scale.SetInches(requestedInches);

        ApplyMonitorInchesToKnownLabels(monitor, requestedInches);
    }

    private DashboardXrMonitor FindDashboardXrMonitor(string monitorId)
    {
        if (activeDashboardXrLayout == null || activeDashboardXrLayout.monitors == null)
            return null;

        for (int i = 0; i < activeDashboardXrLayout.monitors.Length; i++)
        {
            DashboardXrMonitor item = activeDashboardXrLayout.monitors[i];
            if (item != null && string.Equals(item.id, monitorId, StringComparison.OrdinalIgnoreCase))
                return item;
        }

        return null;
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

            ApplyBaseMonitorProcedureName(1, response.procedures.monitor_1, ref lastMonitorOneProcedure);
            ApplyBaseMonitorProcedureName(2, response.procedures.monitor_2, ref lastMonitorTwoProcedure);
            ApplyExtraMonitorProcedureName(3, response.procedures.monitor_3);
            ApplyExtraMonitorProcedureName(4, response.procedures.monitor_4);
            ApplyExtraMonitorProcedureName(5, response.procedures.monitor_5);
            ApplyExtraMonitorProcedureName(6, response.procedures.monitor_6);
            ApplyExtraMonitorProcedureName(7, response.procedures.monitor_7);
            ApplyExtraMonitorProcedureName(8, response.procedures.monitor_8);
            ApplyExtraMonitorProcedureName(9, response.procedures.monitor_9);
            ApplyExtraMonitorProcedureName(10, response.procedures.monitor_10);
        }
        catch (Exception ex)
        {
            LogWarning("Could not parse monitor procedures: " + ex.Message);
        }
    }

    private void ApplyBaseMonitorProcedureName(int monitorIndex, string rawName, ref string lastName)
    {
        if (rawName == null)
            return;

        if (dashboardTitleControlledMonitors.Contains(monitorIndex))
        {
            GameObject dashboardMonitor = GetExistingDashboardMonitorObject(monitorIndex);
            if (dashboardMonitor != null && DashboardMonitorCanAcceptDashboardLayout(monitorIndex))
                SetDashboardMonitorTitle(monitorIndex, dashboardMonitor, StoredDashboardMonitorTitle(monitorIndex, ""));
            return;
        }

        string monitorName = rawName.Trim();
        if (string.Equals(lastName, monitorName, StringComparison.Ordinal))
            return;

        lastName = monitorName;
        GameObject monitor = GetExistingDashboardMonitorObject(monitorIndex);
        if (DashboardMonitorCanAcceptDashboardLayout(monitorIndex))
            SetDashboardMonitorTitle(monitorIndex, monitor, monitorName);
    }

    private void ApplyExtraMonitorProcedureName(int monitorIndex, string rawName)
    {
        if (rawName == null)
            return;

        if (dashboardTitleControlledMonitors.Contains(monitorIndex))
        {
            GameObject dashboardMonitor = FindExistingDashboardExtraMonitor(monitorIndex);
            if (dashboardMonitor != null && DashboardMonitorCanAcceptDashboardLayout(monitorIndex))
                SetDashboardMonitorTitle(monitorIndex, dashboardMonitor, StoredDashboardMonitorTitle(monitorIndex, ""));
            return;
        }

        string monitorName = rawName.Trim();
        if (dashboardExtraProcedureNames.TryGetValue(monitorIndex, out string lastName) &&
            string.Equals(lastName, monitorName, StringComparison.Ordinal))
        {
            return;
        }

        dashboardExtraProcedureNames[monitorIndex] = monitorName;
        GameObject monitor = HasActiveDashboardMonitorFeed(monitorIndex)
            ? GetDashboardMonitorObject(monitorIndex)
            : FindExistingDashboardExtraMonitor(monitorIndex);

        if (monitor != null && DashboardMonitorCanAcceptDashboardLayout(monitorIndex))
            SetDashboardMonitorTitle(monitorIndex, monitor, monitorName);
    }

    private void SetDashboardMonitorTitle(int monitorIndex, GameObject monitor, string title)
    {
        if (monitor == null)
            return;

        title = (title ?? string.Empty).Trim();
        string resolvedTitle = string.IsNullOrWhiteSpace(title)
            ? DefaultDashboardMonitorTitle(monitorIndex)
            : title;
        if (lastAppliedDashboardTitles.TryGetValue(monitorIndex, out string previousTitle) &&
            string.Equals(previousTitle, resolvedTitle, StringComparison.Ordinal) &&
            monitor.activeInHierarchy)
        {
            return;
        }

        RemoveDashboardTitleOverrideCanvas(monitor);
        if (string.IsNullOrWhiteSpace(title))
        {
            ClearDashboardMonitorTitle(monitorIndex, monitor);
            return;
        }

        StoreDashboardMonitorTitle(monitorIndex, title);

        ScaleXR currentScale = monitor.GetComponent<ScaleXR>();
        HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(
            monitor,
            monitorIndex,
            title,
            currentScale != null ? currentScale.CurrentInches : 43);
        lastAppliedDashboardTitles[monitorIndex] = resolvedTitle;

        if (monitorIndex == 1)
        {
            SetMonitorTitle(monitor, ref monitorOneTitleText, title);
            ApplyMonitorTitleToKnownLabels(monitor, title, monitorOneTitleText);
            return;
        }

        if (monitorIndex == 2)
        {
            SetMonitorTitle(monitor, ref monitorTwoTitleText, title);
            ApplyMonitorTitleToKnownLabels(monitor, title, monitorTwoTitleText);
            return;
        }

        TMP_Text cachedText = null;
        dashboardExtraTitleTexts.TryGetValue(monitorIndex, out cachedText);
        if (cachedText == null ||
            !IsVisibleSterisHeaderLabel(cachedText) ||
            !string.Equals(cachedText.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
        {
            cachedText = FindMonitorTitleText(monitor);
        }

        if (cachedText != null &&
            IsVisibleSterisHeaderLabel(cachedText) &&
            string.Equals(cachedText.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
        {
            cachedText.text = title;
            dashboardExtraTitleTexts[monitorIndex] = cachedText;
        }

        ApplyMonitorTitleToKnownLabels(monitor, title, cachedText);
    }

    private static void ClearDashboardMonitorTitle(int monitorIndex, GameObject monitor)
    {
        if (monitorIndex >= 1 && monitorIndex <= DashboardMonitorCount)
        {
            lastAppliedDashboardTitles.Remove(monitorIndex);
            PlayerPrefs.DeleteKey(DashboardMonitorTitleKey(monitorIndex));
            PlayerPrefs.Save();
        }

        RemoveDashboardTitleOverrideCanvas(monitor);

        if (monitor == null)
            return;

        TMP_Text[] texts = monitor.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            if (IsMonitorTitleLabel(text) || LooksLikeMonitorTitleText(text))
                text.text = "";
        }

        // Keep the single canonical header alive and explicitly blank. This prevents
        // a previous dashboard title from flashing back through a legacy label.
        EnsureSterisHeaderTitleOverlay(monitor, string.Empty);
    }

    private static void StoreDashboardMonitorTitle(int monitorIndex, string title)
    {
        if (monitorIndex < 1 || monitorIndex > DashboardMonitorCount)
            return;

        title = (title ?? string.Empty).Trim();
        string key = DashboardMonitorTitleKey(monitorIndex);
        if (string.IsNullOrWhiteSpace(title))
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            return;
        }

        if (string.Equals(PlayerPrefs.GetString(key, ""), title, StringComparison.Ordinal))
            return;

        PlayerPrefs.SetString(key, title);
        PlayerPrefs.Save();
    }

    public static string StoredDashboardMonitorTitle(int monitorIndex, string fallback)
    {
        if (monitorIndex < 1 || monitorIndex > DashboardMonitorCount)
            return fallback;

        string value = PlayerPrefs.GetString(DashboardMonitorTitleKey(monitorIndex), "");
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static string DashboardMonitorTitleKey(int monitorIndex)
    {
        return "HxtendDashboardMonitorTitle" + Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
    }

    private void SetMonitorTitle(GameObject monitor, ref TMP_Text cachedText, string title)
    {
        if (monitor == null || string.IsNullOrWhiteSpace(title))
            return;

        if (cachedText == null ||
            !IsVisibleSterisHeaderLabel(cachedText) ||
            !string.Equals(cachedText.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
        {
            cachedText = FindMonitorTitleText(monitor);
        }

        if (cachedText != null &&
            IsVisibleSterisHeaderLabel(cachedText) &&
            string.Equals(cachedText.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
        {
            cachedText.text = title;
        }

        ApplyMonitorTitleToKnownLabels(monitor, title, cachedText);
    }

    private static void ApplyMonitorInchesToKnownLabels(GameObject monitor, int inches)
    {
        if (monitor == null)
            return;

        RemoveDuplicateSterisDynamicHeaders(monitor);
        HideNonSterisHeaderLabels(monitor);

        string value = Mathf.Clamp(inches, 43, 150) + " in";
        Transform header = FindPreferredSterisHeader(monitor);
        if (header != null)
            EnsureSterisHeaderText(header, "InchesLabel", value, SterisHeaderInchesFontSize, FontStyles.Bold, new Vector2(-650f, 0f), new Vector2(260f, 114f));

        TMP_Text[] texts = monitor.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            bool isSterisHeaderLabel = IsVisibleSterisHeaderLabel(text);
            bool isCanonicalInches = isSterisHeaderLabel &&
                string.Equals(text.gameObject.name, "InchesLabel", StringComparison.OrdinalIgnoreCase);

            if (!isCanonicalInches)
            {
                if (IsMonitorInchesLabel(text) && !isSterisHeaderLabel)
                {
                    text.enabled = false;
                    text.gameObject.SetActive(false);
                }
                continue;
            }

            text.text = value;
            text.enabled = true;
            text.color = new Color32(0, 0, 0, 255);
            text.fontSize = SterisHeaderInchesFontSize;
            text.fontSizeMax = SterisHeaderInchesMaxSize;
            text.fontSizeMin = SterisHeaderInchesMinSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.margin = new Vector4(4f, 0f, 4f, 0f);
            RectTransform rect = text.GetComponent<RectTransform>();
            if (rect != null)
            {
                SetSterisHeaderRect(rect, new Vector2(-650f, 0f), new Vector2(260f, 114f));
            }
            if (text.canvasRenderer != null)
                text.canvasRenderer.SetAlpha(1f);
            text.transform.SetAsLastSibling();
            text.gameObject.SetActive(true);
        }

        if (header != null)
        {
            int headerIndex = HeaderMonitorIndex(monitor);
            Transform frame = header.parent != null ? header.parent : monitor.transform;
            HxtendRuntimeFeatureRestorer.EnsureSterisWorldHeader(
                frame,
                StoredDashboardMonitorTitle(headerIndex, DefaultDashboardMonitorTitle(headerIndex)),
                value);
        }
    }

    private static bool IsMonitorInchesLabel(TMP_Text text)
    {
        if (text == null || text.gameObject == null)
            return false;

        string name = (text.gameObject.name ?? string.Empty).ToLowerInvariant();
        if (name.Contains("inch") || name.Contains("pulgada") || name.Contains("sizebadge"))
            return true;

        string value = (text.text ?? string.Empty).Trim();
        return value.EndsWith(" in", StringComparison.OrdinalIgnoreCase) ||
               value.EndsWith("in", StringComparison.OrdinalIgnoreCase);
    }

    private static Transform FindPreferredSterisHeader(GameObject monitor)
    {
        if (monitor == null)
            return null;

        Transform frame = FindChildRecursiveByName(monitor.transform, "SterisSurgicalFrame");
        Transform header = frame != null ? frame.Find("SterisDynamicHeaderCanvas") : null;
        if (header == null)
            header = FindChildRecursiveByName(monitor.transform, "SterisDynamicHeaderCanvas");

        // Some scene variants contain only the Steris frame artwork and omit
        // the runtime header canvas. Recreate one canonical header instead of
        // falling back to the old baked title canvases (which caused doubled,
        // flickering titles and a black patch over the stream).
        if (frame == null)
        {
            frame = monitor.transform.Find("SterisSurgicalFrame");
            if (frame == null)
            {
                frame = new GameObject("SterisSurgicalFrame").transform;
                frame.SetParent(monitor.transform, false);
                frame.localPosition = Vector3.zero;
                frame.localRotation = Quaternion.identity;
                frame.localScale = Vector3.one;
            }
        }

        if (header == null)
        {
            GameObject headerObject = new GameObject(
                "SterisDynamicHeaderCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasGroup));
            header = headerObject.transform;
            header.SetParent(frame, false);
        }

        if (header != null && frame != null && header.parent != frame)
            header.SetParent(frame, false);

        if (header != null)
        {
            header.gameObject.SetActive(true);
            // The imported Steris bezel is opaque. Keep the runtime-owned header
            // slightly in front of it so the dashboard title remains readable.
            header.localPosition = new Vector3(
                0f,
                HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootY,
                HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootDepth);
            header.localRotation = Quaternion.Euler(0f, 180f, 0f);
            header.localScale = new Vector3(-0.00116f, 0.00116f, 0.00116f);

            RectTransform headerRect = header.GetComponent<RectTransform>();
            if (headerRect != null)
            {
                SetSterisHeaderRect(headerRect, Vector2.zero, new Vector2(1600f, 132f));
                headerRect.anchoredPosition = new Vector2(0f, HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootY);
            }

            Canvas canvas = header.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.enabled = true;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 32767;
                Camera headerCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>(true);
                if (headerCamera != null)
                    canvas.worldCamera = headerCamera;
            }

            CanvasGroup canvasGroup = header.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        if (header != null)
            RemoveDuplicateSterisDynamicHeaders(monitor, header);

        return header;
    }

    private static TMP_Text FindMonitorTitleText(GameObject monitor)
    {
        if (monitor == null)
            return null;

        Transform sterisHeader = FindPreferredSterisHeader(monitor);
        if (sterisHeader != null)
        {
            Transform sterisTitle = sterisHeader.Find("MonitorTitle");
            TMP_Text sterisTitleText = sterisTitle != null ? sterisTitle.GetComponent<TMP_Text>() : null;
            if (sterisTitleText != null)
                return sterisTitleText;
        }

        TMP_Text[] texts = monitor.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null &&
                IsVisibleSterisHeaderLabel(texts[i]) &&
                (IsMonitorTitleLabel(texts[i]) || LooksLikeMonitorTitleText(texts[i])))
                return texts[i];
        }

        return null;
    }

    private static void ApplyMonitorTitleToKnownLabels(GameObject monitor, string title, TMP_Text preferred)
    {
        if (monitor == null)
            return;

        // A blank dashboard field must never erase the visible runtime label.
        // Keep the stable monitor name until a real dashboard title is supplied.
        string resolvedTitle = string.IsNullOrWhiteSpace(title)
            ? DefaultDashboardMonitorTitle(HeaderMonitorIndex(monitor))
            : title.Trim();

        RemoveDuplicateSterisDynamicHeaders(monitor);
        RemoveDashboardTitleOverrideCanvas(monitor);
        HideNonSterisHeaderLabels(monitor);

        if (preferred != null &&
                IsVisibleSterisHeaderLabel(preferred) &&
                preferred.transform.parent != null &&
                string.Equals(preferred.transform.parent.name, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(preferred.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
        {
            preferred.text = resolvedTitle;
            preferred.gameObject.SetActive(true);
        }

        TMP_Text[] texts = monitor.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null && text != preferred && (IsMonitorTitleLabel(text) || LooksLikeMonitorTitleText(text)))
            {
                if (IsVisibleSterisHeaderLabel(text) &&
                    text.transform.parent != null &&
                    string.Equals(text.transform.parent.name, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(text.gameObject.name, "MonitorTitle", StringComparison.OrdinalIgnoreCase))
                {
                    text.text = resolvedTitle;
                    text.gameObject.SetActive(true);
                }
                else
                {
                    text.enabled = false;
                    text.gameObject.SetActive(false);
                }
            }
        }

        EnsureSterisHeaderTitleOverlay(monitor, resolvedTitle);
    }

    private static void EnsureSterisHeaderTitleOverlay(GameObject monitor, string title)
    {
        if (monitor == null)
            return;

        string resolvedTitle = string.IsNullOrWhiteSpace(title)
            ? DefaultDashboardMonitorTitle(HeaderMonitorIndex(monitor))
            : title.Trim();

        Transform sterisHeader = FindPreferredSterisHeader(monitor);
        if (sterisHeader == null)
            return;

        Transform sterisFrame = sterisHeader.parent != null
            ? sterisHeader.parent
            : monitor.transform;

        RemoveDuplicateSterisDynamicHeaders(monitor, sterisHeader);
        RemoveDashboardTitleOverrideCanvas(monitor);
        sterisHeader.gameObject.SetActive(true);
        sterisHeader.localPosition = new Vector3(
            0f,
            HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootY,
            HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootDepth);
        sterisHeader.localRotation = Quaternion.Euler(0f, 180f, 0f);
        sterisHeader.localScale = new Vector3(-0.00116f, 0.00116f, 0.00116f);

        RectTransform headerRect = sterisHeader.GetComponent<RectTransform>();
        if (headerRect != null)
        {
            SetSterisHeaderRect(headerRect, Vector2.zero, new Vector2(1600f, 132f));
            headerRect.anchoredPosition = new Vector2(0f, HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootY);
        }

        Canvas canvas = sterisHeader.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.enabled = true;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32767;
            Camera headerCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>(true);
            if (headerCamera != null)
                canvas.worldCamera = headerCamera;
        }

        CanvasGroup canvasGroup = sterisHeader.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = sterisHeader.gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        TextMeshProUGUI inchesLabel = EnsureSterisHeaderText(
            sterisHeader,
            "InchesLabel",
            ResolveMonitorInchesText(monitor),
            SterisHeaderInchesFontSize,
            FontStyles.Bold,
            new Vector2(-650f, 0f),
            new Vector2(260f, 114f));
        TextMeshProUGUI titleLabel = EnsureSterisHeaderText(
            sterisHeader,
            "MonitorTitle",
            resolvedTitle,
            SterisHeaderTitleFontSize,
            FontStyles.Bold,
            new Vector2(SterisHeaderTitleCenterX, 0f),
            new Vector2(900f, 114f));

        // These labels are the only runtime-owned header text. Assign them on every
        // refresh so a legacy canvas cannot flash stale text.
        inchesLabel.text = ResolveMonitorInchesText(monitor);
        titleLabel.text = resolvedTitle;
        inchesLabel.color = new Color32(0, 0, 0, 255);
        titleLabel.color = new Color32(0, 0, 0, 255);
        inchesLabel.alignment = TextAlignmentOptions.Center;
        titleLabel.alignment = TextAlignmentOptions.Center;
        inchesLabel.fontStyle = FontStyles.Bold;
        titleLabel.fontStyle = FontStyles.Bold;
        inchesLabel.margin = new Vector4(4f, 0f, 4f, 0f);
        titleLabel.margin = new Vector4(18f, 0f, 18f, 0f);
        inchesLabel.raycastTarget = false;
        titleLabel.raycastTarget = false;
        inchesLabel.enabled = true;
        titleLabel.enabled = true;
        if (inchesLabel.canvasRenderer != null)
            inchesLabel.canvasRenderer.SetAlpha(1f);
        if (titleLabel.canvasRenderer != null)
            titleLabel.canvasRenderer.SetAlpha(1f);
        EnsureSterisHeaderCloseButton(sterisHeader, new Vector2(715f, 0f), new Vector2(110f, 114f));

        Image[] images = sterisHeader.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null)
                continue;

            // The surgical frame owns the visible bezel. Header images are only
            // interaction/patch layers, so they must never paint a black rectangle.
            image.color = new Color32(255, 255, 255, 0);
            image.raycastTarget = false;

            string name = image.gameObject.name;
            if (string.Equals(name, "SterisTitlePatch", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "SterisInchesPatch", StringComparison.OrdinalIgnoreCase))
            {
                image.color = new Color32(255, 255, 255, 0);
                image.raycastTarget = false;
                image.gameObject.SetActive(true);
            }

            RectTransform rect = image.GetComponent<RectTransform>();
            if (rect == null)
                continue;

            if (string.Equals(name, "SterisTitlePatch", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(SterisHeaderTitleCenterX, 0f), new Vector2(900f, 114f));
            }
            else if (string.Equals(name, "SterisInchesPatch", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(-650f, 0f), new Vector2(260f, 114f));
            }
            else if (string.Equals(name, "SterisHeaderCyanLine", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(0f, -57f), new Vector2(1480f, 2f));
                image.color = new Color32(20, 160, 216, 0);
            }
            else if (string.Equals(name, "SterisCloseButton", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(715f, 0f), new Vector2(110f, 114f));
            }
            else if (string.Equals(name, "SterisHeaderPatch", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(0f, 0f), new Vector2(1540f, 118f));
                image.color = new Color32(255, 255, 255, 0);
            }
            else if (string.Equals(name, "SterisHeaderTopGlow", StringComparison.OrdinalIgnoreCase))
            {
                SetSterisHeaderRect(rect, new Vector2(0f, 55f), new Vector2(1440f, 2f));
                image.color = new Color32(255, 255, 255, 0);
            }
        }

        // The close button is intentionally transparent, but its hit target
        // must remain active after the transparent patch pass above.
        Image closeButtonImage = sterisHeader.Find("SterisCloseButton") != null
            ? sterisHeader.Find("SterisCloseButton").GetComponent<Image>()
            : null;
        if (closeButtonImage != null)
            closeButtonImage.raycastTarget = true;

        Transform canonicalTitleTransform = sterisHeader.Find("MonitorTitle");
        Transform canonicalInchesTransform = sterisHeader.Find("InchesLabel");
        Transform canonicalCloseTransform = null;
        Transform closeButtonTransform = sterisHeader.Find("SterisCloseButton");
        if (closeButtonTransform != null)
            canonicalCloseTransform = closeButtonTransform.Find("CloseLabel");

        TMP_Text[] texts = sterisHeader.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            RectTransform rect = text.GetComponent<RectTransform>();
            bool isTitle = IsMonitorTitleLabel(text) || LooksLikeMonitorTitleText(text);
            bool isInches = IsMonitorInchesLabel(text);
            bool isClose = string.Equals(text.gameObject.name, "CloseLabel", StringComparison.OrdinalIgnoreCase);
            if (!isClose &&
                string.Equals((text.text ?? string.Empty).Trim(), "X", StringComparison.OrdinalIgnoreCase) &&
                (HasParentNamed(text.transform, "SterisCloseButton") || HasParentNamed(text.transform, "CloseButton")))
            {
                text.gameObject.name = "CloseLabel";
                isClose = true;
            }
            bool isCanonicalTitle = canonicalTitleTransform != null && text.transform == canonicalTitleTransform;
            bool isCanonicalInches = canonicalInchesTransform != null && text.transform == canonicalInchesTransform;
            bool isCanonicalClose = canonicalCloseTransform != null && text.transform == canonicalCloseTransform;

            if (!isCanonicalTitle && !isCanonicalInches && !isCanonicalClose)
            {
                text.enabled = false;
                text.gameObject.SetActive(false);
                continue;
            }

            if (isTitle && !isCanonicalTitle)
            {
                text.enabled = false;
                text.gameObject.SetActive(false);
                continue;
            }

            if (isInches && !isCanonicalInches)
            {
                text.enabled = false;
                text.gameObject.SetActive(false);
                continue;
            }

            if (isCanonicalTitle)
            {
                text.text = title;
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisHeaderTitleFontSize;
                text.fontSizeMax = SterisHeaderTitleMaxSize;
                text.fontSizeMin = SterisHeaderTitleMinSize;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.margin = new Vector4(18f, 0f, 18f, 0f);
                ApplySterisHeaderTextDepth(text, true);
                SetSterisHeaderRect(rect, new Vector2(SterisHeaderTitleCenterX, 0f), new Vector2(900f, 114f));
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
                continue;
            }

            if (isCanonicalInches)
            {
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisHeaderInchesFontSize;
                text.fontSizeMax = SterisHeaderInchesMaxSize;
                text.fontSizeMin = SterisHeaderInchesMinSize;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.margin = new Vector4(4f, 0f, 4f, 0f);
                ApplySterisHeaderTextDepth(text, false);
                SetSterisHeaderRect(rect, new Vector2(-650f, 0f), new Vector2(260f, 114f));
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
                continue;
            }

            if (isCanonicalClose)
            {
                text.text = "X";
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisHeaderCloseFontSize;
                text.fontSizeMax = SterisHeaderCloseMaxSize;
                text.fontSizeMin = SterisHeaderCloseMinSize;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                ApplySterisHeaderTextDepth(text, false);
                SetSterisHeaderRect(rect, Vector2.zero, new Vector2(110f, 114f));
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
            }
        }

        HideNonSterisHeaderLabels(monitor);
        RestoreCanonicalSterisHeaderText(
            sterisHeader,
            title,
            ResolveMonitorInchesText(monitor));
        HxtendRuntimeFeatureRestorer.EnsureSterisWorldHeader(
            sterisFrame != null ? sterisFrame : monitor.transform,
            title,
            ResolveMonitorInchesText(monitor));
    }

    private static void DisableTextGraphic(Transform textTransform)
    {
        if (textTransform == null)
            return;

        TMP_Text text = textTransform.GetComponent<TMP_Text>();
        if (text == null)
            text = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.enabled = false;
    }

    private static void RestoreCanonicalSterisHeaderText(Transform header, string title, string inchText)
    {
        if (header == null)
            return;

        RestoreSterisHeaderText(header.Find("MonitorTitle"), title, TextAlignmentOptions.Center);
        RestoreSterisHeaderText(header.Find("InchesLabel"), inchText, TextAlignmentOptions.Center);

        Transform closeButton = header.Find("SterisCloseButton");
        RestoreSterisHeaderText(
            closeButton != null ? closeButton.Find("CloseLabel") : null,
            "X",
            TextAlignmentOptions.Center);
    }

    private static void RestoreSterisHeaderText(Transform textTransform, string value, TextAlignmentOptions alignment)
    {
        if (textTransform == null)
            return;

        TMP_Text text = textTransform.GetComponent<TMP_Text>();
        if (text == null)
            text = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
            return;

        textTransform.gameObject.SetActive(true);
        text.enabled = true;
        text.text = value ?? string.Empty;
        text.color = new Color32(0, 0, 0, 255);
        text.fontStyle = FontStyles.Bold;
        text.alignment = alignment;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null)
            text.font = font;
        bool isInches = string.Equals(textTransform.name, "InchesLabel", StringComparison.OrdinalIgnoreCase);
        bool isClose = string.Equals(textTransform.name, "CloseLabel", StringComparison.OrdinalIgnoreCase);
        text.fontSize = isInches
            ? SterisHeaderInchesFontSize
            : isClose ? SterisHeaderCloseFontSize : SterisHeaderTitleFontSize;
        text.fontSizeMax = isInches
            ? SterisHeaderInchesMaxSize
            : isClose ? SterisHeaderCloseMaxSize : SterisHeaderTitleMaxSize;
        text.fontSizeMin = isInches
            ? SterisHeaderInchesMinSize
            : isClose ? SterisHeaderCloseMinSize : SterisHeaderTitleMinSize;
        text.enableAutoSizing = true;
        text.margin = isInches || isClose
            ? new Vector4(4f, 0f, 4f, 0f)
            : new Vector4(18f, 0f, 18f, 0f);
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        HxtendRuntimeFeatureRestorer.NormalizeSterisHeaderTextRendering(text);
        text.gameObject.SetActive(true);
    }

    private static void SetSterisHeaderRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void ApplySterisHeaderTextDepth(TMP_Text text, bool subtle)
    {
        if (text == null)
            return;

        Outline outline = text.GetComponent<Outline>();
        if (outline != null)
            outline.enabled = false;
    }

    private static TextMeshProUGUI EnsureSterisHeaderText(Transform parent, string name, string value, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        Transform existing = parent != null ? parent.Find(name) : null;
        TextMeshProUGUI text = existing != null ? existing.GetComponent<TextMeshProUGUI>() : null;
        if (existing != null && text == null)
        {
            // A scene-authored 3D TMP label can share the canonical name but
            // cannot render inside this world-space UGUI header. Keep it out of
            // the slot so the dynamic label is unique and stable.
            existing.name = name + "_Legacy";
        }
        if (text == null)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            text = textObject.GetComponent<TextMeshProUGUI>();
        }

        // Dashboard updates can recreate this header outside the scene's
        // authored canvases. Bind a guaranteed project font to every label so
        // the monitor title, inches and close mark remain visible.
        if (text.font == null)
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null)
                font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null)
                text.font = font;
        }

        RectTransform rect = text.GetComponent<RectTransform>();
        if (rect != null)
            SetSterisHeaderRect(rect, position, size);

        text.text = value ?? string.Empty;
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMax = fontSize;
        text.fontSizeMin = Mathf.Max(14f, fontSize * 0.62f);
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.margin = new Vector4(6f, 0f, 6f, 0f);
        text.color = new Color32(0, 0, 0, 255);
        text.raycastTarget = false;
        text.enabled = true;
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        HxtendRuntimeFeatureRestorer.NormalizeSterisHeaderTextRendering(text);
        text.gameObject.SetActive(true);
        return text;
    }

    private static Button EnsureSterisHeaderCloseButton(Transform parent, Vector2 position, Vector2 size)
    {
        Transform existing = parent != null ? parent.Find("SterisCloseButton") : null;
        Button button = existing != null ? existing.GetComponent<Button>() : null;
        if (button == null)
        {
            GameObject buttonObject = new GameObject("SterisCloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            button = buttonObject.GetComponent<Button>();
        }

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null)
            SetSterisHeaderRect(rect, position, size);

        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = new Color32(255, 255, 255, 0);
            image.raycastTarget = true;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(255, 255, 255, 0);
        colors.highlightedColor = new Color32(16, 55, 82, 24);
        colors.pressedColor = new Color32(16, 55, 82, 48);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(255, 255, 255, 0);
        button.colors = colors;

        button.onClick.RemoveAllListeners();
        HxtendMonitorControls controls = parent != null ? parent.GetComponentInParent<HxtendMonitorControls>(true) : null;
        if (controls != null)
            button.onClick.AddListener(controls.Close);
        else
        {
            button.onClick.AddListener(() =>
            {
                HxtendMonitorControls lateControls = parent != null
                    ? parent.GetComponentInParent<HxtendMonitorControls>(true)
                    : null;
                if (lateControls != null)
                    lateControls.Close();
            });
        }

        TextMeshProUGUI closeText = EnsureSterisHeaderText(button.transform, "CloseLabel", "X", SterisHeaderCloseFontSize, FontStyles.Bold, Vector2.zero, size);
        closeText.alignment = TextAlignmentOptions.Center;
        closeText.raycastTarget = false;
        closeText.transform.SetAsLastSibling();
        button.gameObject.SetActive(true);
        return button;
    }

    private static string ResolveMonitorInchesText(GameObject monitor)
    {
        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        if (scale != null)
            return Mathf.Clamp(scale.CurrentInches, 43, 150) + " in";

        TMP_Text[] texts = monitor != null ? monitor.GetComponentsInChildren<TMP_Text>(true) : null;
        if (texts != null)
        {
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text != null && string.Equals(text.gameObject.name, "InchesLabel", StringComparison.OrdinalIgnoreCase))
                {
                    string value = (text.text ?? string.Empty).Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }
        }

        return "43 in";
    }

	    private static void HideNonSterisHeaderLabels(GameObject monitor)
	    {
	        if (monitor == null || FindChildRecursiveByName(monitor.transform, "SterisDynamicHeaderCanvas") == null)
	            return;

	        Transform preferredHeader = FindPreferredSterisHeader(monitor);
	        Transform canonicalTitleTransform = preferredHeader != null ? preferredHeader.Find("MonitorTitle") : null;
	        Transform canonicalInchesTransform = preferredHeader != null ? preferredHeader.Find("InchesLabel") : null;
	        Transform canonicalCloseTransform = null;
	        Transform closeButtonTransform = preferredHeader != null ? preferredHeader.Find("SterisCloseButton") : null;
	        if (closeButtonTransform != null)
	            canonicalCloseTransform = closeButtonTransform.Find("CloseLabel");

	        TMP_Text[] texts = monitor.GetComponentsInChildren<TMP_Text>(true);
	        for (int i = 0; i < texts.Length; i++)
	        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            bool inSterisHeader = IsVisibleSterisHeaderLabel(text);
            string objectName = text.gameObject.name ?? string.Empty;
            if (inSterisHeader)
            {
                if (string.Equals((text.text ?? string.Empty).Trim(), "X", StringComparison.OrdinalIgnoreCase) &&
                    (HasParentNamed(text.transform, "SterisCloseButton") || HasParentNamed(text.transform, "CloseButton")))
                {
                    text.gameObject.name = "CloseLabel";
	                    objectName = "CloseLabel";
	                }

	                bool belongsToPreferredHeader = preferredHeader != null &&
	                    (text.transform == preferredHeader || text.transform.IsChildOf(preferredHeader));
	                bool canonical = belongsToPreferredHeader &&
	                    ((canonicalTitleTransform != null && text.transform == canonicalTitleTransform) ||
	                     (canonicalInchesTransform != null && text.transform == canonicalInchesTransform) ||
	                     (canonicalCloseTransform != null && text.transform == canonicalCloseTransform));
                if (!canonical)
                {
                    text.enabled = false;
                    text.gameObject.SetActive(false);
                }
                continue;
            }

            if (HasParentNamed(text.transform, "SterisLogoCanvas"))
                continue;

            text.enabled = false;
            text.gameObject.SetActive(false);
        }

        Transform[] descendants = monitor.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform child = descendants[i];
	            bool inSterisHeader = HasParentNamed(child, "SterisDynamicHeaderCanvas") ||
	                string.Equals(child != null ? child.name : string.Empty, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase);
	            bool inPreferredHeader = child != null &&
	                preferredHeader != null &&
	                (child == preferredHeader || child.IsChildOf(preferredHeader));
	            if (child == null ||
	                child == monitor.transform ||
	                (inSterisHeader && inPreferredHeader && IsCanonicalSterisHeaderObject(child)) ||
	                string.Equals(child.name, "HxtendManipulationTitleSurface", StringComparison.OrdinalIgnoreCase) ||
	                string.Equals(child.name, "CloseButtonHandTarget", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsLegacyDashboardHeaderVisual(child))
                child.gameObject.SetActive(false);
        }
    }

    private static bool IsLegacyDashboardHeaderVisual(Transform child)
    {
        if (child == null)
            return false;

        string name = child.gameObject.name ?? string.Empty;
        return name.StartsWith("DashboardMonitorTitle", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("MonitorHeaderCanvas", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("HeaderCanvas", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("HeaderTitle", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("CloseButtonCanvas", StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("DashboardMonitorTitle", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("MonitorHeader", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("TitleBackground", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("InchesBadge", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("SizeBadge", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("CloseButton", StringComparison.OrdinalIgnoreCase) >= 0 ||
               string.Equals(name, "MonitorTitleBackground", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "TitleBackground", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "HeaderCanvas", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "HeaderTitle", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "Header", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SizeBadge", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "InchesBadge", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "MonitorTitleText", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "MonitorTitleLabel", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "MonitorTitle", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "MonitorLabel", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "MonitorName", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "InchesLabel", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "InchesText", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "InchesValue", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "InchLabel", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "CloseLabel", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "HeaderBackground", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "HeaderBar", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "TopHeader", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "HeaderRule", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "HeaderLeftAccent", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "HeaderRightAccent", StringComparison.OrdinalIgnoreCase) ||
		               string.Equals(name, "TopBezel", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "TopAccent", StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "SterisTitlePatch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisInchesPatch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderPatch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderTopGlow", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderCyanLine", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCanonicalSterisHeaderObject(Transform child)
    {
        if (child == null)
            return false;

        string name = child.name ?? string.Empty;
        return string.Equals(name, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitle", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesLabel", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "CloseLabel", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisCloseButton", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderPatch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderTopGlow", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderCyanLine", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisTitlePatch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisInchesPatch", StringComparison.OrdinalIgnoreCase);
    }

    private static void RemoveDashboardTitleOverrideCanvas(GameObject monitor)
    {
        if (monitor == null)
            return;

        List<Transform> existingCanvases = new List<Transform>();
        CollectChildrenByNamePrefix(monitor.transform, "DashboardMonitorTitleCanvas", existingCanvases);
        CollectChildrenByNamePrefix(monitor.transform, "DashboardMonitorTitle", existingCanvases);
        CollectChildrenByNamePrefix(monitor.transform, "MonitorHeaderCanvas", existingCanvases);
        CollectChildrenByNamePrefix(monitor.transform, "HeaderCanvas", existingCanvases);
        CollectChildrenByNamePrefix(monitor.transform, "HeaderTitle", existingCanvases);
        CollectChildrenByNamePrefix(monitor.transform, "CloseButtonCanvas", existingCanvases);
        for (int i = 0; i < existingCanvases.Count; i++)
        {
            Transform existing = existingCanvases[i];
            if (existing == null)
                continue;

            existing.gameObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(existing.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }
    }

    private static void RemoveDuplicateSterisDynamicHeaders(GameObject monitor)
    {
        RemoveDuplicateSterisDynamicHeaders(monitor, null);
    }

    private static void RemoveDuplicateSterisDynamicHeaders(GameObject monitor, Transform preferred)
    {
        if (monitor == null)
            return;

        List<Transform> headers = new List<Transform>();
        CollectChildrenByName(monitor.transform, "SterisDynamicHeaderCanvas", headers);
        if (headers.Count <= 1)
            return;

        Transform keep = preferred;
        if (keep == null)
        {
            Transform frame = FindChildRecursiveByName(monitor.transform, "SterisSurgicalFrame");
            keep = frame != null ? frame.Find("SterisDynamicHeaderCanvas") : null;
        }

        if (keep == null)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (headers[i] != null)
                {
                    keep = headers[i];
                    break;
                }
            }
        }

        for (int i = 0; i < headers.Count; i++)
        {
            Transform header = headers[i];
            if (header == null || header == keep)
                continue;

            header.gameObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(header.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(header.gameObject);
        }
    }

    private static Transform FindChildRecursiveByName(Transform root, string name)
    {
        if (root == null || string.IsNullOrWhiteSpace(name))
            return null;

        if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursiveByName(root.GetChild(i), name);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void CollectChildrenByName(Transform root, string name, List<Transform> results)
    {
        if (root == null || results == null || string.IsNullOrWhiteSpace(name))
            return;

        if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase))
            results.Add(root);

        for (int i = 0; i < root.childCount; i++)
            CollectChildrenByName(root.GetChild(i), name, results);
    }

    private static void CollectChildrenByNamePrefix(Transform root, string prefix, List<Transform> results)
    {
        if (root == null || results == null || string.IsNullOrWhiteSpace(prefix))
            return;

        if (!string.Equals(root.name, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase) &&
            root.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            results.Add(root);
        }

        for (int i = 0; i < root.childCount; i++)
            CollectChildrenByNamePrefix(root.GetChild(i), prefix, results);
    }

    private static bool IsMonitorTitleLabel(TMP_Text text)
    {
        if (text == null)
            return false;

        string name = text.gameObject.name;
        return string.Equals(name, "MonitorTitle", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitleText", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitleLabel", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeMonitorTitleText(TMP_Text text)
    {
        if (text == null || text.gameObject == null)
            return false;

        string name = text.gameObject.name ?? string.Empty;
        string loweredName = name.ToLowerInvariant();
        if (loweredName.Contains("inch") ||
            loweredName.Contains("size") ||
            loweredName.Contains("close") ||
            loweredName.Contains("voice") ||
            loweredName.Contains("page") ||
            loweredName.Contains("steris") ||
            loweredName.Contains("logo"))
        {
            return false;
        }

        string value = (text.text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(value))
            return loweredName.Contains("title") || HasParentNamed(text.transform, "SterisDynamicHeaderCanvas");

        if (string.Equals(value, "X", StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith(" in", StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith("in", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (loweredName.Contains("title"))
            return true;

        if (value.StartsWith("Monitor ", StringComparison.OrdinalIgnoreCase))
            return true;

        for (int i = 1; i <= DashboardMonitorCount; i++)
        {
            if (string.Equals(value, DefaultDashboardMonitorTitle(i), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return HasParentNamed(text.transform, "SterisDynamicHeaderCanvas") ||
               HasParentNamed(text.transform, "MonitorHeaderCanvas") ||
               HasParentNamed(text.transform, "HeaderCanvas");
    }

    private static bool HasParentNamed(Transform transform, string parentName)
    {
        if (transform == null || string.IsNullOrWhiteSpace(parentName))
            return false;

        Transform current = transform.parent;
        while (current != null)
        {
            if (string.Equals(current.name, parentName, StringComparison.OrdinalIgnoreCase))
                return true;

            current = current.parent;
        }

        return false;
    }

    private static bool IsVisibleSterisHeaderLabel(TMP_Text text)
    {
        if (text == null || text.transform == null)
            return false;

        Transform parent = text.transform.parent;
        while (parent != null)
        {
            if (string.Equals(parent.name, "SterisDynamicHeaderCanvas", StringComparison.OrdinalIgnoreCase))
                return true;

            parent = parent.parent;
        }

        return false;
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
                lastDeviceMappingsResponse = "";
                deviceMappingsStateKnown = false;
                Debug.LogWarning("[MRTK3MonitorMappingController] Error al obtener mappings: " + request.error);

                if (!ShouldPreserveActiveRuntimeMonitors())
                    ApplyMonitorLayoutAnimated(false, false);
                SetConnectionWaiting(true);
            }
            else
            {
                string jsonResponse = request.downloadHandler.text;
                if (!string.Equals(jsonResponse, lastDeviceMappingsResponse, StringComparison.Ordinal))
                {
                    if (ProcessMappings(jsonResponse))
                        lastDeviceMappingsResponse = jsonResponse ?? "";
                }
            }
        }

        isCheckingMappings = false;
    }

    private bool ProcessMappings(string jsonResponse)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(jsonResponse))
            {
                if (deviceMappingsStateKnown && !lastMappedOneConnected && !lastMappedTwoConnected)
                    return true;

                deviceMappingsStateKnown = true;
                lastMappedOneConnected = false;
                lastMappedTwoConnected = false;
                if (!ShouldPreserveActiveRuntimeMonitors())
                    ApplyMonitorLayoutAnimated(false, false);
                SetConnectionWaiting(true);
                return true;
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

            if (deviceMappingsStateKnown &&
                connectedOne == lastMappedOneConnected &&
                connectedTwo == lastMappedTwoConnected)
            {
                return true;
            }

            deviceMappingsStateKnown = true;
            lastMappedOneConnected = connectedOne;
            lastMappedTwoConnected = connectedTwo;
            Log("Respuesta API: " + jsonResponse);

            if (!(connectedOne || connectedTwo) && ShouldPreserveActiveRuntimeMonitors())
            {
                SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
                return true;
            }

            ApplyMonitorLayoutAnimated(connectedOne, connectedTwo);
            if (!dashboardExplicitLayoutActive)
                ApplyDashboardArcLayoutForVisibleMonitors(true);
            SetConnectionWaiting(!HasAnyDashboardMonitorVisible());
            return true;
        }
        catch (Exception ex)
        {
            deviceMappingsStateKnown = false;
            Debug.LogError("[MRTK3MonitorMappingController] Error procesando JSON: " + ex.Message);

            if (!ShouldPreserveActiveRuntimeMonitors())
                ApplyMonitorLayoutAnimated(false, false);
            SetConnectionWaiting(true);
            return false;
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

        ApplyLayoutPositions(newMode, forceLayout);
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

    }

    private bool ShouldUseVisibleMonitorConnectionFallback()
    {
#if UNITY_EDITOR
        if (!useVisibleMonitorFallbackInEditor)
            return false;

        return HasActiveDashboardMonitorFeed(1) ||
               HasActiveDashboardMonitorFeed(2);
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

    private bool ShouldAutoPlaceDashboardMonitor(GameObject monitor, bool forceLayout)
    {
        if (monitor == null)
            return true;

        int monitorIndex = DashboardMonitorIndex(monitor);
        if (monitorIndex > 0 && dashboardManuallyPositionedMonitors.Contains(monitorIndex))
            return false;

        return forceLayout || monitorIndex <= 0;
    }

    private void AnimateMonitorToSlotIfAllowed(GameObject monitor, Vector3 position, Quaternion rotation, ref Coroutine routine, bool forceLayout)
    {
        if (!ShouldAutoPlaceDashboardMonitor(monitor, forceLayout))
        {
            FaceDashboardMonitorAtCamera(monitor);
            return;
        }

        AnimateToSlot(monitor, position, rotation, ref routine);
    }

    private void AnimateAitrolIfAllowed(Vector3 position, bool forceLayout)
    {
        if (!ShouldAutoPlaceDashboardMonitor(aitrolSystem, forceLayout))
        {
            FaceDashboardMonitorAtCamera(aitrolSystem);
            return;
        }

        AnimateAitrolIfRequested(position);
    }

    private void ApplyLayoutPositions(LayoutMode newMode, bool forceLayout)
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
                break;

            case LayoutMode.BothNormal:
                ApplyTwoMonitorLayout(forceLayout);
                break;

            case LayoutMode.OnlyOneNormal:
                ApplySingleMonitorLayout(monitorOne, ref animMonitorOne, forceLayout);
                AnimateMonitorToSlotIfAllowed(monitorTwo, slotTwoPosition, GetFinalRotation(slotTwoPosition, slotTwoRotation), ref animMonitorTwo, forceLayout);
                break;

            case LayoutMode.OnlyTwoAsOne:
                ApplySingleMonitorLayout(monitorTwo, ref animMonitorTwo, forceLayout);
                AnimateMonitorToSlotIfAllowed(monitorOne, slotOnePosition, GetFinalRotation(slotOnePosition, slotOneRotation), ref animMonitorOne, forceLayout);
                break;
        }

        // Keep AITROL out of the normal layout equations. It is positioned
        // after the selected layout has been applied, using the current
        // dashboard poses as reference without changing them.
        if (aitrolVisibleRequested)
            PositionAitrolWithoutReflow(forceLayout);
        else
            StopAnim(ref animAitrol);
    }

    private void ApplyTwoMonitorLayout(bool forceLayout)
    {
        // AITROL must never reduce the spacing or shift the two dashboard
        // monitors. Its pose is handled independently by the caller.
        float scaleExpansion = CurrentLayoutScaleExpansion();

        bool canUseDashboardPreset = forceLayout ||
            (ShouldAutoPlaceDashboardMonitor(monitorOne, false) && ShouldAutoPlaceDashboardMonitor(monitorTwo, false));
        if (canUseDashboardPreset && TryApplyDashboardXrMonitorLayout(monitorOne, monitorTwo, ref animMonitorOne, ref animMonitorTwo))
            return;

        if (selectedMonitorLayout == MonitorLayout.LayoutTwo)
        {
            float depth = 2.38f + scaleExpansion * 1.36f;
            float diagonalOffset = 0.26f + scaleExpansion * 0.18f;
            Vector3 monitorOnePosition = CameraRelativeMonitorPosition(-diagonalOffset, 0.18f + scaleExpansion * 0.05f, depth);
            Vector3 monitorTwoPosition = CameraRelativeMonitorPosition(diagonalOffset, -0.16f - scaleExpansion * 0.05f, depth + 0.07f);

            AnimateMonitorToSlotIfAllowed(monitorOne, monitorOnePosition, GetFinalRotation(monitorOnePosition, Quaternion.identity), ref animMonitorOne, forceLayout);
            AnimateMonitorToSlotIfAllowed(monitorTwo, monitorTwoPosition, GetFinalRotation(monitorTwoPosition, Quaternion.identity), ref animMonitorTwo, forceLayout);
            return;
        }

        float layoutOneDepth = 2.40f + scaleExpansion * 1.42f;
        float sideOffset = 0.38f + scaleExpansion * 0.32f;
        Vector3 monitorOneLayoutOne = CameraRelativeMonitorPosition(-sideOffset, 0.11f + scaleExpansion * 0.03f, layoutOneDepth);
        Vector3 monitorTwoLayoutOne = CameraRelativeMonitorPosition(sideOffset, -0.10f - scaleExpansion * 0.03f, layoutOneDepth + 0.06f);

        AnimateMonitorToSlotIfAllowed(monitorOne, monitorOneLayoutOne, GetFinalRotation(monitorOneLayoutOne, Quaternion.identity), ref animMonitorOne, forceLayout);
        AnimateMonitorToSlotIfAllowed(monitorTwo, monitorTwoLayoutOne, GetFinalRotation(monitorTwoLayoutOne, Quaternion.identity), ref animMonitorTwo, forceLayout);
    }

    private void ApplySingleMonitorLayout(GameObject visibleMonitor, ref Coroutine monitorRoutine, bool forceLayout)
    {
        // AITROL is laid out separately so adding it cannot move the visible
        // dashboard monitor away from its existing pose.
        float scaleExpansion = CurrentLayoutScaleExpansion();

        if (ShouldAutoPlaceDashboardMonitor(visibleMonitor, forceLayout) && TryApplyDashboardXrSingleMonitorLayout(visibleMonitor, ref monitorRoutine))
            return;

        Vector3 monitorPosition = CameraRelativeMonitorPosition(0f, 0.02f, 2.18f + scaleExpansion * 1.38f);

        if (visibleMonitor == null)
            return;

        AnimateMonitorToSlotIfAllowed(visibleMonitor, monitorPosition, GetFinalRotation(monitorPosition, Quaternion.identity), ref monitorRoutine, forceLayout);
    }

    private bool TryApplyDashboardXrMonitorLayout(GameObject firstMonitor, GameObject secondMonitor, ref Coroutine firstRoutine, ref Coroutine secondRoutine)
    {
        DashboardXrMonitor first = FindDashboardXrMonitor("monitor-1");
        DashboardXrMonitor second = FindDashboardXrMonitor("monitor-2");
        if (first == null || second == null)
            return false;

        Vector3 firstPosition = CameraRelativePosition(first.x, first.y, first.z + DashboardDepthFitOffset(first));
        Vector3 secondPosition = CameraRelativePosition(second.x, second.y, second.z + DashboardDepthFitOffset(second));
        AnimateToSlot(firstMonitor, firstPosition, GetDashboardMonitorRotation(firstPosition, first), ref firstRoutine);
        AnimateToSlot(secondMonitor, secondPosition, GetDashboardMonitorRotation(secondPosition, second), ref secondRoutine);
        return true;
    }

    private bool TryApplyDashboardXrSingleMonitorLayout(GameObject visibleMonitor, ref Coroutine monitorRoutine)
    {
        if (visibleMonitor == null)
            return false;

        string monitorId = visibleMonitor == monitorTwo ? "monitor-2" : "monitor-1";
        DashboardXrMonitor item = FindDashboardXrMonitor(monitorId);
        if (item == null)
            return false;

        Vector3 position = CameraRelativePosition(item.x, item.y, item.z + DashboardDepthFitOffset(item));
        AnimateToSlot(visibleMonitor, position, GetDashboardMonitorRotation(position, item), ref monitorRoutine);
        return true;
    }

    private static float DashboardDepthFitOffset(DashboardXrMonitor item)
    {
        return DashboardMonitorDepthOffset +
            (item == null ? 0f : DashboardDepthFitOffsetForInches(item.inches));
    }

    private static float DashboardDepthFitOffsetForInches(int inches)
    {
        if (inches <= 43)
            return 0f;

        return Mathf.Clamp01(DashboardInchesScaleMultiplier(inches) - 1f) * 1.24f;
    }

    private static float DashboardInchesScaleMultiplier(int inches)
    {
        switch (Mathf.Clamp(inches, 43, 150))
        {
            case 43:
                return 1f;
            case 50:
                return 1.09f;
            case 60:
                return 1.2f;
            case 70:
                return 1.32f;
            case 80:
                return 1.44f;
            case 90:
                return 1.55f;
            case 120:
                return 1.72f;
            case 150:
                return 1.94f;
            default:
                return Mathf.Lerp(1f, 1.94f, Mathf.InverseLerp(43f, 150f, inches));
        }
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
        float scaleExpansion = CurrentLayoutScaleExpansion();

        if (dashboardManuallyPositionedMonitors.Count > 0)
        {
            // Manual dashboard poses are authoritative for the normal
            // monitors. AITROL keeps its own pose and visibility state.
            SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
            return;
        }

        if (selectedMonitorLayout == MonitorLayout.LayoutTwo && oneVisible && twoVisible)
        {
            float depth = 2.38f + scaleExpansion * 1.36f;
            float diagonalOffset = 0.26f + scaleExpansion * 0.18f;
            ApplyPreviewTransform(monitorOne, CameraRelativeMonitorPosition(-diagonalOffset, 0.18f + scaleExpansion * 0.05f, depth));
            ApplyPreviewTransform(monitorTwo, CameraRelativeMonitorPosition(diagonalOffset, -0.16f - scaleExpansion * 0.05f, depth + 0.07f));
        }
        else if (oneVisible && twoVisible)
        {
            float depth = 2.40f + scaleExpansion * 1.42f;
            float sideOffset = 0.38f + scaleExpansion * 0.32f;
            ApplyPreviewTransform(monitorOne, CameraRelativeMonitorPosition(-sideOffset, 0.11f + scaleExpansion * 0.03f, depth));
            ApplyPreviewTransform(monitorTwo, CameraRelativeMonitorPosition(sideOffset, -0.10f - scaleExpansion * 0.03f, depth + 0.06f));
        }
        else
        {
            GameObject visibleMonitor = oneVisible ? monitorOne : twoVisible ? monitorTwo : null;

            if (visibleMonitor != null)
                ApplyPreviewTransform(visibleMonitor, CameraRelativeMonitorPosition(0f, 0.02f, 2.18f + scaleExpansion * 1.38f));
        }

        SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
        if (aitrolVisibleRequested)
            PositionAitrolWithoutReflow(true);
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
        bool dashboardOneEnabled = HasActiveDashboardMonitorFeed(1);
        bool dashboardTwoEnabled = HasActiveDashboardMonitorFeed(2);

        if (!experienceActive)
        {
            SetMonitorVisible(monitorOne, false);
            SetMonitorVisible(monitorTwo, false);
            SetMonitorVisible(aitrolSystem, false);
            return;
        }

        // Keep every enabled feed object active so its stream can recover after
        // a temporary connection gap. RefreshMonitorImagePresentation hides
        // only the visuals of monitors that have not received a video frame.
        bool keepMonitorOneActive = (dashboardOneEnabled || lastConnectedOne) && !monitorOneClosedByUser;
        bool keepMonitorTwoActive = (dashboardTwoEnabled || lastConnectedTwo) && !monitorTwoClosedByUser;
        SetMonitorVisible(monitorOne, keepMonitorOneActive);
        SetMonitorVisible(monitorTwo, keepMonitorTwoActive);
        SetMonitorVisible(aitrolSystem, aitrolVisibleRequested);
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

    private Quaternion GetDashboardMonitorRotation(Vector3 targetPosition, DashboardXrMonitor item)
    {
        Quaternion facing = GetFinalRotation(targetPosition, Quaternion.identity);
        if (item == null)
            return facing;

        float roll = item.rotation;
        if (Mathf.Abs(roll) < 0.01f &&
            string.Equals(item.orientation, "portrait", StringComparison.OrdinalIgnoreCase))
        {
            roll = 90f;
        }

        return Mathf.Abs(roll) < 0.01f
            ? facing
            : facing * Quaternion.AngleAxis(roll, Vector3.forward);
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

    private Vector3 CameraRelativeMonitorPosition(float x, float y, float z)
    {
        return CameraRelativePosition(x, y, z + DashboardMonitorDepthOffset);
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

    public bool TryGetRuntimeLayoutAnchor(
        out Vector3 position,
        out Vector3 right,
        out Vector3 forward)
    {
        CaptureRuntimeLayoutAnchor(false);
        position = runtimeLayoutAnchorPosition;
        right = runtimeLayoutAnchorRight;
        forward = runtimeLayoutAnchorForward;
        return runtimeLayoutAnchorCaptured;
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
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            ConfigureRuntimeScaleController(monitor);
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
        SetPrivate(scaleController, "refitAfterManipulationEnds", false);
        SetPrivate(scaleController, "followMeEnabled", false);
        SetPrivate(scaleController, "movementControlsFollowOffset", false);
        SetPrivate(scaleController, "lockManipulationToScreenPlane", false);
        SetPrivate(scaleController, "centerWhenScaling", false);
        SetPrivate(scaleController, "snapOnFollowEnable", false);
        SetPrivate(scaleController, "maxDistance", 8.0f);
        SetPrivate(scaleController, "fovPadding", 0.68f);
        SetPrivate(scaleController, "distanceMultiplier", 1.12f);
        SetPrivate(scaleController, "extraDistance", 0.16f);
        scaleController.SetRootScaleLocked(true);
        scaleController.PrepareForFreeMove();
        scaleController.DisableFollowMe();
        scaleController.ResetFollowOffset();
        scaleController.ResetFollowDistanceFit();
        scaleController.ClearPendingFit();
    }

    private void NormalizeRuntimeWebViews()
    {
        NormalizeMonitorStreamRoot(monitorOne, 1);
        NormalizeMonitorStreamRoot(monitorTwo, 2);
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
        {
            int monitorIndex = DashboardMonitorIndex(monitor);
            NormalizeMonitorStreamRoot(monitor, monitorIndex);
        }
        NormalizeMonitorStreamAnchors(aitrolSystem);
    }

    private void NormalizeMonitorStreamRoot(GameObject monitor, int monitorIndex)
    {
        if (monitor == null || monitorIndex < 1 || monitorIndex > DashboardMonitorCount)
            return;

        string streamUrl = HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
        streamUrl = ResolvePlatformDashboardStreamUrl(monitorIndex, streamUrl);
        HxtendStreamSurfaceUtility.ReplaceLegacyMonitorFeed(
            monitor,
            RuntimeWebViewWidth,
            RuntimeWebViewHeight,
            streamUrl);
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
            NormalizeRuntimeRootScale(aitrolSystem, 0.48f);
            NormalizeMonitorStreamAnchors(aitrolSystem);
            return;
        }

        HxtendAitrolSystemPanel existingPanel = FindObjectOfType<HxtendAitrolSystemPanel>(true);
        if (existingPanel != null)
        {
            existingPanel.SetOwner(this);
            existingPanel.EnsureRuntimeFrame();
            aitrolSystem = existingPanel.Root;
            ParentRuntimeObjectToWorldRoot(aitrolSystem);
            ConfigureRuntimeScaleController(aitrolSystem);
            NormalizeRuntimeRootScale(aitrolSystem, 0.48f);
            NormalizeMonitorStreamAnchors(aitrolSystem);
            return;
        }

        Camera camera = xrCamera != null ? xrCamera.GetComponent<Camera>() : Camera.main;
        HxtendAitrolSystemPanel panel = HxtendAitrolSystemPanel.Create(camera);
        panel.SetOwner(this);
        aitrolSystem = panel.Root;
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        aitrolSystem.transform.position = CameraRelativePosition(0.95f, -0.04f, 2.68f);
        aitrolSystem.transform.rotation = GetFinalRotation(aitrolSystem.transform.position, Quaternion.identity);
        // Keep AITROL slightly larger than its old presentation while using
        // one stable scale that does not change when it is toggled.
        aitrolSystem.transform.localScale = Vector3.one * 0.48f;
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

        int monitorIndex = DashboardMonitorIndex(targetObject);

        if (targetObject.activeSelf == visible)
        {
            if (visible && HasAnyDashboardMonitorVisible())
                SetConnectionWaiting(false);
            return;
        }

        if (!visible)
        {
            ClearMonitorStreams(targetObject);
            if (monitorIndex > 0)
                ClearDashboardManualPlacement(monitorIndex);
        }

        targetObject.SetActive(visible);

        if (visible && HasAnyDashboardMonitorVisible())
            SetConnectionWaiting(false);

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
        if (waiting && (HasAnyDashboardMonitorVisible() || HasAnyActiveStreamSurface()))
            waiting = false;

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

    private bool HasAnyActiveStreamSurface()
    {
        HxtendBeamMjpegStreamView[] mjpegViews = FindObjectsOfType<HxtendBeamMjpegStreamView>(true);
        for (int i = 0; i < mjpegViews.Length; i++)
        {
            HxtendBeamMjpegStreamView view = mjpegViews[i];
            if (view != null && view.isActiveAndEnabled && view.gameObject.activeInHierarchy && view.HasRecentFrame)
                return true;
        }

        HxtendRtspVideoPlayerStreamView[] rtspViews = FindObjectsOfType<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
        {
            HxtendRtspVideoPlayerStreamView view = rtspViews[i];
            if (view != null && view.isActiveAndEnabled && view.gameObject.activeInHierarchy && view.HasReceivedFrame)
                return true;
        }

        HxtendVlcStreamView[] vlcViews = FindObjectsOfType<HxtendVlcStreamView>(true);
        for (int i = 0; i < vlcViews.Length; i++)
        {
            HxtendVlcStreamView view = vlcViews[i];
            if (view != null && view.isActiveAndEnabled && view.gameObject.activeInHierarchy && view.HasReceivedFrame)
                return true;
        }

        HxtendWhepVideoStreamView[] whepViews = FindObjectsOfType<HxtendWhepVideoStreamView>(true);
        for (int i = 0; i < whepViews.Length; i++)
        {
            HxtendWhepVideoStreamView view = whepViews[i];
            if (view != null && view.isActiveAndEnabled && view.gameObject.activeInHierarchy && view.HasRecentFrame)
                return true;
        }

        return false;
    }

    private bool ShouldPreserveActiveRuntimeMonitors()
    {
        return HasAnyDashboardMonitorVisible() || HasAnyActiveStreamSurface();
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
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            BindMonitorManipulator(monitor);
        BindMonitorManipulator(aitrolSystem);
    }

    private void EnsureRuntimeMonitorsReady()
    {
        ResolveRuntimeCamera();
        EnsureRuntimeWorldRoot();
        // Normalize the stream path before visual-restoration helpers run.
        // A missing optional TMP font must not leave an extra MJPEG decoder
        // alive or bypass Android's native H.264 route.
        NormalizeRuntimeWebViews();
        EnsureRuntimeMonitors();
        ParentRuntimeObjectToWorldRoot(monitorOne);
        ParentRuntimeObjectToWorldRoot(monitorTwo);
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            ParentRuntimeObjectToWorldRoot(monitor);
        ParentDiscoveredRuntimeMonitorsToWorldRoot();
        ParentRuntimeObjectToWorldRoot(aitrolSystem);
        NormalizeRuntimeRootScales();
        SaveOriginalSlots();
        BindMonitorManipulationEvents();
        ConfigureRuntimeScaleControllers();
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
            runtimeVoiceCommands = HxtendVoiceCommandController.EnsureActiveAndListening();

        if (runtimeVoiceCommands == null)
            return;

        if (!runtimeVoiceCommands.gameObject.activeSelf)
            runtimeVoiceCommands.gameObject.SetActive(true);

        if (!runtimeVoiceCommands.enabled)
            runtimeVoiceCommands.enabled = true;

        runtimeVoiceCommands.EnsureRuntimeListening(true);
    }

    private void EnsureRuntimeDashboardBridges()
    {
        // These bridges are runtime-only services. Keeping them on the active
        // jc_api object guarantees that the Apply button has a live consumer
        // even when the scene was opened without the optional prefab.
        HxtendRuntimeCommandDashboardBridge commandBridge =
            GetComponent<HxtendRuntimeCommandDashboardBridge>();
        if (commandBridge == null)
            commandBridge = gameObject.AddComponent<HxtendRuntimeCommandDashboardBridge>();

        if (!commandBridge.enabled)
            commandBridge.enabled = true;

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
            if (runtimeWorldRoot.GetComponent<HxtendRuntimeWorldRootGuard>() == null)
                runtimeWorldRoot.gameObject.AddComponent<HxtendRuntimeWorldRootGuard>();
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
        if (runtimeWorldRoot.GetComponent<HxtendRuntimeWorldRootGuard>() == null)
            runtimeWorldRoot.gameObject.AddComponent<HxtendRuntimeWorldRootGuard>();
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

    public void AnchorRuntimeMonitorToWorldRoot(GameObject monitor, int monitorIndex)
    {
        if (monitor == null || !experienceActive)
            return;

        ParentRuntimeObjectToWorldRoot(monitor);
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        if (clampedIndex >= 3)
            dashboardExtraMonitors[clampedIndex] = monitor;
    }

    private void ParentDiscoveredRuntimeMonitorsToWorldRoot()
    {
        for (int i = 1; i <= DashboardMonitorCount; i++)
        {
            GameObject namedMonitor = FindObjectByNameInLoadedScenes(RuntimeMonitorObjectName(i));
            if (namedMonitor == null)
                continue;

            ParentRuntimeObjectToWorldRoot(namedMonitor);
            if (i >= 3)
                dashboardExtraMonitors[i] = namedMonitor;
        }

        HxtendMonitorVoiceTarget[] targets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = targets[i];
            if (target == null)
                continue;

            Transform current = target.transform;
            while (current != null)
            {
                int monitorIndex = StableRuntimeMonitorIndex(current.name);
                if (monitorIndex <= 0)
                {
                    current = current.parent;
                    continue;
                }

                GameObject monitor = current.gameObject;
                ParentRuntimeObjectToWorldRoot(monitor);
                if (monitorIndex >= 3)
                    dashboardExtraMonitors[monitorIndex] = monitor;
                break;
            }
        }
    }

    private static int StableRuntimeMonitorIndex(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return 0;

        string normalized = objectName.Trim().ToLowerInvariant();
        for (int i = 1; i <= DashboardMonitorCount; i++)
        {
            string stableName = RuntimeMonitorObjectName(i).ToLowerInvariant();
            if (normalized == stableName || normalized.StartsWith(stableName + "(") || normalized.Contains(stableName))
                return i;
        }

        return 0;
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

        // The first two slots use the dashboard's direct low-latency feeds.
        // Do not attach stale serialized feeds during startup; the dashboard
        // layout remains the source of truth for monitor activation.
        if (monitorOne != null && !HasActiveDashboardMonitorFeed(1))
            SetMonitorVisible(monitorOne, false);
        if (monitorTwo != null && !HasActiveDashboardMonitorFeed(2))
            SetMonitorVisible(monitorTwo, false);

        if (monitorOne != null)
            HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(monitorOne, 1, StoredDashboardMonitorTitle(1, ""));
        if (monitorTwo != null)
            HxtendRuntimeFeatureRestorer.NormalizeMonitorPresentation(monitorTwo, 2, StoredDashboardMonitorTitle(2, ""));

        for (int monitorIndex = 3; monitorIndex <= DashboardMonitorCount; monitorIndex++)
        {
            bool hasStoredFeed = HasActiveDashboardMonitorFeed(monitorIndex);
            GameObject existing = FindExistingDashboardExtraMonitor(monitorIndex);
            if (hasStoredFeed)
                EnsureDashboardExtraMonitor(monitorIndex, false);
            else if (existing != null)
                SetMonitorVisible(existing, false);
        }
    }

    private void NormalizeRuntimeRootScales()
    {
        NormalizeRuntimeRootScale(monitorOne, 0.48f);
        NormalizeRuntimeRootScale(monitorTwo, 0.48f);
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            NormalizeRuntimeRootScale(monitor, 0.48f);
        NormalizeRuntimeRootScale(aitrolSystem, 0.48f);
    }

    private void NormalizeRuntimeRootScales(LayoutMode mode)
    {
        switch (mode)
        {
            case LayoutMode.OnlyOneNormal:
                NormalizeRuntimeRootScale(monitorOne, 0.60f);
                NormalizeRuntimeRootScale(monitorTwo, 0.46f);
                break;

            case LayoutMode.OnlyTwoAsOne:
                NormalizeRuntimeRootScale(monitorOne, 0.46f);
                NormalizeRuntimeRootScale(monitorTwo, 0.60f);
                break;

            case LayoutMode.BothNormal:
                NormalizeRuntimeRootScale(monitorOne, 0.48f);
                NormalizeRuntimeRootScale(monitorTwo, 0.48f);
                break;

            default:
                NormalizeRuntimeRootScale(monitorOne, 0.50f);
                NormalizeRuntimeRootScale(monitorTwo, 0.50f);
                break;
        }

        // AITROL keeps one stable presentation scale whether it is shown or
        // hidden, so toggling it never causes a visible resize or jump.
        NormalizeRuntimeRootScale(aitrolSystem, 0.48f);
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            NormalizeRuntimeRootScale(monitor, 0.48f);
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
        if (voiceCommandController == null)
            voiceCommandController = HxtendVoiceCommandController.EnsureActiveAndListening();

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
            voiceCommandController.EnsureRuntimeListening(true);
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
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            HideChildByName(monitor, "VoiceSelectionCanvas");
        HideChildByName(aitrolSystem, "VoiceSelectionCanvas");
    }

    private void ShowMonitorInchesLabels()
    {
        ShowMonitorInchesLabelFor(monitorOne);
        ShowMonitorInchesLabelFor(monitorTwo);
        foreach (GameObject monitor in dashboardExtraMonitors.Values)
            ShowMonitorInchesLabelFor(monitor);
    }

    private static void ShowMonitorInchesLabelFor(GameObject monitor)
    {
        if (monitor == null)
            return;

        if (HasSterisRuntimeFrame(monitor))
        {
            HideNonSterisHeaderLabels(monitor);
            return;
        }

        SetChildByNameVisible(monitor, "InchesLabel", true);
    }

    private static bool HasSterisRuntimeFrame(GameObject root)
    {
        return root != null && root.transform.Find("SterisSurgicalFrame") != null;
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

        int monitorIndex = DashboardMonitorIndex(monitor);
        if (monitorIndex > 0)
            BindDashboardFreeMoveSentinel(monitor, monitorIndex);

        manipulator.selectEntered.RemoveListener(OnMonitorManipulationStarted);
        manipulator.selectEntered.AddListener(OnMonitorManipulationStarted);
        manipulator.selectExited.RemoveListener(OnMonitorManipulationEnded);
        manipulator.selectExited.AddListener(OnMonitorManipulationEnded);
    }

    private void BindDashboardFreeMoveSentinel(GameObject monitor, int monitorIndex)
    {
        if (monitor == null)
            return;

        int clampedIndex = Mathf.Clamp(monitorIndex, 1, DashboardMonitorCount);
        HxtendDashboardFreeMoveSentinel sentinel = monitor.GetComponent<HxtendDashboardFreeMoveSentinel>();
        if (sentinel == null)
            sentinel = monitor.AddComponent<HxtendDashboardFreeMoveSentinel>();

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            scale.PrepareForFreeMove();

        sentinel.Configure(this, clampedIndex);
    }

    private static void CaptureDashboardFreeMoveSentinel(GameObject monitor, float suppressSeconds = 0f)
    {
        HxtendDashboardFreeMoveSentinel sentinel = monitor != null ? monitor.GetComponent<HxtendDashboardFreeMoveSentinel>() : null;
        if (sentinel == null)
            return;

        if (suppressSeconds > 0f)
            sentinel.SuppressFor(suppressSeconds);
        else
            sentinel.Capture();
    }

    private void CaptureVisibleDashboardFreeMoveSentinels(float suppressSeconds = 0f)
    {
        List<GameObject> monitors = GetVisibleDashboardMonitors();
        for (int i = 0; i < monitors.Count; i++)
            CaptureDashboardFreeMoveSentinel(monitors[i], suppressSeconds);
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
        // Reset the auxiliary panels together with the menu so they keep the
        // same depth and remain visible after every reset.
        HxtendRuntimeFeatureRestorer.RefreshRuntimeAuxiliaryPose();
    }

    private void OnMonitorManipulationStarted(SelectEnterEventArgs args)
    {
        Transform manipulated = args.interactableObject != null ? args.interactableObject.transform : null;
        if (IsAitrolTransform(manipulated))
        {
            aitrolManuallyPositioned = true;
            StopAnim(ref animAitrol);
            StopFollowController(aitrolSystem);
            ConfigureRuntimeScaleController(aitrolSystem);

            ScaleXR aitrolScale = aitrolSystem != null ? aitrolSystem.GetComponent<ScaleXR>() : null;
            if (aitrolScale != null)
            {
                aitrolScale.PrepareForFreeMove();
                aitrolScale.DisableFollowMe();
                aitrolScale.ClearPendingFit();
                aitrolScale.BeginManipulation();
            }

            return;
        }

        int monitorIndex = RuntimeMonitorIndexFromTransform(manipulated);
        if (monitorIndex <= 0)
            return;

        GameObject monitor = GetExistingDashboardMonitorObject(monitorIndex);
        MarkDashboardMonitorAsManual(monitorIndex);
        StopDashboardMonitorAnimation(monitor);
        StopFollowController(monitor);
        ConfigureRuntimeScaleController(monitor);

        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        if (scale != null)
        {
            scale.PrepareForFreeMove();
            scale.DisableFollowMe();
            scale.ClearPendingFit();
            scale.BeginManipulation();
        }

        dashboardMonitorManipulationActive = true;
        nextDashboardManipulationStatusAt = 0f;
        CaptureDashboardFreeMoveSentinel(monitor);
        SendDashboardStatusSoon();
    }

    private void OnMonitorManipulationEnded(SelectExitEventArgs args)
    {
        Transform manipulated = args.interactableObject != null ? args.interactableObject.transform : null;
        if (IsAitrolTransform(manipulated))
        {
            aitrolManuallyPositioned = true;
            StopAnim(ref animAitrol);

            ScaleXR aitrolScale = aitrolSystem != null ? aitrolSystem.GetComponent<ScaleXR>() : null;
            if (aitrolScale != null)
            {
                aitrolScale.EndManipulation();
                aitrolScale.PrepareForFreeMove();
                aitrolScale.DisableFollowMe();
                aitrolScale.ClearPendingFit();
            }

            FaceDashboardMonitorAtCamera(aitrolSystem);
            return;
        }

        int monitorIndex = RuntimeMonitorIndexFromTransform(manipulated);
        if (monitorIndex <= 0)
            return;

        GameObject monitor = GetExistingDashboardMonitorObject(monitorIndex);
        MarkDashboardMonitorAsManual(monitorIndex);
        StopDashboardMonitorAnimation(monitor);
        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        if (scale != null)
        {
            scale.EndManipulation();
            scale.PrepareForFreeMove();
            scale.DisableFollowMe();
            scale.ClearPendingFit();
        }

        FaceDashboardMonitorAtCamera(monitor);
        CaptureDashboardFreeMoveSentinel(monitor);
        dashboardMonitorManipulationActive = false;
        SendDashboardStatusSoon();
    }

    private bool IsRuntimeMonitorTransform(Transform candidate)
    {
        return RuntimeMonitorIndexFromTransform(candidate) > 0;
    }

    private bool IsAitrolTransform(Transform candidate)
    {
        return aitrolSystem != null && candidate != null &&
               (candidate == aitrolSystem.transform || candidate.IsChildOf(aitrolSystem.transform));
    }

    private int RuntimeMonitorIndexFromTransform(Transform candidate)
    {
        if (candidate == null)
            return 0;

        if (monitorOne != null && (candidate == monitorOne.transform || candidate.IsChildOf(monitorOne.transform)))
            return 1;

        if (monitorTwo != null && (candidate == monitorTwo.transform || candidate.IsChildOf(monitorTwo.transform)))
            return 2;

        if (aitrolSystem != null && (candidate == aitrolSystem.transform || candidate.IsChildOf(aitrolSystem.transform)))
            return 7;

        foreach (KeyValuePair<int, GameObject> pair in dashboardExtraMonitors)
        {
            GameObject monitor = pair.Value;
            if (monitor != null && (candidate == monitor.transform || candidate.IsChildOf(monitor.transform)))
                return pair.Key;
        }

        return 0;
    }


    public void RequestMonitorSnapIfNeeded()
    {
        if (!experienceActive)
        {
            ScheduleMonitorLayoutRepair();
            return;
        }

        EnsureRuntimeMonitorsReady();
        if (activeDashboardXrLayout != null)
            SeparateDashboardRuntimeMonitors();
    }

    public void RestoreVoiceCommandMonitorLayout()
    {
        if (experienceActive)
            EnsureRuntimeMonitorsReady();

        if (AnyRuntimeMonitorFollowing())
        {
            NormalizeRuntimeRootScales(currentMode);
            SnapFollowingRuntimeMonitorsIntoFov();
            return;
        }

        monitorLayoutRepairPending = false;
    }

    private bool AnyRuntimeMonitorFollowing()
    {
        return IsRuntimeMonitorFollowing(monitorOne) ||
               IsRuntimeMonitorFollowing(monitorTwo) ||
               IsRuntimeMonitorFollowing(aitrolSystem);
    }

    private static bool IsRuntimeMonitorFollowing(GameObject monitor)
    {
        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        return scale != null && scale.IsFollowing();
    }

    private void SnapFollowingRuntimeMonitorsIntoFov()
    {
        SnapFollowingRuntimeMonitorIntoFov(monitorOne);
        SnapFollowingRuntimeMonitorIntoFov(monitorTwo);
        SnapFollowingRuntimeMonitorIntoFov(aitrolSystem);
    }

    private static void SnapFollowingRuntimeMonitorIntoFov(GameObject monitor)
    {
        ScaleXR scale = monitor != null ? monitor.GetComponent<ScaleXR>() : null;
        if (scale != null && scale.IsFollowing())
            scale.SnapIntoFovNow(false);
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

        if (dashboardManuallyPositionedMonitors.Count > 0)
        {
            monitorLayoutRepairPending = false;
            return;
        }

        monitorLayoutRepairPending = true;
        monitorLayoutRepairAt = Time.unscaledTime + Mathf.Max(0.02f, layoutRepairDelay);
    }

    private void UpdateMonitorLayoutGuard()
    {
        if (!repairLayoutAfterManipulation || !experienceActive)
            return;

        if (dashboardManuallyPositionedMonitors.Count > 0)
        {
            monitorLayoutRepairPending = false;
            return;
        }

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
        if (dashboardManuallyPositionedMonitors.Count > 0)
            return false;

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
        if (dashboardManuallyPositionedMonitors.Count > 0)
            return;

        Transform anchor = xrCamera != null ? xrCamera : Camera.main != null ? Camera.main.transform : null;
        if ((!runtimeLayoutAnchorCaptured && anchor == null) || monitorOne == null || monitorTwo == null)
            return;

        if (!monitorOne.activeInHierarchy || !monitorTwo.activeInHierarchy)
            return;

        if (dashboardManuallyPositionedMonitors.Contains(1) || dashboardManuallyPositionedMonitors.Contains(2))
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
            return Mathf.Max(0.32f, monitor.transform.lossyScale.x * 0.92f);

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

        return Mathf.Clamp(max, 0.34f, 1.24f);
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
        if (anchor == null && !runtimeLayoutAnchorCaptured)
            return;

        if (!runtimeLayoutAnchorCaptured)
            CaptureRuntimeLayoutAnchor(false);

        Canvas canvas = waitingOverlayRoot.GetComponent<Canvas>();
        if (canvas != null)
        {
            Camera anchorCamera = anchor != null ? anchor.GetComponent<Camera>() : null;
            canvas.worldCamera = anchorCamera != null ? anchorCamera : Camera.main;
        }

        waitingOverlayRoot.transform.localScale = Vector3.one * 0.00105f;
        Vector3 origin = runtimeLayoutAnchorCaptured ? runtimeLayoutAnchorPosition : anchor.position;
        Vector3 forward = runtimeLayoutAnchorCaptured ? runtimeLayoutAnchorForward : Vector3.ProjectOnPlane(anchor.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        waitingOverlayRoot.transform.position = origin + forward * 2.34f + Vector3.up * -0.06f;
        Vector3 lookDirection = waitingOverlayRoot.transform.position - origin;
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

        if (xrealStatusPushCoroutine != null)
        {
            StopCoroutine(xrealStatusPushCoroutine);
            xrealStatusPushCoroutine = null;
        }
        xrealStatusPushQueued = false;

        if (procedureCoroutine != null)
        {
            StopCoroutine(procedureCoroutine);
            procedureCoroutine = null;
        }

        if (monitorLayoutCoroutine != null)
        {
            StopCoroutine(monitorLayoutCoroutine);
            monitorLayoutCoroutine = null;
        }

        if (startupPresentationRoutine != null)
        {
            StopCoroutine(startupPresentationRoutine);
            startupPresentationRoutine = null;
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
    public string monitor_3;
    public string monitor_4;
    public string monitor_5;
    public string monitor_6;
    public string monitor_7;
    public string monitor_8;
    public string monitor_9;
    public string monitor_10;
}

[System.Serializable]
public class DashboardMonitorLayoutResponse
{
    public bool ok;
    public DashboardMonitorLayoutItem[] layout;
}

[System.Serializable]
public class DashboardMonitorLayoutItem
{
    public string id;
    public string title;
    public bool enabled;
    public bool locked;
    public int slot;
    public int sourcePort;
    public string unityUrl;
    public string rtspUrl;
    public string feedUrl;
    // -1 = no real source image, 0 = server has no status, 1 = image is live.
    public int sourceStatus;
}

[System.Serializable]
public class DashboardProfileConfigResponse
{
    public bool ok;
    public DashboardProfileConfig config;
}

[System.Serializable]
public class DashboardProfileConfig
{
    public DashboardXrLayout xrLayout;
}

[System.Serializable]
public class DashboardXrLayout
{
    public string preset;
    public DashboardXrMonitor[] monitors;
}

[System.Serializable]
public class DashboardXrMonitor
{
    public string id;
    public string title;
    public float x;
    public float y;
    public float z;
    public int inches;
    public float rotation;
    public string orientation;
}
