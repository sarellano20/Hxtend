using System.Collections;
using MixedReality.Toolkit;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class UserProfileSelectorMRTK3 : MonoBehaviour
{
    [Header("Initial Loading")]
    public bool playInitialLoading = true;
    public GameObject initialLoadingPanel;
    public TextMeshProUGUI loadingStatusText;
    public float loadingStepDuration = 0.7f;
    public string[] loadingSteps =
    {
        "Loading scripts...",
        "Loading resources...",
        "Loading APIs..."
    };

    [Header("Panels")]
    public GameObject languageSelectionPanel;
    public GameObject languageLoadingPanel;
    public TextMeshProUGUI languageLoadingText;
    public RectTransform languageProgressFill;
    public HxtendHandTrackingTutorial handTrackingTutorial;
    public GameObject tutorialReplayPromptPanel;
    public Button tutorialReplayYesButton;
    public Button tutorialReplayNoButton;
    public TextMeshProUGUI tutorialReplayText;
    public GameObject profileSelectionPanel;
    public GameObject welcomePanel;
    public GameObject restOfScene;
    public GameObject[] additionalRestOfSceneObjects;

    [Header("Welcome UI")]
    public TextMeshProUGUI welcomeText;
    public Image welcomeImage;

    [Header("Manager")]
    public DoctorProfileManagerMRTK3 doctorManager;
    public HxtendVoicePromptPlayer voicePrompts;
    public jc_api monitorApi;
    public HxtendLanguageManager languageManager;
    public HxtendQrPairingClient qrPairingClient;
    public string appStateApiUrl;
    public bool syncLanguageToDashboard = true;
    public float dashboardLanguagePollSeconds = 8f;
    public bool resetLanguageToUniversalOnStart = false;
    public bool skipLanguageSelectionAndCalibration = true;

    [Header("Split Scene Runtime")]
    [SerializeField] private bool loadRuntimeSceneAfterWelcome = true;
    [SerializeField] private string runtimeSceneName = "HxtendXR_Runtime";
    [SerializeField] private bool preferRuntimeMonitorApi = true;
    [SerializeField] private bool loadRuntimeSceneSingle = true;

    [Header("Timing")]
    public float welcomeDuration = 3f;
    public float languageSelectionDelay = 2f;

    private Coroutine welcomeRoutine;
    private Coroutine loadingRoutine;
    private Coroutine languageRoutine;
    private Coroutine dashboardLanguageRoutine;
    private bool? tutorialReplayChoice;
    private bool selectingLanguage;
    private bool runtimeSceneLoaded;
    private bool startupPromptPlayed;
    private bool startupLanguageDetectionComplete;
    private HxtendVoiceCommandController voiceCommandController;
    private string selectedDashboardProfileId = "";
    private string lastDashboardLanguagePushCode = "";

    public bool IsExperienceActive => restOfScene != null && restOfScene.activeInHierarchy;

    private void Start()
    {
        if (voicePrompts == null)
            voicePrompts = HxtendVoicePromptPlayer.EnsureInstance();

        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        startupLanguageDetectionComplete = false;

        EnsureQrPairingClient();
        EnsureAppVoiceRecognition();
        EnsureHandTrackingTutorial();
        if (syncLanguageToDashboard)
            dashboardLanguageRoutine = StartCoroutine(DashboardLanguageSyncLoop());
        monitorApi?.SetExperienceActive(false);

        if (playInitialLoading)
        {
            loadingRoutine = StartCoroutine(InitialLoadingSequence());
        }
        else
        {
            loadingRoutine = StartCoroutine(RunStartupFlowWithoutLanguageOrCalibration());
        }
    }

    private void InitializeScene(bool showProfiles)
    {
        if (doctorManager == null)
            doctorManager = FindObjectOfType<DoctorProfileManagerMRTK3>();

        if (initialLoadingPanel != null)
            initialLoadingPanel.SetActive(false);

        if (profileSelectionPanel != null)
            profileSelectionPanel.SetActive(showProfiles);

        if (languageSelectionPanel != null)
            languageSelectionPanel.SetActive(false);

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        if (handTrackingTutorial != null)
            handTrackingTutorial.gameObject.SetActive(true);

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (restOfScene != null)
            restOfScene.SetActive(false);

        SetAdditionalRestObjects(false);
        monitorApi?.SetExperienceActive(false);
    }

    private void OnDestroy()
    {
        if (dashboardLanguageRoutine != null)
        {
            StopCoroutine(dashboardLanguageRoutine);
            dashboardLanguageRoutine = null;
        }
    }

    private IEnumerator InitialLoadingSequence()
    {
        InitializeScene(false);

        if (initialLoadingPanel != null)
            initialLoadingPanel.SetActive(true);

        if (loadingSteps == null || loadingSteps.Length == 0)
            loadingSteps = new[] { "Loading scripts...", "Loading resources...", "Loading APIs..." };

        float delay = Mathf.Max(0.05f, loadingStepDuration);

        for (int i = 0; i < loadingSteps.Length; i++)
        {
            if (loadingStatusText != null)
                loadingStatusText.text = loadingSteps[i];

            yield return new WaitForSeconds(delay);
        }

        if (initialLoadingPanel != null)
            initialLoadingPanel.SetActive(false);

        yield return StartCoroutine(RunStartupFlowWithoutLanguageOrCalibration());

        loadingRoutine = null;
    }

    private IEnumerator RunStartupFlowWithoutLanguageOrCalibration()
    {
        InitializeScene(false);
        selectingLanguage = true;

        if (languageSelectionPanel != null)
            languageSelectionPanel.SetActive(false);

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        languageManager?.SetLanguage(HxtendLanguageCode.English);
        languageManager?.RefreshAllText();

        if (syncLanguageToDashboard)
            StartCoroutine(PushLanguageToDashboard(HxtendLanguageCode.English));

        PlayStartupPromptOnce();
        yield return StartCoroutine(RunPostLogoTutorialFlow());

        if (profileSelectionPanel != null)
            profileSelectionPanel.SetActive(true);

        voicePrompts?.PlaySelectProfilePrompt();
        startupLanguageDetectionComplete = true;
        selectingLanguage = false;
        loadingRoutine = null;
    }

    private IEnumerator RunLanguageSelectionFlow()
    {
        if (skipLanguageSelectionAndCalibration)
        {
            yield return StartCoroutine(RunStartupFlowWithoutLanguageOrCalibration());
            yield break;
        }

        InitializeScene(false);
        selectingLanguage = false;

        if (languageSelectionPanel != null)
        {
            EnsureLanguageSelectionButtons();
            languageSelectionPanel.SetActive(true);
        }

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        languageManager?.RefreshAllText();
        voicePrompts?.PlaySelectLanguagePrompt();

        loadingRoutine = null;
        yield break;
    }

    private void PlayStartupPromptOnce()
    {
        if (startupPromptPlayed)
            return;

        startupPromptPlayed = true;
        voicePrompts?.PlayStartupPrompt();
    }

    private IEnumerator RunPostLogoTutorialFlow()
    {
        EnsureHandTrackingTutorial();
        if (handTrackingTutorial == null)
            yield break;

        if (!handTrackingTutorial.HasCompletedTutorial)
        {
            yield return StartCoroutine(handTrackingTutorial.RunIfNeeded());
            yield break;
        }

        yield return StartCoroutine(ShowTutorialReplayPrompt());

        if (tutorialReplayChoice == true)
            yield return StartCoroutine(handTrackingTutorial.RunTutorial());
    }

    private IEnumerator ShowTutorialReplayPrompt()
    {
        EnsureTutorialReplayPrompt();
        tutorialReplayChoice = null;

        if (tutorialReplayPromptPanel == null)
            yield break;

        tutorialReplayPromptPanel.SetActive(true);

        NormalizeTutorialReplayPromptText();

        while (!tutorialReplayChoice.HasValue)
            yield return null;

        tutorialReplayPromptPanel.SetActive(false);
    }

    private void EnsureTutorialReplayPrompt()
    {
        if (tutorialReplayPromptPanel != null)
        {
            WireTutorialReplayButtons();
            NormalizeTutorialReplayPromptText();
            return;
        }

        Transform parent = languageSelectionPanel != null && languageSelectionPanel.transform.parent != null
            ? languageSelectionPanel.transform.parent
            : transform;

        RectTransform panel = CreateRuntimeRect(parent, "TutorialReplayPromptPanel", Vector2.zero, new Vector2(620f, 300f));
        tutorialReplayPromptPanel = panel.gameObject;
        tutorialReplayPromptPanel.SetActive(false);

        Image background = tutorialReplayPromptPanel.AddComponent<Image>();
        background.color = new Color32(2, 12, 16, 242);
        Outline outline = tutorialReplayPromptPanel.AddComponent<Outline>();
        outline.effectColor = new Color32(90, 236, 248, 90);
        outline.effectDistance = new Vector2(2f, -2f);

        tutorialReplayText = CreateRuntimeText(panel, "PromptText", "Would you like to view the tutorial again?", 30f, FontStyles.Bold, new Vector2(0f, 58f), new Vector2(540f, 86f));
        tutorialReplayText.color = new Color32(224, 252, 255, 255);

        tutorialReplayYesButton = CreateRuntimeButton(panel, "YesButton", "Yes", new Vector2(-120f, -82f), () => tutorialReplayChoice = true);
        tutorialReplayNoButton = CreateRuntimeButton(panel, "NoButton", "No", new Vector2(120f, -82f), () => tutorialReplayChoice = false);

        WireTutorialReplayButtons();
        NormalizeTutorialReplayPromptText();
    }

    private void NormalizeTutorialReplayPromptText()
    {
        if (tutorialReplayText != null)
            tutorialReplayText.text = languageManager != null
                ? languageManager.Translate("Would you like to view the tutorial again?")
                : "Would you like to view the tutorial again?";

        SetButtonLabel(tutorialReplayYesButton, languageManager != null ? languageManager.Translate("Yes") : "Yes");
        SetButtonLabel(tutorialReplayNoButton, languageManager != null ? languageManager.Translate("No") : "No");
    }

    private void EnsureLanguageSelectionButtons()
    {
        if (languageSelectionPanel == null)
            return;

        HxtendLanguageCode[] languages =
        {
            HxtendLanguageCode.English,
            HxtendLanguageCode.Spanish,
            HxtendLanguageCode.German,
            HxtendLanguageCode.Italian,
            HxtendLanguageCode.French,
            HxtendLanguageCode.Russian,
            HxtendLanguageCode.Portuguese,
            HxtendLanguageCode.Japanese
        };

        string[] names =
        {
            "EnglishLanguageButton",
            "SpanishLanguageButton",
            "GermanLanguageButton",
            "ItalianLanguageButton",
            "FrenchLanguageButton",
            "RussianLanguageButton",
            "PortugueseLanguageButton",
            "JapaneseLanguageButton"
        };

        string[] labels =
        {
            "English",
            "Español",
            "Deutsch",
            "Italian",
            "Français",
            "Русский",
            "Português",
            "Japanese"
        };

        Transform buttonParent = ResolveLanguageButtonParent();

        for (int i = 0; i < languages.Length; i++)
            EnsureLanguageButton(buttonParent, names[i], labels[i], languages[i]);

        LayoutLanguageButtons(buttonParent);
    }

    private Transform ResolveLanguageButtonParent()
    {
        if (languageSelectionPanel == null)
            return transform;

        HxtendLanguageOptionButton[] options = languageSelectionPanel.GetComponentsInChildren<HxtendLanguageOptionButton>(true);
        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] != null && options[i].name.Contains("EnglishLanguageButton") && options[i].transform.parent != null)
                return options[i].transform.parent;
        }

        return languageSelectionPanel.transform;
    }

    private void EnsureLanguageButton(Transform buttonParent, string objectName, string label, HxtendLanguageCode language)
    {
        if (languageSelectionPanel == null)
            return;

        Transform existing = buttonParent != null ? buttonParent.Find(objectName) : null;
        if (existing == null)
            existing = languageSelectionPanel.transform.Find(objectName);

        if (existing == null)
        {
            Button created = CreateRuntimeButton(buttonParent != null ? buttonParent : languageSelectionPanel.transform, objectName, label, Vector2.zero, () => SelectLanguage(language));
            HxtendLanguageOptionButton createdOption = created.gameObject.GetComponent<HxtendLanguageOptionButton>();
            if (createdOption == null)
                createdOption = created.gameObject.AddComponent<HxtendLanguageOptionButton>();

            createdOption.Configure(language, this);
            SetButtonLabel(created, label);
            return;
        }

        existing.gameObject.SetActive(true);
        HxtendLanguageOptionButton option = existing.GetComponent<HxtendLanguageOptionButton>();
        if (option == null)
            option = existing.gameObject.AddComponent<HxtendLanguageOptionButton>();

        option.Configure(language, this);

        Button button = existing.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(option.SelectLanguage);
        }

        StatefulInteractable interactable = existing.GetComponent<StatefulInteractable>();
        if (interactable != null)
        {
            interactable.OnClicked.RemoveAllListeners();
            interactable.OnClicked.AddListener(option.SelectLanguage);
        }

        SetButtonLabel(button, label);
    }

    private void EnsurePortugueseLanguageButton()
    {
        EnsureLanguageSelectionButtons();
    }

    private void LayoutLanguageButtons(Transform buttonParent)
    {
        if (buttonParent == null)
            return;

        string[] names =
        {
            "EnglishLanguageButton",
            "SpanishLanguageButton",
            "GermanLanguageButton",
            "ItalianLanguageButton",
            "FrenchLanguageButton",
            "RussianLanguageButton",
            "PortugueseLanguageButton",
            "JapaneseLanguageButton"
        };

        string[] labels =
        {
            "English",
            "Español",
            "Deutsch",
            "Italian",
            "Français",
            "Русский",
            "Português",
            "Japanese"
        };

        RectTransform parentRect = buttonParent as RectTransform;
        int buttonCount = names.Length;
        float parentHeight = parentRect != null ? parentRect.rect.height : 760f;
        float parentWidth = parentRect != null ? parentRect.rect.width : 760f;
        float topLimit = parentHeight * 0.5f - 174f;
        float bottomLimit = -parentHeight * 0.5f + 92f;
        float availableHeight = Mathf.Max(300f, topLimit - bottomLimit);
        float step = buttonCount > 1 ? availableHeight / (buttonCount - 1) : 0f;
        float buttonHeight = Mathf.Clamp(step - 14f, 42f, 52f);
        float startX = 0f;
        float startY = topLimit - buttonHeight * 0.5f;
        float gap = Mathf.Max(buttonHeight + 10f, step);
        Vector2 buttonSize = new Vector2(Mathf.Clamp(parentWidth - 440f, 244f, 286f), buttonHeight);

        for (int i = 0; i < names.Length; i++)
        {
            Transform child = buttonParent.Find(names[i]);
            if (child == null)
                child = languageSelectionPanel.transform.Find(names[i]);

            if (child == null)
                continue;

            child.gameObject.SetActive(true);

            RectTransform rect = child as RectTransform;
            if (rect != null)
            {
                rect.anchoredPosition = new Vector2(startX, startY - gap * i);
                rect.sizeDelta = buttonSize;
            }

            NormalizeLanguageButtonVisual(child, labels[i]);
        }
    }

    private static void NormalizeLanguageButtonVisual(Transform buttonTransform, string label)
    {
        if (buttonTransform == null)
            return;

        Image image = buttonTransform.GetComponent<Image>();
        if (image == null)
            image = buttonTransform.gameObject.AddComponent<Image>();

        image.color = new Color32(56, 108, 136, 236);

        Outline outline = buttonTransform.GetComponent<Outline>();
        if (outline == null)
            outline = buttonTransform.gameObject.AddComponent<Outline>();

        outline.effectColor = new Color32(214, 244, 250, 82);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = buttonTransform.GetComponent<Button>();
        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = image.color;
            colors.highlightedColor = new Color32(72, 126, 154, 244);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(102, 161, 188, 255);
            colors.fadeDuration = 0.04f;
            button.colors = colors;
            button.targetGraphic = image;
        }

        TMP_Text[] texts = buttonTransform.GetComponentsInChildren<TMP_Text>(true);
        TMP_Text mainText = null;
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
                continue;

            if (mainText == null || texts[i].name == "Label")
                mainText = texts[i];
            else
                texts[i].gameObject.SetActive(false);
        }

        if (mainText != null)
        {
            mainText.gameObject.SetActive(true);
            mainText.text = label;
            float dynamicFontSize = 18f;
            RectTransform buttonRect = buttonTransform as RectTransform;
            if (buttonRect != null)
                dynamicFontSize = Mathf.Clamp(buttonRect.sizeDelta.y * 0.38f, 17f, 20f);

            mainText.fontSize = dynamicFontSize;
            mainText.fontStyle = FontStyles.Bold;
            mainText.color = new Color32(225, 252, 255, 255);
            mainText.alignment = TextAlignmentOptions.Center;
            mainText.enableWordWrapping = false;

            RectTransform textRect = mainText.transform as RectTransform;
            if (textRect != null)
            {
                textRect.anchoredPosition = Vector2.zero;
                textRect.sizeDelta = new Vector2(228f, 38f);
            }
        }

        for (int i = 0; i < buttonTransform.childCount; i++)
        {
            Transform child = buttonTransform.GetChild(i);
            if (mainText != null && (child == mainText.transform || mainText.transform.IsChildOf(child)))
                continue;

            child.gameObject.SetActive(false);
        }
    }

    private static void SetButtonLabel(Button button, string label)
    {
        if (button == null)
            return;

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.text = label;
    }

    private void WireTutorialReplayButtons()
    {
        WireTutorialReplayButton(tutorialReplayYesButton, true);
        WireTutorialReplayButton(tutorialReplayNoButton, false);
    }

    private void WireTutorialReplayButton(Button button, bool choice)
    {
        if (button == null)
            return;

        HxtendDirectTapProxy tapProxy = button.GetComponent<HxtendDirectTapProxy>();
        if (tapProxy == null)
            tapProxy = button.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(() => tutorialReplayChoice = choice, 0.14f);

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);

        StatefulInteractable interactable = button.GetComponent<StatefulInteractable>();
        if (interactable != null)
        {
            interactable.OnClicked.RemoveAllListeners();
            interactable.OnClicked.AddListener(tapProxy.InvokeFromUnityEvent);
        }
    }

    public void SelectLanguage(HxtendLanguageCode language)
    {
        if (selectingLanguage || languageRoutine != null)
            return;

        selectingLanguage = true;

        if (languageRoutine != null)
            StopCoroutine(languageRoutine);

        languageRoutine = StartCoroutine(SelectLanguageRoutine(language));
    }

    private IEnumerator SelectLanguageRoutine(HxtendLanguageCode language)
    {
        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        if (languageSelectionPanel != null)
            languageSelectionPanel.SetActive(false);

        if (languageLoadingPanel != null)
        {
            EnsureLanguageProgressBar();
            languageLoadingPanel.SetActive(true);
        }

        Canvas.ForceUpdateCanvases();
        languageManager?.SetLanguage(language);
        voicePrompts?.PlayLanguageSelectedPrompt();

        if (languageLoadingText != null && languageManager != null)
            languageLoadingText.text = languageManager.Translate("Setting language") + "\n" + languageManager.Translate("Preparing voice and resources...");

        ConfigureLanguageProgressBar();

        if (syncLanguageToDashboard)
            StartCoroutine(PushLanguageToDashboard(language));

        yield return new WaitForSecondsRealtime(Mathf.Max(0.05f, languageSelectionDelay));
        CompleteLanguageProgressBar();
        yield return null;

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        PlayStartupPromptOnce();

        yield return StartCoroutine(RunPostLogoTutorialFlow());

        if (profileSelectionPanel != null)
            profileSelectionPanel.SetActive(true);

        voicePrompts?.PlaySelectProfilePrompt();
        startupLanguageDetectionComplete = true;
        selectingLanguage = false;
        languageRoutine = null;
    }

    private IEnumerator RunLanguageVoiceCalibration(bool detectLanguage)
    {
        yield break;
    }

    private IEnumerator PushLanguageToDashboard(HxtendLanguageCode language)
    {
        string url = ResolveAppStateApiUrl();
        if (string.IsNullOrWhiteSpace(url))
            yield break;

        string json = "{\"language\":\"" + ToDashboardLanguageCode(language) + "\"}";
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 4;
            yield return request.SendWebRequest();
        }
    }

    private IEnumerator DashboardLanguageSyncLoop()
    {
        while (!runtimeSceneLoaded && this != null && isActiveAndEnabled)
        {
            if (startupLanguageDetectionComplete && !selectingLanguage && syncLanguageToDashboard && languageManager != null)
            {
                string languageCode = ToDashboardLanguageCode(languageManager.CurrentLanguage);
                if (languageCode != lastDashboardLanguagePushCode)
                {
                    lastDashboardLanguagePushCode = languageCode;
                    yield return StartCoroutine(PushLanguageToDashboard(languageManager.CurrentLanguage));
                }
            }

            yield return new WaitForSeconds(Mathf.Max(6f, dashboardLanguagePollSeconds));
        }

        dashboardLanguageRoutine = null;
    }

    private IEnumerator PullLanguageFromDashboard()
    {
        string url = ResolveAppStateApiUrl();
        if (string.IsNullOrWhiteSpace(url))
            yield break;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 4;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success || languageManager == null)
                yield break;

            AppStateResponse state = JsonUtility.FromJson<AppStateResponse>(request.downloadHandler.text);
            if (state != null && TryParseUniversalDashboardLanguage(state.language, out HxtendLanguageCode dashboardLanguage))
                languageManager.SetLanguage(dashboardLanguage);
        }
    }

    private static bool TryParseUniversalDashboardLanguage(string code, out HxtendLanguageCode language)
    {
        language = HxtendLanguageCode.English;
        if (string.IsNullOrWhiteSpace(code))
            return false;

        string normalized = code.Trim().ToLowerInvariant().Replace('_', '-');
        if (normalized.StartsWith("en")) { language = HxtendLanguageCode.English; return true; }
        if (normalized.StartsWith("es")) { language = HxtendLanguageCode.Spanish; return true; }
        if (normalized.StartsWith("de")) { language = HxtendLanguageCode.German; return true; }
        if (normalized.StartsWith("it")) { language = HxtendLanguageCode.Italian; return true; }
        if (normalized.StartsWith("fr")) { language = HxtendLanguageCode.French; return true; }
        if (normalized.StartsWith("pt")) { language = HxtendLanguageCode.Portuguese; return true; }
        if (normalized.StartsWith("ja")) { language = HxtendLanguageCode.Japanese; return true; }
        if (normalized.StartsWith("ru")) { language = HxtendLanguageCode.Russian; return true; }
        return false;
    }

    private string ResolveAppStateApiUrl()
    {
        if (!string.IsNullOrWhiteSpace(appStateApiUrl))
            return appStateApiUrl;

        string baseUrl = "";

        if (doctorManager != null)
            baseUrl = doctorManager.ResolveDashboardBaseUrl();

        if (string.IsNullOrWhiteSpace(baseUrl) && monitorApi != null)
            baseUrl = monitorApi.ResolveDashboardBaseUrl();

        if (string.IsNullOrWhiteSpace(baseUrl))
            return "";

        return baseUrl.TrimEnd('/') + "/api/hxtend/app-state";
    }

    private static string ToDashboardLanguageCode(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish: return "es-ES";
            case HxtendLanguageCode.German: return "de-DE";
            case HxtendLanguageCode.Italian: return "it-IT";
            case HxtendLanguageCode.French: return "fr-FR";
            case HxtendLanguageCode.Russian: return "ru-RU";
            case HxtendLanguageCode.Portuguese: return "pt-PT";
            case HxtendLanguageCode.Chinese: return "zh-CN";
            case HxtendLanguageCode.Japanese: return "ja-JP";
            default: return "en-US";
        }
    }

    [System.Serializable]
    private class AppStateResponse
    {
        public string language;
    }

    private void EnsureLanguageProgressBar()
    {
        if (languageLoadingPanel == null)
            return;

        HxtendLanguageLoadingBar loadingBar = languageLoadingPanel.GetComponent<HxtendLanguageLoadingBar>();
        if (loadingBar == null)
            loadingBar = languageLoadingPanel.AddComponent<HxtendLanguageLoadingBar>();

        Transform oldSpinner = languageLoadingPanel.transform.Find("LanguageLoader");
        if (oldSpinner != null)
            oldSpinner.gameObject.SetActive(false);

        if (languageProgressFill != null)
        {
            loadingBar.SetFill(languageProgressFill);
            return;
        }

        Transform existing = languageLoadingPanel.transform.Find("LanguageProgressBar/Fill");
        if (existing != null)
        {
            languageProgressFill = existing as RectTransform;
            loadingBar.SetFill(languageProgressFill);
            return;
        }

        RectTransform bar = CreateRuntimeRect(languageLoadingPanel.transform, "LanguageProgressBar", new Vector2(0f, -62f), new Vector2(520f, 24f));
        Image background = bar.gameObject.AddComponent<Image>();
        background.color = new Color32(4, 24, 31, 235);
        Outline outline = bar.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(90, 236, 248, 92);
        outline.effectDistance = new Vector2(1f, -1f);

        languageProgressFill = CreateRuntimeRect(bar, "Fill", new Vector2(10f, 0f), new Vector2(500f, 12f));
        languageProgressFill.anchorMin = new Vector2(0f, 0.5f);
        languageProgressFill.anchorMax = new Vector2(0f, 0.5f);
        languageProgressFill.pivot = new Vector2(0f, 0.5f);
        Image fillImage = languageProgressFill.gameObject.AddComponent<Image>();
        fillImage.color = new Color32(87, 235, 248, 255);
        loadingBar.SetFill(languageProgressFill);
        ConfigureLanguageProgressBar();
    }

    private void ConfigureLanguageProgressBar()
    {
        if (languageLoadingPanel == null)
            return;

        HxtendLanguageLoadingBar loadingBar = languageLoadingPanel.GetComponent<HxtendLanguageLoadingBar>();
        if (loadingBar == null)
            return;

        string title = languageManager != null ? languageManager.Translate("Setting language") : "Setting language";
        string detail = languageManager != null ? languageManager.Translate("Preparing voice and resources...") : "Preparing voice and resources...";
        loadingBar.Configure(Mathf.Max(0.05f, languageSelectionDelay), languageLoadingText, title, detail);
    }

    private void CompleteLanguageProgressBar()
    {
        if (languageLoadingPanel == null)
            return;

        HxtendLanguageLoadingBar loadingBar = languageLoadingPanel.GetComponent<HxtendLanguageLoadingBar>();
        if (loadingBar != null)
            loadingBar.CompleteNow();
    }

    private static RectTransform CreateRuntimeRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TextMeshProUGUI CreateRuntimeText(Transform parent, string name, string text, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, size);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.enableWordWrapping = true;
        return label;
    }

    private static Button CreateRuntimeButton(Transform parent, string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, new Vector2(170f, 72f));
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(7, 28, 34, 238);
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(90, 236, 248, 95);
        outline.effectDistance = new Vector2(1f, -1f);

        HxtendDirectTapProxy tapProxy = rect.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(action, 0.14f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);

        BoxCollider collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(210f, 96f, 58f);
        collider.center = new Vector3(0f, 0f, -8f);

        StatefulInteractable interactable = rect.gameObject.AddComponent<StatefulInteractable>();
        interactable.colliders.Add(collider);
        interactable.OnClicked.AddListener(tapProxy.InvokeFromUnityEvent);

        TextMeshProUGUI text = CreateRuntimeText(rect, "Label", label, 25f, FontStyles.Bold, Vector2.zero, new Vector2(150f, 52f));
        text.color = new Color32(224, 252, 255, 255);
        return button;
    }

    public void ShowWelcome(string doctorName, Sprite doctorSprite)
    {
        ShowWelcome(doctorName, doctorSprite, PlayerPrefs.GetString("SelectedDashboardProfileId", string.Empty));
    }

    public void ShowWelcome(string doctorName, Sprite doctorSprite, string dashboardProfileId)
    {
        selectedDashboardProfileId = string.IsNullOrWhiteSpace(dashboardProfileId) ? "" : dashboardProfileId.Trim();
        if (!string.IsNullOrWhiteSpace(selectedDashboardProfileId))
        {
            PlayerPrefs.SetString("SelectedDashboardProfileId", selectedDashboardProfileId);
            PlayerPrefs.Save();
        }

        if (welcomeRoutine != null)
            StopCoroutine(welcomeRoutine);

        if (loadingRoutine != null)
        {
            StopCoroutine(loadingRoutine);
            loadingRoutine = null;
        }

        if (initialLoadingPanel != null)
            initialLoadingPanel.SetActive(false);

        if (languageSelectionPanel != null)
            languageSelectionPanel.SetActive(false);

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        if (profileSelectionPanel != null)
            profileSelectionPanel.SetActive(false);

        if (restOfScene != null)
            restOfScene.SetActive(false);

        SetAdditionalRestObjects(false);
        if (welcomePanel != null)
            welcomePanel.SetActive(true);

        string displayDoctorName = CleanDoctorNameForSpeech(doctorName);

        if (welcomeText != null)
        {
            DisableDynamicLocalization(welcomeText);
            HxtendLanguageManager.Instance?.ApplyLanguageFont(welcomeText);
            welcomeText.text = languageManager != null ? languageManager.Format("Welcome,\n{0}", displayDoctorName) : $"Welcome,\n{displayDoctorName}";
        }

        if (welcomeImage != null)
        {
            if (doctorSprite != null)
            {
                welcomeImage.sprite = doctorSprite;
                welcomeImage.preserveAspect = true;
                welcomeImage.gameObject.SetActive(true);
            }
            else
            {
                welcomeImage.sprite = DoctorProfileMRTK3.CreateDefaultDoctorSprite();
                welcomeImage.preserveAspect = true;
                welcomeImage.gameObject.SetActive(true);
            }
        }

        welcomeRoutine = StartCoroutine(WelcomeSequence());

        try
        {
            if (voicePrompts == null)
                voicePrompts = HxtendVoicePromptPlayer.EnsureInstance();

            voicePrompts?.PlayDoctorWelcome(displayDoctorName);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[UserProfileSelectorMRTK3] Doctor welcome voice failed: " + e.Message);
        }
    }

    private IEnumerator WelcomeSequence()
    {
        yield return new WaitForSeconds(welcomeDuration);

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        yield return StartCoroutine(RunStreamPairingIfNeeded());

        if (loadRuntimeSceneAfterWelcome)
            yield return StartCoroutine(LoadRuntimeExperienceScene());
        else if (restOfScene != null)
            restOfScene.SetActive(true);

        if (!loadRuntimeSceneAfterWelcome)
            SetAdditionalRestObjects(true);

        monitorApi?.SetExperienceActive(true);
        if (monitorApi != null && !string.IsNullOrWhiteSpace(selectedDashboardProfileId))
            monitorApi.SetDashboardProfileId(selectedDashboardProfileId);
        EnsureAppVoiceRecognition();

        welcomeRoutine = null;
    }

    private void EnsureQrPairingClient()
    {
        if (qrPairingClient != null)
            return;

        qrPairingClient = FindObjectOfType<HxtendQrPairingClient>(true);
        if (qrPairingClient != null)
            return;

        GameObject clientObject = new GameObject("HxtendQrPairingClient");
        qrPairingClient = clientObject.AddComponent<HxtendQrPairingClient>();
    }

    private IEnumerator RunStreamPairingIfNeeded()
    {
        EnsureQrPairingClient();
        if (qrPairingClient == null)
            yield break;

        Transform parent = null;
        if (welcomePanel != null && welcomePanel.transform.parent != null)
            parent = welcomePanel.transform.parent;
        else if (profileSelectionPanel != null && profileSelectionPanel.transform.parent != null)
            parent = profileSelectionPanel.transform.parent;
        else
            parent = transform;

        yield return StartCoroutine(qrPairingClient.RunPairingIfNeeded(parent, languageManager));
    }

    private IEnumerator LoadRuntimeExperienceScene()
    {
        if (string.IsNullOrWhiteSpace(runtimeSceneName))
            yield break;

        Scene runtimeScene = SceneManager.GetSceneByName(runtimeSceneName);
        if (!runtimeScene.isLoaded && !runtimeSceneLoaded)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(runtimeSceneName, loadRuntimeSceneSingle ? LoadSceneMode.Single : LoadSceneMode.Additive);
            if (operation == null)
            {
                Debug.LogWarning("[UserProfileSelectorMRTK3] Could not start runtime scene load: " + runtimeSceneName);
                yield break;
            }

            while (!operation.isDone)
                yield return null;
        }

        runtimeSceneLoaded = true;
        if (dashboardLanguageRoutine != null)
        {
            StopCoroutine(dashboardLanguageRoutine);
            dashboardLanguageRoutine = null;
        }
        yield return null;

        if (preferRuntimeMonitorApi)
        {
            jc_api[] apis = FindObjectsOfType<jc_api>(true);
            for (int i = 0; i < apis.Length; i++)
            {
                if (apis[i] == null)
                    continue;

                if (apis[i].gameObject.scene.name == runtimeSceneName)
                {
                    monitorApi = apis[i];
                    break;
                }
            }
        }

        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);
    }

    public void ResetToProfiles()
    {
        if (welcomeRoutine != null)
        {
            StopCoroutine(welcomeRoutine);
            welcomeRoutine = null;
        }

        if (profileSelectionPanel != null)
            profileSelectionPanel.SetActive(true);

        if (languageSelectionPanel != null)
            languageSelectionPanel.SetActive(false);

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (restOfScene != null)
            restOfScene.SetActive(false);

        SetAdditionalRestObjects(false);
        monitorApi?.SetExperienceActive(false);

        if (doctorManager != null)
            doctorManager.SetProfilesInteractable(true);
    }

    public void RefreshProfiles()
    {
        ResetToProfiles();

        if (doctorManager != null)
            doctorManager.RefreshProfiles();
    }

    public string GetCurrentDoctorName()
    {
        return PlayerPrefs.GetString("SelectedDoctorName", "Doctor");
    }

    private static void DisableDynamicLocalization(TextMeshProUGUI label)
    {
        if (label == null)
            return;

        HxtendLocalizedText[] localizedLabels = label.GetComponents<HxtendLocalizedText>();
        for (int i = 0; i < localizedLabels.Length; i++)
        {
            if (localizedLabels[i] != null)
                localizedLabels[i].DisableLocalization();
        }
    }

    private void SetAdditionalRestObjects(bool active)
    {
        if (additionalRestOfSceneObjects == null)
            return;

        for (int i = 0; i < additionalRestOfSceneObjects.Length; i++)
        {
            if (additionalRestOfSceneObjects[i] != null)
            {
                if (additionalRestOfSceneObjects[i].GetComponent<HxtendVoiceCommandController>() != null)
                {
                    additionalRestOfSceneObjects[i].SetActive(true);
                    continue;
                }

                additionalRestOfSceneObjects[i].SetActive(active);
            }
        }
    }

    private void EnsureAppVoiceRecognition()
    {
        if (voiceCommandController == null)
            voiceCommandController = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (voiceCommandController == null)
            voiceCommandController = HxtendVoiceCommandController.EnsureActiveAndListening();

        if (voiceCommandController == null)
            return;

        voiceCommandController.gameObject.SetActive(true);
        voiceCommandController.EnsureRuntimeListening(true);
    }

    private static string CleanDoctorNameForSpeech(string doctorName)
    {
        if (string.IsNullOrWhiteSpace(doctorName))
            return "Doctor";

        string clean = doctorName.Trim();
        if (clean.StartsWith("Dr. ", System.StringComparison.OrdinalIgnoreCase))
            clean = clean.Substring(4).Trim();
        else if (clean.StartsWith("Dr ", System.StringComparison.OrdinalIgnoreCase))
            clean = clean.Substring(3).Trim();

        return string.IsNullOrWhiteSpace(clean) ? "Doctor" : clean;
    }

    public void ResetHandTrackingTutorial()
    {
        EnsureHandTrackingTutorial();
        handTrackingTutorial?.ResetTutorialProgress();
    }

    private void EnsureHandTrackingTutorial()
    {
        if (handTrackingTutorial != null)
            return;

        handTrackingTutorial = GetComponent<HxtendHandTrackingTutorial>();
        if (handTrackingTutorial == null)
            handTrackingTutorial = gameObject.AddComponent<HxtendHandTrackingTutorial>();
    }
}
