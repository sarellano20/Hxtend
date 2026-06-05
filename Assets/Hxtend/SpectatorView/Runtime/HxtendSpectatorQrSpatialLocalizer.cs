using Microsoft.MixedReality.OpenXR;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorQrSpatialLocalizer : MonoBehaviour
    {
        [SerializeField] private HxtendSpectatorCameraAnchor cameraAnchor;
        [SerializeField] private string expectedPayloadPrefix = "hxtend-spectator://join";

        private ARMarkerManager markerManager;

        private void OnEnable()
        {
            EnsureMarkerManager();

            if (markerManager != null)
                markerManager.markersChanged += OnMarkersChanged;
        }

        private void OnDisable()
        {
            if (markerManager != null)
                markerManager.markersChanged -= OnMarkersChanged;
        }

        private void EnsureMarkerManager()
        {
            markerManager = FindObjectOfType<ARMarkerManager>(true);
            if (markerManager != null)
                return;

            XROrigin origin = FindObjectOfType<XROrigin>(true);
            if (origin == null)
                return;

            markerManager = origin.gameObject.AddComponent<ARMarkerManager>();
        }

        private void OnMarkersChanged(ARMarkersChangedEventArgs args)
        {
            for (int i = 0; i < args.added.Count; i++)
                TryUseMarker(args.added[i]);

            for (int i = 0; i < args.updated.Count; i++)
                TryUseMarker(args.updated[i]);
        }

        private void TryUseMarker(ARMarker marker)
        {
            if (marker == null)
                return;

            string decoded = marker.GetDecodedString();
            if (string.IsNullOrWhiteSpace(decoded) || !decoded.StartsWith(expectedPayloadPrefix))
                return;

            if (cameraAnchor == null)
                cameraAnchor = FindObjectOfType<HxtendSpectatorCameraAnchor>(true);

            if (cameraAnchor == null)
                return;

            cameraAnchor.CreateOrMoveAnchor(new Pose(marker.transform.position, marker.transform.rotation));
        }
    }
}
