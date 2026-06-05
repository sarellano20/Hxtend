using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZXing;
using ZXing.Common;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorQrJoinClient : MonoBehaviour
    {
        [SerializeField] private HxtendSpectatorPoseBroadcaster broadcaster;
        [SerializeField] private bool requireQrBeforeExperience = true;
        [SerializeField] private float timeoutSeconds = 30f;

        private WebCamTexture cameraTexture;
        private BarcodeReaderGeneric reader;
        private RectTransform panel;
        private RawImage preview;
        private TMP_Text status;

        public IEnumerator RunBeforeExperience()
        {
            if (!requireQrBeforeExperience)
                yield break;

            if (broadcaster == null)
                broadcaster = FindObjectOfType<HxtendSpectatorPoseBroadcaster>(true);

            BuildPanel();
            yield return EnsureCameraPermission();
            StartCamera();

            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            float nextScan = 0f;
            bool joined = false;

            while (!joined && Time.realtimeSinceStartup < deadline)
            {
                if (cameraTexture != null && cameraTexture.isPlaying && cameraTexture.width > 32 && Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + 0.2f;
                    joined = TryScan();
                }

                yield return null;
            }

            StopCamera();
            if (panel != null)
                Destroy(panel.gameObject);
        }

        private bool TryScan()
        {
            try
            {
                reader ??= new BarcodeReaderGeneric
                {
                    AutoRotate = true,
                    Options = new DecodingOptions { TryInverted = true }
                };
                Color32[] pixels = cameraTexture.GetPixels32();
                byte[] raw = new byte[pixels.Length * 4];

                for (int i = 0, j = 0; i < pixels.Length; i++)
                {
                    raw[j++] = pixels[i].r;
                    raw[j++] = pixels[i].g;
                    raw[j++] = pixels[i].b;
                    raw[j++] = pixels[i].a;
                }

                Result result = reader.Decode(raw, cameraTexture.width, cameraTexture.height, RGBLuminanceSource.BitmapFormat.RGBA32);
                if (result == null)
                    return false;

                HxtendSpectatorQrSession session;
                if (!HxtendSpectatorQrSession.TryParse(result.Text, out session))
                    return false;

                if (broadcaster != null)
                    broadcaster.ConfigureSession(session.host, session.port, session.session);

                SetStatus("Spectator joined: " + session.host);
                return true;
            }
            catch (Exception ex)
            {
                SetStatus("QR scan skipped: " + ex.Message);
                return false;
            }
        }

        private void BuildPanel()
        {
            GameObject canvasObject = new GameObject("Spectator QR Join Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;

            GameObject panelObject = new GameObject("Spectator QR Join Panel", typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(canvasObject.transform, false);
            panel = panelObject.GetComponent<RectTransform>();
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(820f, 560f);
            panel.anchoredPosition = Vector2.zero;
            panelObject.GetComponent<Image>().color = new Color32(4, 16, 22, 245);

            status = CreateText(panel, "Status", "Scan the spectator QR", new Vector2(0f, 230f), new Vector2(760f, 48f), 30f);

            GameObject previewObject = new GameObject("Camera Preview", typeof(RectTransform), typeof(RawImage));
            previewObject.transform.SetParent(panel, false);
            RectTransform previewRect = previewObject.GetComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0.5f, 0.5f);
            previewRect.anchorMax = new Vector2(0.5f, 0.5f);
            previewRect.anchoredPosition = new Vector2(0f, -20f);
            previewRect.sizeDelta = new Vector2(680f, 390f);
            preview = previewObject.GetComponent<RawImage>();
        }

        private static TMP_Text CreateText(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            TMP_Text label = textObject.GetComponent<TMP_Text>();
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(220, 250, 255, 255);
            return label;
        }

        private void SetStatus(string text)
        {
            if (status != null)
                status.text = text;
        }

        private IEnumerator EnsureCameraPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                Permission.RequestUserPermission(Permission.Camera);
                while (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                    yield return null;
            }
#else
            yield return null;
#endif
        }

        private void StartCamera()
        {
            WebCamDevice[] devices = WebCamTexture.devices;
            string cameraName = string.Empty;

            for (int i = 0; i < devices.Length; i++)
            {
                if (!devices[i].isFrontFacing)
                {
                    cameraName = devices[i].name;
                    break;
                }
            }

            cameraTexture = string.IsNullOrWhiteSpace(cameraName)
                ? new WebCamTexture(1280, 720, 30)
                : new WebCamTexture(cameraName, 1280, 720, 30);

            if (preview != null)
                preview.texture = cameraTexture;

            cameraTexture.Play();
        }

        private void StopCamera()
        {
            if (cameraTexture == null)
                return;

            if (cameraTexture.isPlaying)
                cameraTexture.Stop();

            Destroy(cameraTexture);
            cameraTexture = null;
        }
    }
}
