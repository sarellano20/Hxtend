using UnityEngine;
using UnityEngine.Events;
using Microsoft.MixedReality.Toolkit.Input;

public class MRTKClickRelay : MonoBehaviour, IMixedRealityPointerHandler
{
    [Header("Click Event")]
    public UnityEvent OnClicked = new UnityEvent();

    public void OnPointerClicked(MixedRealityPointerEventData eventData)
    {
        OnClicked?.Invoke();
    }

    public void OnPointerDown(MixedRealityPointerEventData eventData) { }
    public void OnPointerDragged(MixedRealityPointerEventData eventData) { }
    public void OnPointerUp(MixedRealityPointerEventData eventData) { }
}
