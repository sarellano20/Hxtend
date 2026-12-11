using TMPro;
using UnityEngine;

public class HxtendMonitorVoiceTarget : MonoBehaviour
{
    [SerializeField] private int monitorIndex = 1;
    [SerializeField] private ScaleXR scaleController;
    [SerializeField] private GameObject selectedIndicator;
    [SerializeField] private TMP_Text selectedText;
    [SerializeField] private bool showSelectedIndicator = true;

    private bool isSelected;

    public int MonitorIndex => monitorIndex;
    public ScaleXR ScaleController => scaleController != null ? scaleController : GetComponent<ScaleXR>();

    private void Awake()
    {
        if (scaleController == null)
            scaleController = GetComponent<ScaleXR>();

        SetSelected(false);
    }

    private void OnEnable()
    {
        ApplySelectionVisual();
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        ApplySelectionVisual();
    }

    public void SetVoiceSelected(bool selected)
    {
        SetSelected(selected);
    }

    private void ApplySelectionVisual()
    {
        if (selectedIndicator != null)
        {
            selectedIndicator.transform.localPosition = new Vector3(0f, 0.665f, -0.205f);
            selectedIndicator.transform.localRotation = Quaternion.identity;
            selectedIndicator.transform.localScale = Vector3.one * 0.00112f;
            selectedIndicator.SetActive(showSelectedIndicator && isSelected);
        }

        if (selectedText != null && HxtendLanguageManager.Instance != null)
            selectedText.text = HxtendLanguageManager.Instance.Translate("SELECTED");
    }

    public void RefreshLanguage()
    {
        if (selectedText != null && HxtendLanguageManager.Instance != null)
            selectedText.text = HxtendLanguageManager.Instance.Translate("SELECTED");
    }
}
