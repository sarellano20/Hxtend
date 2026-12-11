using UnityEngine;
using TMPro;

public class HxtendMonitorControls : MonoBehaviour
{
    [SerializeField] private GameObject monitorRoot;
    [SerializeField] private jc_api monitorApi;
    [SerializeField] private TMP_Text inchesLabel;

    private bool closeRequested;

    private void OnEnable()
    {
        closeRequested = false;
    }

    public void Close()
    {
        if (closeRequested)
            return;

        closeRequested = true;
        GameObject root = monitorRoot != null ? monitorRoot : gameObject;
        if (root == null)
            return;

        HxtendStreamSurfaceUtility.StopAndHideStreamSurface(root);

        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);

        if (monitorApi != null)
            monitorApi.CloseMonitor(root);

        HxtendRuntimeFeatureRestorer.HideMonitor(root);
    }

    public void RefreshInchesLabel()
    {
        if (inchesLabel == null)
            inchesLabel = FindInchesLabel();

        if (inchesLabel == null)
            return;

        ScaleXR scale = (monitorRoot != null ? monitorRoot : gameObject).GetComponent<ScaleXR>();
        if (scale == null)
            scale = GetComponentInParent<ScaleXR>(true);

        if (scale != null)
            inchesLabel.text = scale.CurrentInches + " in";
    }

    private TMP_Text FindInchesLabel()
    {
        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null)
                continue;

            if (label.name == "InchesLabel" || label.name == "CurrentInchesText")
                return label;
        }

        return null;
    }
}
