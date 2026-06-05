using UnityEngine;

public class HxtendLanguageOptionButton : MonoBehaviour
{
    [SerializeField] private HxtendLanguageCode language;
    [SerializeField] private UserProfileSelectorMRTK3 selector;

    public void Configure(HxtendLanguageCode nextLanguage, UserProfileSelectorMRTK3 nextSelector)
    {
        language = nextLanguage;
        selector = nextSelector;
    }

    public void SelectLanguage()
    {
        if (selector == null)
            selector = FindObjectOfType<UserProfileSelectorMRTK3>();

        if (selector != null)
            selector.SelectLanguage(language);
        else if (HxtendLanguageManager.Instance != null)
            HxtendLanguageManager.Instance.SetLanguage(language);
    }
}
