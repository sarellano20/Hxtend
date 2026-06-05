using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public sealed class HxtendDirectTapProxy : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    [SerializeField] private float cooldownSeconds = 0.14f;

    private UnityAction tapAction;
    private float lastTapTime = -10f;

    public void Configure(UnityAction action, float cooldown = 0.14f)
    {
        tapAction = action;
        cooldownSeconds = Mathf.Max(0.05f, cooldown);
    }

    public void InvokeFromUnityEvent()
    {
        InvokeTap();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        InvokeTap();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        InvokeTap();
    }

    private void InvokeTap()
    {
        if (!isActiveAndEnabled || tapAction == null)
            return;

        if (Application.isPlaying && Time.unscaledTime - lastTapTime < cooldownSeconds)
            return;

        lastTapTime = Time.unscaledTime;
        tapAction.Invoke();
    }
}
