using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.WebRTC;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

/// <summary>
/// Receives the dashboard's H.264 WebRTC stream and draws it on the monitor's
/// world-space mesh, so the video remains inside the XR scene on Android.
/// </summary>
[DisallowMultipleComponent]
public sealed class HxtendWhepVideoStreamView : MonoBehaviour
{
    [SerializeField] private string whepUrl;
    [SerializeField] private Renderer targetRenderer;

    private const float IceGatherTimeoutSeconds = 3f;
    private const float FirstFrameTimeoutSeconds = 8f;
    
    private const float StatsPollIntervalSeconds = 2f;
    private const float StalledFrameTimeoutSeconds = 5f;
    private const float FrameActivityFreshnessTimeoutSeconds = 2.5f;
    private const float ConnectionHealthPollIntervalSeconds = 0.1f;

    private RTCPeerConnection peerConnection;
    private VideoStreamTrack remoteVideoTrack;
    private UnityWebRequest activeRequest;
    private Coroutine connectionRoutine;
    private Material runtimeMaterial;
    private Material fallbackMaterial;
    
    private Texture boundTexture;
    private Texture receivedTexture;
    private RenderTexture frozenFrame;
    private bool receivedFrameForCurrentConnection;
    private bool monitorVisualsHidden;
    private bool presentationVisible = true;
    private readonly List<RendererVisualState> rendererVisualStates = new List<RendererVisualState>();
    private readonly List<CanvasVisualState> canvasVisualStates = new List<CanvasVisualState>();
    private string sessionUrl;
    private string lastFailureMessage;
    private float lastFailureLogTime = -100f;
    private float lastVideoFrameTime;
    private float lastInboundVideoActivityTime;
    private int connectionGeneration;

    private sealed class RendererVisualState
    {
        public Renderer Renderer;
        public bool Enabled;
    }

    private sealed class CanvasVisualState
    {
        public Canvas Canvas;
        public bool Enabled;
    }

    public Texture CurrentTexture => receivedTexture != null ? receivedTexture : frozenFrame;
    public bool HasRecentFrame => receivedFrameForCurrentConnection && receivedTexture != null && lastInboundVideoActivityTime > 0f && Time.realtimeSinceStartup - lastInboundVideoActivityTime <= FrameActivityFreshnessTimeoutSeconds;
    public Renderer TargetRenderer => targetRenderer;

    public void SetPresentationVisible(bool visible)
    {
        presentationVisible = visible;
        if (targetRenderer != null)
            targetRenderer.enabled = visible && CurrentTexture != null;
    }

public void Configure(string url, Renderer rendererTarget)
    {
        string normalized = string.IsNullOrWhiteSpace(url) ? string.Empty : url.Trim();
        bool changed = !string.Equals(whepUrl, normalized, StringComparison.Ordinal);
        whepUrl = normalized;
        targetRenderer = rendererTarget;

        if (targetRenderer != null && fallbackMaterial == null)
            fallbackMaterial = targetRenderer.sharedMaterial;

        if (changed)
            StopConnection(preserveDisplayedFrame: !string.IsNullOrWhiteSpace(whepUrl) && CurrentTexture != null);

        if (isActiveAndEnabled && !string.IsNullOrWhiteSpace(whepUrl))
            StartConnection();
    }

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(whepUrl))
            StartConnection();
    }

    private void OnDisable()
    {
        StopConnection();
    }

    private void OnDestroy()
    {
        StopConnection();
        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);
    }

private void StartConnection()
    {
        if (connectionRoutine != null || targetRenderer == null || string.IsNullOrWhiteSpace(whepUrl))
            return;

        HxtendWebRtcUpdateDriver.EnsureRunning();
        connectionRoutine = StartCoroutine(ConnectionLoop(connectionGeneration));
    }

private IEnumerator ConnectionLoop(int generation)
    {
        int failures = 0;
        while (IsCurrent(generation))
        {
            bool connected = false;
            receivedFrameForCurrentConnection = false;
            lastInboundVideoActivityTime = 0f;
            yield return ConnectOnce(generation, result => connected = result);
            if (!IsCurrent(generation))
                break;

            if (connected)
            {
                float firstFrameDeadline = Time.realtimeSinceStartup + FirstFrameTimeoutSeconds;
                float nextStatsPoll = Time.realtimeSinceStartup;
                float lastInboundActivityTime = Time.realtimeSinceStartup;
                ulong lastInboundActivity = 0;
                bool hasInboundActivity = false;

                while (IsCurrent(generation) && peerConnection != null)
                {
                    RTCIceConnectionState state = peerConnection.IceConnectionState;
                    if (state == RTCIceConnectionState.Failed || state == RTCIceConnectionState.Closed)
                        break;

                    if (receivedFrameForCurrentConnection && Time.realtimeSinceStartup >= nextStatsPoll)
                    {
                        bool hasStats = false;
                        ulong inboundActivity = 0;
                        yield return ReadInboundVideoActivity(
                            generation,
                            (found, activity) =>
                            {
                                hasStats = found;
                                inboundActivity = activity;
                            });

                        if (!IsCurrent(generation) || peerConnection == null)
                            break;

                        nextStatsPoll = Time.realtimeSinceStartup + StatsPollIntervalSeconds;
                        if (hasStats && inboundActivity > 0)
                        {
                            if (!hasInboundActivity || inboundActivity > lastInboundActivity)
                            {
                                lastInboundActivityTime = Time.realtimeSinceStartup;
                                lastInboundVideoActivityTime = lastInboundActivityTime;
                            }

                            lastInboundActivity = inboundActivity;
                            hasInboundActivity = true;
                        }
                    }

                    if (hasInboundActivity &&
                        Time.realtimeSinceStartup - lastInboundActivityTime > StalledFrameTimeoutSeconds)
                        break;

                    if (!receivedFrameForCurrentConnection &&
                        Time.realtimeSinceStartup >= firstFrameDeadline)
                        break;

                    // Video delivery is event-driven through OnVideoReceived.
                    // Poll connection health at 10 Hz instead of scheduling
                    // one coroutine wake-up per stream on every rendered frame.
                    yield return new WaitForSecondsRealtime(ConnectionHealthPollIntervalSeconds);
                }
            }

            bool receivedFrame = receivedFrameForCurrentConnection;
            PreserveLastVideoFrame();
            ReleasePeerConnection(true, true);
            if (!IsCurrent(generation))
                break;

            if (receivedFrame)
                failures = 0;

            float retryDelay = Mathf.Min(3f, 0.35f * Mathf.Pow(2f, failures));
            failures = Mathf.Min(failures + 1, 4);
            yield return new WaitForSecondsRealtime(retryDelay);
        }

        connectionRoutine = null;
    }

private IEnumerator ReadInboundVideoActivity(int generation, Action<bool, ulong> completed)
    {
        if (peerConnection == null)
        {
            completed(false, 0);
            yield break;
        }

        RTCStatsReportAsyncOperation operation;
        try
        {
            operation = peerConnection.GetStats();
        }
        catch (Exception exception)
        {
            LogFailure("Unable to request WebRTC stats: " + exception.Message);
            completed(false, 0);
            yield break;
        }

        yield return operation;
        RTCStatsReport report = !operation.IsError ? operation.Value : null;
        if (!IsCurrent(generation) || peerConnection == null || report == null)
        {
            if (report != null)
                report.Dispose();
            completed(false, 0);
            yield break;
        }

        bool found = false;
        ulong activity = 0;
        foreach (RTCStats stat in report.Stats.Values)
        {
            RTCInboundRTPStreamStats inbound = stat as RTCInboundRTPStreamStats;
            if (inbound == null)
                continue;

            ulong decodedFrames = inbound.framesDecoded;
            ulong receivedPackets = inbound.packetsReceived;
            activity = Math.Max(activity, Math.Max(decodedFrames, receivedPackets));
            found = true;
        }

        report.Dispose();
        completed(found, activity);
    }


    private IEnumerator ConnectOnce(int generation, Action<bool> completed)
    {
        RTCConfiguration configuration = new RTCConfiguration
        {
            iceServers = Array.Empty<RTCIceServer>()
        };

        peerConnection = new RTCPeerConnection(ref configuration);
        peerConnection.OnTrack = OnTrack;

        RTCRtpTransceiverInit transceiverInit = new RTCRtpTransceiverInit
        {
            direction = RTCRtpTransceiverDirection.RecvOnly
        };
        peerConnection.AddTransceiver(TrackKind.Video, transceiverInit);

        RTCSessionDescriptionAsyncOperation offerOperation = peerConnection.CreateOffer();
        yield return offerOperation;
        if (!IsCurrent(generation) || offerOperation.IsError)
        {
            LogFailure(offerOperation.IsError ? offerOperation.Error.message : "offer cancelled");
            completed(false);
            yield break;
        }

        RTCSessionDescription offer = offerOperation.Desc;
        RTCSetSessionDescriptionAsyncOperation localOperation = peerConnection.SetLocalDescription(ref offer);
        yield return localOperation;
        if (!IsCurrent(generation) || localOperation.IsError)
        {
            LogFailure(localOperation.IsError ? localOperation.Error.message : "local description cancelled");
            completed(false);
            yield break;
        }

        float gatheringDeadline = Time.realtimeSinceStartup + IceGatherTimeoutSeconds;
        while (IsCurrent(generation) && peerConnection.GatheringState != RTCIceGatheringState.Complete &&
               Time.realtimeSinceStartup < gatheringDeadline)
        {
            yield return null;
        }

        if (!IsCurrent(generation))
        {
            completed(false);
            yield break;
        }

        offer = peerConnection.LocalDescription;
        UnityWebRequest request = new UnityWebRequest(whepUrl, "POST");
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(offer.sdp));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/sdp");
        request.SetRequestHeader("Accept", "application/sdp");
        request.timeout = 8;
        activeRequest = request;
        yield return request.SendWebRequest();

        if (activeRequest == request)
            activeRequest = null;

        if (!IsCurrent(generation))
        {
            request.Dispose();
            completed(false);
            yield break;
        }

        if (request.result != UnityWebRequest.Result.Success)
        {
            LogFailure("WHEP HTTP " + request.responseCode + ": " + request.error);
            request.Dispose();
            completed(false);
            yield break;
        }

        string location = request.GetResponseHeader("Location");
        if (!string.IsNullOrWhiteSpace(location) && Uri.TryCreate(new Uri(whepUrl), location, out Uri sessionUri))
            sessionUrl = sessionUri.AbsoluteUri;

        RTCSessionDescription answer = new RTCSessionDescription
        {
            type = RTCSdpType.Answer,
            sdp = request.downloadHandler.text
        };
        request.Dispose();

        RTCSetSessionDescriptionAsyncOperation remoteOperation = peerConnection.SetRemoteDescription(ref answer);
        yield return remoteOperation;
        if (!IsCurrent(generation) || remoteOperation.IsError)
        {
            LogFailure(remoteOperation.IsError ? remoteOperation.Error.message : "remote description cancelled");
            completed(false);
            yield break;
        }

        completed(true);
    }

    private void OnTrack(RTCTrackEvent trackEvent)
    {
        VideoStreamTrack videoTrack = trackEvent.Track as VideoStreamTrack;
        if (videoTrack == null)
            return;

        if (remoteVideoTrack != null)
            remoteVideoTrack.OnVideoReceived -= OnVideoReceived;

        remoteVideoTrack = videoTrack;
        receivedFrameForCurrentConnection = false;
        lastInboundVideoActivityTime = 0f;
        remoteVideoTrack.OnVideoReceived += OnVideoReceived;
    }

    private void OnVideoReceived(Texture texture)
    {
        if (texture == null || targetRenderer == null)
            return;

        receivedTexture = texture;
        lastVideoFrameTime = Time.realtimeSinceStartup;
        lastInboundVideoActivityTime = lastVideoFrameTime;
        receivedFrameForCurrentConnection = true;
        if (presentationVisible)
            SetMonitorVisualsVisible(true);

        if (runtimeMaterial == null)
        {
            Material includedShaderMaterial = Resources.Load<Material>("Hxtend/HxtendWebRtcUnlitTexture");
            Shader shader = includedShaderMaterial != null ? includedShaderMaterial.shader : null;
            if (shader == null)
            {
                shader = GraphicsSettings.currentRenderPipeline != null
                    ? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture")
                    : Shader.Find("Unlit/Texture") ?? Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (shader == null)
            {
                LogFailure("No unlit texture shader is available");
                return;
            }

            runtimeMaterial = new Material(shader)
            {
                name = "Hxtend WebRTC Video Material",
                hideFlags = HideFlags.DontSave
            };
            if (runtimeMaterial.HasProperty("_BaseColor"))
                runtimeMaterial.SetColor("_BaseColor", Color.white);
            if (runtimeMaterial.HasProperty("_Color"))
                runtimeMaterial.SetColor("_Color", Color.white);
            if (runtimeMaterial.HasProperty("_Cull"))
                runtimeMaterial.SetFloat("_Cull", 0f);
            runtimeMaterial.renderQueue = 2000;
        }

        // WebRTC updates this texture in place; only rebind when the texture object changes.
        if (boundTexture != texture)
        {
            if (texture.filterMode != FilterMode.Bilinear)
                texture.filterMode = FilterMode.Bilinear;

            runtimeMaterial.mainTexture = texture;
            if (runtimeMaterial.HasProperty("_BaseMap"))
                runtimeMaterial.SetTexture("_BaseMap", texture);
            boundTexture = texture;
        }

        if (targetRenderer.sharedMaterial != runtimeMaterial)
            targetRenderer.sharedMaterial = runtimeMaterial;
        if (targetRenderer.enabled != presentationVisible)
            targetRenderer.enabled = presentationVisible;
    }

    private bool IsCurrent(int generation)
    {
        return generation == connectionGeneration && isActiveAndEnabled && !string.IsNullOrWhiteSpace(whepUrl);
    }

private void StopConnection(bool preserveDisplayedFrame = false)
    {
        connectionGeneration++;
        if (connectionRoutine != null)
        {
            StopCoroutine(connectionRoutine);
            connectionRoutine = null;
        }

        if (activeRequest != null)
        {
            activeRequest.Abort();
            activeRequest.Dispose();
            activeRequest = null;
        }

        if (preserveDisplayedFrame)
            PreserveLastVideoFrame();

        ReleasePeerConnection(true, preserveDisplayedFrame);
    }

    private void PreserveLastVideoFrame()
    {
        if (receivedTexture == null)
            return;

        try
        {
            int width = Mathf.Max(1, receivedTexture.width);
            int height = Mathf.Max(1, receivedTexture.height);
            if (frozenFrame == null || frozenFrame.width != width || frozenFrame.height != height || !frozenFrame.IsCreated())
            {
                ReleaseFrozenFrame();
                frozenFrame = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Hxtend WebRTC Frozen Frame",
                    filterMode = receivedTexture.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
                if (!frozenFrame.Create())
                {
                    ReleaseFrozenFrame();
                    return;
                }
            }

            Graphics.Blit(receivedTexture, frozenFrame);
            receivedTexture = null;
            boundTexture = null;
            if (runtimeMaterial != null)
            {
                runtimeMaterial.mainTexture = frozenFrame;
                if (runtimeMaterial.HasProperty("_BaseMap"))
                    runtimeMaterial.SetTexture("_BaseMap", frozenFrame);
            }
        }
        catch (Exception exception)
        {
            LogFailure("Unable to preserve the last WebRTC frame: " + exception.Message);
        }
    }
    private void ReleaseFrozenFrame()
    {
        if (frozenFrame == null)
            return;

        frozenFrame.Release();
        Destroy(frozenFrame);
        frozenFrame = null;
    }

    private void SetMonitorVisualsVisible(bool visible)
    {
        if (visible)
        {
            if (!monitorVisualsHidden)
                return;

            for (int i = 0; i < rendererVisualStates.Count; i++)
            {
                RendererVisualState state = rendererVisualStates[i];
                if (state.Renderer != null)
                    state.Renderer.enabled = state.Enabled;
            }

            for (int i = 0; i < canvasVisualStates.Count; i++)
            {
                CanvasVisualState state = canvasVisualStates[i];
                if (state.Canvas != null)
                    state.Canvas.enabled = state.Enabled;
            }

            rendererVisualStates.Clear();
            canvasVisualStates.Clear();
            monitorVisualsHidden = false;
            return;
        }

        if (monitorVisualsHidden)
            return;

        Transform monitorRoot = ResolveMonitorVisualRoot();
        if (monitorRoot == null)
            return;

        Renderer[] renderers = monitorRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            rendererVisualStates.Add(new RendererVisualState
            {
                Renderer = renderer,
                Enabled = renderer.enabled
            });
            renderer.enabled = false;
        }

        Canvas[] canvases = monitorRoot.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null)
                continue;

            canvasVisualStates.Add(new CanvasVisualState
            {
                Canvas = canvas,
                Enabled = canvas.enabled
            });
            canvas.enabled = false;
        }

        monitorVisualsHidden = true;
    }

    private Transform ResolveMonitorVisualRoot()
    {
        Transform current = transform;
        while (current != null)
        {
            if (current.GetComponent<HxtendMonitorControls>() != null ||
                current.name.StartsWith("Monitor_", StringComparison.OrdinalIgnoreCase))
                return current;

            current = current.parent;
        }

        return transform;
    }

    private void ReleasePeerConnection(bool deleteSession, bool preserveDisplayedFrame)
    {
        if (remoteVideoTrack != null)
        {
            remoteVideoTrack.OnVideoReceived -= OnVideoReceived;
            remoteVideoTrack = null;
        }

        RTCPeerConnection previousConnection = peerConnection;
        peerConnection = null;
        if (previousConnection != null)
        {
            previousConnection.OnTrack = null;
            try
            {
                previousConnection.Dispose();
            }
            catch (Exception exception)
            {
                LogFailure("WebRTC release: " + exception.Message);
            }
        }

        if (deleteSession && !string.IsNullOrWhiteSpace(sessionUrl))
            HxtendWebRtcUpdateDriver.DeleteWhepSession(sessionUrl);
        sessionUrl = null;
        if (!preserveDisplayedFrame)
        {
            receivedTexture = null;
            boundTexture = null;
            receivedFrameForCurrentConnection = false;
            ReleaseFrozenFrame();

            if (runtimeMaterial != null)
            {
                runtimeMaterial.mainTexture = null;
                if (runtimeMaterial.HasProperty("_BaseMap"))
                    runtimeMaterial.SetTexture("_BaseMap", null);
            }
            if (targetRenderer != null && runtimeMaterial != null && targetRenderer.sharedMaterial == runtimeMaterial)
                targetRenderer.sharedMaterial = fallbackMaterial;
        }
    }

    private void LogFailure(string message)
    {
        if (string.IsNullOrWhiteSpace(message) ||
            (string.Equals(message, lastFailureMessage, StringComparison.Ordinal) &&
             Time.realtimeSinceStartup - lastFailureLogTime < 10f))
            return;

        lastFailureMessage = message;
        lastFailureLogTime = Time.realtimeSinceStartup;
        Debug.LogWarning("[Hxtend WebRTC] " + message + " | " + whepUrl);
    }
}
