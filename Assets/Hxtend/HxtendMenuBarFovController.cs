using UnityEngine;

public sealed class HxtendMenuBarFovController : MonoBehaviour
{
    [SerializeField] private bool followCameraContinuously = false;
    [SerializeField] private float targetDistance = 2.22f;
    [SerializeField] private float verticalOffset = -0.58f;
    [SerializeField] private float maxLateralOffset = 0.08f;
    [SerializeField] private float positionSmoothing = 18f;
    [SerializeField] private float yawSmoothing = 22f;

    private Camera xrCamera;
    private bool placedOnce;
    private float layoutVerticalOffset;

    private void Awake()
    {
        ApplyXrealDefaults();
    }

    private void OnValidate()
    {
        ApplyXrealDefaults();
    }

    private void Start()
    {
        ApplyXrealDefaults();
        SnapIntoFov(true);
    }

    private void ApplyXrealDefaults()
    {
        followCameraContinuously = false;
        // Keep the bar inside the usable FOV while giving the monitors and
        // auxiliary panels a little visual breathing room in front of it.
        targetDistance = 2.72f;
        verticalOffset = -0.62f;
        maxLateralOffset = 0.04f;
    }

    private void LateUpdate()
    {
        if (!followCameraContinuously)
            return;

        SnapIntoFov(false);
    }

    public void SnapIntoFov(bool instant)
    {
        xrCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        if (xrCamera == null)
            return;

        Vector3 cameraPosition = xrCamera.transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(xrCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 toMenu = transform.position - cameraPosition;
        float lateral = Mathf.Clamp(Vector3.Dot(toMenu, right), -maxLateralOffset, maxLateralOffset);
        float smooth = instant || !placedOnce ? 1f : 1f - Mathf.Exp(-positionSmoothing * Time.deltaTime);

        Vector3 targetPosition =
            cameraPosition +
            forward * targetDistance +
            right * lateral +
            Vector3.up * (verticalOffset + layoutVerticalOffset);

        transform.position = Vector3.Lerp(transform.position, targetPosition, smooth);
        placedOnce = true;

        Vector3 lookDirection = transform.position - cameraPosition;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
        transform.rotation = instant
            ? targetRotation
            : Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-yawSmoothing * Time.deltaTime));
    }

    public void SetLayoutVerticalOffset(float offset)
    {
        layoutVerticalOffset = Mathf.Clamp(offset, -0.9f, 0.35f);
        SnapIntoFov(true);
    }
}
