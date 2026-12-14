using UnityEngine;

[DisallowMultipleComponent]
public sealed class HxtendDashboardFreeMoveSentinel : MonoBehaviour
{
    private const float PositionEpsilon = 0.0025f;
    private const float ScaleEpsilon = 0.001f;
    private const float RotationEpsilon = 0.35f;
    private const float NotifyInterval = 0.14f;

    [SerializeField] private int monitorIndex;

    private jc_api owner;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private Vector3 lastScale;
    private bool hasSnapshot;
    private float suppressUntil;
    private float nextNotifyAt;

    public int MonitorIndex => monitorIndex;

    public void Configure(jc_api api, int index)
    {
        owner = api;
        monitorIndex = Mathf.Clamp(index, 1, 10);
        Capture();
    }

    public void Capture()
    {
        lastPosition = transform.position;
        lastRotation = transform.rotation;
        lastScale = transform.localScale;
        hasSnapshot = true;
    }

    public void SuppressFor(float seconds)
    {
        suppressUntil = Mathf.Max(suppressUntil, Time.unscaledTime + Mathf.Max(0f, seconds));
        Capture();
    }

    private void OnEnable()
    {
        if (!hasSnapshot)
            Capture();
    }

    private void LateUpdate()
    {
        if (monitorIndex <= 0)
            return;

        if (!hasSnapshot)
        {
            Capture();
            return;
        }

        if (Time.unscaledTime < suppressUntil)
        {
            Capture();
            return;
        }

        if (!HasChangedEnough())
            return;

        Capture();
        HxtendRuntimeFeatureRestorer.MarkMonitorManuallyPositioned(monitorIndex);

        if (owner == null)
            owner = FindObjectOfType<jc_api>(true);

        if (owner != null)
            owner.RegisterDashboardMonitorManualPose(monitorIndex);

        if (owner == null || Time.unscaledTime < nextNotifyAt)
            return;

        nextNotifyAt = Time.unscaledTime + NotifyInterval;
        owner.NotifyDashboardMonitorPoseChangedByUser(monitorIndex);
    }

    private bool HasChangedEnough()
    {
        return Vector3.Distance(transform.position, lastPosition) > PositionEpsilon ||
               Quaternion.Angle(transform.rotation, lastRotation) > RotationEpsilon ||
               Vector3.Distance(transform.localScale, lastScale) > ScaleEpsilon;
    }
}
