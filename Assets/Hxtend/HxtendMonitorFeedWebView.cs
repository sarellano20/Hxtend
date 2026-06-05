using System;
using System.Text;
using UnityEngine;
using Vuplex.WebView;

public sealed class HxtendMonitorFeedWebView : MonoBehaviour
{
    [SerializeField] private WebViewPrefab webViewPrefab;
    [SerializeField] private string feedUrl;
    [SerializeField] private float width = 1.54f;
    [SerializeField] private float height = 0.84f;
    [SerializeField] private float resolution = 3000f;

    private bool configured;
    private bool loadStarted;
    private string loadedUrl;

    public void Configure(string nextFeedUrl, float nextWidth, float nextHeight, float nextResolution)
    {
        feedUrl = nextFeedUrl;
        width = nextWidth;
        height = nextHeight;
        resolution = Mathf.Max(1f, nextResolution);
        configured = true;

        EnsurePrefab();
        ClearPrefabInitialUrl();

        if (isActiveAndEnabled && webViewPrefab != null && webViewPrefab.WebView != null && loadedUrl != feedUrl)
            LoadFeed();
    }

    private void Awake()
    {
        EnsurePrefab();
        ClearPrefabInitialUrl();
    }

    private void OnEnable()
    {
        EnsurePrefab();
        ClearPrefabInitialUrl();

        if (!loadStarted)
            InitializeAndLoad();
    }

    private async void InitializeAndLoad()
    {
        if (loadStarted)
            return;

        loadStarted = true;
        EnsurePrefab();

        if (webViewPrefab == null)
            return;

        ClearPrefabInitialUrl();
        webViewPrefab.Resolution = Mathf.Max(1f, resolution);

        try
        {
            await webViewPrefab.WaitUntilInitialized();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[HxtendMonitorFeedWebView] WebView initialization failed: " + exception.Message);
            return;
        }

        if (this == null || webViewPrefab == null)
            return;

        LoadFeed();
    }

    private void LoadFeed()
    {
        if (webViewPrefab == null || webViewPrefab.WebView == null)
            return;

        if (!configured && string.IsNullOrWhiteSpace(feedUrl))
            return;

        string safeUrl = string.IsNullOrWhiteSpace(feedUrl) ? "about:blank" : feedUrl.Trim();
        webViewPrefab.Resolution = Mathf.Max(1f, resolution);

        try
        {
            webViewPrefab.Resize(width, height);
        }
        catch
        {
            // Resize can be rejected while Vuplex is settling; the init size still matches the frame.
        }

        webViewPrefab.WebView.LoadHtml(BuildFeedHtml(safeUrl));
        loadedUrl = safeUrl;
    }

    private void EnsurePrefab()
    {
        if (webViewPrefab == null)
            webViewPrefab = GetComponent<WebViewPrefab>();
    }

    private void ClearPrefabInitialUrl()
    {
        if (webViewPrefab == null)
            return;

        webViewPrefab.InitialUrl = string.Empty;
    }

    private static string BuildFeedHtml(string url)
    {
        string htmlUrl = EscapeHtmlAttribute(url);
        string jsUrl = EscapeJavaScriptString(url);

        return "<!doctype html><html><head><meta charset=\"utf-8\">" +
               "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no\">" +
               "<style>" +
               "html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#000;}" +
               "#feed{position:fixed;inset:0;width:100vw;height:100vh;object-fit:fill;background:#000;display:block;}" +
               "</style></head><body>" +
               "<img id=\"feed\" src=\"" + htmlUrl + "\" alt=\"monitor feed\">" +
               "<script>" +
               "const feed=document.getElementById('feed');const src='" + jsUrl + "';" +
               "feed.onerror=function(){setTimeout(function(){feed.src=src+(src.indexOf('?')>=0?'&':'?')+'_hx='+Date.now();},900);};" +
               "</script></body></html>";
    }

    private static string EscapeHtmlAttribute(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("&", "&amp;")
                    .Replace("\"", "&quot;")
                    .Replace("<", "&lt;")
                    .Replace(">", "&gt;");
    }

    private static string EscapeJavaScriptString(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        StringBuilder builder = new StringBuilder(value.Length + 8);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\'':
                    builder.Append("\\'");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        return builder.ToString();
    }
}
