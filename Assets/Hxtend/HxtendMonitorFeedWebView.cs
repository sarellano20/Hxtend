using UnityEngine;

public sealed class HxtendMonitorFeedWebView : MonoBehaviour
{
    [SerializeField] private string feedUrl;
    [SerializeField] private float width = 1.54f;
    [SerializeField] private float height = 0.84f;
    [SerializeField] private float resolution = 3000f;

    public void Configure(string nextFeedUrl, float nextWidth, float nextHeight, float nextResolution)
    {
        feedUrl = nextFeedUrl;
        width = nextWidth;
        height = nextHeight;
        resolution = Mathf.Max(1f, nextResolution);

        Renderer renderer = GetComponent<Renderer>();
        HxtendWebRtcJpegStreamView oldWebRtcView = GetComponent<HxtendWebRtcJpegStreamView>();
        if (oldWebRtcView != null)
        {
            oldWebRtcView.enabled = false;
            Destroy(oldWebRtcView);
        }

        HxtendBeamMjpegStreamView streamView = GetComponent<HxtendBeamMjpegStreamView>();
        if (renderer != null)
        {
            if (streamView == null)
                streamView = gameObject.AddComponent<HxtendBeamMjpegStreamView>();

            streamView.Configure(feedUrl, renderer);
        }
    }
}
