using UnityEngine;

public class TutorialUI : MonoBehaviour
{
    [Header("UI")]
    public GameObject tutorialPanel; // el panel yes/no

    [Header("Audio Manager")]
    public AudioCueManager audioCues;

    [Header("Tutorial Cues a reactivar si YES")]
    [Tooltip("IDs de los audios del tutorial (comandos de voz) que quieres que puedan sonar otra vez al elegir YES.")]
    public string[] tutorialCueIdsToReset;

    private void Awake()
    {
        if (audioCues == null) audioCues = AudioCueManager.Instance;
        if (tutorialPanel == null) tutorialPanel = gameObject;
    }

    // ✅ OnClick() del botón YES
    public void OnYes()
    {
        if (audioCues != null)
        {
            // 1) Activar tutorial para esta ejecución
            audioCues.SetTutorialEnabledThisRun(true);

            // 2) (Opcional) Re-activar audios del tutorial para que vuelvan a sonar
            if (tutorialCueIdsToReset != null)
            {
                for (int i = 0; i < tutorialCueIdsToReset.Length; i++)
                {
                    string id = tutorialCueIdsToReset[i];
                    if (!string.IsNullOrWhiteSpace(id))
                        audioCues.ResetCue(id);
                }
            }
        }

        // 3) Ocultar panel
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
    }

    // ✅ OnClick() del botón NO
    public void OnNo()
    {
        if (audioCues != null)
        {
            // Desactivar tutorial para esta ejecución
            audioCues.SetTutorialEnabledThisRun(false);
        }

        // Ocultar panel
        if (tutorialPanel != null) tutorialPanel.SetActive(false);
    }
}
