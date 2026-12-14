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
    public const string Feed4UrlKey = "HxtendPairingFeed4Url";
    public const string Feed5UrlKey = "HxtendPairingFeed5Url";
    public const string Feed6UrlKey = "HxtendPairingFeed6Url";
    public const string Feed7UrlKey = "HxtendPairingFeed7Url";
    public const string Feed8UrlKey = "HxtendPairingFeed8Url";
    public const string Feed9UrlKey = "HxtendPairingFeed9Url";
    public const string Feed10UrlKey = "HxtendPairingFeed10Url";
    public const string HeartbeatUrlKey = "HxtendPairingHeartbeatUrl";
    public const string DisconnectUrlKey = "HxtendPairingDisconnectUrl";
    public const string DeviceIdKey = "HxtendPairingDeviceId";
    public const string DeviceNameKey = "HxtendPairingDeviceName";
    public const string PairingServerIpKey = "HxtendPairingServerIp";
    private const string DefaultMonitorFeedHost = "192.168.8.237";
    private static readonly bool SkipQrScanOnGlasses = true;
    private static readonly string[] LegacyFeedHosts = { "192.168.8.22", "192.168.8.237", "192.168.8.250", "192.168.66.93" };

    [Header("Device")]
    public string deviceName = "HXTEND Glasses";
    public string deviceId = "";

    [Header("Fallback")]
    public string boxIp = "192.168.8.237";
    public int gatePort = 8765;
    public bool allowManualPairingButton = true;

    [Header("Pairing Result")]
    public bool isPaired;
    public string feed1Url;
    public string feed2Url;
    public string feed3Url;
    public string feed4Url;
    public string feed5Url;
    public string feed6Url;
    public string feed7Url;
    public string feed8Url;
    public string feed9Url;
    public string feed10Url;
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
    private Coroutine silentPairingRoutine;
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
        public string feed4Url;
        public string feed5Url;
        public string feed6Url;
        public string feed7Url;
        public string feed8Url;
        public string feed9Url;
        public string feed10Url;
        public string heartbeatUrl;
        public string disconnectUrl;
    }

    public bool HasStoredPairing =>
        PlayerPrefs.GetInt(PairingCompletedKey, 0) == 1 &&
        HasAnyStoredFeed();

    private static bool HasAnyStoredFeed()
    {
        for (int monitorIndex = 1; monitorIndex <= 10; monitorIndex++)
        {
            if (!string.IsNullOrWhiteSpace(GetStoredFeedUrl(monitorIndex, string.Empty)))
                return true;
        }

        return false;
    }

    private void Awake()
    {
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        deviceName = HxtendXrealDeviceProfile.ResolveDeviceName(deviceName);
        if (string.IsNullOrWhiteSpace(deviceId))
            deviceId = HxtendXrealDeviceProfile.ResolveDeviceId(
                PlayerPrefs.GetString(DeviceIdKey, SystemInfo.deviceUniqueIdentifier));

        EnsureStoredPairingMatchesConfiguredBox();
        RestoreStoredPairing();
    }

    private void OnEnable()
    {
        EnsureStoredPairingMatchesConfiguredBox();
        RestoreStoredPairing();
    }

    private void OnDisable()
    {
        StopCamera();
        if (silentPairingRoutine != null)
        {
            StopCoroutine(silentPairingRoutine);
            silentPairingRoutine = null;
        }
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
        string key = GetFeedUrlKey(monitorIndex);
        string value = PlayerPrefs.GetString(key, string.Empty);
        string safeFallback = IsLegacyFixedFeedUrl(fallbackUrl, monitorIndex)
            ? string.Empty
            : (fallbackUrl ?? string.Empty);
        // The dashboard now intentionally uses the direct 8001/8002 feeds for
        // monitors 1 and 2. Only the old dashboard proxy URL is deprecated.
        if (IsLegacyFixedFeedUrl(value, monitorIndex))
            return safeFallback;

        return string.IsNullOrWhiteSpace(value) ? safeFallback : value;
    }

    public static void SetStoredFeedUrl(int monitorIndex, string feedUrl)
    {
        string key = GetFeedUrlKey(monitorIndex);
        string normalizedFeedUrl = NormalizeFeedUrlForMonitorIndex(monitorIndex, feedUrl) ?? string.Empty;
        if (IsLegacyFixedFeedUrl(normalizedFeedUrl, monitorIndex))
            normalizedFeedUrl = string.Empty;
        if (string.Equals(PlayerPrefs.GetString(key, string.Empty), normalizedFeedUrl, StringComparison.Ordinal))
            return;

        PlayerPrefs.SetString(key, normalizedFeedUrl);
        string feedHost = ExtractHost(normalizedFeedUrl);
        if (monitorIndex <= 2 && !string.IsNullOrWhiteSpace(feedHost) &&
            !IsLegacyFixedFeedUrl(normalizedFeedUrl, monitorIndex))
            PlayerPrefs.SetString(PairingServerIpKey, feedHost);
        PlayerPrefs.SetInt(PairingCompletedKey, 1);
        PlayerPrefs.Save();
    }

    public static void ResetStoredPairing()
    {
        PlayerPrefs.DeleteKey(PairingCompletedKey);
        PlayerPrefs.DeleteKey(Feed1UrlKey);
        PlayerPrefs.DeleteKey(Feed2UrlKey);
        PlayerPrefs.DeleteKey(Feed3UrlKey);
        PlayerPrefs.DeleteKey(Feed4UrlKey);
        PlayerPrefs.DeleteKey(Feed5UrlKey);
        PlayerPrefs.DeleteKey(Feed6UrlKey);
        PlayerPrefs.DeleteKey(Feed7UrlKey);
        PlayerPrefs.DeleteKey(Feed8UrlKey);
        PlayerPrefs.DeleteKey(Feed9UrlKey);
        PlayerPrefs.DeleteKey(Feed10UrlKey);
        PlayerPrefs.DeleteKey(HeartbeatUrlKey);
        PlayerPrefs.DeleteKey(DisconnectUrlKey);
        PlayerPrefs.DeleteKey(DeviceIdKey);
        PlayerPrefs.DeleteKey(DeviceNameKey);
        PlayerPrefs.DeleteKey(PairingServerIpKey);
        PlayerPrefs.Save();
    }

    private static string GetFeedUrlKey(int monitorIndex)
    {
        switch (Mathf.Clamp(monitorIndex, 1, 10))
        {
            case 10:
                return Feed10UrlKey;
            case 9:
                return Feed9UrlKey;
            case 8:
                return Feed8UrlKey;
            case 7:
                return Feed7UrlKey;
            case 6:
                return Feed6UrlKey;
            case 5:
                return Feed5UrlKey;
            case 4:
                return Feed4UrlKey;
            case 3:
                return Feed3UrlKey;
            case 2:
                return Feed2UrlKey;
            default:
                return Feed1UrlKey;
        }
    }

    public IEnumerator RunPairingIfNeeded(Transform parent, HxtendLanguageManager languageManager)
    {
        EnsureStoredPairingMatchesConfiguredBox();
        RestoreStoredPairing();
        if (HasStoredPairing)
        {
            StartHeartbeat();
            BeginXrealConnectedReporting();
            yield break;
        }

        if (SkipQrScanOnGlasses)
        {
            // Pair through the station endpoint without opening the camera or
            // adding any QR UI. If the box is temporarily unavailable, keep
            // retrying silently while the rest of the setup flow continues.
            BeginSilentPairingRetry();
            yield break;
        }

        BuildPairingPanel(parent, languageManager);
        yield return EnsureCameraPermission();

        bool cameraAvailable = CanUseCamera();
        if (!cameraAvailable)
            SetStatus(languageManager, "Camera permission is required to scan the QR code.");
        else
            StartCamera();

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
        StartCoroutine(PairRoutine(BuildUrlWithDevice($"http://{boxIp}:{gatePort}/pair")));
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

    private IEnumerator PairRoutine(string url, bool notifyErrors = true)
    {
        if (pairingInProgress)
            yield break;

        pairingInProgress = true;
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 5;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                pairingInProgress = false;
                ReportPairingFailure("Pairing failed: " + request.error, notifyErrors);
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
                ReportPairingFailure("Invalid pairing JSON: " + e.Message, notifyErrors);
                yield break;
            }

            if (response == null || !response.ok)
            {
                pairingInProgress = false;
                ReportPairingFailure("Pairing response was not OK.", notifyErrors);
                yield break;
            }

            ApplyPairing(response);
        }

        pairingInProgress = false;
    }

    private void BeginSilentPairingRetry()
    {
        if (silentPairingRoutine == null && isActiveAndEnabled)
            silentPairingRoutine = StartCoroutine(SilentPairingRetryRoutine());
    }

    private IEnumerator SilentPairingRetryRoutine()
    {
        while (!pairingSucceeded && isActiveAndEnabled)
        {
            yield return PairRoutine(BuildUrlWithDevice($"http://{boxIp}:{gatePort}/pair"), false);
            if (!pairingSucceeded)
                yield return new WaitForSecondsRealtime(3f);
        }

        silentPairingRoutine = null;
    }

    private void ReportPairingFailure(string message, bool notifyErrors)
    {
        if (notifyErrors)
        {
            NotifyError(message);
            return;
        }

        lastPairingError = message;
        Debug.LogWarning("[HxTend Pairing] Silent pairing attempt failed: " + message);
    }

    private void ApplyPairing(PairResponse response)
    {
        isPaired = true;
        pairingSucceeded = true;
        if (!string.IsNullOrWhiteSpace(response.deviceId)) deviceId = response.deviceId;
        if (!string.IsNullOrWhiteSpace(response.name)) deviceName = response.name;

        feed1Url = SanitizeFeedUrlForSlot(1, response.feed1Url);
        feed2Url = SanitizeFeedUrlForSlot(2, response.feed2Url);
        feed3Url = response.feed3Url;
        feed4Url = response.feed4Url;
        feed5Url = response.feed5Url;
        feed6Url = response.feed6Url;
        feed7Url = response.feed7Url;
        feed8Url = response.feed8Url;
        feed9Url = response.feed9Url;
        feed10Url = response.feed10Url;
        heartbeatUrl = response.heartbeatUrl;
        disconnectUrl = response.disconnectUrl;

        PlayerPrefs.SetInt(PairingCompletedKey, 1);
        PlayerPrefs.SetString(DeviceIdKey, deviceId ?? string.Empty);
        PlayerPrefs.SetString(DeviceNameKey, deviceName ?? string.Empty);
        PlayerPrefs.SetString(Feed1UrlKey, feed1Url ?? string.Empty);
        PlayerPrefs.SetString(Feed2UrlKey, feed2Url ?? string.Empty);
        PlayerPrefs.SetString(Feed3UrlKey, feed3Url ?? string.Empty);
        PlayerPrefs.SetString(Feed4UrlKey, feed4Url ?? string.Empty);
        PlayerPrefs.SetString(Feed5UrlKey, feed5Url ?? string.Empty);
        PlayerPrefs.SetString(Feed6UrlKey, feed6Url ?? string.Empty);
        PlayerPrefs.SetString(Feed7UrlKey, feed7Url ?? string.Empty);
        PlayerPrefs.SetString(Feed8UrlKey, feed8Url ?? string.Empty);
        PlayerPrefs.SetString(Feed9UrlKey, feed9Url ?? string.Empty);
        PlayerPrefs.SetString(Feed10UrlKey, feed10Url ?? string.Empty);
        PlayerPrefs.SetString(HeartbeatUrlKey, heartbeatUrl ?? string.Empty);
        PlayerPrefs.SetString(DisconnectUrlKey, disconnectUrl ?? string.Empty);
        PlayerPrefs.SetString(PairingServerIpKey, ResolvePairingServerIp(response));
        PlayerPrefs.Save();

        Debug.Log($"[HxTend QR] Device paired. Feed 1: {feed1Url} | Feed 2: {feed2Url}");
        OnFeedsReady?.Invoke(feed1Url, feed2Url);
        StartHeartbeat();
        BeginXrealConnectedReporting();
    }

    private void RestoreStoredPairing()
    {
        feed1Url = SanitizeFeedUrlForSlot(1, PlayerPrefs.GetString(Feed1UrlKey, feed1Url));
        feed2Url = SanitizeFeedUrlForSlot(2, PlayerPrefs.GetString(Feed2UrlKey, feed2Url));
        feed3Url = PlayerPrefs.GetString(Feed3UrlKey, feed3Url);
        feed4Url = PlayerPrefs.GetString(Feed4UrlKey, feed4Url);
        feed5Url = PlayerPrefs.GetString(Feed5UrlKey, feed5Url);
        feed6Url = PlayerPrefs.GetString(Feed6UrlKey, feed6Url);
        feed7Url = PlayerPrefs.GetString(Feed7UrlKey, feed7Url);
        feed8Url = PlayerPrefs.GetString(Feed8UrlKey, feed8Url);
        feed9Url = PlayerPrefs.GetString(Feed9UrlKey, feed9Url);
        feed10Url = PlayerPrefs.GetString(Feed10UrlKey, feed10Url);
        heartbeatUrl = PlayerPrefs.GetString(HeartbeatUrlKey, heartbeatUrl);
        disconnectUrl = PlayerPrefs.GetString(DisconnectUrlKey, disconnectUrl);
        deviceId = PlayerPrefs.GetString(DeviceIdKey, string.IsNullOrWhiteSpace(deviceId) ? SystemInfo.deviceUniqueIdentifier : deviceId);
        deviceName = PlayerPrefs.GetString(DeviceNameKey, deviceName);
        deviceName = HxtendXrealDeviceProfile.ResolveDeviceName(deviceName);
        deviceId = HxtendXrealDeviceProfile.ResolveDeviceId(deviceId);
        isPaired = HasStoredPairing;
    }

    private void EnsureStoredPairingMatchesConfiguredBox()
    {
        if (PlayerPrefs.GetInt(PairingCompletedKey, 0) != 1)
            return;

        string configuredBoxIp = (boxIp ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(configuredBoxIp))
            return;

        string[] storedUrls =
        {
            PlayerPrefs.GetString(Feed1UrlKey, string.Empty),
            PlayerPrefs.GetString(Feed2UrlKey, string.Empty),
            PlayerPrefs.GetString(HeartbeatUrlKey, string.Empty),
            PlayerPrefs.GetString(DisconnectUrlKey, string.Empty)
        };

        for (int i = 0; i < storedUrls.Length; i++)
        {
            if (i < 2 && IsLegacyFixedFeedUrl(storedUrls[i], i + 1))
                continue;

            string host = ExtractHost(storedUrls[i]);
            if (string.IsNullOrWhiteSpace(host))
                continue;

            if (!string.Equals(host, configuredBoxIp, StringComparison.OrdinalIgnoreCase))
            {
                ResetStoredPairing();
                return;
            }
        }

        PlayerPrefs.SetString(PairingServerIpKey, configuredBoxIp);
        PlayerPrefs.Save();
    }

    private string ResolvePairingServerIp(PairResponse response)
    {
        if (!string.IsNullOrWhiteSpace(response?.boxIp))
            return response.boxIp.Trim();

        string host = ExtractHost(response?.feed1Url);
        return string.IsNullOrWhiteSpace(host) ? (boxIp ?? string.Empty).Trim() : host;
    }

    private static string ExtractHost(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        try
        {
            Uri uri = new Uri(url.Trim());
            return uri.Host;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static int ExtractPort(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return 0;

        try
        {
            Uri uri = new Uri(url.Trim());
            return uri.Port;
        }
        catch
        {
            return 0;
        }
    }

    private static string NormalizeFeedUrlForMonitorIndex(int monitorIndex, string feedUrl)
    {
        return string.IsNullOrWhiteSpace(feedUrl) ? string.Empty : feedUrl.Trim();
    }

    private static string SanitizeFeedUrlForSlot(int monitorIndex, string feedUrl)
    {
        string normalized = string.IsNullOrWhiteSpace(feedUrl) ? string.Empty : feedUrl.Trim();
        return IsLegacyFixedFeedUrl(normalized, monitorIndex) ? string.Empty : normalized;
    }

    private static bool IsLegacyFixedFeedUrl(string feedUrl, int monitorIndex)
    {
        if (monitorIndex != 1 && monitorIndex != 2 || string.IsNullOrWhiteSpace(feedUrl))
            return false;

        int legacyPort = monitorIndex == 1 ? 8001 : 8002;
        if (feedUrl.IndexOf("/api/hxtend/feed?port=" + legacyPort,
                           StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        try
        {
            Uri uri = new Uri(feedUrl.Trim());
            return uri.AbsolutePath.IndexOf("/api/hxtend/feed", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   uri.Query.IndexOf("port=" + legacyPort, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsLegacyFeedHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;

        for (int i = 0; i < LegacyFeedHosts.Length; i++)
        {
            if (string.Equals(host, LegacyFeedHosts[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private string BuildUrlWithDevice(string baseUrl)
    {
        string separator = baseUrl.Contains("?") ? "&" : "?";
        return baseUrl
            + separator
            + "name=" + UnityWebRequest.EscapeURL(deviceName)
            + "&deviceId=" + UnityWebRequest.EscapeURL(deviceId);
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

    private void BeginXrealConnectedReporting()
    {
        try
        {
            HxtendXrealConnectionReporter.EnsureReporter().BeginReporting();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[HxTend QR] XREAL connected report could not start: " + e.Message);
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

    private void StartCamera()
    {
        if (cameraTexture != null && cameraTexture.isPlaying)
            return;

        WebCamDevice[] devices = WebCamTexture.devices;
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
            ? new WebCamTexture(1280, 720, 30)
            : new WebCamTexture(cameraName, 1280, 720, 30);

        if (cameraPreview != null)
            cameraPreview.texture = cameraTexture;

        cameraTexture.Play();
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

        statusText = CreateText(pairingPanel, "Status", Translate(languageManager, "Point the HXTEND camera at the QR code shown on the HXTEND station."), 20f, FontStyles.Bold, new Vector2(0f, -210f), new Vector2(680f, 48f));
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
        Debug.LogError("[HxTend QR] " + message);
        if (statusText != null)
            statusText.text = message;
        OnPairingError?.Invoke(message);
    }
}
