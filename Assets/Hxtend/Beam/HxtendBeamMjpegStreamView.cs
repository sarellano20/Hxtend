using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

public sealed class HxtendBeamMjpegStreamView : MonoBehaviour
{
    private const string MonitorFeedHost = "192.168.8.237";
    private const float InitialDecodeStaggerSeconds = 0.018f;

    public enum StreamTransport
    {
        RawTcp,
        UnityWebRequest,
        HttpWebRequest
    }

    public enum StreamOrientation
    {
        Normal,
        MirrorHorizontal,
        FlipVertical,
        Rotate180
    }

    [SerializeField] private string feedUrl;
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private float reconnectDelaySeconds = 0.25f;
    [SerializeField] private float maxDecodeFps = 25f;
    [SerializeField] private float dualMonitorMaxDecodeFps = 25f;
    [Tooltip("Total JPEG decodes per second shared by all active monitor views.")]
    [SerializeField] private float multiStreamDecodeFpsBudget = 125f;
    [SerializeField] private float minimumMultiStreamDecodeFps = 12f;
    [SerializeField] private float maxFrameAgeMs = 120f;
    [SerializeField] private StreamOrientation orientation = StreamOrientation.Normal;
    [SerializeField] private StreamTransport transport = StreamTransport.RawTcp;
    [SerializeField] private bool logDiagnostics = false;

    private Texture2D texture;
    private Material runtimeMaterial;
    private Coroutine unityStreamRoutine;
    private UnityWebRequest activeUnityRequest;
    private Thread streamThread;
    private volatile bool stopRequested;
    private volatile bool hasFrame;
    private HttpWebRequest activeRequest;
    private TcpClient activeTcpClient;
    private byte[] latestFrame;
    private float nextDecodeTime;
    private float nextDiagnosticTime;
    private bool decodedFirstFrame;
    private float lastDecodedFrameTime;
    private bool presentationVisible = true;
    private volatile string lastWorkerError;
    private long latestFrameTicks;
    private byte[] reusableFrame;
    private readonly object frameLock = new object();
    private static readonly List<HxtendBeamMjpegStreamView> activeViews = new List<HxtendBeamMjpegStreamView>();
    private static bool lowLatencyRuntimeSettingsApplied;
    private Texture boundMaterialTexture;
    private int appliedTextureOrientation = -1;

    public Texture CurrentTexture => decodedFirstFrame ? texture : null;
    public bool HasRecentFrame => decodedFirstFrame && Time.realtimeSinceStartup - lastDecodedFrameTime <= 1.25f;
    public Renderer TargetRenderer => targetRenderer;

    public void SetPresentationVisible(bool visible)
    {
        presentationVisible = visible;
        SetRendererVisible(visible && decodedFirstFrame);
    }

    public Rect CurrentUvRect
    {
        get
        {
            if (runtimeMaterial == null)
                return new Rect(0f, 0f, 1f, 1f);

            Vector2 offset = runtimeMaterial.mainTextureOffset;
            Vector2 scale = runtimeMaterial.mainTextureScale;
            return new Rect(offset.x, offset.y, scale.x, scale.y);
        }
    }

    public void Configure(string url, Renderer rendererTarget)
    {
        string normalizedUrl = NormalizeFeedUrl(url);
        bool urlChanged = !string.Equals(feedUrl, normalizedUrl, StringComparison.Ordinal);
        StreamTransport previousTransport = transport;
        feedUrl = normalizedUrl;
        targetRenderer = rendererTarget;
        orientation = StreamOrientation.Normal;
        transport = SelectTransport(normalizedUrl);
        bool transportChanged = previousTransport != transport;
        if (urlChanged || transportChanged)
        {
            decodedFirstFrame = false;
            lastWorkerError = null;
        }

        EnsureTexture();
        EnsureMaterial();
        SetRendererVisible(!string.IsNullOrWhiteSpace(feedUrl) && decodedFirstFrame);
        ApplyWaitingTexture();
        ApplyLowLatencyRuntimeSettings();

        if (string.IsNullOrWhiteSpace(feedUrl))
        {
            StopStream(true);
            return;
        }

        if (!isActiveAndEnabled)
            return;

        if (urlChanged || transportChanged)
            StopStream(false);

        StartStream();
    }

    private void OnEnable()
    {
        RegisterActiveView();
        orientation = StreamOrientation.Normal;
        feedUrl = NormalizeFeedUrl(feedUrl);
        EnsureTexture();
        EnsureMaterial();
        SetRendererVisible(!string.IsNullOrWhiteSpace(feedUrl) && decodedFirstFrame);
        ApplyLowLatencyRuntimeSettings();
        StartStream();
    }

    private void OnDisable()
    {
        UnregisterActiveView();
        StopStream(false);
    }

    private void OnDestroy()
    {
        UnregisterActiveView();
        StopStream(true);

        if (texture != null)
            Destroy(texture);

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

    private void Update()
    {
        if (!decodedFirstFrame &&
            !string.IsNullOrWhiteSpace(lastWorkerError) &&
            logDiagnostics &&
            Time.unscaledTime >= nextDiagnosticTime)
        {
            nextDiagnosticTime = Time.unscaledTime + 2f;
            Debug.LogWarning("[Hxtend MJPEG] Waiting for stream frame from " + feedUrl + " | " + lastWorkerError);
        }

        if (!hasFrame || Time.unscaledTime < nextDecodeTime)
            return;

        // Do not gate all views behind one global per-Unity-frame claim. That
        // scheduler could see a ready frame on an earlier view and make later
        // views (notably monitors 4 and 5) wait indefinitely. Each view already
        // has its own decode interval and the worker keeps only the newest
        // frame, so this preserves low latency while sharing the configured
        // per-view FPS budget fairly.

        byte[] frame;
        long frameTicks;
        lock (frameLock)
        {
            frame = latestFrame;
            frameTicks = latestFrameTicks;
            latestFrame = null;
            hasFrame = false;
        }

        if (frame == null || frame.Length == 0)
            return;

        try
        {
            if (decodedFirstFrame && IsFrameTooOld(frameTicks))
                return;

            nextDecodeTime = Time.unscaledTime + 1f / Mathf.Max(1f, EffectiveMaxDecodeFps());

            EnsureTexture();
            if (texture.LoadImage(frame, false))
            {
                decodedFirstFrame = true;
                lastDecodedFrameTime = Time.realtimeSinceStartup;
                lastWorkerError = null;
                SetRendererVisible(true);
                ApplyTexture();
            }
            else if (logDiagnostics && Time.unscaledTime >= nextDiagnosticTime)
            {
                nextDiagnosticTime = Time.unscaledTime + 2f;
                Debug.LogWarning("[Hxtend MJPEG] JPEG frame arrived but Unity could not decode it: " + feedUrl);
            }
        }
        finally
        {
            RecycleFrame(frame);
        }
    }

    private float EffectiveMaxDecodeFps()
    {
        int activeCount = ActiveViewCount();
        if (activeCount > 1)
        {
            float perViewBudget = Mathf.Max(1f, multiStreamDecodeFpsBudget) / activeCount;
            float configuredCap = Mathf.Min(Mathf.Max(1f, maxDecodeFps), Mathf.Max(1f, dualMonitorMaxDecodeFps));
            return Mathf.Clamp(perViewBudget, Mathf.Max(1f, minimumMultiStreamDecodeFps), configuredCap);
        }

        return Mathf.Max(1f, maxDecodeFps);
    }

    private void RegisterActiveView()
    {
        CleanupActiveViews();
        if (!activeViews.Contains(this))
        {
            activeViews.Add(this);
            // Avoid five JPEG decompressions landing in the same Unity frame
            // when the dashboard creates all monitor surfaces together.
            nextDecodeTime = Time.unscaledTime +
                InitialDecodeStaggerSeconds * Mathf.Max(0, activeViews.Count - 1);
        }
    }

    private void UnregisterActiveView()
    {
        activeViews.Remove(this);
        CleanupActiveViews();
    }

    private static int ActiveViewCount()
    {
        CleanupActiveViews();
        return activeViews.Count;
    }

    private static void CleanupActiveViews()
    {
        for (int i = activeViews.Count - 1; i >= 0; i--)
        {
            HxtendBeamMjpegStreamView view = activeViews[i];
            if (view == null || !view.isActiveAndEnabled || string.IsNullOrWhiteSpace(view.feedUrl))
                activeViews.RemoveAt(i);
        }
    }

    private void StartStream()
    {
        feedUrl = NormalizeFeedUrl(feedUrl);
        if (unityStreamRoutine != null || streamThread != null || string.IsNullOrWhiteSpace(feedUrl))
            return;

        stopRequested = false;

        if (transport == StreamTransport.UnityWebRequest)
        {
            unityStreamRoutine = StartCoroutine(UnityWebRequestStreamWorker());
            if (logDiagnostics)
                Debug.Log("[Hxtend MJPEG] Connecting Unity low-latency stream: " + feedUrl);

            return;
        }

        streamThread = new Thread(StreamWorker)
        {
            IsBackground = true,
            Name = "HxtendMJPEGLowLatency",
            Priority = System.Threading.ThreadPriority.Normal
        };
        streamThread.Start();

        if (logDiagnostics)
            Debug.Log("[Hxtend MJPEG] Connecting " + transport + " low-latency stream: " + feedUrl);
    }

    private void StopStream(bool hideRenderer)
    {
        stopRequested = true;

        if (unityStreamRoutine != null)
        {
            StopCoroutine(unityStreamRoutine);
            unityStreamRoutine = null;
        }

        if (activeUnityRequest != null)
        {
            activeUnityRequest.Abort();
            activeUnityRequest.Dispose();
            activeUnityRequest = null;
        }

        try
        {
            activeRequest?.Abort();
        }
        catch
        {
            // Best effort shutdown for Android's HTTP stack.
        }

        try
        {
            activeTcpClient?.Close();
        }
        catch
        {
            // Best effort shutdown for the raw TCP reader.
        }

        if (streamThread != null)
        {
            if (!streamThread.Join(220))
            {
                try
                {
                    streamThread.Interrupt();
                }
                catch
                {
                    // Background thread will be torn down with the app if the socket is still blocked.
                }
            }

            streamThread = null;
        }

        activeRequest = null;
        activeTcpClient = null;
        lock (frameLock)
        {
            latestFrame = null;
            hasFrame = false;
            latestFrameTicks = 0;
        }

        if (hideRenderer)
        {
            decodedFirstFrame = false;
            SetRendererVisible(false);
        }
        else
        {
            SetRendererVisible(decodedFirstFrame);
        }
    }

    private IEnumerator UnityWebRequestStreamWorker()
    {
        while (!stopRequested && !string.IsNullOrWhiteSpace(feedUrl))
        {
            using UnityWebRequest request = new UnityWebRequest(AddCacheBust(feedUrl), UnityWebRequest.kHttpVerbGET)
            {
                downloadHandler = new MjpegDownloadHandler(PushFrame),
                disposeDownloadHandlerOnDispose = true,
                timeout = 0
            };

            activeUnityRequest = request;
            request.SetRequestHeader("Accept", "multipart/x-mixed-replace,image/jpeg,*/*");
            TrySetRequestHeader(request, "Cache-Control", "no-cache, no-store, must-revalidate");
            TrySetRequestHeader(request, "Pragma", "no-cache");

            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            float connectedAt = Time.unscaledTime;

            while (!stopRequested && !operation.isDone)
            {
                if (!decodedFirstFrame &&
                    Time.unscaledTime - connectedAt > 3f &&
                    latestFrameTicks == 0 &&
                    logDiagnostics &&
                    Time.unscaledTime >= nextDiagnosticTime)
                {
                    nextDiagnosticTime = Time.unscaledTime + 2f;
                    Debug.LogWarning("[Hxtend MJPEG] Connected but no MJPEG bytes decoded yet: " + feedUrl);
                }

                yield return null;
            }

            if (activeUnityRequest == request)
                activeUnityRequest = null;

            if (!stopRequested && request.result != UnityWebRequest.Result.Success && logDiagnostics)
                lastWorkerError = request.result + ": " + request.error;

            if (!stopRequested)
                yield return new WaitForSecondsRealtime(Mathf.Max(0.02f, reconnectDelaySeconds));
        }

        unityStreamRoutine = null;
    }

    private void StreamWorker()
    {
        ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 16);
        ServicePointManager.UseNagleAlgorithm = false;
        ServicePointManager.Expect100Continue = false;

        while (!stopRequested && !string.IsNullOrWhiteSpace(feedUrl))
        {
            try
            {
                if (transport == StreamTransport.HttpWebRequest)
                    ReadHttpWebRequestMjpegStream(feedUrl);
                else
                    ReadRawTcpMjpegStream(feedUrl);
            }
            catch (ThreadInterruptedException)
            {
                return;
            }
            catch (Exception exception)
            {
                lastWorkerError = exception.GetType().Name + ": " + exception.Message;
                // Reconnect immediately enough to feel live, but leave a tiny breath for Android networking.
            }

            if (!stopRequested)
                Thread.Sleep((int)Math.Round(Math.Max(0.02f, reconnectDelaySeconds) * 1000f));
        }
    }

    private void ReadRawTcpMjpegStream(string url)
    {
        Uri uri = new Uri(AddCacheBust(url));
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Only HTTP MJPEG feeds are supported by RawTcp transport.");

        bool dashboardRtspRelay = IsDashboardRtspRelayUrl(url);
        int port = uri.IsDefaultPort ? 80 : uri.Port;
        string pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;

        using TcpClient client = new TcpClient
        {
            NoDelay = true,
            ReceiveBufferSize = 96 * 1024,
            SendBufferSize = 8 * 1024
        };

        activeTcpClient = client;
        client.Connect(uri.Host, port);

        using NetworkStream stream = client.GetStream();
        stream.ReadTimeout = 2500;
        stream.WriteTimeout = 1200;

        string request =
            "GET " + pathAndQuery + " HTTP/1.1\r\n" +
            "Host: " + uri.Host + ":" + port + "\r\n" +
            "User-Agent: HxtendUnityRawMJPEG/1.0\r\n" +
            "Accept: multipart/x-mixed-replace,image/jpeg,*/*\r\n" +
            "Cache-Control: no-cache, no-store, must-revalidate\r\n" +
            "Pragma: no-cache\r\n" +
            "Connection: keep-alive\r\n\r\n";
        byte[] requestBytes = Encoding.ASCII.GetBytes(request);
        stream.Write(requestBytes, 0, requestBytes.Length);

        MjpegFrameParser parser = new MjpegFrameParser(PushFrame);
        byte[] readBuffer = new byte[32 * 1024];

        while (!stopRequested)
        {
            int read = stream.Read(readBuffer, 0, readBuffer.Length);
            if (read <= 0)
                break;

            parser.Append(readBuffer, read);
        }
    }

    private void ReadHttpWebRequestMjpegStream(string url)
    {
        bool dashboardRtspRelay = IsDashboardRtspRelayUrl(url);
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(AddCacheBust(url));
        activeRequest = request;
        request.Method = "GET";
        request.KeepAlive = false;
        request.Proxy = null;
        request.Timeout = dashboardRtspRelay ? 3500 : 2500;
        request.ReadWriteTimeout = dashboardRtspRelay ? 3500 : 2500;
        request.AllowReadStreamBuffering = false;
        request.AutomaticDecompression = DecompressionMethods.None;
        request.Accept = "multipart/x-mixed-replace,image/jpeg,*/*";
        request.UserAgent = "HxtendUnityMJPEG/1.0";
        TrySetHeader(request, "Cache-Control", "no-cache, no-store, must-revalidate");
        TrySetHeader(request, "Pragma", "no-cache");
        request.ServicePoint.ConnectionLimit = Math.Max(request.ServicePoint.ConnectionLimit, 8);
        request.ServicePoint.UseNagleAlgorithm = false;
        request.ServicePoint.Expect100Continue = false;

        using WebResponse response = request.GetResponse();
        using Stream stream = response.GetResponseStream();
        if (stream == null)
            return;

        MjpegFrameParser parser = new MjpegFrameParser(PushFrame);
        byte[] readBuffer = new byte[32 * 1024];

        while (!stopRequested)
        {
            int read = stream.Read(readBuffer, 0, readBuffer.Length);
            if (read <= 0)
                break;

            parser.Append(readBuffer, read);
        }
    }

    private bool PushFrame(byte[] source, int offset, int length)
    {
        if (source == null || length <= 0 || stopRequested)
            return false;

        long nowTicks = DateTime.UtcNow.Ticks;
        lock (frameLock)
        {
            // Keep one pending frame and replace it with the newest one. This
            // prevents latency from growing while reusing the allocated byte
            // array whenever the next JPEG fits in the same buffer.
            if (latestFrame == null || latestFrame.Length < length)
            {
                latestFrame = reusableFrame != null && reusableFrame.Length >= length
                    ? reusableFrame
                    : new byte[length];
                reusableFrame = null;
            }

            Buffer.BlockCopy(source, offset, latestFrame, 0, length);
            latestFrameTicks = nowTicks;
            hasFrame = true;
            return true;
        }
    }

    private void RecycleFrame(byte[] frame)
    {
        if (frame == null)
            return;

        lock (frameLock)
        {
            if (reusableFrame == null || reusableFrame.Length < frame.Length)
                reusableFrame = frame;
        }
    }

    private bool IsFrameTooOld(long frameTicks)
    {
        if (frameTicks <= 0 || maxFrameAgeMs <= 0f)
            return false;

        double ageMs = (DateTime.UtcNow.Ticks - frameTicks) / (double)TimeSpan.TicksPerMillisecond;
        return ageMs > maxFrameAgeMs;
    }

    private static void ApplyLowLatencyRuntimeSettings()
    {
        if (lowLatencyRuntimeSettingsApplied)
            return;

        Application.targetFrameRate = 50;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        lowLatencyRuntimeSettingsApplied = true;
    }

    private void EnsureTexture()
    {
        if (texture != null)
            return;

        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color32 black = new Color32(0, 0, 0, 255);
        texture.SetPixels32(new[]
        {
            black,
            black,
            black,
            black
        });
        texture.Apply(false, false);
    }

    private void EnsureMaterial()
    {
        if (targetRenderer == null)
            return;

        if (runtimeMaterial != null)
        {
            if (targetRenderer.sharedMaterial != runtimeMaterial)
                targetRenderer.sharedMaterial = runtimeMaterial;

            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Texture") ??
                        Shader.Find("Standard");

        runtimeMaterial = new Material(shader)
        {
            name = "HxtendMJPEGLowLatencyMaterial",
            color = Color.black
        };
        runtimeMaterial.renderQueue = 3250;
        boundMaterialTexture = null;
        appliedTextureOrientation = -1;

        if (runtimeMaterial.HasProperty("_Cull"))
            runtimeMaterial.SetFloat("_Cull", 0f);

        ApplyTextureTransform();
        targetRenderer.sharedMaterial = runtimeMaterial;
        ApplyWaitingTexture();
    }

    private void ApplyWaitingTexture()
    {
        if (runtimeMaterial == null || texture == null)
            return;

        BindMaterialTexture();
        runtimeMaterial.color = decodedFirstFrame ? Color.white : Color.black;

        if (runtimeMaterial.HasProperty("_BaseColor"))
            runtimeMaterial.SetColor("_BaseColor", decodedFirstFrame ? Color.white : Color.black);

        ApplyTextureTransform();
    }

    private void ApplyTexture()
    {
        if (targetRenderer == null || texture == null)
            return;

        SetRendererVisible(true);
        EnsureMaterial();
        if (runtimeMaterial == null)
            return;

        BindMaterialTexture();

        if (runtimeMaterial.HasProperty("_BaseColor"))
            runtimeMaterial.SetColor("_BaseColor", Color.white);

        ApplyTextureTransform();
        runtimeMaterial.color = Color.white;
    }

    private void SetRendererVisible(bool visible)
    {
        visible = visible && presentationVisible;
        if (targetRenderer != null && targetRenderer.enabled != visible)
            targetRenderer.enabled = visible;
    }

    private void ApplyTextureTransform()
    {
        if (runtimeMaterial == null)
            return;

        int orientationKey = (int)orientation;
        if (appliedTextureOrientation == orientationKey)
            return;

        bool flipHorizontally = orientation == StreamOrientation.MirrorHorizontal || orientation == StreamOrientation.Rotate180;
        bool flipVertically = orientation == StreamOrientation.FlipVertical || orientation == StreamOrientation.Rotate180;
        Vector2 coverScale = Vector2.one;

        Vector2 scale = new Vector2(
            flipHorizontally ? -coverScale.x : coverScale.x,
            flipVertically ? -coverScale.y : coverScale.y
        );
        Vector2 offset = new Vector2(
            flipHorizontally ? 1f - (1f - coverScale.x) * 0.5f : (1f - coverScale.x) * 0.5f,
            flipVertically ? 1f - (1f - coverScale.y) * 0.5f : (1f - coverScale.y) * 0.5f
        );

        runtimeMaterial.mainTextureScale = scale;
        runtimeMaterial.mainTextureOffset = offset;

        if (runtimeMaterial.HasProperty("_BaseMap"))
        {
            runtimeMaterial.SetTextureScale("_BaseMap", scale);
            runtimeMaterial.SetTextureOffset("_BaseMap", offset);
        }

        if (runtimeMaterial.HasProperty("_MainTex"))
        {
            runtimeMaterial.SetTextureScale("_MainTex", scale);
            runtimeMaterial.SetTextureOffset("_MainTex", offset);
        }

        appliedTextureOrientation = orientationKey;
    }

    private void BindMaterialTexture()
    {
        if (runtimeMaterial == null || texture == null || boundMaterialTexture == texture)
            return;

        runtimeMaterial.mainTexture = texture;
        if (runtimeMaterial.HasProperty("_BaseMap"))
            runtimeMaterial.SetTexture("_BaseMap", texture);
        if (runtimeMaterial.HasProperty("_MainTex"))
            runtimeMaterial.SetTexture("_MainTex", texture);
        boundMaterialTexture = texture;
    }

    private static StreamTransport SelectTransport(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return StreamTransport.UnityWebRequest;

        if (IsDashboardRtspRelayUrl(url))
            // Let Unity's HTTP stack handle the dashboard relay. This
            // correctly handles chunked multipart responses on Editor and
            // Android, including the larger M4/M5 JPEG parts.
            return StreamTransport.UnityWebRequest;

        return url.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? StreamTransport.RawTcp
            : StreamTransport.UnityWebRequest;
    }

    private static bool IsDashboardRtspRelayUrl(string url)
    {
        return !string.IsNullOrWhiteSpace(url) &&
               url.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private string NormalizeFeedUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        string trimmed = url.Trim();
        if (IsDashboardRtspRelayUrl(trimmed))
            return trimmed;

        if (IsRemovedFixedFeedUrl(trimmed))
            return string.Empty;

        try
        {
            Uri uri = new Uri(trimmed);
            int expectedPort = ExpectedMonitorPortFromHierarchy();
            int targetPort = expectedPort > 0 ? expectedPort : uri.Port;

            if ((targetPort == 8001 || targetPort == 8002) &&
                (!string.Equals(uri.Host, MonitorFeedHost, StringComparison.OrdinalIgnoreCase) ||
                 uri.Port != targetPort ||
                 !string.Equals(uri.AbsolutePath, "/feed", StringComparison.OrdinalIgnoreCase)))
            {
                UriBuilder builder = new UriBuilder(uri)
                {
                    Host = MonitorFeedHost,
                    Port = targetPort,
                    Path = "/feed",
                    Query = string.Empty
                };
                return builder.Uri.ToString();
            }
        }
        catch
        {
            return trimmed;
        }

        return trimmed;
    }

    private static bool IsRemovedFixedFeedUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (url.IndexOf("/api/hxtend/feed?port=8001", StringComparison.OrdinalIgnoreCase) >= 0 ||
            url.IndexOf("/api/hxtend/feed?port=8002", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        // Direct http://<stream-host>:8001/feed and :8002/feed URLs are the
        // active sources for monitors 1 and 2, not removed proxy endpoints.
        return false;
    }

    private int ExpectedMonitorPortFromHierarchy()
    {
        Transform current = transform;
        while (current != null)
        {
            string name = current.name != null ? current.name.ToLowerInvariant() : string.Empty;
            if (name.Contains("monitor-2") ||
                name.Contains("monitor_2") ||
                name.Contains("monitor 2") ||
                name.Contains("monitortwo") ||
                name.Contains("_two") ||
                name.Contains(" two") ||
                name.Contains("slate 2") ||
                name.Contains("container 2"))
            {
                return 8002;
            }

            if (name.Contains("monitor-1") ||
                name.Contains("monitor_1") ||
                name.Contains("monitor 1") ||
                name.Contains("monitorone") ||
                name.Contains("_one") ||
                name.Contains(" one") ||
                name.Contains("slate 1") ||
                name.Contains("container 1"))
            {
                return 8001;
            }

            current = current.parent;
        }

        return 0;
    }

    private static void TrySetHeader(HttpWebRequest request, string name, string value)
    {
        try
        {
            request.Headers[name] = value;
        }
        catch
        {
            // Some platforms restrict specific headers; cache-busting URL still prevents stale frames.
        }
    }

    private static void TrySetRequestHeader(UnityWebRequest request, string name, string value)
    {
        try
        {
            request.SetRequestHeader(name, value);
        }
        catch
        {
            // Unity restricts some headers on specific platforms.
        }
    }

    private static string AddCacheBust(string url)
    {
        return url;
    }

    private sealed class MjpegFrameParser
    {
        private const int InitialBufferBytes = 256 * 1024;
        private const int MaxBufferBytes = 8 * 1024 * 1024;
        private const int KeepTailBytes = 192 * 1024;
        private const int MaxHeaderBytes = 16 * 1024;

        private readonly Func<byte[], int, int, bool> onFrame;
        private byte[] buffer = new byte[InitialBufferBytes];
        private int bufferLength;

        public MjpegFrameParser(Func<byte[], int, int, bool> onFrame)
        {
            this.onFrame = onFrame;
        }

        public void Append(byte[] data, int dataLength)
        {
            if (data == null || dataLength <= 0)
                return;

            EnsureCapacity(bufferLength + dataLength);
            Buffer.BlockCopy(data, 0, buffer, bufferLength, dataLength);
            bufferLength += dataLength;

            ExtractFrames();
            TrimBufferIfNeeded();
        }

        private void ExtractFrames()
        {
            while (TryExtractFrameByContentLength() || TryExtractFrameByMarkers())
            {
                // Keep draining; PushFrame keeps only the newest frame for the render thread.
            }
        }

        private bool TryExtractFrameByContentLength()
        {
            int headerDelimiterLength;
            int headerEnd = FindHeaderEnd(out headerDelimiterLength);
            if (headerEnd < 0)
                return false;

            if (headerEnd > MaxHeaderBytes)
            {
                RemoveFromStart(headerEnd + headerDelimiterLength);
                return true;
            }

            int contentLength = ParseContentLength(headerEnd);
            if (contentLength <= 0)
            {
                int soi = FindMarker(0xFF, 0xD8, headerEnd + headerDelimiterLength);
                if (soi >= 0)
                    RemoveFromStart(soi);

                return soi >= 0;
            }

            int bodyStart = headerEnd + headerDelimiterLength;
            int frameEnd = bodyStart + contentLength;
            if (bufferLength < frameEnd)
                return false;

            onFrame?.Invoke(buffer, bodyStart, contentLength);
            RemoveFromStart(frameEnd);
            return true;
        }

        private bool TryExtractFrameByMarkers()
        {
            int start = FindMarker(0xFF, 0xD8, 0);
            if (start < 0)
            {
                KeepPartialMarker();
                return false;
            }

            if (start > 0)
            {
                RemoveFromStart(start);
                return true;
            }

            int end = FindMarker(0xFF, 0xD9, 2);
            if (end < 0)
                return false;

            int frameLength = end + 2;
            onFrame?.Invoke(buffer, 0, frameLength);
            RemoveFromStart(frameLength);
            return true;
        }

        private int ParseContentLength(int headerEnd)
        {
            const string contentLengthHeader = "Content-Length:";
            for (int i = 0; i + contentLengthHeader.Length <= headerEnd; i++)
            {
                if (!MatchesAsciiIgnoreCase(i, headerEnd, contentLengthHeader))
                    continue;

                int valueStart = i + contentLengthHeader.Length;
                while (valueStart < headerEnd &&
                       (buffer[valueStart] == (byte)' ' || buffer[valueStart] == (byte)'\t'))
                    valueStart++;

                int length = 0;
                bool hasDigit = false;
                while (valueStart < headerEnd)
                {
                    byte value = buffer[valueStart++];
                    if (value < (byte)'0' || value > (byte)'9')
                        break;

                    hasDigit = true;
                    length = Math.Min(MaxBufferBytes, length * 10 + value - (byte)'0');
                }

                if (hasDigit)
                    return length;
            }

            return -1;
        }

        private bool MatchesAsciiIgnoreCase(int offset, int limit, string value)
        {
            if (offset < 0 || offset + value.Length > limit)
                return false;

            for (int i = 0; i < value.Length; i++)
            {
                byte expected = (byte)value[i];
                byte actual = buffer[offset + i];
                if (actual >= (byte)'a' && actual <= (byte)'z')
                    actual = (byte)(actual - ((byte)'a' - (byte)'A'));
                if (expected >= (byte)'a' && expected <= (byte)'z')
                    expected = (byte)(expected - ((byte)'a' - (byte)'A'));
                if (actual != expected)
                    return false;
            }

            return true;
        }

        private int FindHeaderEnd(out int delimiterLength)
        {
            for (int i = 0; i < bufferLength - 3; i++)
            {
                if (buffer[i] == '\r' &&
                    buffer[i + 1] == '\n' &&
                    buffer[i + 2] == '\r' &&
                    buffer[i + 3] == '\n')
                {
                    delimiterLength = 4;
                    return i;
                }
            }

            for (int i = 0; i < bufferLength - 1; i++)
            {
                if (buffer[i] == '\n' && buffer[i + 1] == '\n')
                {
                    delimiterLength = 2;
                    return i;
                }
            }

            delimiterLength = 0;
            return -1;
        }

        private int FindMarker(byte first, byte second, int startIndex)
        {
            for (int i = Math.Max(0, startIndex); i < bufferLength - 1; i++)
            {
                if (buffer[i] == first && buffer[i + 1] == second)
                    return i;
            }

            return -1;
        }

        private void EnsureCapacity(int required)
        {
            if (required <= buffer.Length)
                return;

            int nextSize = buffer.Length;
            while (nextSize < required && nextSize < MaxBufferBytes)
                nextSize *= 2;

            Array.Resize(ref buffer, Math.Min(nextSize, MaxBufferBytes));

            if (required <= buffer.Length)
                return;

            int keep = Math.Min(bufferLength, KeepTailBytes);
            Buffer.BlockCopy(buffer, bufferLength - keep, buffer, 0, keep);
            bufferLength = keep;
        }

        private void RemoveFromStart(int count)
        {
            if (count <= 0)
                return;

            if (count >= bufferLength)
            {
                bufferLength = 0;
                return;
            }

            int remaining = bufferLength - count;
            Buffer.BlockCopy(buffer, count, buffer, 0, remaining);
            bufferLength = remaining;
        }

        private void KeepPartialMarker()
        {
            if (bufferLength <= 0)
                return;

            bool keepLast = buffer[bufferLength - 1] == 0xFF;
            buffer[0] = keepLast ? (byte)0xFF : (byte)0;
            bufferLength = keepLast ? 1 : 0;
        }

        private void TrimBufferIfNeeded()
        {
            if (bufferLength <= MaxBufferBytes)
                return;

            int keep = Math.Min(bufferLength, KeepTailBytes);
            Buffer.BlockCopy(buffer, bufferLength - keep, buffer, 0, keep);
            bufferLength = keep;
        }
    }

    private sealed class MjpegDownloadHandler : DownloadHandlerScript
    {
        private readonly MjpegFrameParser parser;

        public MjpegDownloadHandler(Func<byte[], int, int, bool> onFrame)
            : base(new byte[64 * 1024])
        {
            parser = new MjpegFrameParser(onFrame);
        }

        protected override bool ReceiveData(byte[] data, int dataLength)
        {
            if (data == null || dataLength <= 0)
                return true;

            parser.Append(data, dataLength);
            return true;
        }
    }
}
