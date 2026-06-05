using System.Collections;
using UnityEngine;
using Vuplex.WebView;

public sealed class HxtendDeferredWebViewLoader : MonoBehaviour
{
    [SerializeField] private string webViewName = "Deferred_WebViewPrefab";
    [SerializeField] private string initialUrl;
    [SerializeField] private float width = 1.46f;
    [SerializeField] private float height = 0.76f;
    [SerializeField] private float resolution = 3000f;
    [SerializeField] private float delaySeconds = 0.55f;
    [SerializeField] private bool addAitrolAutoLogin;
    [SerializeField] private bool stretchFeedToViewport;

    private WebViewPrefab webViewPrefab;
    private Coroutine loadRoutine;

    public WebViewPrefab WebView => webViewPrefab;
    public string InitialUrl => initialUrl;
    public float Width => width;
    public float Height => height;
    public float Resolution => resolution;
    public bool StretchFeedToViewport => stretchFeedToViewport;

    public void Configure(string name, string url, float webViewWidth, float webViewHeight, float webViewResolution, bool aitrolAutoLogin)
    {
        Configure(name, url, webViewWidth, webViewHeight, webViewResolution, aitrolAutoLogin, false);
    }

    public void Configure(string name, string url, float webViewWidth, float webViewHeight, float webViewResolution, bool aitrolAutoLogin, bool stretchFeed)
    {
        webViewName = name;
        initialUrl = url;
        width = webViewWidth;
        height = webViewHeight;
        resolution = webViewResolution;
        addAitrolAutoLogin = aitrolAutoLogin;
        stretchFeedToViewport = stretchFeed;
    }

    private void OnEnable()
    {
        if (webViewPrefab != null)
            return;

        if (loadRoutine == null)
            loadRoutine = StartCoroutine(LoadWhenStable());
    }

    private void OnDisable()
    {
        if (loadRoutine != null)
        {
            StopCoroutine(loadRoutine);
            loadRoutine = null;
        }
    }

    private IEnumerator LoadWhenStable()
    {
        yield return null;
        yield return null;

        if (delaySeconds > 0f)
            yield return new WaitForSeconds(delaySeconds);

        loadRoutine = null;

        if (webViewPrefab != null || !isActiveAndEnabled)
            yield break;

        webViewPrefab = WebViewPrefab.Instantiate(width, height);
        webViewPrefab.name = string.IsNullOrWhiteSpace(webViewName) ? "Deferred_WebViewPrefab" : webViewName;
        webViewPrefab.transform.SetParent(transform, false);
        webViewPrefab.transform.localPosition = Vector3.zero;
        webViewPrefab.transform.localRotation = Quaternion.identity;
        webViewPrefab.transform.localScale = Vector3.one;
        webViewPrefab.Resolution = Mathf.Max(1f, resolution);

        if (stretchFeedToViewport)
        {
            webViewPrefab.InitialUrl = string.Empty;
            HxtendMonitorFeedWebView fitView = webViewPrefab.GetComponent<HxtendMonitorFeedWebView>();
            if (fitView == null)
                fitView = webViewPrefab.gameObject.AddComponent<HxtendMonitorFeedWebView>();

            fitView.Configure(initialUrl, width, height, resolution);
        }
        else if (!string.IsNullOrWhiteSpace(initialUrl))
        {
            webViewPrefab.InitialUrl = initialUrl;
        }

        if (addAitrolAutoLogin && webViewPrefab.GetComponent<HxtendAitrolAutoLogin>() == null)
        {
            HxtendAitrolAutoLogin autoLogin = webViewPrefab.gameObject.AddComponent<HxtendAitrolAutoLogin>();
            SetPrivate(autoLogin, "webViewPrefab", webViewPrefab);
        }
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        if (target == null)
            return;

        System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field != null)
            field.SetValue(target, value);
    }
}
