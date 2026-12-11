using UnityEngine;

[AddComponentMenu("Hxtend/Voice Bypass Test Button")]
public sealed class HxtendVoiceBypassTestButton : MonoBehaviour
{
    [SerializeField] private HxtendLanguageCode bypassLanguage = HxtendLanguageCode.English;
    [SerializeField] private bool restartVoiceCommands = true;

    [ContextMenu("Bypass Voice For Testing")]
    public void BypassVoiceForTesting()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[HxtendVoiceBypassTestButton] Enter Play Mode to bypass voice flow.");
            return;
        }

        HxtendLanguageManager languageManager = HxtendLanguageManager.Instance != null
            ? HxtendLanguageManager.Instance
            : FindObjectOfType<HxtendLanguageManager>(true);

        if (languageManager != null)
            languageManager.SetLanguage(bypassLanguage);

        if (restartVoiceCommands)
        {
            HxtendVoiceCommandController controller = HxtendVoiceCommandController.EnsureActiveAndListening();
            if (controller != null)
                controller.ResumeRecognition(true);
        }

        Debug.Log("[HxtendVoiceBypassTestButton] Voice flow bypassed for testing. Language: " + bypassLanguage);
    }
}
