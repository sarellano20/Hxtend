using UnityEngine;

public sealed class HxtendWebRtcJpegStreamView : MonoBehaviour
{
    [SerializeField] private string feedUrl;
    [SerializeField] private Renderer targetRenderer;

    private HxtendBeamMjpegStreamView mjpegView;

    public void Configure(string url, Renderer rendererTarget, bool fallbackToMjpeg = true)
    {
        feedUrl = url;
        targetRenderer = rendererTarget;

        if (mjpegView == null)
        {
            mjpegView = GetComponent<HxtendBeamMjpegStreamView>();
            if (mjpegView == null)
                mjpegView = gameObject.AddComponent<HxtendBeamMjpegStreamView>();
        }

        mjpegView.Configure(feedUrl, targetRenderer);
        enabled = false;
    }

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(feedUrl) && targetRenderer != null)
            Configure(feedUrl, targetRenderer, true);
    }
}
