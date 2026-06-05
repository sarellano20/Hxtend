using UnityEngine;
using UnityEngine.UI;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendLocalCameraBackground : MonoBehaviour
    {
        [SerializeField] private string deviceNameContains = "Azure";
        [SerializeField] private int requestedWidth = 1280;
        [SerializeField] private int requestedHeight = 720;
        [SerializeField] private int requestedFps = 30;
        [SerializeField] private RawImage target;
        [SerializeField] private AspectRatioFitter aspectRatioFitter;
        [SerializeField] private bool mirrorHorizontally;

        private WebCamTexture cameraTexture;

        private void OnEnable()
        {
            StartCamera();
        }

        private void OnDisable()
        {
            StopCamera();
        }

        private void StartCamera()
        {
            string deviceName = FindDeviceName();

            cameraTexture = string.IsNullOrEmpty(deviceName)
                ? new WebCamTexture(requestedWidth, requestedHeight, requestedFps)
                : new WebCamTexture(deviceName, requestedWidth, requestedHeight, requestedFps);

            cameraTexture.Play();

            if (target != null)
                target.texture = cameraTexture;
        }

        private string FindDeviceName()
        {
            WebCamDevice[] devices = WebCamTexture.devices;

            for (int i = 0; i < devices.Length; i++)
            {
                if (devices[i].name.IndexOf(deviceNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return devices[i].name;
            }

            return devices.Length > 0 ? devices[0].name : null;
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

        private void Update()
        {
            if (cameraTexture == null || target == null)
                return;

            if (aspectRatioFitter != null && cameraTexture.width > 16 && cameraTexture.height > 16)
                aspectRatioFitter.aspectRatio = (float)cameraTexture.width / cameraTexture.height;

            target.uvRect = mirrorHorizontally
                ? new Rect(1f, 0f, -1f, 1f)
                : new Rect(0f, 0f, 1f, 1f);
        }
    }
}
