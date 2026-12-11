using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public sealed class HxtendBeamStreamScene : MonoBehaviour
{
    private enum ViewMode
    {
        Menu,
        StreamOne,
        StreamTwo,
        Both
    }

    [Header("Network")]
    [SerializeField] private string xrealStatusApiUrl = "http://192.168.8.237:3000/api/xreal/status";
    [SerializeField] private string xrealGateStatusUrl = "http://192.168.8.237:8765/status";
    [SerializeField] private string monitorLayoutApiUrl = "http://192.168.8.237:3000/api/hxtend/monitor-layout";
    [SerializeField] private string streamOneUrl = "";
    [SerializeField] private string streamTwoUrl = "";
    [SerializeField] private float startupConnectSeconds = 5f;
    [SerializeField] private float pollIntervalSeconds = 2f;
    [SerializeField] private float probeTimeoutSeconds = 1.35f;

    [Header("Beam FOV")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private float menuDistance = 1.9f;
    [SerializeField] private float streamDistance = 1.9f;
    [SerializeField] private float uiScale = 0.00135f;

    private Canvas menuCanvas;
    private RectTransform spinnerRoot;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI hintText;
    private Button streamOneButton;
    private Button streamTwoButton;
    private Button bothButton;
    private Button refreshButton;
    private Button exitButton;
    private GameObject streamRoot;
    private Canvas streamControlsCanvas;
    private TextMeshProUGUI streamTitleText;
    private Button backButton;
    private BeamPointerFallback beamPointerFallback;

    private bool connecting = true;
    private bool xrealConnected;
    private bool streamOneAvailable;
    private bool streamTwoAvailable;
    private ViewMode mode = ViewMode.Menu;
    private Coroutine pollRoutine;

    private void Awake()
    {
        RestoreStoredStreamUrls();

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            targetCamera = FindObjectOfType<Camera>();

        Application.targetFrameRate = 50;
        Application.runInBackground = false;
        QualitySettings.vSyncCount = 0;

        EnsureEventSystem();
        BuildMenu();
        BuildStreamControls();
        EnsureBeamPointerFallback();
        PlaceMenuInFrontOfCamera();
        ShowConnecting();
    }

    private void OnEnable()
    {
        StartCoroutine(StartScene());
    }

    private void OnDisable()
    {
        if (pollRoutine != null)
        {
            StopCoroutine(pollRoutine);
            pollRoutine = null;
        }
    }

    private void Update()
    {
        if (spinnerRoot != null && spinnerRoot.gameObject.activeInHierarchy)
            spinnerRoot.Rotate(0f, 0f, -180f * Time.unscaledDeltaTime);
    }

    private IEnumerator StartScene()
    {
        connecting = true;
        ShowConnecting();

        yield return FetchXrealConnection();
        yield return FetchLayoutUrls();
        yield return ProbeStreams();

        float elapsed = 0f;
        while (elapsed < startupConnectSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            statusText.text = "CONNECTING TO SERVER";
            hintText.text = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, startupConnectSeconds)).ToString("P0");
            yield return null;
        }

        connecting = false;
        RefreshMenuState();

        if (pollRoutine == null)
            pollRoutine = StartCoroutine(PollStreams());
    }

    private IEnumerator PollStreams()
    {
        WaitForSeconds wait = new WaitForSeconds(Mathf.Max(0.5f, pollIntervalSeconds));

        while (enabled)
        {
            yield return FetchXrealConnection();
            yield return FetchLayoutUrls();

            if (mode == ViewMode.Menu)
                yield return ProbeStreams();

            if (mode == ViewMode.Menu && !connecting)
                RefreshMenuState();

            yield return wait;
        }
    }

    private void RestoreStoredStreamUrls()
    {
        streamOneUrl = HxtendQrPairingClient.GetStoredFeedUrl(1, string.Empty);
        streamTwoUrl = HxtendQrPairingClient.GetStoredFeedUrl(2, string.Empty);
    }

    private IEnumerator FetchXrealConnection()
    {
        bool connected = false;
        bool receivedStatus = false;

        if (!string.IsNullOrWhiteSpace(xrealStatusApiUrl))
        {
            using UnityWebRequest request = UnityWebRequest.Get(xrealStatusApiUrl);
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(request.downloadHandler.text))
            {
                receivedStatus = TryParseXrealStatus(request.downloadHandler.text, out connected);
            }
        }

        if (!receivedStatus && !string.IsNullOrWhiteSpace(xrealGateStatusUrl))
        {
            using UnityWebRequest request = UnityWebRequest.Get(xrealGateStatusUrl);
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(request.downloadHandler.text))
                receivedStatus = TryParseXrealGateStatus(request.downloadHandler.text, out connected);
        }

        xrealConnected = receivedStatus && connected;
    }

    private IEnumerator FetchLayoutUrls()
    {
        if (string.IsNullOrWhiteSpace(monitorLayoutApiUrl))
            yield break;

        using UnityWebRequest request = UnityWebRequest.Get(monitorLayoutApiUrl);
        request.timeout = 2;
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success || string.IsNullOrWhiteSpace(request.downloadHandler.text))
            yield break;

        try
        {
            MonitorLayoutResponse response = JsonUtility.FromJson<MonitorLayoutResponse>(request.downloadHandler.text);
            if (response?.layout == null)
                yield break;

            // The dashboard is authoritative. Clear removed slots before
            // applying the current dashboard URLs so a deleted monitor cannot
            // keep playing an old stream.
            streamOneUrl = string.Empty;
            streamTwoUrl = string.Empty;
            for (int i = 0; i < response.layout.Length; i++)
            {
                MonitorLayoutItem item = response.layout[i];
                if (item == null)
                    continue;

                string monitorUrl = !string.IsNullOrWhiteSpace(item.unityUrl)
                    ? item.unityUrl
                    : item.feedUrl;

                if (item.id == "monitor-1")
                    streamOneUrl = NormalizeMonitorFeedUrl(monitorUrl);
                else if (item.id == "monitor-2")
                    streamTwoUrl = NormalizeMonitorFeedUrl(monitorUrl);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[HxtendBeamStreamScene] Could not parse monitor layout: " + exception.Message);
        }
    }

    private string NormalizeMonitorFeedUrl(string url)
    {
        string trimmed = string.IsNullOrWhiteSpace(url) ? string.Empty : url.Trim();
#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
        if (HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(trimmed, out string dashboardMjpegUrl))
            return dashboardMjpegUrl;
#endif
        return trimmed;
    }

    private IEnumerator ProbeStreams()
    {
        bool one = false;
        bool two = false;

        yield return ProbeStream(streamOneUrl, value => one = value);
        yield return ProbeStream(streamTwoUrl, value => two = value);

        streamOneAvailable = one;
        streamTwoAvailable = two;
    }

    private void ClearStreamAvailability()
    {
        streamOneAvailable = false;
        streamTwoAvailable = false;
    }

    private IEnumerator ProbeStream(string url, Action<bool> result)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            result(false);
            yield break;
        }

        ProbeDownloadHandler handler = new ProbeDownloadHandler();
        using UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET)
        {
            downloadHandler = handler,
            timeout = Mathf.CeilToInt(Mathf.Max(1f, probeTimeoutSeconds))
        };

        UnityWebRequestAsyncOperation operation = request.SendWebRequest();
        float elapsed = 0f;

        while (!operation.isDone && elapsed < probeTimeoutSeconds && !handler.ReceivedData)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        bool ok = handler.ReceivedData ||
                  request.responseCode == 426 ||
                  (request.responseCode >= 200 && request.responseCode < 400 && request.result != UnityWebRequest.Result.ConnectionError);

        if (!operation.isDone)
            request.Abort();

        result(ok);
    }

    private void ShowConnecting()
    {
        mode = ViewMode.Menu;
        if (menuCanvas != null)
            menuCanvas.gameObject.SetActive(true);
        if (streamRoot != null)
            streamRoot.SetActive(false);
        if (streamControlsCanvas != null)
            streamControlsCanvas.gameObject.SetActive(false);

        titleText.text = "HXTEND VIEWER";
        statusText.text = "CONNECTING TO SERVER";
        hintText.text = "0%";
        SetButtonVisible(streamOneButton, false);
        SetButtonVisible(streamTwoButton, false);
        SetButtonVisible(bothButton, false);
        SetButtonVisible(refreshButton, false);
        SetButtonVisible(exitButton, false);
        if (spinnerRoot != null)
            spinnerRoot.gameObject.SetActive(true);
    }

    private void RefreshMenuState()
    {
        PlaceMenuInFrontOfCamera();
        ClearStreams();
        menuCanvas.gameObject.SetActive(true);
        if (streamControlsCanvas != null)
            streamControlsCanvas.gameObject.SetActive(false);

        if (spinnerRoot != null)
            spinnerRoot.gameObject.SetActive(false);

        bool any = streamOneAvailable || streamTwoAvailable;
        titleText.text = any ? "SELECT STREAM" : "HXTEND VIEWER";
        statusText.text = any ? "STREAMS AVAILABLE" : xrealConnected ? "NO CONNECTION AVAILABLE" : "WAITING FOR STREAM";
        hintText.text = any
            ? "Choose a live feed from the Beam pointer."
            : xrealConnected
                ? "Waiting for a source on this network."
                : "Waiting for the MJPEG feed on this network.";

        SetButtonVisible(streamOneButton, any && streamOneAvailable);
        SetButtonVisible(streamTwoButton, any && streamTwoAvailable);
        SetButtonVisible(bothButton, any && streamOneAvailable && streamTwoAvailable);
        SetButtonVisible(refreshButton, true);
        SetButtonVisible(exitButton, true);

        SetButtonPosition(refreshButton, any ? new Vector2(-120f, -190f) : new Vector2(-120f, -112f));
        SetButtonPosition(exitButton, any ? new Vector2(120f, -190f) : new Vector2(120f, -112f));
    }

    private void OpenStreamOne()
    {
        if (streamOneAvailable)
            OpenStreams(ViewMode.StreamOne);
    }

    private void OpenStreamTwo()
    {
        if (streamTwoAvailable)
            OpenStreams(ViewMode.StreamTwo);
    }

    private void OpenBoth()
    {
        if (streamOneAvailable && streamTwoAvailable)
            OpenStreams(ViewMode.Both);
    }

    private void OpenStreams(ViewMode nextMode)
    {
        mode = nextMode;
        menuCanvas.gameObject.SetActive(false);
        streamControlsCanvas.gameObject.SetActive(true);
        PlaceStreamRootInFrontOfCamera();
        ClearStreams();

        if (streamRoot == null)
            streamRoot = new GameObject("HxtendBeamStreams");

        streamRoot.SetActive(true);

        if (nextMode == ViewMode.Both)
        {
            streamTitleText.text = "STREAM 1 + STREAM 2";
            CreateStreamSurface("Beam_Stream_1", streamOneUrl, new Vector3(-0.58f, 0.08f, 0f), 1.04f, 0.585f);
            CreateStreamSurface("Beam_Stream_2", streamTwoUrl, new Vector3(0.58f, 0.08f, 0f), 1.04f, 0.585f);
        }
        else
        {
            bool isOne = nextMode == ViewMode.StreamOne;
            streamTitleText.text = isOne ? "STREAM 1" : "STREAM 2";
            CreateStreamSurface(isOne ? "Beam_Stream_1" : "Beam_Stream_2", isOne ? streamOneUrl : streamTwoUrl, new Vector3(0f, 0.08f, 0f), 1.62f, 0.91f);
        }
    }

    private void OpenMenu()
    {
        mode = ViewMode.Menu;
        RefreshMenuState();
    }

    private void RequestRefresh()
    {
        if (!connecting)
            StartCoroutine(RefreshNow());
    }

    private IEnumerator RefreshNow()
    {
        statusText.text = "CHECKING NETWORK";
        if (spinnerRoot != null)
            spinnerRoot.gameObject.SetActive(true);

        yield return FetchXrealConnection();
        yield return FetchLayoutUrls();
        if (xrealConnected)
            yield return ProbeStreams();
        else
            ClearStreamAvailability();
        RefreshMenuState();
    }

    private void ExitApp()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void CreateStreamSurface(string name, string url, Vector3 localPosition, float width, float height)
    {
        if (streamRoot == null || string.IsNullOrWhiteSpace(url))
            return;

        GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = name + "_Frame";
        frame.transform.SetParent(streamRoot.transform, false);
        frame.transform.localPosition = localPosition + new Vector3(0f, 0f, 0.025f);
        frame.transform.localRotation = Quaternion.identity;
        frame.transform.localScale = new Vector3(width + 0.055f, height + 0.055f, 0.02f);
        Destroy(frame.GetComponent<Collider>());
        frame.GetComponent<Renderer>().sharedMaterial = CreateMaterial("HxtendBeamStreamFrame", new Color32(11, 30, 38, 255));

        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
        surface.name = name + "_LowLatencySurface";
        surface.transform.SetParent(streamRoot.transform, false);
        surface.transform.localPosition = localPosition + new Vector3(0f, 0f, -0.018f);
        surface.transform.localRotation = Quaternion.identity;
        surface.transform.localScale = new Vector3(width, height, 0.006f);
        Destroy(surface.GetComponent<Collider>());

        Renderer renderer = surface.GetComponent<Renderer>();
        renderer.sharedMaterial = CreateMaterial("HxtendBeamStreamWaitingMaterial", Color.black);

        HxtendBeamMjpegStreamView streamView = surface.AddComponent<HxtendBeamMjpegStreamView>();
        streamView.Configure(url, renderer);
    }

    private void ClearStreams()
    {
        if (streamRoot == null)
            return;

        for (int i = streamRoot.transform.childCount - 1; i >= 0; i--)
            Destroy(streamRoot.transform.GetChild(i).gameObject);
    }

    private void BuildMenu()
    {
        GameObject root = new GameObject("HxtendBeamMenu");
        menuCanvas = root.AddComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.WorldSpace;
        menuCanvas.worldCamera = targetCamera;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<TrackedDeviceGraphicRaycaster>();
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 12f;

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(980f, 620f);

        Image panel = CreateImage(root.transform, "Panel", Vector2.zero, rect.sizeDelta, new Color32(4, 11, 18, 235));
        panel.raycastTarget = false;
        CreateImage(root.transform, "TopLine", new Vector2(0f, 246f), new Vector2(610f, 2f), new Color32(52, 218, 236, 210)).raycastTarget = false;
        CreateImage(root.transform, "BottomLine", new Vector2(0f, -245f), new Vector2(610f, 2f), new Color32(52, 218, 236, 150)).raycastTarget = false;

        titleText = CreateText(root.transform, "Title", "HXTEND VIEWER", 32, FontStyles.Bold, new Vector2(0f, 188f), new Vector2(700f, 70f));
        statusText = CreateText(root.transform, "Status", "CONNECTING TO SERVER", 25, FontStyles.Bold, new Vector2(0f, 104f), new Vector2(780f, 70f));
        hintText = CreateText(root.transform, "Hint", "0%", 19, FontStyles.Normal, new Vector2(0f, 56f), new Vector2(760f, 54f));
        hintText.color = new Color32(169, 212, 224, 255);

        spinnerRoot = CreateSpinner(root.transform, new Vector2(0f, -54f));

        streamOneButton = CreateButton(root.transform, "StreamOneButton", "STREAM 1", new Vector2(-250f, -74f), new Vector2(210f, 82f), OpenStreamOne);
        streamTwoButton = CreateButton(root.transform, "StreamTwoButton", "STREAM 2", new Vector2(0f, -74f), new Vector2(210f, 82f), OpenStreamTwo);
        bothButton = CreateButton(root.transform, "BothButton", "BOTH", new Vector2(250f, -74f), new Vector2(210f, 82f), OpenBoth);
        refreshButton = CreateButton(root.transform, "RefreshButton", "REFRESH", new Vector2(-120f, -190f), new Vector2(210f, 62f), RequestRefresh);
        exitButton = CreateButton(root.transform, "ExitButton", "EXIT APP", new Vector2(120f, -190f), new Vector2(210f, 62f), ExitApp);
    }

    private void BuildStreamControls()
    {
        GameObject root = new GameObject("HxtendBeamStreamControls");
        streamControlsCanvas = root.AddComponent<Canvas>();
        streamControlsCanvas.renderMode = RenderMode.WorldSpace;
        streamControlsCanvas.worldCamera = targetCamera;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<TrackedDeviceGraphicRaycaster>();
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 12f;

        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(980f, 220f);

        streamTitleText = CreateText(root.transform, "StreamTitle", "STREAM", 25, FontStyles.Bold, new Vector2(0f, 45f), new Vector2(520f, 60f));
        backButton = CreateButton(root.transform, "BackButton", "BACK", new Vector2(0f, -40f), new Vector2(210f, 64f), OpenMenu);
        streamControlsCanvas.gameObject.SetActive(false);
    }

    private void PlaceMenuInFrontOfCamera()
    {
        if (menuCanvas == null || targetCamera == null)
            return;

        Transform t = menuCanvas.transform;
        t.position = targetCamera.transform.position + targetCamera.transform.forward * menuDistance;
        t.rotation = Quaternion.LookRotation(t.position - targetCamera.transform.position, targetCamera.transform.up);
        t.localScale = Vector3.one * uiScale;
    }

    private void PlaceStreamRootInFrontOfCamera()
    {
        if (streamRoot == null)
            streamRoot = new GameObject("HxtendBeamStreams");

        if (targetCamera == null)
            return;

        Transform streamTransform = streamRoot.transform;
        streamTransform.position = targetCamera.transform.position + targetCamera.transform.forward * streamDistance + targetCamera.transform.up * 0.18f;
        streamTransform.rotation = Quaternion.LookRotation(streamTransform.position - targetCamera.transform.position, targetCamera.transform.up);
        streamTransform.localScale = Vector3.one;

        if (streamControlsCanvas != null)
        {
            Transform controls = streamControlsCanvas.transform;
            controls.position = targetCamera.transform.position + targetCamera.transform.forward * streamDistance - targetCamera.transform.up * 0.76f;
            controls.rotation = Quaternion.LookRotation(controls.position - targetCamera.transform.position, targetCamera.transform.up);
            controls.localScale = Vector3.one * uiScale;
        }
    }

    private static Image CreateImage(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        Image image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, int fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(226, 248, 252, 255);
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        Image image = CreateImage(parent, name, position, size, new Color32(9, 35, 45, 245));
        Button button = image.gameObject.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(9, 35, 45, 245);
        colors.highlightedColor = new Color32(19, 78, 92, 255);
        colors.pressedColor = new Color32(62, 221, 238, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(14, 20, 25, 120);
        colors.fadeDuration = 0.05f;
        button.colors = colors;
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        TextMeshProUGUI text = CreateText(image.transform, "Label", label, 20, FontStyles.Bold, Vector2.zero, size);
        text.color = new Color32(230, 252, 255, 255);
        return button;
    }

    private static RectTransform CreateSpinner(Transform parent, Vector2 position)
    {
        GameObject root = new GameObject("Spinner");
        root.transform.SetParent(parent, false);
        RectTransform rect = root.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(100f, 100f);

        for (int i = 0; i < 12; i++)
        {
            float alpha = Mathf.Lerp(55f, 255f, i / 11f);
            Image bar = CreateImage(root.transform, "Tick_" + i, Vector2.zero, new Vector2(8f, 26f), new Color32(69, 234, 246, (byte)alpha));
            RectTransform tick = bar.rectTransform;
            tick.localRotation = Quaternion.Euler(0f, 0f, i * 30f);
            tick.anchoredPosition = tick.localRotation * new Vector3(0f, 36f, 0f);
            bar.raycastTarget = false;
        }

        return rect;
    }

    private static void SetButtonVisible(Button button, bool visible)
    {
        if (button != null)
            button.gameObject.SetActive(visible);
    }

    private static void SetButtonPosition(Button button, Vector2 position)
    {
        if (button == null)
            return;

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null)
            rect.anchoredPosition = position;
    }

    private static bool TryParseXrealStatus(string json, out bool connected)
    {
        connected = false;

        try
        {
            XrealStatusResponse response = JsonUtility.FromJson<XrealStatusResponse>(json);
            if (response?.data == null)
                return false;

            for (int i = 0; i < response.data.Length; i++)
            {
                XrealStatusDevice device = response.data[i];
                if (device != null && (device.connected || device.status == 1))
                {
                    connected = true;
                    return true;
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryParseXrealGateStatus(string json, out bool connected)
    {
        connected = false;

        try
        {
            XrealGateStatus response = JsonUtility.FromJson<XrealGateStatus>(json);
            connected = response != null && response.connected;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Material CreateMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        return material;
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject go = new GameObject("EventSystem");
            eventSystem = go.AddComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<XRUIInputModule>() == null)
            eventSystem.gameObject.AddComponent<XRUIInputModule>();
    }

    private void EnsureBeamPointerFallback()
    {
        if (beamPointerFallback != null)
            return;

        GameObject pointerObject = new GameObject("Hxtend Beam Pointer Fallback");
        beamPointerFallback = pointerObject.AddComponent<BeamPointerFallback>();
        beamPointerFallback.Configure(targetCamera);
    }

    [Serializable]
    private sealed class MonitorLayoutResponse
    {
        public MonitorLayoutItem[] layout;
    }

    [Serializable]
    private sealed class MonitorLayoutItem
    {
        public string id;
        public string unityUrl;
        public string feedUrl;
    }

    [Serializable]
    private sealed class XrealStatusResponse
    {
        public XrealStatusDevice[] data;
    }

    [Serializable]
    private sealed class XrealStatusDevice
    {
        public bool connected;
        public int status;
    }

    [Serializable]
    private sealed class XrealGateStatus
    {
        public bool connected;
    }

    private sealed class ProbeDownloadHandler : DownloadHandlerScript
    {
        public bool ReceivedData { get; private set; }

        protected override bool ReceiveData(byte[] data, int dataLength)
        {
            if (data != null && dataLength > 0)
            {
                ReceivedData = true;
                return false;
            }

            return true;
        }
    }

    private sealed class BeamPointerFallback : MonoBehaviour
    {
        private Camera targetCamera;
        private EventSystem eventSystem;
        private PointerEventData pointerEventData;
        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>(16);
        private Button hoveredButton;
        private RectTransform reticle;
        private Image reticleRing;
        private Image reticleDot;
        private Vector2 lastPointerPosition;
        private bool hasLastPointerPosition;
        private float lastClickTime = -10f;

        public void Configure(Camera camera)
        {
            targetCamera = camera != null ? camera : Camera.main;
            eventSystem = EventSystem.current != null ? EventSystem.current : FindObjectOfType<EventSystem>();
            pointerEventData = new PointerEventData(eventSystem);
            BuildReticle();
        }

        private void Update()
        {
            if (eventSystem == null)
            {
                eventSystem = EventSystem.current != null ? EventSystem.current : FindObjectOfType<EventSystem>();
                if (eventSystem == null)
                    return;

                pointerEventData = new PointerEventData(eventSystem);
            }

            Vector2 pointerPosition = GetPointerPosition();
            Button nextButton = RaycastButton(pointerPosition);
            SetHover(nextButton);
            UpdateReticle(pointerPosition, nextButton != null);

            if (nextButton != null && WasPressedThisFrame() && Time.unscaledTime - lastClickTime > 0.22f)
            {
                lastClickTime = Time.unscaledTime;
                pointerEventData.position = pointerPosition;
                ExecuteEvents.Execute(nextButton.gameObject, pointerEventData, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(nextButton.gameObject, pointerEventData, ExecuteEvents.pointerUpHandler);
                nextButton.onClick.Invoke();
            }
        }

        private Button RaycastButton(Vector2 pointerPosition)
        {
            raycastResults.Clear();
            pointerEventData.Reset();
            pointerEventData.position = pointerPosition;
            eventSystem.RaycastAll(pointerEventData, raycastResults);

            Button bestButton = FindFirstButton();
            if (bestButton != null)
                return bestButton;

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if ((pointerPosition - center).sqrMagnitude < 4f)
                return null;

            raycastResults.Clear();
            pointerEventData.Reset();
            pointerEventData.position = center;
            eventSystem.RaycastAll(pointerEventData, raycastResults);
            return FindFirstButton();
        }

        private Button FindFirstButton()
        {
            for (int i = 0; i < raycastResults.Count; i++)
            {
                Button button = raycastResults[i].gameObject.GetComponentInParent<Button>();
                if (button != null && button.IsActive() && button.IsInteractable())
                    return button;
            }

            return null;
        }

        private void SetHover(Button button)
        {
            if (hoveredButton == button)
                return;

            hoveredButton = button;
            if (eventSystem != null)
                eventSystem.SetSelectedGameObject(button != null ? button.gameObject : null);
        }

        private Vector2 GetPointerPosition()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                Vector2 touchPosition = Input.GetTouch(0).position;
                SavePointerPosition(touchPosition);
                return touchPosition;
            }

            Vector2 mousePosition = Input.mousePosition;
            if (mousePosition.sqrMagnitude > 4f)
            {
                SavePointerPosition(mousePosition);
                return mousePosition;
            }
#endif

#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Touchscreen touchscreen = UnityEngine.InputSystem.Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.isPressed)
            {
                Vector2 touchPosition = touchscreen.primaryTouch.position.ReadValue();
                SavePointerPosition(touchPosition);
                return touchPosition;
            }

            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                Vector2 nextPosition = mouse.position.ReadValue();
                if (nextPosition.sqrMagnitude > 4f)
                {
                    SavePointerPosition(nextPosition);
                    return nextPosition;
                }
            }
#endif

            if (hasLastPointerPosition)
                return lastPointerPosition;

            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        private void SavePointerPosition(Vector2 position)
        {
            lastPointerPosition = position;
            hasLastPointerPosition = true;
        }

        private static bool WasPressedThisFrame()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0) ||
                Input.GetButtonDown("Submit") ||
                Input.GetButtonDown("Fire1") ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                return true;
            }

            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                    return true;
            }
#endif

#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return true;

            UnityEngine.InputSystem.Touchscreen touchscreen = UnityEngine.InputSystem.Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
                return true;

            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                return true;

            UnityEngine.InputSystem.Gamepad gamepad = UnityEngine.InputSystem.Gamepad.current;
            if (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame))
                return true;
#endif

            return false;
        }

        private void BuildReticle()
        {
            // Beam already renders its own pointer; keep this fallback input-only to avoid an extra square on press.
        }

        private void UpdateReticle(Vector2 pointerPosition, bool overButton)
        {
            if (reticle == null)
                return;

            reticle.position = pointerPosition;
            reticle.sizeDelta = overButton ? new Vector2(42f, 42f) : new Vector2(30f, 30f);

            if (reticleRing != null)
                reticleRing.color = overButton ? new Color32(71, 240, 255, 235) : new Color32(77, 230, 245, 155);

            if (reticleDot != null)
                reticleDot.color = overButton ? new Color32(255, 255, 255, 255) : new Color32(229, 252, 255, 210);
        }
    }
}
