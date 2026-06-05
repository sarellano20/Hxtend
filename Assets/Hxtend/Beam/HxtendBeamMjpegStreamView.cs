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
    [SerializeField] private float reconnectDelaySeconds = 0.08f;
    [SerializeField] private float maxDecodeFps = 50f;
    [SerializeField] private float dualMonitorMaxDecodeFps = 25f;
    [SerializeField] private int maxDecodesPerFrame = 1;
    [SerializeField] private float maxFrameAgeMs = 180f;
    [SerializeField] private StreamOrientation orientation = StreamOrientation.Rotate180;
    [SerializeField] private StreamTransport transport = StreamTransport.RawTcp;
    [SerializeField] private bool shareDecodeBudget = true;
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
    private volatile string lastWorkerError;
    private long latestFrameTicks;
    private readonly object frameLock = new object();
    private static readonly List<HxtendBeamMjpegStreamView> activeViews = new List<HxtendBeamMjpegStreamView>();
    private static int schedulerFrame = -1;
    private static int schedulerDecodesThisFrame;
    private static int schedulerNextIndex;

    public void Configure(string url, Renderer rendererTarget)
    {
        string normalizedUrl = NormalizeFeedUrl(url);
        bool urlChanged = !string.Equals(feedUrl, normalizedUrl, StringComparison.Ordinal);
        feedUrl = normalizedUrl;
        targetRenderer = rendererTarget;
        EnsureTexture();
        EnsureMaterial();
        SetRendererVisible(!string.IsNullOrWhiteSpace(feedUrl) && decodedFirstFrame);
        ApplyWaitingTexture();
        ApplyLowLatencyRuntimeSettings();

        if (string.IsNullOrWhiteSpace(feedUrl))
        {
            StopStream();
            return;
        }

        if (!isActiveAndEnabled)
            return;

        if (urlChanged)
            StopStream();

        StartStream();
    }

    private void OnEnable()
    {
        RegisterActiveView();
        EnsureTexture();
        EnsureMaterial();
        SetRendererVisible(!string.IsNullOrWhiteSpace(feedUrl) && decodedFirstFrame);
        ApplyLowLatencyRuntimeSettings();
        StartStream();
    }

    private void OnDisable()
    {
        UnregisterActiveView();
        StopStream();
    }

    private void OnDestroy()
    {
        UnregisterActiveView();
        StopStream();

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

        if (!TryClaimDecodeBudget())
            return;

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

        if (IsFrameTooOld(frameTicks))
            return;

        nextDecodeTime = Time.unscaledTime + 1f / Mathf.Max(1f, EffectiveMaxDecodeFps());

        EnsureTexture();
        if (texture.LoadImage(frame, false))
        {
            decodedFirstFrame = true;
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

    private float EffectiveMaxDecodeFps()
    {
        int activeCount = ActiveViewCount();
        if (activeCount > 1)
            return Mathf.Min(Mathf.Max(1f, maxDecodeFps), Mathf.Max(1f, dualMonitorMaxDecodeFps));

        return Mathf.Max(1f, maxDecodeFps);
    }

    private bool TryClaimDecodeBudget()
    {
        if (!shareDecodeBudget)
            return true;

        CleanupActiveViews();
        if (activeViews.Count <= 1)
            return true;

        int frame = Time.frameCount;
        if (schedulerFrame != frame)
        {
            schedulerFrame = frame;
            schedulerDecodesThisFrame = 0;
        }

        int frameBudget = Mathf.Max(1, maxDecodesPerFrame);
        if (schedulerDecodesThisFrame >= frameBudget)
            return false;

        int count = activeViews.Count;
        if (count == 0)
            return true;

        schedulerNextIndex = ((schedulerNextIndex % count) + count) % count;

        for (int offset = 0; offset < count; offset++)
        {
            int index = (schedulerNextIndex + offset) % count;
            HxtendBeamMjpegStreamView candidate = activeViews[index];
            if (candidate == null || !candidate.HasDecodeWorkReady())
                continue;

            if (candidate != this)
                return false;

            schedulerDecodesThisFrame++;
            schedulerNextIndex = (index + 1) % count;
            return true;
        }

        return false;
    }

    private bool HasDecodeWorkReady()
    {
        return isActiveAndEnabled && hasFrame && Time.unscaledTime >= nextDecodeTime;
    }

    private void RegisterActiveView()
    {
        CleanupActiveViews();
        if (!activeViews.Contains(this))
            activeViews.Add(this);
    }

    private void UnregisterActiveView()
    {
        activeViews.Remove(this);
        CleanupActiveViews();
        if (schedulerNextIndex >= activeViews.Count)
            schedulerNextIndex = 0;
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

    private void StopStream()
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

        decodedFirstFrame = false;
        SetRendererVisible(false);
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
            TrySetRequestHeader(request, "Connection", "close");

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
            "Connection: close\r\n\r\n";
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
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(AddCacheBust(url));
        activeRequest = request;
        request.Method = "GET";
        request.KeepAlive = false;
        request.Proxy = null;
        request.Timeout = 2500;
        request.ReadWriteTimeout = 2500;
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

    private void PushFrame(byte[] frame)
    {
        if (frame == null || frame.Length == 0)
            return;

        long nowTicks = DateTime.UtcNow.Ticks;
        lock (frameLock)
        {
            latestFrame = frame;
            latestFrameTicks = nowTicks;
            hasFrame = true;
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
        Application.targetFrameRate = 50;
        Application.runInBackground = false;
        QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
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

        runtimeMaterial.mainTexture = texture;
        runtimeMaterial.color = decodedFirstFrame ? Color.white : Color.black;

        if (runtimeMaterial.HasProperty("_BaseMap"))
            runtimeMaterial.SetTexture("_BaseMap", texture);

        if (runtimeMaterial.HasProperty("_MainTex"))
            runtimeMaterial.SetTexture("_MainTex", texture);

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

        runtimeMaterial.mainTexture = texture;

        if (runtimeMaterial.HasProperty("_BaseMap"))
            runtimeMaterial.SetTexture("_BaseMap", texture);

        if (runtimeMaterial.HasProperty("_MainTex"))
            runtimeMaterial.SetTexture("_MainTex", texture);

        if (runtimeMaterial.HasProperty("_BaseColor"))
            runtimeMaterial.SetColor("_BaseColor", Color.white);

        ApplyTextureTransform();
        runtimeMaterial.color = Color.white;
    }

    private void SetRendererVisible(bool visible)
    {
        if (targetRenderer != null && targetRenderer.enabled != visible)
            targetRenderer.enabled = visible;
    }

    private void ApplyTextureTransform()
    {
        if (runtimeMaterial == null)
            return;

        bool flipHorizontally = orientation == StreamOrientation.MirrorHorizontal || orientation == StreamOrientation.Rotate180;
        bool flipVertically = orientation == StreamOrientation.FlipVertical || orientation == StreamOrientation.Rotate180;
        Vector2 scale = new Vector2(flipHorizontally ? -1f : 1f, flipVertically ? -1f : 1f);
        Vector2 offset = new Vector2(flipHorizontally ? 1f : 0f, flipVertically ? 1f : 0f);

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
    }

    private static string NormalizeFeedUrl(string url)
    {
        return string.IsNullOrWhiteSpace(url) ? string.Empty : url.Trim();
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

        private readonly Action<byte[]> onFrame;
        private byte[] buffer = new byte[InitialBufferBytes];
        private int bufferLength;

        public MjpegFrameParser(Action<byte[]> onFrame)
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

            byte[] frame = new byte[contentLength];
            Buffer.BlockCopy(buffer, bodyStart, frame, 0, contentLength);
            RemoveFromStart(frameEnd);
            onFrame?.Invoke(frame);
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
            byte[] frame = new byte[frameLength];
            Buffer.BlockCopy(buffer, 0, frame, 0, frameLength);
            RemoveFromStart(frameLength);
            onFrame?.Invoke(frame);
            return true;
        }

        private int ParseContentLength(int headerEnd)
        {
            string header = Encoding.ASCII.GetString(buffer, 0, headerEnd);
            string[] lines = header.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (!line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    continue;

                string value = line.Substring("Content-Length:".Length).Trim();
                if (int.TryParse(value, out int length))
                    return length;
            }

            return -1;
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

        public MjpegDownloadHandler(Action<byte[]> onFrame)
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
