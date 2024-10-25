/**
* Copyright (c) 2021 Vuplex Inc. All rights reserved.
*
* Licensed under the Vuplex Commercial Software Library License, you may
* not use this file except in compliance with the License. You may obtain
* a copy of the License at
*
*     https://vuplex.com/commercial-library-license
*
* Unless required by applicable law or agreed to in writing, software
* distributed under the License is distributed on an "AS IS" BASIS,
* WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
* See the License for the specific language governing permissions and
* limitations under the License.
*/
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Vuplex.WebView.Internal;
using UnityEngine.XR; // Para VR

namespace Vuplex.WebView {

    [HelpURL("https://developer.vuplex.com/webview/WebViewPrefab")]
    public partial class WebViewPrefab : BaseWebViewPrefab {

        public Collider Collider {
            get {
                return _view.GetComponent<Collider>();
            }
        }

        [Label("Initial Resolution (px / Unity unit)")]
        [Tooltip("You can change this to make web content appear larger or smaller.")]
        [HideInInspector]
        public float InitialResolution = 2048; // Ajuste de resolución para balancear calidad y rendimiento

        [Label("Native On-Screen Keyboard (Android and iOS only)")]
        [Header("Platform-specific")]
        [Tooltip("Determines whether the operating system's native on-screen keyboard is automatically shown when a text input in the webview is focused.")]
        public bool NativeOnScreenKeyboardEnabled;

        [Obsolete("The static WebViewPrefab.ScrollSensitivity property is obsolete.")]
        public static float ScrollSensitivity { get; set; }

        [HideInInspector]
        public float ScrollingSensitivity = 0.005f;

        public static WebViewPrefab Instantiate(float width, float height) {
            return Instantiate(width, height, new WebViewOptions());
        }

        public static WebViewPrefab Instantiate(float width, float height, WebViewOptions options) {
            var prefabPrototype = (GameObject) Resources.Load("WebViewPrefab");
            var gameObject = (GameObject) Instantiate(prefabPrototype);
            var webViewPrefab = gameObject.GetComponent<WebViewPrefab>();
            webViewPrefab._sizeForInitialization = new Vector2(width, height);
            webViewPrefab._options = options;
            webViewPrefab.Resize(width, height); // Redimensiona correctamente
            return webViewPrefab;
        }

        public static WebViewPrefab Instantiate(IWebView webView) {
            var prefabPrototype = (GameObject) Resources.Load("WebViewPrefab");
            var gameObject = (GameObject) Instantiate(prefabPrototype);
            var webViewPrefab = gameObject.GetComponent<WebViewPrefab>();
            webViewPrefab.SetWebViewForInitialization(webView);
            webViewPrefab._sizeForInitialization = webView.Size;
            return webViewPrefab;
        }

        public void Resize(float width, float height) {
            if (WebView != null) {
                WebView.Resize(width, height);
            }
            _setViewSize(width, height);
            WebView.SetResolution(2048); // Resolución ajustada para mejorar rendimiento
        }

        Vector2 _sizeForInitialization = Vector2.zero;
        [SerializeField]
        [HideInInspector]
        Transform _videoRectPositioner;
        [SerializeField]
        [HideInInspector]
        protected Transform _viewResizer;

        partial void OnInit();

        protected override Vector2 _convertRatioPointToUnityUnits(Vector2 point) {
            var unityUnitsX = _viewResizer.transform.localScale.x * point.x;
            var unityUnitsY = _viewResizer.transform.localScale.y * point.y;
            return new Vector2(unityUnitsX, unityUnitsY);
        }

        protected override float _getInitialResolution() {
            return InitialResolution;
        }

        protected override float _getScrollingSensitivity() {
            return ScrollingSensitivity;
        }

        protected override bool _getNativeOnScreenKeyboardEnabled() {
            return NativeOnScreenKeyboardEnabled;
        }

        protected override ViewportMaterialView _getVideoLayer() {
            return _videoRectPositioner?.GetComponentInChildren<ViewportMaterialView>();
        }

        protected override ViewportMaterialView _getView() {
            return transform.Find("WebViewPrefabResizer/WebViewPrefabView").GetComponent<ViewportMaterialView>();
        }

        void _initWebViewPrefab() {
            OnInit();

            if (_sizeForInitialization == Vector2.zero) {
                _sizeForInitialization = transform.localScale;
                _resetLocalScale();
            }
            _viewResizer = transform.GetChild(0);
            _videoRectPositioner = _viewResizer.Find("VideoRectPositioner");
            _setViewSize(_sizeForInitialization.x, _sizeForInitialization.y);
            _init(_sizeForInitialization);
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

        void Start() {
            _initWebViewPrefab();
            Application.targetFrameRate = 60; // Limita los FPS a 60
            Input.multiTouchEnabled = false; // Desactiva multi-touch si no es necesario
            
            // Configura para VR, ajusta la escala si es necesario
            if (XRSettings.enabled) {
                XRSettings.eyeTextureResolutionScale = 1.0f; // Ajusta según el rendimiento
            }
        }
    }
}
