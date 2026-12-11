using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public sealed class HxtendDirectTapProxy : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    private const float RejectedTapSuppressionSeconds = 0.22f;

    [SerializeField] private float cooldownSeconds = 0.34f;
    [SerializeField] private float minimumPressSeconds = 0.08f;
    [SerializeField] private bool invokeFromPointerEvents;

    private UnityAction tapAction;
    private float lastTapTime = -10f;
    private int lastTapFrame = -1000;
    private float pointerDownTime = -10f;
    private float lastPointerUpTapTime = -10f;
    private float lastRejectedPointerTime = -10f;
    private int activePointerId = int.MinValue;
    private bool pointerIsDown;

    public void Configure(UnityAction action, float cooldown = 0.34f, float minimumPress = 0.08f, bool enablePointerEvents = false)
    {
        tapAction = action;
        cooldownSeconds = Mathf.Clamp(cooldown, 0.12f, 1.5f);
        minimumPressSeconds = Mathf.Clamp(minimumPress, 0f, 0.45f);
        invokeFromPointerEvents = enablePointerEvents;
    }

    public void InvokeFromUnityEvent()
    {
        InvokeTap();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pointerIsDown = true;
        activePointerId = eventData != null ? eventData.pointerId : int.MinValue;
        pointerDownTime = Time.unscaledTime;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        int pointerId = eventData != null ? eventData.pointerId : int.MinValue;
        if (!pointerIsDown || pointerId != activePointerId)
        {
            ResetPointerState();
            return;
        }

        float heldSeconds = Time.unscaledTime - pointerDownTime;
        ResetPointerState();

        if (heldSeconds < minimumPressSeconds)
        {
            lastRejectedPointerTime = Time.unscaledTime;
            return;
        }

        lastPointerUpTapTime = Time.unscaledTime;
        if (invokeFromPointerEvents)
            InvokeTap();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!invokeFromPointerEvents)
            return;

        if (Application.isPlaying &&
            (Time.unscaledTime - lastPointerUpTapTime < 0.08f ||
             Time.unscaledTime - lastRejectedPointerTime < RejectedTapSuppressionSeconds))
        {
            return;
        }

        InvokeTap();
    }

    private void InvokeTap()
    {
        if (!isActiveAndEnabled || tapAction == null)
            return;

        if (Application.isPlaying && Time.unscaledTime - lastRejectedPointerTime < RejectedTapSuppressionSeconds)
            return;

        if (Application.isPlaying && Time.frameCount == lastTapFrame)
            return;

        if (Application.isPlaying && Time.unscaledTime - lastTapTime < cooldownSeconds)
            return;

        lastTapTime = Time.unscaledTime;
        lastTapFrame = Time.frameCount;
        tapAction.Invoke();
    }

    private void ResetPointerState()
    {
        pointerIsDown = false;
        activePointerId = int.MinValue;
        pointerDownTime = -10f;
    }
}
