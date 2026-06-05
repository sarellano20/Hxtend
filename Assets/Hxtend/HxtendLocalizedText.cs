using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class HxtendLocalizedText : MonoBehaviour
{
    [SerializeField] private string key;
    [SerializeField] private bool useOriginalAsKey = true;
    [SerializeField] private bool localizationDisabled;

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();

        if (string.IsNullOrEmpty(key) && label != null)
            key = label.text;
    }

    private void OnEnable()
    {
        Refresh();
    }

    public void SetKey(string localizationKey)
    {
        key = localizationKey;
        useOriginalAsKey = false;
        localizationDisabled = false;
        Refresh();
    }

    public void DisableLocalization()
    {
        localizationDisabled = true;
    }

    public void Refresh()
    {
        if (localizationDisabled)
            return;

        if (label == null)
            label = GetComponent<TMP_Text>();

        if (label == null)
            return;

        if (string.IsNullOrEmpty(key) && useOriginalAsKey)
            key = label.text;

        if (HxtendLanguageManager.Instance != null)
        {
            HxtendLanguageManager.Instance.ApplyLanguageFont(label);
            label.text = HxtendLanguageManager.Instance.Translate(key);
        }
    }
}
