using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class HxtendRuntimeWorldRootGuard : MonoBehaviour
{
    private const float PositionTolerance = 0.0005f;
    private const float RotationTolerance = 0.05f;

    private Vector3 lockedPosition;
    private Quaternion lockedRotation;
    private bool hasLockedPose;

    private void Awake()
    {
        CaptureCurrentPose();
    }

    private void OnEnable()
    {
        Application.onBeforeRender += LockPose;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= LockPose;
    }

    public void CaptureCurrentPose()
    {
        lockedPosition = transform.position;
        lockedRotation = transform.rotation;
        hasLockedPose = true;
    }

    private void LateUpdate()
    {
        LockPose();
    }

    private void LockPose()
    {
        if (!hasLockedPose)
            CaptureCurrentPose();

        // The monitor canvas is world-anchored. If an XR subsystem reparents
        // or moves the root with the camera, undo only that root-level change;
        // dashboard commands still move the individual monitor children.
        if (transform.parent != null)
            transform.SetParent(null, true);

        if (Vector3.Distance(transform.position, lockedPosition) > PositionTolerance ||
            Quaternion.Angle(transform.rotation, lockedRotation) > RotationTolerance)
        {
            transform.SetPositionAndRotation(lockedPosition, lockedRotation);
        }

        transform.localScale = Vector3.one;
    }
}
