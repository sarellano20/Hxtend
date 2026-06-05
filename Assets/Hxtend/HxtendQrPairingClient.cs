using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using ZXing;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

public sealed class HxtendQrPairingClient : MonoBehaviour
{
    public const string PairingCompletedKey = "HxtendQrPairingCompleted";
    public const string Feed1UrlKey = "HxtendPairingFeed1Url";
    public const string Feed2UrlKey = "HxtendPairingFeed2Url";
    public const string Feed3UrlKey = "HxtendPairingFeed3Url";
    public const string HeartbeatUrlKey = "HxtendPairingHeartbeatUrl";
    public const string DisconnectUrlKey = "HxtendPairingDisconnectUrl";
    public const string DeviceIdKey = "HxtendPairingDeviceId";
    public const string DeviceNameKey = "HxtendPairingDeviceName";

    [Header("Device")]
    public string deviceName = "Meta Quest Pro";
    public string deviceId = "";

    [Header("Fallback")]
    public string boxIp = "192.168.8.221";
    public int gatePort = 8765;
    public bool allowManualPairingButton = true;

    [Header("Quest Pro Direct Pairing")]
    public bool skipQrPairingPanel = true;
    public bool autoPairFromConfiguredBoxIp = true;
    public bool refreshDirectPairingOnLaunch = true;
    public bool allowFallbackFeedsWithoutPairing = true;
    public float directPairTimeoutSeconds = 3f;
    public int feed1Port = 8001;
    public int feed2Port = 8002;
    public int feed3Port = 8003;

    [Header("Pairing Result")]
    public bool isPaired;
    public string feed1Url;
    public string feed2Url;
    public string feed3Url;
    public string heartbeatUrl;
    public string disconnectUrl;

    [Header("Heartbeat")]
    public bool sendHeartbeat = true;
    public float heartbeatIntervalSeconds = 3f;

    public event Action<string, string> OnFeedsReady;
    public event Action<string> OnPairingError;

    private WebCamTexture cameraTexture;
    private BarcodeReaderGeneric barcodeReader;
    private Coroutine heartbeatRoutine;
    private bool pairingInProgress;
    private bool pairingSucceeded;
    private string lastPairingError;
    private RectTransform pairingPanel;
    private RawImage cameraPreview;
    private TextMeshProUGUI statusText;

    [Serializable]
    private sealed class PairResponse
    {
        public bool ok;
        public bool paired;
        public string deviceId;
        public string name;
        public string boxIp;
        public int gatePort;
        public string feed1Url;
        public string feed2Url;
        public string feed3Url;
        public string heartbeatUrl;
        public string disconnectUrl;
    }

    public bool HasStoredPairing =>
        PlayerPrefs.GetInt(PairingCompletedKey, 0) == 1 &&
        !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(Feed1UrlKey, string.Empty));

    private void Awake()
    {
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        if (string.IsNullOrWhiteSpace(deviceId))
            deviceId = PlayerPrefs.GetString(DeviceIdKey, SystemInfo.deviceUniqueIdentifier);

        RestoreStoredPairing();
    }

    private void OnEnable()
    {
        RestoreStoredPairing();
    }

    private void OnDisable()
    {
        StopCamera();
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
            StartHeartbeat();
    }

    private void OnApplicationQuit()
    {
        SendDisconnect();
    }

    public static string GetStoredFeedUrl(int monitorIndex, string fallbackUrl)
    {
        string key = monitorIndex == 2 ? Feed2UrlKey : monitorIndex == 3 ? Feed3UrlKey : Feed1UrlKey;
        string value = PlayerPrefs.GetString(key, string.Empty);
        return string.IsNullOrWhiteSpace(value) ? fallbackUrl : value;
    }

    public static void ResetStoredPairing()
    {
        PlayerPrefs.DeleteKey(PairingCompletedKey);
        PlayerPrefs.DeleteKey(Feed1UrlKey);
        PlayerPrefs.DeleteKey(Feed2UrlKey);
        PlayerPrefs.DeleteKey(Feed3UrlKey);
        PlayerPrefs.DeleteKey(HeartbeatUrlKey);
        PlayerPrefs.DeleteKey(DisconnectUrlKey);
        PlayerPrefs.DeleteKey(DeviceIdKey);
        PlayerPrefs.DeleteKey(DeviceNameKey);
        PlayerPrefs.Save();
    }

    public IEnumerator RunPairingIfNeeded(Transform parent, HxtendLanguageManager languageManager)
    {
        RestoreStoredPairing();
        if (skipQrPairingPanel)
        {
            if (HasStoredPairing && !refreshDirectPairingOnLaunch)
            {
                StartHeartbeat();
                BeginQuestConnectedReporting();
                yield break;
            }

            yield return RunDirectPairingWithoutQr(languageManager);
            yield break;
        }

        if (HasStoredPairing)
        {
            StartHeartbeat();
            BeginQuestConnectedReporting();
            yield break;
        }

        BuildPairingPanel(parent, languageManager);
        yield return EnsureCameraPermission();

        bool cameraAvailable = CanUseCamera();
        if (!cameraAvailable)
            SetStatus(languageManager, "Camera permission is required to scan the QR code.");
        else
            cameraAvailable = StartCamera(languageManager);

        pairingSucceeded = false;
        lastPairingError = string.Empty;

        float nextScan = 0f;
        while (!pairingSucceeded)
        {
            if (cameraAvailable && cameraTexture != null && cameraTexture.isPlaying && cameraTexture.width > 32 && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.25f;
                TryDecodeCameraFrame(languageManager);
            }

            yield return null;
        }

        SetStatus(languageManager, "Stream pairing complete");
        yield return new WaitForSecondsRealtime(0.8f);
        StopCamera();
        if (pairingPanel != null)
            Destroy(pairingPanel.gameObject);
    }

    public void PairFromQrText(string qrText)
    {
        if (string.IsNullOrWhiteSpace(qrText))
        {
            NotifyError("QR text is empty.");
            return;
        }

        StartCoroutine(PairRoutine(BuildUrlWithDevice(qrText.Trim())));
    }

    public void PairFromConfiguredBoxIp()
    {
        StartCoroutine(PairRoutine(BuildUrlWithDevice(BuildBoxUrl(gatePort, "/pair"))));
    }

    private IEnumerator RunDirectPairingWithoutQr(HxtendLanguageManager languageManager)
    {
        StopCamera();
        if (pairingPanel != null)
            Destroy(pairingPanel.gameObject);

        pairingSucceeded = false;
        lastPairingError = string.Empty;

        if (autoPairFromConfiguredBoxIp)
        {
            int timeout = Mathf.Max(1, Mathf.CeilToInt(directPairTimeoutSeconds));
            SetStatus(languageManager, "Pairing stream...");
            yield return StartCoroutine(PairRoutine(BuildUrlWithDevice(BuildBoxUrl(gatePort, "/pair")), false, timeout));
        }

        if (pairingSucceeded)
            yield break;

        if (allowFallbackFeedsWithoutPairing)
        {
            ApplyFallbackDirectPairing();
            yield break;
        }

        if (HasStoredPairing)
        {
            StartHeartbeat();
            BeginQuestConnectedReporting();
            yield break;
        }

        NotifyError(string.IsNullOrWhiteSpace(lastPairingError) ? "Direct pairing failed." : lastPairingError);
    }

    private void TryDecodeCameraFrame(HxtendLanguageManager languageManager)
    {
        try
        {
            barcodeReader ??= new BarcodeReaderGeneric
            {
                AutoRotate = true
            };
            barcodeReader.Options.TryInverted = true;

            Color32[] pixels = cameraTexture.GetPixels32();
            byte[] raw = new byte[pixels.Length * 4];
            for (int i = 0, j = 0; i < pixels.Length; i++)
            {
                raw[j++] = pixels[i].r;
                raw[j++] = pixels[i].g;
                raw[j++] = pixels[i].b;
                raw[j++] = pixels[i].a;
            }

            Result result = barcodeReader.Decode(raw, cameraTexture.width, cameraTexture.height, RGBLuminanceSource.BitmapFormat.RGBA32);
            if (result == null || pairingInProgress)
                return;

            SetStatus(languageManager, "Pairing stream...");
            StartCoroutine(PairRoutine(BuildUrlWithDevice(result.Text.Trim())));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HxTend QR] Decode skipped: " + e.Message);
        }
    }

    private IEnumerator PairRoutine(string url, bool notifyOnFailure = true, int timeoutSeconds = 5)
    {
        if (pairingInProgress)
            yield break;

        pairingInProgress = true;
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = Mathf.Max(1, timeoutSeconds);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                pairingInProgress = false;
                ReportPairingFailure("Pairing failed: " + request.error, notifyOnFailure);
                yield break;
            }

            PairResponse response = null;
            try
            {
                response = JsonUtility.FromJson<PairResponse>(request.downloadHandler.text);
            }
            catch (Exception e)
            {
                pairingInProgress = false;
                ReportPairingFailure("Invalid pairing JSON: " + e.Message, notifyOnFailure);
                yield break;
            }

            if (response == null || !response.ok)
            {
                pairingInProgress = false;
                ReportPairingFailure("Pairing response was not OK.", notifyOnFailure);
                yield break;
            }

            ApplyPairing(response);
        }

        pairingInProgress = false;
    }

    private void ApplyPairing(PairResponse response)
    {
        isPaired = true;
        pairingSucceeded = true;
        if (!string.IsNullOrWhiteSpace(response.deviceId)) deviceId = response.deviceId;
        if (!string.IsNullOrWhiteSpace(response.name)) deviceName = response.name;

        feed1Url = response.feed1Url;
        feed2Url = response.feed2Url;
        feed3Url = response.feed3Url;
        heartbeatUrl = response.heartbeatUrl;
        disconnectUrl = response.disconnectUrl;

        if (string.IsNullOrWhiteSpace(feed1Url))
            feed1Url = BuildFeedUrl(feed1Port);
        if (string.IsNullOrWhiteSpace(feed2Url))
            feed2Url = BuildFeedUrl(feed2Port);
        if (string.IsNullOrWhiteSpace(feed3Url))
            feed3Url = BuildFeedUrl(feed3Port);

        PlayerPrefs.SetInt(PairingCompletedKey, 1);
        PlayerPrefs.SetString(DeviceIdKey, deviceId ?? string.Empty);
        PlayerPrefs.SetString(DeviceNameKey, deviceName ?? string.Empty);
        PlayerPrefs.SetString(Feed1UrlKey, feed1Url ?? string.Empty);
        PlayerPrefs.SetString(Feed2UrlKey, feed2Url ?? string.Empty);
        PlayerPrefs.SetString(Feed3UrlKey, feed3Url ?? string.Empty);
        PlayerPrefs.SetString(HeartbeatUrlKey, heartbeatUrl ?? string.Empty);
        PlayerPrefs.SetString(DisconnectUrlKey, disconnectUrl ?? string.Empty);
        PlayerPrefs.Save();

        Debug.Log($"[HxTend DirectPairing] Device paired. Feed 1: {feed1Url} | Feed 2: {feed2Url}");
        OnFeedsReady?.Invoke(feed1Url, feed2Url);
        StartHeartbeat();
        BeginQuestConnectedReporting();
    }

    private void ApplyFallbackDirectPairing()
    {
        PairResponse response = new PairResponse
        {
            ok = true,
            paired = true,
            deviceId = deviceId,
            name = deviceName,
            boxIp = boxIp,
            gatePort = gatePort,
            feed1Url = BuildFeedUrl(feed1Port),
            feed2Url = BuildFeedUrl(feed2Port),
            feed3Url = BuildFeedUrl(feed3Port),
            heartbeatUrl = heartbeatUrl,
            disconnectUrl = disconnectUrl
        };

        Debug.Log("[HxTend DirectPairing] QR skipped. Using configured Quest Pro feed URLs.");
        ApplyPairing(response);
    }

    private void RestoreStoredPairing()
    {
        feed1Url = PlayerPrefs.GetString(Feed1UrlKey, feed1Url);
        feed2Url = PlayerPrefs.GetString(Feed2UrlKey, feed2Url);
        feed3Url = PlayerPrefs.GetString(Feed3UrlKey, feed3Url);
        heartbeatUrl = PlayerPrefs.GetString(HeartbeatUrlKey, heartbeatUrl);
        disconnectUrl = PlayerPrefs.GetString(DisconnectUrlKey, disconnectUrl);
        deviceId = PlayerPrefs.GetString(DeviceIdKey, string.IsNullOrWhiteSpace(deviceId) ? SystemInfo.deviceUniqueIdentifier : deviceId);
        deviceName = PlayerPrefs.GetString(DeviceNameKey, deviceName);
        isPaired = HasStoredPairing;
    }

    private string BuildUrlWithDevice(string baseUrl)
    {
        string separator = baseUrl.Contains("?") ? "&" : "?";
        return baseUrl
            + separator
            + "name=" + UnityWebRequest.EscapeURL(deviceName)
            + "&deviceId=" + UnityWebRequest.EscapeURL(deviceId);
    }

    private string BuildFeedUrl(int port)
    {
        return BuildBoxUrl(port, "/feed");
    }

    private string BuildBoxUrl(int port, string path)
    {
        string scheme = "http";
        string host = string.IsNullOrWhiteSpace(boxIp) ? "192.168.8.221" : boxIp.Trim().TrimEnd('/');

        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Uri uri = new Uri(host);
                scheme = uri.Scheme;
                host = uri.Host;
            }
            catch
            {
                if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                    host = host.Substring("http://".Length);
                else if (host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    host = host.Substring("https://".Length);

                host = host.Trim('/');
            }
        }

        path = string.IsNullOrWhiteSpace(path) ? string.Empty : path.StartsWith("/") ? path : "/" + path;
        return $"{scheme}://{host}:{port}{path}";
    }

    private void StartHeartbeat()
    {
        if (!sendHeartbeat || string.IsNullOrWhiteSpace(heartbeatUrl))
            return;

        if (heartbeatRoutine != null)
            StopCoroutine(heartbeatRoutine);

        heartbeatRoutine = StartCoroutine(HeartbeatRoutine());
    }

    private IEnumerator HeartbeatRoutine()
    {
        while (isPaired && sendHeartbeat)
        {
            if (!string.IsNullOrWhiteSpace(heartbeatUrl))
            {
                using (UnityWebRequest request = UnityWebRequest.Get(BuildUrlWithDevice(heartbeatUrl)))
                {
                    request.timeout = 2;
                    yield return request.SendWebRequest();
                }
            }

            yield return new WaitForSecondsRealtime(heartbeatIntervalSeconds);
        }
    }

    private void SendDisconnect()
    {
        if (string.IsNullOrWhiteSpace(disconnectUrl))
            return;

        UnityWebRequest request = UnityWebRequest.Get(BuildUrlWithDevice(disconnectUrl));
        request.timeout = 1;
        request.SendWebRequest();
    }

    private void BeginQuestConnectedReporting()
    {
        try
        {
            HxtendXrealConnectionReporter.EnsureReporter().BeginReporting();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HxTend DirectPairing] Quest connected report could not start: " + e.Message);
        }
    }

    private IEnumerator EnsureCameraPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Permission.RequestUserPermission(Permission.Camera);
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!Permission.HasUserAuthorizedPermission(Permission.Camera) && Time.realtimeSinceStartup < deadline)
                yield return null;
        }
#else
        yield return null;
#endif
    }

    private static bool CanUseCamera()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
        return true;
#endif
    }

    private bool StartCamera(HxtendLanguageManager languageManager)
    {
        if (cameraTexture != null && cameraTexture.isPlaying)
            return true;

        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices == null || devices.Length == 0)
        {
            SetStatus(languageManager, "Camera API is not available on this headset. Use manual pairing.");
            Debug.LogWarning("[HxTend QR] No WebCamTexture camera devices are exposed by this Quest runtime.");
            return false;
        }

        string cameraName = string.Empty;
        for (int i = 0; i < devices.Length; i++)
        {
            if (!devices[i].isFrontFacing)
            {
                cameraName = devices[i].name;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(cameraName) && devices.Length > 0)
            cameraName = devices[0].name;

        cameraTexture = string.IsNullOrWhiteSpace(cameraName)
            ? new WebCamTexture(1280, 960, 30)
            : new WebCamTexture(cameraName, 1280, 960, 30);

        if (cameraPreview != null)
            cameraPreview.texture = cameraTexture;

        cameraTexture.Play();
        return true;
    }

    private void StopCamera()
    {
        if (cameraTexture != null)
        {
            if (cameraTexture.isPlaying)
                cameraTexture.Stop();
            Destroy(cameraTexture);
            cameraTexture = null;
        }
    }

    private void BuildPairingPanel(Transform parent, HxtendLanguageManager languageManager)
    {
        if (pairingPanel != null)
            Destroy(pairingPanel.gameObject);

        Transform rootParent = parent != null ? parent : transform;
        GameObject panelObject = new GameObject("QrStreamPairingPanel", typeof(RectTransform));
        panelObject.transform.SetParent(rootParent, false);
        pairingPanel = panelObject.GetComponent<RectTransform>();
        pairingPanel.anchorMin = new Vector2(0.5f, 0.5f);
        pairingPanel.anchorMax = new Vector2(0.5f, 0.5f);
        pairingPanel.anchoredPosition = Vector2.zero;
        pairingPanel.sizeDelta = new Vector2(780f, 520f);

        Image background = panelObject.AddComponent<Image>();
        background.color = new Color32(3, 12, 18, 238);
        background.raycastTarget = true;
        Outline outline = panelObject.AddComponent<Outline>();
        outline.effectColor = new Color32(72, 232, 244, 135);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        TextMeshProUGUI title = CreateText(pairingPanel, "Title", Translate(languageManager, "Stream Pairing"), 34f, FontStyles.Bold, new Vector2(0f, 205f), new Vector2(660f, 48f));
        title.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI body = CreateText(pairingPanel, "Body", Translate(languageManager, "Please scan the QR code with your phone camera to pair the stream."), 22f, FontStyles.Normal, new Vector2(0f, 153f), new Vector2(680f, 58f));
        body.alignment = TextAlignmentOptions.Center;

        RectTransform previewRect = CreateRect(pairingPanel, "CameraPreview", new Vector2(0f, -15f), new Vector2(560f, 315f));
        cameraPreview = previewRect.gameObject.AddComponent<RawImage>();
        cameraPreview.color = Color.white;
        Outline previewOutline = previewRect.gameObject.AddComponent<Outline>();
        previewOutline.effectColor = new Color32(75, 232, 244, 120);
        previewOutline.effectDistance = new Vector2(1f, -1f);

        statusText = CreateText(pairingPanel, "Status", Translate(languageManager, "Point the Quest camera at the QR code shown on the HxTend box."), 20f, FontStyles.Bold, new Vector2(0f, -210f), new Vector2(680f, 48f));
        statusText.alignment = TextAlignmentOptions.Center;

        if (allowManualPairingButton)
        {
            Button button = CreateButton(pairingPanel, "ManualPairButton", Translate(languageManager, "Pair manually"), new Vector2(0f, -258f));
            button.onClick.AddListener(() =>
            {
                if (!pairingInProgress)
                {
                    SetStatus(languageManager, "Pairing stream...");
                    PairFromConfiguredBoxIp();
                }
            });
        }
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.color = new Color32(214, 244, 248, 255);
        label.enableWordWrapping = true;
        label.raycastTarget = false;
        HxtendLanguageManager.Instance?.ApplyLanguageFont(label);
        return label;
    }

    private static Button CreateButton(Transform parent, string name, string label, Vector2 position)
    {
        RectTransform rect = CreateRect(parent, name, position, new Vector2(210f, 54f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(9, 55, 63, 235);
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(90, 237, 245, 120);
        outline.effectDistance = new Vector2(1f, -1f);
        Button button = rect.gameObject.AddComponent<Button>();
        TextMeshProUGUI text = CreateText(rect, "Label", label, 18f, FontStyles.Bold, Vector2.zero, new Vector2(180f, 32f));
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private void SetStatus(HxtendLanguageManager languageManager, string key)
    {
        if (statusText != null)
            statusText.text = Translate(languageManager, key);
    }

    private static string Translate(HxtendLanguageManager languageManager, string key)
    {
        return languageManager != null ? languageManager.Translate(key) : key;
    }

    private void NotifyError(string message)
    {
        lastPairingError = message;
        Debug.LogError("[HxTend DirectPairing] " + message);
        if (statusText != null)
            statusText.text = message;
        OnPairingError?.Invoke(message);
    }

    private void ReportPairingFailure(string message, bool notify)
    {
        lastPairingError = message;
        if (notify)
        {
            NotifyError(message);
            return;
        }

        Debug.LogWarning("[HxTend DirectPairing] " + message);
    }
}
