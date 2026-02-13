using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UserProfileSelector : MonoBehaviour
{
    [Header("UI References")]
    public GameObject profileSelectionPanel;
    public TextMeshPro welcomeText;
    public GameObject restOfScene;

    [Header("Manager Reference")]
    public DoctorProfileManager doctorManager;

    [Header("Loading Settings")]
    public float welcomeDuration = 3f;

    [Header("Audio (Play Once)")]
    [Tooltip("Arrastra aquí tu AudioSystem con AudioCueManager.")]
    public AudioCueManager audioCues;

    private bool initialized = false;
    private Coroutine welcomeRoutine;
    private Coroutine refreshRoutine;
    private bool isRefreshing = false;

    private void Start()
    {
        InitializeScene();

        // AUDIO 1: cuando aparece el apartado de perfiles (solo 1 vez)
        if (audioCues != null) audioCues.PlayOnce("profile");

        if (doctorManager == null) doctorManager = FindObjectOfType<DoctorProfileManager>();

        StartCoroutine(WaitForProfilesAndSetup());
    }

    private void InitializeScene()
    {
        if (initialized) return;
        initialized = true;

        if (profileSelectionPanel != null) profileSelectionPanel.SetActive(true);
        if (welcomeText != null) welcomeText.gameObject.SetActive(false);
        if (restOfScene != null) restOfScene.SetActive(false);
    }

    /// <summary>
    /// Espera correctamente a que el DoctorProfileManager cree perfiles dentro de container.
    /// </summary>
    private IEnumerator WaitForProfilesAndSetup()
    {
        // Espera a que exista el manager y el container
        while (doctorManager == null || doctorManager.container == null)
            yield return null;

        // Espera a que el container tenga hijos (perfiles)
        while (doctorManager.container.childCount == 0)
            yield return new WaitForSeconds(0.2f);

        SetupProfileButtons();
    }

    private void SetupProfileButtons()
    {
        if (doctorManager == null || doctorManager.container == null) return;

        for (int i = 0; i < doctorManager.container.childCount; i++)
        {
            Transform child = doctorManager.container.GetChild(i);
            DoctorProfile profile = child.GetComponent<DoctorProfile>();
            if (profile == null) continue;

            Button profileButton = profile.GetComponentInChildren<Button>(true);
            if (profileButton == null) continue;

            int profileIndex = i;
            string doctorName = (profile.nameText != null && !string.IsNullOrEmpty(profile.nameText.text))
                ? profile.nameText.text
                : "Doctor";

            profileButton.onClick.RemoveAllListeners();
            profileButton.onClick.AddListener(() => OnProfileButtonClick(profileIndex, doctorName));
        }
    }

    public void OnProfileButtonClick(int profileIndex, string doctorName)
    {
        SetProfileButtonsInteractable(false);
        SaveSelectedProfile(profileIndex, doctorName);

        if (profileSelectionPanel != null) profileSelectionPanel.SetActive(false);

        ShowWelcomeMessage(doctorName);

        if (welcomeRoutine != null) StopCoroutine(welcomeRoutine);
        welcomeRoutine = StartCoroutine(WelcomeSequence());
    }

    private void ShowWelcomeMessage(string doctorName)
    {
        // AUDIO 2: cuando sale la bienvenida / justo al entrar al content scene (solo 1 vez)
        if (audioCues != null) audioCues.PlayOnce("welcome");

        if (welcomeText != null)
        {
            welcomeText.text = $"Welcome\nDr. {doctorName}";
            welcomeText.gameObject.SetActive(true);
            Debug.Log($"Mostrando bienvenida para Dr. {doctorName}");
        }
    }

    private IEnumerator WelcomeSequence()
    {
        yield return new WaitForSeconds(welcomeDuration);

        if (welcomeText != null) welcomeText.gameObject.SetActive(false);

        ShowRestOfSceneInternal();
        welcomeRoutine = null;
    }

    public void ShowRestOfScene()
    {
        if (welcomeRoutine != null)
        {
            StopCoroutine(welcomeRoutine);
            welcomeRoutine = null;
        }

        if (profileSelectionPanel != null)
        {
            profileSelectionPanel.SetActive(false);
            Debug.Log("Panel de perfiles ocultado");
        }

        string selectedDoctorName = GetSelectedDoctorNameFromProfiles();

        // (Opcional) Si este método también puede mostrar welcome,
        // el audio seguirá sin repetirse gracias a PlayOnce.
        if (audioCues != null) audioCues.PlayOnce("welcome");

        if (welcomeText != null)
        {
            welcomeText.text = $"Welcome\nDr. {selectedDoctorName}";
            welcomeText.gameObject.SetActive(true);
            Debug.Log($"Mostrando bienvenida para Dr. {selectedDoctorName}");
        }

        if (welcomeRoutine != null) StopCoroutine(welcomeRoutine);
        welcomeRoutine = StartCoroutine(ShowWelcomeAndRestOfScene());
    }

    private void ShowRestOfSceneInternal()
    {
        if (restOfScene != null)
        {
            restOfScene.SetActive(true);
            Debug.Log("Resto de la escena cargado exitosamente");
        }

        string selectedDoctorName = PlayerPrefs.GetString("SelectedDoctorName", "Doctor");
        Debug.Log($"Escena principal cargada para Dr. {selectedDoctorName}");
    }

    private string GetSelectedDoctorNameFromProfiles()
    {
        string savedName = PlayerPrefs.GetString("SelectedDoctorName", "");
        if (!string.IsNullOrEmpty(savedName))
            return savedName;

        if (doctorManager != null && doctorManager.container != null)
        {
            for (int i = 0; i < doctorManager.container.childCount; i++)
            {
                Transform child = doctorManager.container.GetChild(i);
                DoctorProfile profile = child.GetComponent<DoctorProfile>();

                if (profile != null && profile.nameText != null)
                {
                    string doctorName = profile.nameText.text;
                    if (!string.IsNullOrEmpty(doctorName))
                    {
                        PlayerPrefs.SetString("SelectedDoctorName", doctorName);
                        PlayerPrefs.Save();
                        return doctorName;
                    }
                }
            }
        }

        return "Doctor";
    }

    private IEnumerator ShowWelcomeAndRestOfScene()
    {
        yield return new WaitForSeconds(welcomeDuration);

        if (welcomeText != null) welcomeText.gameObject.SetActive(false);

        ShowRestOfSceneInternal();
        welcomeRoutine = null;
    }

    private void SaveSelectedProfile(int profileIndex, string doctorName)
    {
        PlayerPrefs.SetInt("SelectedProfile", profileIndex);
        PlayerPrefs.SetString("SelectedDoctorName", doctorName);
        PlayerPrefs.Save();

        Debug.Log($"Perfil {profileIndex} - Dr. {doctorName} seleccionado y guardado");
    }

    private void SetProfileButtonsInteractable(bool interactable)
    {
        if (doctorManager == null || doctorManager.container == null) return;

        for (int i = 0; i < doctorManager.container.childCount; i++)
        {
            Transform child = doctorManager.container.GetChild(i);
            Button profileButton = child.GetComponentInChildren<Button>(true);
            if (profileButton != null) profileButton.interactable = interactable;
        }
    }

    public void ResetScene()
    {
        if (welcomeRoutine != null)
        {
            StopCoroutine(welcomeRoutine);
            welcomeRoutine = null;
        }

        if (refreshRoutine != null)
        {
            StopCoroutine(refreshRoutine);
            refreshRoutine = null;
        }

        if (profileSelectionPanel != null) profileSelectionPanel.SetActive(true);
        if (welcomeText != null) welcomeText.gameObject.SetActive(false);
        if (restOfScene != null) restOfScene.SetActive(false);

        SetProfileButtonsInteractable(true);

        initialized = false;
        InitializeScene();

        // NOTA:
        // No reseteo audios aquí a propósito, porque tú pediste "solo una vez".
        // Si quieres que al ResetScene vuelva a sonar, lo hacemos.
    }

    public void SetWelcomeDuration(float newDuration) => welcomeDuration = newDuration;
    public string GetCurrentDoctorName() => PlayerPrefs.GetString("SelectedDoctorName", "Doctor");
    public void RefreshProfileButtons() => SetupProfileButtons();

    // =========================================================
    // ✅ REFRESH ONCLICK (Actualizar usuarios agregados/eliminados)
    // =========================================================

    /// <summary>
    /// Asigna este método a un botón OnClick para refrescar perfiles.
    /// </summary>
    public void OnClickRefreshProfiles()
    {
        if (isRefreshing) return;

        if (refreshRoutine != null) StopCoroutine(refreshRoutine);
        refreshRoutine = StartCoroutine(RefreshProfilesRoutine());
    }

    private IEnumerator RefreshProfilesRoutine()
    {
        isRefreshing = true;

        // Recomendado: mostrar panel si estaba oculto (opcional)
        if (profileSelectionPanel != null && !profileSelectionPanel.activeSelf)
            profileSelectionPanel.SetActive(true);

        SetProfileButtonsInteractable(false);

        if (doctorManager == null) doctorManager = FindObjectOfType<DoctorProfileManager>();
        if (doctorManager == null)
        {
            Debug.LogWarning("DoctorProfileManager no encontrado. No se puede refrescar.");
            SetProfileButtonsInteractable(true);
            isRefreshing = false;
            yield break;
        }

        // 🔥 Llama al refresh real del manager (servidor + cache + rebuild container)
        doctorManager.ActualizarDoctores();

        // Espera a que el container se reconstruya
        float timeout = 12f;
        float t = 0f;

        // Espera a que el manager tenga container listo
        while (doctorManager.container == null && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        // Espera hasta que existan perfiles en el container (o timeout)
        t = 0f;
        while (doctorManager.container != null && doctorManager.container.childCount == 0 && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        // Re-enlazar listeners a perfiles nuevos
        SetupProfileButtons();
        SetProfileButtonsInteractable(true);

        Debug.Log("✅ Refresh completo: perfiles actualizados y botones re-enlazados.");

        refreshRoutine = null;
        isRefreshing = false;
    }
}
