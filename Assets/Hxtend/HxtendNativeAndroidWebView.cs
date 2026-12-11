using System.Collections;
using UnityEngine;

/// <summary>
/// Hosts the AITROL page in Android's native WebView and keeps its native overlay
/// aligned with the world-space monitor content without adding a Unity render surface.
/// </summary>
public sealed class HxtendNativeAndroidWebView : MonoBehaviour
{
    private string initialUrl;
    private string pageLoadScript;
    private float worldWidth;
    private float worldHeight;
    private float resolution;
    private Camera targetCamera;
    private Coroutine loginRoutine;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject activity;
    private AndroidJavaObject contentRoot;
    private AndroidJavaObject nativeWebView;
    private AndroidJavaObject layoutParams;
    private RectInt lastScreenRect;
    private bool nativeViewAdded;
    private bool nativeViewInitialized;
#endif

    public void Configure(string url, float contentWidth, float contentHeight, float webViewResolution, string loginScript, Camera camera)
    {
        initialUrl = url;
        worldWidth = Mathf.Max(0.01f, contentWidth);
        worldHeight = Mathf.Max(0.01f, contentHeight);
        resolution = Mathf.Max(256f, webViewResolution);
        pageLoadScript = loginScript;
        targetCamera = camera != null ? camera : Camera.main;
    }

    private void OnEnable()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!nativeViewInitialized)
            StartCoroutine(InitializeWhenReady());
        else
            Show();
#endif
    }

    private IEnumerator InitializeWhenReady()
    {
        yield return null;

#if UNITY_ANDROID && !UNITY_EDITOR
        InitializeNativeView();
#endif
    }

    private void LateUpdate()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (nativeViewInitialized && nativeViewAdded)
            UpdateNativeFrame();
#endif
    }

    public void Show()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (activity == null || nativeWebView == null)
            return;

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (nativeWebView != null)
                nativeWebView.Call("setVisibility", 0);
        }));
#endif
    }

    public void Hide()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (activity == null || nativeWebView == null)
            return;

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (nativeWebView != null)
                nativeWebView.Call("setVisibility", 8);
        }));
#endif
    }

    private void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        DisposeNativeView();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void InitializeNativeView()
    {
        if (nativeViewInitialized || string.IsNullOrWhiteSpace(initialUrl))
            return;

        try
        {
            AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    AndroidJavaClass colorClass = new AndroidJavaClass("android.graphics.Color");
                    AndroidJavaClass resourcesClass = new AndroidJavaClass("android.R$id");

                    nativeWebView = new AndroidJavaObject("android.webkit.WebView", activity);
                    AndroidJavaObject settings = nativeWebView.Call<AndroidJavaObject>("getSettings");
                    settings.Call("setJavaScriptEnabled", true);
                    settings.Call("setDomStorageEnabled", true);
                    settings.Call("setDatabaseEnabled", true);
                    settings.Call("setMediaPlaybackRequiresUserGesture", false);
                    settings.Call("setSupportZoom", false);
                    settings.Call("setBuiltInZoomControls", false);
                    settings.Call("setDisplayZoomControls", false);
                    settings.Call("setCacheMode", -1);

                    nativeWebView.Call("setBackgroundColor", colorClass.GetStatic<int>("TRANSPARENT"));
                    nativeWebView.Call("setVerticalScrollBarEnabled", false);
                    nativeWebView.Call("setHorizontalScrollBarEnabled", false);
                    nativeWebView.Call("setWebViewClient", new AndroidJavaObject("android.webkit.WebViewClient"));

                    int contentId = resourcesClass.GetStatic<int>("content");
                    contentRoot = activity.Call<AndroidJavaObject>("findViewById", contentId);
                    layoutParams = new AndroidJavaObject("android.widget.FrameLayout$LayoutParams", 1, 1);
                    contentRoot.Call("addView", nativeWebView, layoutParams);
                    nativeViewAdded = true;
                    nativeViewInitialized = true;
                    nativeWebView.Call("loadUrl", initialUrl.Trim());

                    nativeWebView.Call("setVisibility", 0);
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning($"[Hxtend] Native AITROL WebView initialization failed: {exception.Message}");
                }
            }));
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"[Hxtend] Native Android WebView is unavailable: {exception.Message}");
        }

        if (!string.IsNullOrWhiteSpace(pageLoadScript))
            loginRoutine = StartCoroutine(InjectLoginScriptWhenReady());
    }

    private IEnumerator InjectLoginScriptWhenReady()
    {
        // The script polls for the login form, so one delayed injection also covers redirects.
        yield return new WaitForSecondsRealtime(1.25f);

        if (nativeWebView == null || string.IsNullOrWhiteSpace(pageLoadScript))
            yield break;

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (nativeWebView != null)
                nativeWebView.Call("evaluateJavascript", pageLoadScript, null);
        }));
        loginRoutine = null;
    }

    private void UpdateNativeFrame()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null || layoutParams == null || activity == null)
            return;

        Vector3[] corners =
        {
            transform.TransformPoint(new Vector3(-worldWidth * 0.5f, -worldHeight * 0.5f, 0f)),
            transform.TransformPoint(new Vector3(worldWidth * 0.5f, -worldHeight * 0.5f, 0f)),
            transform.TransformPoint(new Vector3(worldWidth * 0.5f, worldHeight * 0.5f, 0f)),
            transform.TransformPoint(new Vector3(-worldWidth * 0.5f, worldHeight * 0.5f, 0f))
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

        if (screenRect.x == lastScreenRect.x &&
            screenRect.y == lastScreenRect.y &&
            screenRect.width == lastScreenRect.width &&
            screenRect.height == lastScreenRect.height)
            return;

        lastScreenRect = screenRect;
        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (layoutParams == null || nativeWebView == null)
                return;

            layoutParams.Set("leftMargin", screenRect.x);
            layoutParams.Set("topMargin", screenRect.y);
            layoutParams.Set("width", screenRect.width);
            layoutParams.Set("height", screenRect.height);
            nativeWebView.Call("setLayoutParams", layoutParams);
        }));
    }

    private void DisposeNativeView()
    {
        if (activity == null)
            return;

        AndroidJavaObject viewToRemove = nativeWebView;
        AndroidJavaObject rootToUse = contentRoot;
        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            if (rootToUse != null && viewToRemove != null)
                rootToUse.Call("removeView", viewToRemove);
            if (viewToRemove != null)
            {
                viewToRemove.Call("stopLoading");
                viewToRemove.Call("destroy");
            }
        }));

        if (loginRoutine != null)
        {
            StopCoroutine(loginRoutine);
            loginRoutine = null;
        }

        nativeWebView = null;
        contentRoot = null;
        layoutParams = null;
        activity = null;
        nativeViewAdded = false;
        nativeViewInitialized = false;
    }
#endif
}
