using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Video;

public sealed class HxtendRtspVideoPlayerStreamView : MonoBehaviour
{
    [SerializeField] private string streamUrl;
    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private int renderWidth = 960;
    [SerializeField] private int renderHeight = 540;
    [SerializeField] private float retryDelaySeconds = 0.45f;
    [SerializeField] private float stalledFrameTimeoutSeconds = 1.4f;
    [SerializeField] private bool logDiagnostics = true;

    private VideoPlayer videoPlayer;
    private RenderTexture renderTexture;
    private Material runtimeMaterial;
    private Coroutine retryRoutine;
    private bool prepared;
    private long lastVideoFrame = -2;
    private float lastVideoFrameTime;
    private bool presentationVisible = true;

#if UNITY_EDITOR
    private HxtendBeamMjpegStreamView editorMjpegFallback;
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject androidActivity;
    private AndroidJavaObject androidContentRoot;
    private AndroidJavaObject androidView;
    private AndroidJavaObject androidLayoutParams;
    private Coroutine nativeInitRoutine;
    private bool androidInitQueued;
    private bool nativeInitWarningLogged;
    private int nativeViewGeneration;
    private Camera androidTargetCamera;
    private bool androidViewAdded;
    private const float AndroidFrameGraceSeconds = 2.25f;
    private float lastAndroidVideoFrameTime = float.NegativeInfinity;

    private RectInt lastAndroidRect = new RectInt(int.MinValue, int.MinValue, 0, 0);
#endif

    public Renderer TargetRenderer => targetRenderer;
    public bool UsesNativeAndroidSurface
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    public bool HasReceivedFrame
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!androidViewAdded || androidView == null)
                return false;

            try
            {
                bool receivedFrame = androidView.Call<bool>("hasVideoFrame");
                if (receivedFrame)
                    lastAndroidVideoFrameTime = Time.realtimeSinceStartup;
                return receivedFrame ||
                       Time.realtimeSinceStartup - lastAndroidVideoFrameTime <= AndroidFrameGraceSeconds;
            }
            catch
            {
                return false;
            }
#else
            return prepared && videoPlayer != null && videoPlayer.frame >= 0 &&
                   Time.realtimeSinceStartup - lastVideoFrameTime <= stalledFrameTimeoutSeconds;
#endif
        }
    }

    public Texture CurrentTexture
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return null;
#else
            return prepared ? renderTexture : null;
#endif
        }
    }

    public void SetPresentationVisible(bool visible)
    {
        if (presentationVisible == visible)
            return;

        presentationVisible = visible;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject activity = androidActivity;
        AndroidJavaObject view = androidView;
        if (activity == null || view == null)
            return;

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            try
            {
                if (view != null)
                    view.Call("setAlpha", visible ? 1f : 0f);
            }
            catch
            {
                // The Android activity may already be closing.
            }
        }));
#else
        ApplyRendererTexture(visible && HasReceivedFrame);
#endif
    }

    public void Configure(string url, Renderer rendererTarget)
    {
        string normalized = NormalizeUrl(url);
        bool changed = !string.Equals(streamUrl, normalized, StringComparison.Ordinal);
#if UNITY_ANDROID && !UNITY_EDITOR
        if (changed)
            lastAndroidVideoFrameTime = float.NegativeInfinity;
#endif

        streamUrl = normalized;
        targetRenderer = rendererTarget;

#if UNITY_ANDROID && !UNITY_EDITOR
        // Android/XREAL uses the native SurfaceView + MediaPlayer RTSP path.
        // MediaPlayer delegates H.264 to the platform MediaCodec decoder and
        // avoids Unity VideoPlayer's inability to open endless HTTP fMP4.
        if (targetRenderer != null)
            targetRenderer.enabled = false;

        if (androidTargetCamera == null)
            androidTargetCamera = Camera.main;

        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            StopPlayback();
            return;
        }

        if (changed && androidView != null)
            androidView.Call("start", streamUrl);

        if (isActiveAndEnabled)
            StartPlayback();
        return;
#else
        if (TryConfigureEditorMjpegFallback())
            return;

        EnsureMaterial();
        EnsureVideoPlayer();
        ApplyRendererTexture(false);

        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            StopPlayback();
            return;
        }

        if (!isActiveAndEnabled)
            return;

        if (changed)
            StopPlayback();

        StartPlayback();
#endif
    }

    private void OnEnable()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        StartPlayback();
#else
        if (TryConfigureEditorMjpegFallback())
            return;

        EnsureMaterial();
        EnsureVideoPlayer();
        StartPlayback();
#endif
    }

    private void OnDisable()
    {
        StopPlayback();
#if UNITY_EDITOR
        if (editorMjpegFallback != null)
            editorMjpegFallback.enabled = false;
#endif
    }

    private void OnDestroy()
    {
        StopPlayback();

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);

        if (renderTexture != null)
            renderTexture.Release();
    }

    private void EnsureVideoPlayer()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return;
#else
        if (videoPlayer != null)
            return;

        videoPlayer = gameObject.GetComponent<VideoPlayer>();
        if (videoPlayer == null)
            videoPlayer = gameObject.AddComponent<VideoPlayer>();

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.waitForFirstFrame = false;
        videoPlayer.skipOnDrop = true;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
        videoPlayer.playbackSpeed = 1f;
        videoPlayer.sendFrameReadyEvents = false;
        videoPlayer.controlledAudioTrackCount = 0;
        videoPlayer.prepareCompleted -= OnPrepared;
        videoPlayer.prepareCompleted += OnPrepared;
        videoPlayer.errorReceived -= OnError;
        videoPlayer.errorReceived += OnError;
#endif
    }

    private void EnsureRenderTexture()
    {
        int width = Mathf.Max(320, renderWidth);
        int height = Mathf.Max(180, renderHeight);
        if (renderTexture != null && renderTexture.width == width && renderTexture.height == height)
            return;

        if (renderTexture != null)
            renderTexture.Release();

        renderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            name = "HxtendRTSP_" + gameObject.name,
            useMipMap = false,
            autoGenerateMips = false,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            antiAliasing = 1
        };
        renderTexture.Create();
    }

    private void EnsureMaterial()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return;
#else
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (runtimeMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                            Shader.Find("Unlit/Texture") ??
                            Shader.Find("Standard");
            runtimeMaterial = new Material(shader)
            {
                name = "HxtendRTSPStreamMaterial"
            };
        }

        if (targetRenderer != null && targetRenderer.sharedMaterial != runtimeMaterial)
            targetRenderer.sharedMaterial = runtimeMaterial;
#endif
    }

    private void StartPlayback()
    {
        if (string.IsNullOrWhiteSpace(streamUrl))
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        InitializeNativeView();
        BeginNativeInitialization();
        UpdateNativeFrame();
        return;
#else
        if (TryConfigureEditorMjpegFallback())
            return;

        EnsureVideoPlayer();
        EnsureRenderTexture();
        EnsureMaterial();

        if (videoPlayer.isPlaying || videoPlayer.isPrepared)
            return;

        prepared = false;
        lastVideoFrame = -2;
        lastVideoFrameTime = Time.realtimeSinceStartup;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = streamUrl;
        videoPlayer.targetTexture = renderTexture;
        videoPlayer.skipOnDrop = true;
        videoPlayer.waitForFirstFrame = false;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoPlayer.Prepare();
#endif
    }

#if UNITY_EDITOR
    private bool TryConfigureEditorMjpegFallback()
    {
        if (!HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(streamUrl, out string editorUrl))
            return false;

        if (videoPlayer != null)
        {
            if (videoPlayer.isPlaying || videoPlayer.isPrepared)
                videoPlayer.Stop();
            videoPlayer.enabled = false;
            videoPlayer.targetTexture = null;
        }

        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (editorMjpegFallback == null)
            editorMjpegFallback = GetComponent<HxtendBeamMjpegStreamView>();
        if (editorMjpegFallback == null)
            editorMjpegFallback = gameObject.AddComponent<HxtendBeamMjpegStreamView>();

        editorMjpegFallback.enabled = true;
        editorMjpegFallback.Configure(editorUrl, targetRenderer);
        return true;
    }
#endif

    private void StopPlayback()
    {
        prepared = false;
        lastVideoFrame = -2;
        lastVideoFrameTime = 0f;

        if (retryRoutine != null)
        {
            StopCoroutine(retryRoutine);
            retryRoutine = null;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        StopNativePlayback();
#else
        if (videoPlayer != null)
        {
            if (videoPlayer.isPlaying)
                videoPlayer.Stop();

            videoPlayer.targetTexture = null;
        }
#endif
    }

    private void OnPrepared(VideoPlayer player)
    {
#if !UNITY_ANDROID || UNITY_EDITOR
        prepared = true;
        ApplyRendererTexture(true);
        lastVideoFrame = player.frame;
        lastVideoFrameTime = Time.realtimeSinceStartup;
        player.Play();
#endif
    }

    private void Update()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!androidViewAdded && nativeInitRoutine == null && isActiveAndEnabled &&
            !string.IsNullOrWhiteSpace(streamUrl))
            BeginNativeInitialization();

        UpdateNativeFrame();
        return;
#else
        if (!prepared || videoPlayer == null || !videoPlayer.isPlaying || retryRoutine != null)
            return;

        long frame = videoPlayer.frame;
        if (frame >= 0 && frame != lastVideoFrame)
        {
            lastVideoFrame = frame;
            lastVideoFrameTime = Time.realtimeSinceStartup;
            return;
        }

        if (frame >= 0 && Time.realtimeSinceStartup - lastVideoFrameTime > stalledFrameTimeoutSeconds)
        {
            if (logDiagnostics)
                Debug.LogWarning("[Hxtend RTSP] Stream stalled, reconnecting | " + streamUrl);

            retryRoutine = StartCoroutine(RetryPlayback());
        }
#endif
    }

    private void OnError(VideoPlayer player, string message)
    {
#if !UNITY_ANDROID || UNITY_EDITOR
        if (logDiagnostics)
            Debug.LogWarning("[Hxtend RTSP] " + message + " | " + streamUrl);

        prepared = false;
        ApplyRendererTexture(false);

        if (isActiveAndEnabled && retryRoutine == null)
            retryRoutine = StartCoroutine(RetryPlayback());
#endif
    }

    private IEnumerator RetryPlayback()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.15f, retryDelaySeconds));
        retryRoutine = null;
        StopPlayback();
        StartPlayback();
    }

    private void ApplyRendererTexture(bool visible)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (targetRenderer != null)
            targetRenderer.enabled = false;
        return;
#else
        EnsureMaterial();
        if (runtimeMaterial != null)
        {
            runtimeMaterial.mainTexture = renderTexture;
            runtimeMaterial.mainTextureScale = Vector2.one;
            runtimeMaterial.mainTextureOffset = Vector2.zero;
        }

        if (targetRenderer != null)
            targetRenderer.enabled = visible && presentationVisible && HasReceivedFrame;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void BeginNativeInitialization()
    {
        if (nativeInitRoutine != null || androidViewAdded || string.IsNullOrWhiteSpace(streamUrl) ||
            !isActiveAndEnabled)
            return;

        nativeInitRoutine = StartCoroutine(InitializeNativeWhenReady());
    }

    private IEnumerator InitializeNativeWhenReady()
    {
        // Unity can invoke OnEnable before UnityPlayer.currentActivity and its
        // content root are attached. Keep retrying on the Unity thread until
        // the Android UI thread has created the TextureView, instead of
        // permanently losing the first initialization attempt.
        while (isActiveAndEnabled && !androidViewAdded && !string.IsNullOrWhiteSpace(streamUrl))
        {
            InitializeNativeView();
            yield return null;
        }

        nativeInitRoutine = null;
    }

    private void InitializeNativeView()
    {
        if (androidViewAdded || androidInitQueued || string.IsNullOrWhiteSpace(streamUrl))
            return;

        try
        {
            AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

            if (activity == null)
                return;

            AndroidJavaClass resourcesClass = new AndroidJavaClass("android.R$id");
            int contentId = resourcesClass.GetStatic<int>("content");
            AndroidJavaObject contentRoot = activity.Call<AndroidJavaObject>("findViewById", contentId);
            if (contentRoot == null)
                return;

            androidActivity = activity;
            androidContentRoot = contentRoot;
            androidInitQueued = true;
            int generation = nativeViewGeneration;

            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                if (generation != nativeViewGeneration || androidViewAdded || androidView != null ||
                    androidActivity == null || androidContentRoot == null)
                {
                    androidInitQueued = false;
                    return;
                }

                try
                {
                    AndroidJavaObject view = new AndroidJavaObject("com.hxtend.rtsp.HxtendRtspTextureView", activity);
                    AndroidJavaObject layout = new AndroidJavaObject("android.widget.FrameLayout$LayoutParams", 1, 1);
                    view.Call("setVisibility", 0);
                    view.Call("setAlpha", presentationVisible ? 1f : 0f);
                    view.Call("setKeepScreenOn", false);
                    contentRoot.Call("addView", view, layout);
                    view.Call("bringToFront");
                    androidView = view;
                    androidLayoutParams = layout;
                    androidViewAdded = true;
                    androidInitQueued = false;
                    nativeInitWarningLogged = false;
                    androidView.Call("start", streamUrl);
                }
                catch (Exception exception)
                {
                    androidInitQueued = false;
                    if (logDiagnostics && !nativeInitWarningLogged)
                    {
                        nativeInitWarningLogged = true;
                        Debug.LogWarning("[Hxtend RTSP] Native Android RTSP view initialization failed: " + exception.Message);
                    }
                }
            }));
        }
        catch (Exception exception)
        {
            if (logDiagnostics && !nativeInitWarningLogged)
            {
                nativeInitWarningLogged = true;
                Debug.LogWarning("[Hxtend RTSP] Native Android RTSP is unavailable: " + exception.Message);
            }
        }
    }

    private void UpdateNativeFrame()
    {
        if (!androidViewAdded || androidActivity == null || androidLayoutParams == null)
            return;

        if (androidTargetCamera == null)
            androidTargetCamera = Camera.main;

        Camera targetCamera = androidTargetCamera;
        if (targetCamera == null || Screen.width <= 1 || Screen.height <= 1)
            return;

        Vector3[] corners =
        {
            transform.TransformPoint(new Vector3(-0.5f, -0.5f, 0f)),
            transform.TransformPoint(new Vector3(0.5f, -0.5f, 0f)),
            transform.TransformPoint(new Vector3(0.5f, 0.5f, 0f)),
            transform.TransformPoint(new Vector3(-0.5f, 0.5f, 0f))
        };

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity;
        float maxY = float.NegativeInfinity;
        for (int index = 0; index < corners.Length; index++)
        {
            Vector3 screenPoint = targetCamera.WorldToScreenPoint(corners[index]);
            if (screenPoint.z <= 0f)
                return;

            minX = Mathf.Min(minX, screenPoint.x);
            maxX = Mathf.Max(maxX, screenPoint.x);
            minY = Mathf.Min(minY, screenPoint.y);
            maxY = Mathf.Max(maxY, screenPoint.y);
        }

        RectInt screenRect = new RectInt(
            Mathf.FloorToInt(minX),
            Mathf.FloorToInt(Screen.height - maxY),
            Mathf.CeilToInt(maxX - minX),
            Mathf.CeilToInt(maxY - minY));

        screenRect.x = Mathf.Clamp(screenRect.x, 0, Screen.width - 1);
        screenRect.y = Mathf.Clamp(screenRect.y, 0, Screen.height - 1);
        screenRect.width = Mathf.Clamp(screenRect.width, 1, Screen.width - screenRect.x);
        screenRect.height = Mathf.Clamp(screenRect.height, 1, Screen.height - screenRect.y);

        if (screenRect.x == lastAndroidRect.x &&
            screenRect.y == lastAndroidRect.y &&
            screenRect.width == lastAndroidRect.width &&
            screenRect.height == lastAndroidRect.height)
            return;

        lastAndroidRect = screenRect;
        AndroidJavaObject view = androidView;
        AndroidJavaObject layout = androidLayoutParams;
        androidActivity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (view == null || layout == null)
                return;

            layout.Set("leftMargin", screenRect.x);
            layout.Set("topMargin", screenRect.y);
            layout.Set("width", screenRect.width);
            layout.Set("height", screenRect.height);
            view.Call("setLayoutParams", layout);
            view.Call("bringToFront");
            view.Call("setVisibility", 0);
        }));
    }

    private void StopNativePlayback()
    {
        if (nativeInitRoutine != null)
        {
            StopCoroutine(nativeInitRoutine);
            nativeInitRoutine = null;
        }

        lastAndroidVideoFrameTime = float.NegativeInfinity;
        nativeViewGeneration++;
        androidInitQueued = false;
        nativeInitWarningLogged = false;
        AndroidJavaObject activity = androidActivity;
        AndroidJavaObject root = androidContentRoot;
        AndroidJavaObject view = androidView;
        androidView = null;
        androidLayoutParams = null;
        androidContentRoot = null;
        androidActivity = null;
        androidViewAdded = false;
        lastAndroidRect = new RectInt(int.MinValue, int.MinValue, 0, 0);

        if (activity == null || view == null)
            return;

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            try
            {
                view.Call("stop");
                if (root != null)
                    root.Call("removeView", view);
                view.Call("release");
            }
            catch
            {
                // The Android activity may already be closing.
            }
        }));
    }
#endif

    private static string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "";

        string trimmed = url.Trim();
#if UNITY_ANDROID && !UNITY_EDITOR
        // Convert stale PlayerPrefs/scene URLs in the field without requiring
        // a scene rebuild. The old URL points at the HTTP fMP4 compatibility
        // relay; Android must instead connect to the local H.264 RTSP path.
        if (TryConvertHttpRelayToNativeRtsp(trimmed, out string nativeRtspUrl))
            return nativeRtspUrl;
#endif

        // Existing scene/PlayerPrefs URLs used the old HTTP relay. Keep them
        // valid for Editor fallback; current dashboard URLs are native RTSP.
        if (trimmed.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            trimmed = Regex.Replace(
                trimmed,
                @"(/api/hxtend/rtsp-relay)(\?|#|$)",
                "$1.mp4$2",
                RegexOptions.IgnoreCase);
            trimmed = Regex.Replace(
                trimmed,
                @"([?&]format=)(?:h264|mpegts|mpeg-ts|ts)(?=&|$)",
                "$1mp4",
                RegexOptions.IgnoreCase);
        }

        return trimmed;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool TryConvertHttpRelayToNativeRtsp(string url, out string nativeUrl)
    {
        nativeUrl = "";
        if (string.IsNullOrWhiteSpace(url) ||
            url.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        try
        {
            Uri relayUri = new Uri(url);
            string monitorId = "";
            string[] pairs = relayUri.Query.TrimStart('?').Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string[] keyValue = pairs[i].Split(new[] { '=' }, 2);
                if (keyValue.Length == 2 &&
                    string.Equals(Uri.UnescapeDataString(keyValue[0]), "monitorId", StringComparison.OrdinalIgnoreCase))
                {
                    monitorId = Uri.UnescapeDataString(keyValue[1]);
                    break;
                }
            }

            if (!Regex.IsMatch(monitorId, "^monitor-(?:[1-9]|10)$", RegexOptions.IgnoreCase) ||
                string.IsNullOrWhiteSpace(relayUri.Host))
                return false;

            string formattedHost = relayUri.Host.IndexOf(':') >= 0
                ? "[" + relayUri.Host + "]"
                : relayUri.Host;
            nativeUrl = "rtsp://" + formattedHost + ":8554/" + monitorId.ToLowerInvariant();
            return true;
        }
        catch
        {
            return false;
        }
    }
#endif
}
