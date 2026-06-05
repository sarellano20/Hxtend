using UnityEngine;
using TMPro;

public sealed class HxtendLanguageLoadingBar : MonoBehaviour
{
    [SerializeField] private RectTransform fill;
    [SerializeField] private float duration = 2f;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private string title = "Setting language";
    [SerializeField] private string detail = "Preparing voice and resources...";

    private Vector3 baseScale = Vector3.one;
    private float progress;
    private float elapsed;

    private void Awake()
    {
        if (fill == null)
        {
            Transform found = transform.Find("LanguageProgressBar/Fill");
            if (found != null)
                fill = found as RectTransform;
        }

        if (fill != null)
            baseScale = fill.localScale;
    }

    private void OnEnable()
    {
        progress = 0f;
        elapsed = 0f;
        ApplyProgress(0.01f);
        ApplyLabel(0f);
    }

    public void SetFill(RectTransform fillRect)
    {
        fill = fillRect;
        if (fill != null)
            baseScale = fill.localScale;

        ApplyProgress(progress);
    }

    public void Configure(float seconds, TMP_Text label, string titleText, string detailText)
    {
        duration = Mathf.Max(0.05f, seconds);
        statusLabel = label;
        title = string.IsNullOrWhiteSpace(titleText) ? "Setting language" : titleText;
        detail = string.IsNullOrWhiteSpace(detailText) ? "Preparing voice and resources..." : detailText;
        progress = 0f;
        elapsed = 0f;
        ApplyProgress(0.01f);
        ApplyLabel(0f);
    }

    public void CompleteNow()
    {
        elapsed = duration;
        progress = 1f;
        ApplyProgress(1f);
        ApplyLabel(1f);
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        progress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
        float eased = 1f - Mathf.Pow(1f - progress, 3f);
        ApplyProgress(eased);
        ApplyLabel(progress);
    }

    private void ApplyProgress(float value)
    {
        if (fill == null)
            return;

        fill.localScale = new Vector3(Mathf.Clamp(Mathf.Clamp01(value), 0.01f, 1f), baseScale.y, baseScale.z);
    }

    private void ApplyLabel(float value)
    {
        if (statusLabel == null)
            return;

        int percent = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(value) * 100f), 1, 100);
        statusLabel.text = title + "\n" + detail + "\n" + percent + "%";
    }
}
