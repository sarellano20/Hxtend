using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.UI;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorQrSessionDisplay : MonoBehaviour
    {
        [SerializeField] private string hostOverride;
        [SerializeField] private int posePort = 54545;
        [SerializeField] private float markerSizeMeters = 0.16f;
        [SerializeField] private int qrPixels = 512;
        [SerializeField] private RawImage target;
        [SerializeField] private bool createOverlay = true;

        private string sessionId;
        private string payload;

        public string Payload
        {
            get { return payload; }
        }

        private void Awake()
        {
            sessionId = Guid.NewGuid().ToString("N");
            BuildAndShowQr();
        }

        [ContextMenu("Rebuild QR")]
        public void BuildAndShowQr()
        {
            HxtendSpectatorQrSession session = new HxtendSpectatorQrSession
            {
                host = string.IsNullOrWhiteSpace(hostOverride) ? ResolveLocalIPv4() : hostOverride,
                port = posePort,
                session = sessionId,
                markerSizeMeters = markerSizeMeters
            };

            payload = session.ToPayload();
            EnsureOverlay();

            if (target != null)
                target.texture = BuildQrTexture(payload, Mathf.Max(128, qrPixels));
        }

        private void EnsureOverlay()
        {
            if (target != null || !createOverlay)
                return;

            GameObject canvasObject = new GameObject("Spectator Session QR Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            GameObject imageObject = new GameObject("Spectator Session QR", typeof(RectTransform), typeof(RawImage));
            imageObject.transform.SetParent(canvasObject.transform, false);
            RectTransform rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(260f, 260f);
            target = imageObject.GetComponent<RawImage>();
            target.color = Color.white;
        }

        private static Texture2D BuildQrTexture(string text, int size)
        {
            Dictionary<EncodeHintType, object> hints = new Dictionary<EncodeHintType, object>
            {
                { EncodeHintType.CHARACTER_SET, "UTF-8" },
                { EncodeHintType.MARGIN, 2 }
            };

            BitMatrix matrix = new QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, size, size, hints);
            Texture2D texture = new Texture2D(matrix.Width, matrix.Height);
            Color32[] pixels = new Color32[matrix.Width * matrix.Height];
            Color32 black = new Color32(0, 0, 0, 255);
            Color32 white = new Color32(255, 255, 255, 255);

            for (int y = 0; y < matrix.Height; y++)
            {
                int flippedY = matrix.Height - 1 - y;
                for (int x = 0; x < matrix.Width; x++)
                    pixels[flippedY * matrix.Width + x] = matrix[x, y] ? black : white;
            }

            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static string ResolveLocalIPv4()
        {
            string fallback = "127.0.0.1";
            IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());

            for (int i = 0; i < host.AddressList.Length; i++)
            {
                IPAddress address = host.AddressList[i];
                if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                    return address.ToString();
            }

            return fallback;
        }
    }
}
