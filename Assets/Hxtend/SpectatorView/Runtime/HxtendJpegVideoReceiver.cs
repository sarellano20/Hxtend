using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendJpegVideoReceiver : MonoBehaviour
    {
        [SerializeField] private string frameUrl = "http://127.0.0.1:8090/frame.jpg";
        [SerializeField, Range(1f, 60f)] private float refreshRate = 24f;
        [SerializeField] private RawImage target;
        [SerializeField] private bool createFullscreenTarget = true;
        [SerializeField] private AspectRatioFitter aspectRatioFitter;

        private Coroutine downloadLoop;

        public string FrameUrl
        {
            get { return frameUrl; }
            set { frameUrl = value; }
        }

        private void OnEnable()
        {
            EnsureTarget();
            downloadLoop = StartCoroutine(DownloadLoop());
        }

        private void OnDisable()
        {
            if (downloadLoop != null)
            {
                StopCoroutine(downloadLoop);
                downloadLoop = null;
            }
        }

        private IEnumerator DownloadLoop()
        {
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(1f / Mathf.Max(1f, refreshRate));

            while (enabled)
            {
                if (!string.IsNullOrWhiteSpace(frameUrl))
                    yield return DownloadFrame();

                yield return wait;
            }
        }

        private IEnumerator DownloadFrame()
        {
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(frameUrl, false))
            {
                request.timeout = 2;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                    yield break;

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null || target == null)
                    yield break;

                Texture previous = target.texture;
                target.texture = texture;

                if (aspectRatioFitter != null && texture.height > 0)
                    aspectRatioFitter.aspectRatio = (float)texture.width / texture.height;

                if (previous != null && previous != texture)
                    Destroy(previous);
            }
        }

        private void EnsureTarget()
        {
            if (target != null || !createFullscreenTarget)
                return;

            Camera backgroundCamera = new GameObject("Spectator Background Camera", typeof(Camera)).GetComponent<Camera>();
            backgroundCamera.clearFlags = CameraClearFlags.SolidColor;
            backgroundCamera.backgroundColor = Color.black;
            int uiLayer = GetUiLayer();
            backgroundCamera.cullingMask = uiLayer >= 0 ? 1 << uiLayer : -1;
            backgroundCamera.depth = -100f;

            GameObject canvasObject = new GameObject("Spectator Video Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SetLayerRecursively(canvasObject, uiLayer);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = backgroundCamera;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = 0;

            GameObject imageObject = new GameObject("Spectator Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            imageObject.transform.SetParent(canvasObject.transform, false);
            SetLayerRecursively(imageObject, uiLayer);

            RectTransform rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            target = imageObject.GetComponent<RawImage>();
            target.color = Color.white;
            aspectRatioFitter = imageObject.GetComponent<AspectRatioFitter>();
            aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        private static void SetLayerRecursively(GameObject targetObject, int layer)
        {
            if (layer < 0)
                return;

            targetObject.layer = layer;
            Transform targetTransform = targetObject.transform;

            for (int i = 0; i < targetTransform.childCount; i++)
                SetLayerRecursively(targetTransform.GetChild(i).gameObject, layer);
        }

        private static int GetUiLayer()
        {
            return LayerMask.NameToLayer("UI");
        }
    }
}
