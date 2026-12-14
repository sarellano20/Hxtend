using System;
using UnityEngine;
using UnityEngine.Video;

public static class HxtendStreamSurfaceUtility
{
    // Keep the runtime video surface centered on the monitor frame's opening.
    private static readonly Vector3 StreamCenterLocalPosition = new Vector3(0f, -0.006f, -0.064f);
    // Landscape stream surface sized to the monitor frame's inner opening.
    private const float StreamVisibleWidth = 1.90809f;
    private const float StreamVisibleHeight = 1.08782f;
    // Keep the complete source image visible; the landscape quad matches the frame.
    private const float StreamFillUvInset = 0.00f;
    private const int DashboardRtspServerPort = 8554;
    private static Mesh streamQuadMesh;

    public static void StopAndHideStreamSurface(GameObject monitorRoot)
    {
        if (monitorRoot == null)
            return;

        HxtendRtspVideoPlayerStreamView[] rtspViews =
            monitorRoot.GetComponentsInChildren<HxtendRtspVideoPlayerStreamView>(true);
        for (int i = 0; i < rtspViews.Length; i++)
        {
            if (rtspViews[i] != null)
                rtspViews[i].enabled = false;
        }

        HxtendBeamMjpegStreamView[] mjpegViews =
            monitorRoot.GetComponentsInChildren<HxtendBeamMjpegStreamView>(true);
        for (int i = 0; i < mjpegViews.Length; i++)
        {
            if (mjpegViews[i] != null)
                mjpegViews[i].enabled = false;
        }

        HxtendWebRtcJpegStreamView[] webRtcViews =
            monitorRoot.GetComponentsInChildren<HxtendWebRtcJpegStreamView>(true);
        for (int i = 0; i < webRtcViews.Length; i++)
        {
            if (webRtcViews[i] != null)
                webRtcViews[i].enabled = false;
        }

        HxtendVlcStreamView[] vlcViews =
            monitorRoot.GetComponentsInChildren<HxtendVlcStreamView>(true);
        for (int i = 0; i < vlcViews.Length; i++)
        {
            if (vlcViews[i] != null)
                vlcViews[i].enabled = false;
        }

        HxtendWhepVideoStreamView[] whepViews =
            monitorRoot.GetComponentsInChildren<HxtendWhepVideoStreamView>(true);
        for (int i = 0; i < whepViews.Length; i++)
        {
            if (whepViews[i] != null)
                whepViews[i].enabled = false;
        }

        VideoPlayer[] videoPlayers = monitorRoot.GetComponentsInChildren<VideoPlayer>(true);
        for (int i = 0; i < videoPlayers.Length; i++)
        {
            VideoPlayer player = videoPlayers[i];
            if (player == null)
                continue;

            if (player.isPlaying || player.isPrepared)
                player.Stop();
            player.targetTexture = null;
        }

        Transform nativeAnchor = monitorRoot.transform.Find(monitorRoot.name + "_NativeStreamAnchor");
        if (nativeAnchor != null)
            nativeAnchor.gameObject.SetActive(false);
    }

    public static GameObject CreateOrConfigureStreamSurface(Transform parent, string name, string url, float width, float height)
    {
        if (parent == null)
            return null;

        // Dashboard MJPEG and RTSP URLs identify source feeds, not the format
        // the XR client should decode. Subscribe to the server's WHEP endpoint
        // so H.264 arrives over low-latency WebRTC and renders on the world-space
        // Unity surface instead of an Android 2D SurfaceView.
        if (TryResolvePublishedWhepUrl(url, out string whepUrl))
            url = whepUrl;

        if (IsRemovedFixedFeedUrl(url))
            url = string.Empty;

        string anchorName = name + "_NativeStreamAnchor";
        if (string.IsNullOrWhiteSpace(url))
        {
            Transform emptyAnchor = parent.Find(anchorName);
            if (emptyAnchor != null)
                emptyAnchor.gameObject.SetActive(false);

            return null;
        }

        Transform existing = parent.Find(anchorName);
        GameObject anchor = existing != null ? existing.gameObject : new GameObject(anchorName);
        anchor.SetActive(true);
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = StreamCenterLocalPosition;
        anchor.transform.localRotation = Quaternion.identity;
        anchor.transform.localScale = Vector3.one;

        Transform surfaceTransform = anchor.transform.Find("NativeStreamSurface");
        GameObject surface = surfaceTransform != null ? surfaceTransform.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "NativeStreamSurface";
        surface.transform.SetParent(anchor.transform, false);
        surface.transform.localPosition = new Vector3(-0.0004f, 0.0023f, 0f);
        surface.transform.localRotation = Quaternion.identity;
        surface.transform.localScale = new Vector3(StreamVisibleWidth, StreamVisibleHeight, 1f);
        EnsureQuadSurface(surface);

        Collider collider = surface.GetComponent<Collider>();
        if (collider != null)
            UnityEngine.Object.Destroy(collider);

        Renderer renderer = surface.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sortingOrder = 40;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = UnityEngine.MotionVectorGenerationMode.ForceNoMotion;
            if (renderer.sharedMaterial == null)
                renderer.sharedMaterial = CreateBlackMaterial();
        }

        HxtendWebRtcJpegStreamView oldWebRtcView = surface.GetComponent<HxtendWebRtcJpegStreamView>();
        if (oldWebRtcView != null)
        {
            oldWebRtcView.enabled = false;
            UnityEngine.Object.Destroy(oldWebRtcView);
        }

        if (IsWhepUrl(url))
        {
            HxtendVlcStreamView oldVlcView = surface.GetComponent<HxtendVlcStreamView>();
            if (oldVlcView != null)
            {
                oldVlcView.enabled = false;
                UnityEngine.Object.Destroy(oldVlcView);
            }

            HxtendRtspVideoPlayerStreamView oldRtspView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (oldRtspView != null)
            {
                oldRtspView.enabled = false;
                UnityEngine.Object.Destroy(oldRtspView);
            }

            HxtendBeamMjpegStreamView oldMjpegView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (oldMjpegView != null)
            {
                oldMjpegView.enabled = false;
                UnityEngine.Object.Destroy(oldMjpegView);
            }

            VideoPlayer[] staleVideoPlayers = surface.GetComponents<VideoPlayer>();
            for (int i = 0; i < staleVideoPlayers.Length; i++)
            {
                if (staleVideoPlayers[i] == null)
                    continue;
                staleVideoPlayers[i].Stop();
                staleVideoPlayers[i].targetTexture = null;
                UnityEngine.Object.Destroy(staleVideoPlayers[i]);
            }

            HxtendWhepVideoStreamView whepView = surface.GetComponent<HxtendWhepVideoStreamView>();
            if (whepView == null)
                whepView = surface.AddComponent<HxtendWhepVideoStreamView>();

            whepView.enabled = true;
            whepView.Configure(url, renderer);
            return anchor;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Windows Editor RTSP previews use the project's existing MJPEG relay
        // when the VLC managed package is unavailable. Android keeps the native
        // H.264 RTSP path below.
        if (IsNativeVideoUrl(url))
        {
            HxtendRtspVideoPlayerStreamView oldRtspView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (oldRtspView != null)
            {
                oldRtspView.enabled = false;
                UnityEngine.Object.Destroy(oldRtspView);
            }

            HxtendBeamMjpegStreamView oldMjpegView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (oldMjpegView != null)
            {
                oldMjpegView.enabled = false;
                UnityEngine.Object.Destroy(oldMjpegView);
            }

            HxtendVlcStreamView vlcStreamView = surface.GetComponent<HxtendVlcStreamView>();
            if (vlcStreamView == null)
                vlcStreamView = surface.AddComponent<HxtendVlcStreamView>();

            vlcStreamView.enabled = true;
            vlcStreamView.Configure(url, renderer);
            return anchor;
        }
#elif UNITY_EDITOR
        // Keep the existing compatibility path for non-Windows Editor
        // sessions, where this project does not bundle a libVLC native build.
        if (TryBuildDashboardMjpegUrl(url, out string dashboardMjpegUrl))
        {
            HxtendRtspVideoPlayerStreamView oldRtspView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (oldRtspView != null)
            {
                oldRtspView.enabled = false;
                UnityEngine.Object.Destroy(oldRtspView);
            }

            HxtendBeamMjpegStreamView mjpegStreamView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (mjpegStreamView == null)
                mjpegStreamView = surface.AddComponent<HxtendBeamMjpegStreamView>();

            mjpegStreamView.enabled = true;
            mjpegStreamView.Configure(dashboardMjpegUrl, renderer);
            return anchor;
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        // Android/XREAL uses the native H.264 RTSP surface. MediaPlayer hands
        // the stream to Android's MediaCodec decoder, avoiding JPEG decode work
        // on Unity's main thread and keeping one RTSP stream per monitor.
        if (IsNativeVideoUrl(url))
        {
            HxtendBeamMjpegStreamView oldMjpegView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (oldMjpegView != null)
            {
                oldMjpegView.enabled = false;
                UnityEngine.Object.Destroy(oldMjpegView);
            }

            HxtendRtspVideoPlayerStreamView nativeView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (nativeView == null)
                nativeView = surface.AddComponent<HxtendRtspVideoPlayerStreamView>();

            nativeView.enabled = true;
            nativeView.Configure(url, renderer);
            return anchor;
        }
#endif

        if (IsNativeVideoUrl(url))
        {
            HxtendBeamMjpegStreamView mjpegView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (mjpegView != null)
            {
                mjpegView.enabled = false;
                UnityEngine.Object.Destroy(mjpegView);
            }

            HxtendRtspVideoPlayerStreamView rtspView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (rtspView == null)
                rtspView = surface.AddComponent<HxtendRtspVideoPlayerStreamView>();

            rtspView.enabled = true;
            rtspView.Configure(url, renderer);
        }
        else
        {
            HxtendRtspVideoPlayerStreamView rtspView = surface.GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (rtspView != null)
            {
                rtspView.enabled = false;
                UnityEngine.Object.Destroy(rtspView);
            }

            HxtendBeamMjpegStreamView streamView = surface.GetComponent<HxtendBeamMjpegStreamView>();
            if (streamView == null)
                streamView = surface.AddComponent<HxtendBeamMjpegStreamView>();

            streamView.enabled = true;
            streamView.Configure(url, renderer);
        }
        return anchor;
    }

    private static bool IsRemovedFixedFeedUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string url = value.Trim();
        if (url.IndexOf("/api/hxtend/feed?port=8001", StringComparison.OrdinalIgnoreCase) >= 0 ||
            url.IndexOf("/api/hxtend/feed?port=8002", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        // http://<stream-host>:8001/feed and :8002/feed are the active direct
        // feeds for monitors 1 and 2. They must reach the MJPEG view instead
        // of being treated as the removed dashboard proxy endpoints.
        return false;
    }

    private static bool IsNativeVideoUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        string normalized = url.Trim();
        return normalized.StartsWith("rtsp://", System.StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("rtsps://", System.StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("srt://", System.StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("rtmp://", System.StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("udp://", System.StringComparison.OrdinalIgnoreCase) ||
               IsH264RelayUrl(normalized);
    }

    private static bool TryResolvePublishedWhepUrl(string url, out string whepUrl)
    {
        whepUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri))
            return false;

        


        if (IsWhepUrl(uri))
        {
            whepUrl = uri.AbsoluteUri;
            return true;
        }

        string monitorId = string.Empty;
        bool useDashboardPublisher = false;
        string publisherHost = string.Empty;

        if (uri.AbsolutePath.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            monitorId = NormalizePublisherMonitorId(QueryValue(uri, "monitorId"));
            useDashboardPublisher = !string.IsNullOrEmpty(monitorId);
            publisherHost = uri.Host;
        }
        else if (string.Equals(uri.Scheme, "rtsp", StringComparison.OrdinalIgnoreCase) &&
                 uri.AbsolutePath.Trim('/').StartsWith("monitor-", StringComparison.OrdinalIgnoreCase))
        {
            monitorId = NormalizePublisherMonitorId(uri.AbsolutePath.Trim('/'));
            useDashboardPublisher = !string.IsNullOrEmpty(monitorId);
            publisherHost = uri.Host;
        }
        else if (uri.AbsolutePath.TrimEnd('/').EndsWith("/feed", StringComparison.OrdinalIgnoreCase))
        {
            int monitorNumber = uri.Port == 8001 ? 1 : uri.Port == 8002 ? 2 : 0;
            if (monitorNumber == 0)
                monitorNumber = ParseMonitorNumber(QueryValue(uri, "port")) - 8000;

            if (monitorNumber >= 1 && monitorNumber <= 2)
            {
                monitorId = "monitor-" + monitorNumber;
                useDashboardPublisher = true;
                publisherHost = ResolveConfiguredDashboardHost();
            }
        }

        if (!useDashboardPublisher || string.IsNullOrEmpty(monitorId))
            return false;

        if (IsLoopbackHost(publisherHost))
            publisherHost = ResolveConfiguredDashboardHost();
        if (string.IsNullOrWhiteSpace(publisherHost))
            return false;

        string formattedHost = publisherHost.IndexOf(':') >= 0 ? "[" + publisherHost + "]" : publisherHost;
        whepUrl = "http://" + formattedHost + ":8889/" + monitorId + "/whep";
        return true;
    }

    private static bool IsWhepUrl(string url)
    {
        return !string.IsNullOrWhiteSpace(url) &&
               Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri) &&
               IsWhepUrl(uri);
    }

    private static bool IsWhepUrl(Uri uri)
    {
        return uri != null &&
               uri.AbsolutePath.TrimEnd('/').EndsWith("/whep", StringComparison.OrdinalIgnoreCase);
    }

    private static string QueryValue(Uri uri, string key)
    {
        if (uri == null || string.IsNullOrWhiteSpace(key))
            return string.Empty;

        string[] pairs = uri.Query.TrimStart('?').Split('&');
        for (int i = 0; i < pairs.Length; i++)
        {
            string[] keyValue = pairs[i].Split(new[] { '=' }, 2);
            if (keyValue.Length == 2 &&
                string.Equals(Uri.UnescapeDataString(keyValue[0]), key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(keyValue[1]);
            }
        }

        return string.Empty;
    }

    private static string NormalizePublisherMonitorId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        string normalized = value.Trim().Trim('/').ToLowerInvariant();
        const string prefix = "monitor-";
        if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
            return string.Empty;

        int monitorNumber = ParseMonitorNumber(normalized.Substring(prefix.Length));
        return monitorNumber >= 1 && monitorNumber <= 5 ? prefix + monitorNumber : string.Empty;
    }

    private static int ParseMonitorNumber(string value)
    {
        return int.TryParse(value, out int number) ? number : 0;
    }

    private static bool IsLoopbackHost(string host)
    {
        return string.IsNullOrWhiteSpace(host) ||
               string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(host, "0.0.0.0", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveConfiguredDashboardHost()
    {
        jc_api owner = UnityEngine.Object.FindObjectOfType<jc_api>(true);
        if (owner != null)
        {
            string baseUrl = owner.ResolveDashboardBaseUrl();
            if (Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri dashboardUri) && !IsLoopbackHost(dashboardUri.Host))
                return dashboardUri.Host;
        }

        return "192.168.8.237";
    }

    private static bool IsH264RelayUrl(string url)
    {
        if (url.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        try
        {
            Uri uri = new Uri(url);
            string query = uri.Query.TrimStart('?');
            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string[] keyValue = pairs[i].Split(new[] { '=' }, 2);
                if (keyValue.Length != 2 ||
                    !string.Equals(Uri.UnescapeDataString(keyValue[0]), "format", StringComparison.OrdinalIgnoreCase))
                    continue;

                string value = Uri.UnescapeDataString(keyValue[1]);
                return string.Equals(value, "h264", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(value, "mp4", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(value, "fmp4", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(value, "mpegts", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(value, "ts", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            return false;
        }

        // The Windows relay defaults to H.264. Treat legacy relay URLs that
        // predate the explicit format query as H.264 too, so a saved PlayerPrefs
        // URL never sends MPEG-TS bytes through the JPEG decoder.
        return true;
    }

#if UNITY_EDITOR || (UNITY_ANDROID && !UNITY_EDITOR)
    public static bool TryBuildDashboardMjpegUrl(string url, out string dashboardUrl)
    {
        dashboardUrl = "";
        if (string.IsNullOrWhiteSpace(url))
            return false;

        try
        {
            Uri uri = new Uri(url.Trim());
            string monitorId = "";
            if (uri.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase) &&
                uri.AbsolutePath.Trim('/').StartsWith("monitor-", StringComparison.OrdinalIgnoreCase))
            {
                monitorId = uri.AbsolutePath.Trim('/');
            }
            else if (uri.AbsolutePath.IndexOf("/api/hxtend/rtsp-relay", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string[] pairs = uri.Query.TrimStart('?').Split('&');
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
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(monitorId, "^monitor-(?:[1-9]|10)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return false;

            string host = uri.Host;
            if (string.IsNullOrWhiteSpace(host))
                return false;

            string formattedHost = host.IndexOf(':') >= 0 ? "[" + host + "]" : host;
            // The Windows launcher publishes each camera once through
            // MediaMTX/NVENC. Make the MJPEG compatibility relay consume that
            // local H.264 publication instead of opening a second RTSP session
            // directly against the camera. This is especially important for
            // monitors 4/5, whose sources may reject a second connection.
            string publishedRtspUrl = "rtsp://127.0.0.1:" + DashboardRtspServerPort + "/" +
                                      monitorId.ToLowerInvariant();
            int monitorNumber = int.Parse(monitorId.Substring("monitor-".Length));
            bool optimized = monitorNumber >= 6;
            dashboardUrl = "http://" + formattedHost + ":3000/api/hxtend/rtsp-relay" +
                        "?monitorId=" + Uri.EscapeDataString(monitorId) +
                        (optimized
                            ? "&width=640&fps=20&quality=8&format=mjpeg&transport=tcp"
                            : monitorNumber >= 3
                            ? "&width=854&fps=24&quality=7&format=mjpeg&transport=tcp"
                            : "&width=960&fps=25&quality=6&format=mjpeg&transport=tcp") +
                        "&url=" + Uri.EscapeDataString(publishedRtspUrl);
            return true;
        }
        catch
        {
            return false;
        }
    }
#endif

    private static void EnsureQuadSurface(GameObject surface)
    {
        if (surface == null)
            return;

        MeshFilter filter = surface.GetComponent<MeshFilter>();
        if (filter == null)
            filter = surface.AddComponent<MeshFilter>();

        if (streamQuadMesh == null)
        {
            streamQuadMesh = new Mesh
            {
                name = "HxtendStreamQuadMesh",
                hideFlags = HideFlags.DontSave
            };
            streamQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            float uvMin = StreamFillUvInset;
            float uvMax = 1f - uvMin;
            streamQuadMesh.uv = new[]
            {
                new Vector2(uvMin, uvMin),
                new Vector2(uvMax, uvMin),
                new Vector2(uvMin, uvMax),
                new Vector2(uvMax, uvMax)
            };
            streamQuadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            streamQuadMesh.RecalculateNormals();
            streamQuadMesh.RecalculateBounds();
        }

        filter.sharedMesh = streamQuadMesh;

        if (surface.GetComponent<MeshRenderer>() == null)
            surface.AddComponent<MeshRenderer>();
    }

    public static bool ReplaceLegacyMonitorFeed(GameObject monitorRoot, float width, float height, string replacementUrl = null)
    {
        if (monitorRoot == null || monitorRoot.name.ToLowerInvariant().Contains("aitrol"))
            return false;

        bool replaced = false;
        // The serialized loader may still contain an old 8001/8002 URL from
        // an earlier scene build. Only the dashboard-owned stored URL is
        // authoritative now.
        if (replacementUrl == null)
            replacementUrl = GuessFeedUrl(monitorRoot.name);
        HxtendDeferredWebViewLoader[] loaders = monitorRoot.GetComponentsInChildren<HxtendDeferredWebViewLoader>(true);
        for (int i = 0; i < loaders.Length; i++)
        {
            HxtendDeferredWebViewLoader loader = loaders[i];
            if (loader == null || !loader.StretchFeedToViewport)
                continue;

            loader.enabled = false;

            UnityEngine.Object.Destroy(loader.gameObject);
            replaced = true;
        }

        if (replaced)
        {
            CreateOrConfigureStreamSurface(monitorRoot.transform, monitorRoot.name, replacementUrl, width, height);
        }
        else
        {
            CreateOrConfigureStreamSurface(monitorRoot.transform, monitorRoot.name, replacementUrl, width, height);
            replaced = true;
        }

        return replaced;
    }

    private static string GuessFeedUrl(string objectName)
    {
        int monitorIndex = MonitorIndexFromName(objectName);
        if (monitorIndex >= 3)
            return HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");

        // A missing dashboard URL means an inactive monitor. Returning a
        // legacy fixed endpoint here made deleted monitors reappear.
        return HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
    }

    private static int MonitorIndexFromName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return 1;

        string normalized = objectName.ToLowerInvariant();
        if (normalized.Contains("eight") || normalized.Contains("_8") || normalized.Contains(" 8")) return 8;
        if (normalized.Contains("seven") || normalized.Contains("_7") || normalized.Contains(" 7")) return 7;
        if (normalized.Contains("six") || normalized.Contains("_6") || normalized.Contains(" 6")) return 6;
        if (normalized.Contains("five") || normalized.Contains("_5") || normalized.Contains(" 5")) return 5;
        if (normalized.Contains("four") || normalized.Contains("_4") || normalized.Contains(" 4")) return 4;
        if (normalized.Contains("three") || normalized.Contains("_3") || normalized.Contains(" 3")) return 3;
        if (normalized.Contains("two") || normalized.Contains("_2") || normalized.Contains(" 2")) return 2;
        return 1;
    }

    private static Material CreateBlackMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Color") ??
                        Shader.Find("Standard");
        Material material = new Material(shader)
        {
            name = "HxtendNativeStreamWaitingMaterial",
            color = Color.black
        };
        material.renderQueue = 3250;

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.black);

        return material;
    }
}
