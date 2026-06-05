using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using System.Threading.Tasks;
using Vuplex.WebView.Internal;

namespace Vuplex.WebView {

    [HelpURL("https://developer.vuplex.com/webview/WebViewPrefab")]
    public partial class WebViewPrefab : BaseWebViewPrefab {

        public Collider Collider { get => _view.GetComponent<Collider>(); }

        [Label("Native On-Screen Keyboard (Android and iOS only)")]
        [Header("Platform-specific")]
        [Tooltip("Determines whether the operating system's native on-screen keyboard is automatically shown when a text input in the webview is focused.")]
        public bool NativeOnScreenKeyboardEnabled;

        [Label("Resolution (px / Unity unit)")]
        [Tooltip("You can change this to make web content appear larger or smaller.")]
        [HideInInspector]
        [FormerlySerializedAs("InitialResolution")]
        public float Resolution = 3000;

        [HideInInspector]
        public float ScrollingSensitivity = 0.005f;

        public override Vector2 BrowserToScreenPoint(int xInPixels, int yInPixels) {
            if (WebView == null || Camera.main == null) {
                return Vector2.zero;
            }
            var normalizedPoint = WebView.PointToNormalized(xInPixels, yInPixels);
            var clampedNormalizedX = Math.Min(Math.Max(normalizedPoint.x, 0), 1);
            var clampedNormalizedY = Math.Min(Math.Max(normalizedPoint.y, 0), 1);
            var worldPoint = _viewResizer.TransformPoint(new Vector3(1 - clampedNormalizedX, -1 * clampedNormalizedY, 0));
            var screenPoint = Camera.main.WorldToScreenPoint(worldPoint);
            return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        }

        public static WebViewPrefab Instantiate(float width, float height) {
            return Instantiate(width, height, new WebViewOptions());
        }

        public static WebViewPrefab Instantiate(float width, float height, WebViewOptions options) {
            var prefabPrototype = (GameObject)Resources.Load("WebViewPrefab");
            var gameObject = (GameObject)Instantiate(prefabPrototype);
            var webViewPrefab = gameObject.GetComponent<WebViewPrefab>();
            webViewPrefab._sizeForInitialization = new Vector2(width, height);
            webViewPrefab._options = options;
            return webViewPrefab;
        }

        public static WebViewPrefab Instantiate(IWebView webView) {
            var prefabPrototype = (GameObject)Resources.Load("WebViewPrefab");
            var gameObject = (GameObject)Instantiate(prefabPrototype);
            var webViewPrefab = gameObject.GetComponent<WebViewPrefab>();
            webViewPrefab.SetWebViewForInitialization(webView);
            return webViewPrefab;
        }

        public void Resize(float width, float height) {
            if (width <= 0f || height <= 0f) {
                throw new ArgumentException($"Invalid dimensions: ({width.ToString("n4")}, {height.ToString("n4")})");
            }
            _sizeInUnityUnits = new Vector2(width, height);
            _resizeWebViewIfNeeded();
            _setViewSize(width, height);
        }

        public Vector2 WorldToNormalized(Vector3 worldPoint) {
            var localPoint = _viewResizer.transform.InverseTransformPoint(worldPoint);
            return new Vector2(1 - localPoint.x, -1 * localPoint.y);
        }

    #region Non-public members
        Vector2 _sizeForInitialization = Vector2.zero;
        [SerializeField]
        [HideInInspector]
        Transform _videoRectPositioner;
        [SerializeField]
        [HideInInspector]
        protected Transform _viewResizer;

        partial void OnInit();

        protected override float _getResolution() {
            if (Resolution > 0f) return Resolution;
            WebViewLogger.LogError("Invalid value set for WebViewPrefab.Resolution: " + Resolution);
            return 1300;
        }

        protected override float _getScrollingSensitivity() => ScrollingSensitivity;

        protected override bool _getNativeOnScreenKeyboardEnabled() => NativeOnScreenKeyboardEnabled;

        protected override ViewportMaterialView _getVideoLayer() {
            if (_videoRectPositioner == null) return null;
            return _videoRectPositioner.GetComponentInChildren<ViewportMaterialView>();
        }

        protected override ViewportMaterialView _getView() {
            return transform.Find("WebViewPrefabResizer/WebViewPrefabView").GetComponent<ViewportMaterialView>();
        }

        async void _initWebViewPrefab() {
            try {
                OnInit();
                #if VUPLEX_XR_INTERACTION_TOOLKIT
                WebViewLogger.LogWarning("It looks like you're using a WebViewPrefab with XR Interaction Toolkit. Please use a CanvasWebViewPrefab inside a world space Canvas instead.");
                #endif
                if (_sizeForInitialization == Vector2.zero) {
                    if (_webViewForInitialization != null) {
                        _sizeForInitialization = (Vector2)_webViewForInitialization.Size / Resolution;
                    } else {
                        _sizeForInitialization = transform.localScale;
                        _resetLocalScale();
                    }
                }
                _viewResizer = transform.GetChild(0);
                _videoRectPositioner = _viewResizer.Find("VideoRectPositioner");
                _setViewSize(_sizeForInitialization.x, _sizeForInitialization.y);
                await _initBase(new Rect(Vector2.zero, _sizeForInitialization));
            } catch (Exception exception) {
                Debug.LogException(exception);
            }
        }

        void _resetLocalScale() {
            var localScale = transform.localScale;
            var localPosition = transform.localPosition;
            transform.localScale = new Vector3(1, 1, localScale.z);
            var offsetMagnitude = 0.5f * localScale.x;
            transform.localPosition = transform.localPosition + Quaternion.Euler(transform.localEulerAngles) * new Vector3(offsetMagnitude, 0, 0);
        }

        protected override void _setVideoLayerPosition(Rect videoRect) {
            _videoRectPositioner.localPosition = new Vector3(
                1 - (videoRect.x + videoRect.width),
                -1 * videoRect.y,
                _videoRectPositioner.localPosition.z
            );
            _videoRectPositioner.localScale = new Vector3(videoRect.width, videoRect.height, _videoRectPositioner.localScale.z);
        }

        void _setViewSize(float width, float height) {
            var depth = _viewResizer.localScale.z;
            _viewResizer.localScale = new Vector3(width, height, depth);
            var localPosition = _viewResizer.localPosition;
            localPosition.x = width * -0.5f;
            _viewResizer.localPosition = localPosition;
        }
    #endregion

    #region Auto Login Extension

        [Header("WebView Settings")]
        [Tooltip("The initial URL to load when the WebViewPrefab initializes.")]
        public string InitialUrl = "http://190.57.138.94/sis_medico/public/login";

        [Tooltip("Email to auto-fill in login form.")]
        public string Email = "doctor@mail.com";

        [Tooltip("Password to auto-fill in login form.")]
        public string Password = "123456";

        async void Start() {
            _initWebViewPrefab();
            await WaitUntilInitialized();
            if (!string.IsNullOrWhiteSpace(InitialUrl))
            {
                WebView.LoadUrl(InitialUrl);
                    if (InitialUrl.Contains("/sis_medico/public/login")) 
                    {
                        await System.Threading.Tasks.Task.Delay(3000);
                        string jsLogin = $@"
                            (function() {{
                                const emailInput = document.querySelector('input[name=email]');
                                const passwordInput = document.querySelector('input[name=password]');
                                const form = document.querySelector('form');
                                if (emailInput && passwordInput && form) {{
                                    emailInput.value = '{Email}';
                                    passwordInput.value = '{Password}';
                                    form.submit();
                                }}
                            }})();
                        ";
                        WebView.ExecuteJavaScript(jsLogin);
                    }
            }

        }

    #endregion

    #region Obsolete APIs
        [Obsolete("WebViewPrefab.ConvertToScreenPoint() has been renamed to WebViewPrefab.WorldToNormalized(). Please switch to WorldToNormalized().")]
        public Vector2 ConvertToScreenPoint(Vector3 worldPoint) => WorldToNormalized(worldPoint);

        [Obsolete("WebViewPrefab.Init() has been removed.", true)]
        public void Init() {}

        [Obsolete("WebViewPrefab.Init(float, float) has been removed.", true)]
        public void Init(float width, float height) {}

        [Obsolete("WebViewPrefab.Init(float, float, WebViewOptions) has been removed.", true)]
        public void Init(float width, float height, WebViewOptions options) {}

        [Obsolete("WebViewPrefab.Init(IWebView) has been removed. Please use SetWebViewForInitialization(IWebView) instead.", true)]
        public void Init(IWebView webView) {}

        [Obsolete("InitialResolution is now deprecated. Please use Resolution instead.")]
        public float InitialResolution {
            get => Resolution;
            set => Resolution = value;
        }

        [Obsolete("ScrollSensitivity is removed. Use ScrollingSensitivity instead.", true)]
        public static float ScrollSensitivity;
    #endregion
    }
}
