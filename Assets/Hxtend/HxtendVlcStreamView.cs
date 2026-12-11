using UnityEngine;

/// <summary>
/// Compatibility component for scenes that previously used VLC for their
/// Windows Editor preview. The VLC managed package is not present in this
/// project, so monitor RTSP feeds use the existing MJPEG relay in the Editor.
/// Android continues to use HxtendRtspVideoPlayerStreamView's native path.
/// </summary>
public sealed class HxtendVlcStreamView : MonoBehaviour
{
    [SerializeField] private string streamUrl;
    [SerializeField] private Renderer targetRenderer;

    private HxtendBeamMjpegStreamView mjpegView;
    private HxtendRtspVideoPlayerStreamView rtspView;
    private bool useMjpegView;

    public Texture CurrentTexture => useMjpegView
        ? (mjpegView != null ? mjpegView.CurrentTexture : null)
        : (rtspView != null ? rtspView.CurrentTexture : null);

    public string StreamUrl => streamUrl;
    public bool HasReceivedFrame => useMjpegView
        ? mjpegView != null && mjpegView.HasRecentFrame
        : rtspView != null && rtspView.HasReceivedFrame;

    public bool IsPlaying => CurrentTexture != null;

    public void Configure(string url, Renderer rendererTarget)
    {
        streamUrl = string.IsNullOrWhiteSpace(url) ? string.Empty : url.Trim();
        targetRenderer = rendererTarget;

        if (string.IsNullOrWhiteSpace(streamUrl))
        {
            StopPlayback();
            return;
        }

        string playbackUrl = streamUrl;
        useMjpegView = false;

#if UNITY_EDITOR
        if (HxtendStreamSurfaceUtility.TryBuildDashboardMjpegUrl(streamUrl, out string editorUrl))
        {
            playbackUrl = editorUrl;
            useMjpegView = true;
        }
#endif

        if (useMjpegView)
        {
            if (rtspView != null)
                rtspView.enabled = false;

            if (mjpegView == null)
                mjpegView = GetComponent<HxtendBeamMjpegStreamView>();
            if (mjpegView == null)
                mjpegView = gameObject.AddComponent<HxtendBeamMjpegStreamView>();

            mjpegView.enabled = true;
            mjpegView.Configure(playbackUrl, targetRenderer);
        }
        else
        {
            if (mjpegView != null)
                mjpegView.enabled = false;

            if (rtspView == null)
                rtspView = GetComponent<HxtendRtspVideoPlayerStreamView>();
            if (rtspView == null)
                rtspView = gameObject.AddComponent<HxtendRtspVideoPlayerStreamView>();

            rtspView.enabled = true;
            rtspView.Configure(playbackUrl, targetRenderer);
        }
    }

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(streamUrl))
            Configure(streamUrl, targetRenderer);
    }

    private void OnDisable()
    {
        StopPlayback();
    }

    private void OnDestroy()
    {
        StopPlayback();
    }

    private void StopPlayback()
    {
        if (mjpegView != null)
            mjpegView.enabled = false;

        if (rtspView != null)
            rtspView.enabled = false;

        if (targetRenderer != null)
            targetRenderer.enabled = false;
    }
}
