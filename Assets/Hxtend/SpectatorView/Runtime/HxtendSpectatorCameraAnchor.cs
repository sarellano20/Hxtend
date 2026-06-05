using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorCameraAnchor : MonoBehaviour
    {
        [SerializeField] private string anchorName = "SpectatorCameraAnchor";
        [SerializeField] private Camera xrealCamera;
        [SerializeField] private Transform explicitPose;
        [SerializeField] private bool createOnStart;
        [SerializeField] private bool showRuntimeControls = true;
        [SerializeField] private float createInFrontOfCameraMeters = 0f;

        private ARAnchor currentAnchor;
        private Rect window = new Rect(20f, 380f, 320f, 130f);

        public ARAnchor CurrentAnchor
        {
            get { return currentAnchor; }
        }

        private void Start()
        {
            if (createOnStart)
                CreateOrMoveAnchor();
        }

        private void OnGUI()
        {
            if (!showRuntimeControls)
                return;

            window = GUI.Window(GetInstanceID(), window, DrawWindow, "XREAL Spectator Anchor");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Label(currentAnchor != null ? currentAnchor.name : "No spectator anchor yet");

            if (GUILayout.Button("Set Kinect Anchor Here"))
                CreateOrMoveAnchor();

            GUILayout.Label("Place the glasses at the Kinect lens pose first.");
            GUI.DragWindow();
        }

        [ContextMenu("Create Or Move Spectator Camera Anchor")]
        public void CreateOrMoveAnchor()
        {
            CreateOrMoveAnchor(ResolvePose());
        }

        public void CreateOrMoveAnchor(Pose pose)
        {
            if (currentAnchor != null)
            {
                currentAnchor.transform.SetPositionAndRotation(pose.position, pose.rotation);
                currentAnchor.name = anchorName;
                return;
            }

            GameObject anchorObject = new GameObject(anchorName);
            anchorObject.transform.SetPositionAndRotation(pose.position, pose.rotation);
            currentAnchor = anchorObject.AddComponent<ARAnchor>();
            currentAnchor.name = anchorName;
        }

        private Pose ResolvePose()
        {
            if (explicitPose != null)
                return new Pose(explicitPose.position, explicitPose.rotation);

            if (xrealCamera == null)
                xrealCamera = Camera.main;

            if (xrealCamera == null)
                return new Pose(transform.position, transform.rotation);

            Transform cameraTransform = xrealCamera.transform;
            Vector3 position = cameraTransform.position + cameraTransform.forward * Mathf.Max(0f, createInFrontOfCameraMeters);
            return new Pose(position, cameraTransform.rotation);
        }
    }
}
