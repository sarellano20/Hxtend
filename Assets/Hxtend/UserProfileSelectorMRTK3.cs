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
    public float dashboardLanguagePollSeconds = 3f;

    [Header("Split Scene Runtime")]
    [SerializeField] private bool loadRuntimeSceneAfterWelcome = true;
    [SerializeField] private string runtimeSceneName = "HxtendXR_Runtime";
    [SerializeField] private bool preferRuntimeMonitorApi = true;
    [SerializeField] private bool loadRuntimeSceneSingle = true;

    [Header("Timing")]
    public float welcomeDuration = 3f;
    public float languageSelectionDelay = 4f;

    [Header("Quest Pro Panel Placement")]
    [SerializeField] private bool placeStartupPanelsInFrontOfCamera = true;
    [SerializeField] private float startupPanelDistanceFromCamera = 1.78f;
    [SerializeField] private float startupPanelVerticalOffset = 0f;
    [SerializeField] private int startupPanelSettleFrames = 12;

    private Coroutine welcomeRoutine;
    private Coroutine loadingRoutine;
    private Coroutine languageRoutine;
    private Coroutine dashboardLanguageRoutine;
    private Coroutine startupPanelPlacementRoutine;
    private bool? tutorialReplayChoice;
    private bool selectingLanguage;
    private bool runtimeSceneLoaded;
    private HxtendVoiceCommandController voiceCommandController;

    public bool IsExperienceActive => restOfScene != null && restOfScene.activeInHierarchy;

    private void Start()
    {
        if (voicePrompts == null)
            voicePrompts = FindObjectOfType<HxtendVoicePromptPlayer>(true);

        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        EnsureQrPairingClient();
        EnsureAppVoiceRecognition();
        EnsureHandTrackingTutorial();
        dashboardLanguageRoutine = StartCoroutine(DashboardLanguageSyncLoop());
        monitorApi?.SetExperienceActive(false);
        voicePrompts?.PlayStartupPrompt();

        if (playInitialLoading)
        {
            loadingRoutine = StartCoroutine(InitialLoadingSequence());
        }
        else
        {
            InitializeScene(true);
        }

        RestartStartupPanelPlacement();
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

        if (showProfiles)
            RestartStartupPanelPlacement();
    }

    private IEnumerator InitialLoadingSequence()
    {
        InitializeScene(false);

        if (initialLoadingPanel != null)
        {
            initialLoadingPanel.SetActive(true);
            RestartStartupPanelPlacement();
        }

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

        if (languageSelectionPanel != null)
        {
            EnsurePortugueseLanguageButton();
            languageSelectionPanel.SetActive(true);
            EnsurePortugueseLanguageButton();
            RestartStartupPanelPlacement();
        }
        else if (profileSelectionPanel != null)
        {
            profileSelectionPanel.SetActive(true);
            RestartStartupPanelPlacement();
            voicePrompts?.PlaySelectProfilePrompt();
        }

        languageManager?.RefreshAllText();

        loadingRoutine = null;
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
        RestartStartupPanelPlacement();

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

    private void EnsurePortugueseLanguageButton()
    {
        if (languageSelectionPanel == null)
            return;

        HxtendLanguageOptionButton[] options = languageSelectionPanel.GetComponentsInChildren<HxtendLanguageOptionButton>(true);
        HxtendLanguageOptionButton chineseOption = null;
        Transform buttonParent = languageSelectionPanel.transform;

        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] == null)
                continue;

            if (options[i].name.Contains("PortugueseLanguageButton"))
            {
                options[i].gameObject.SetActive(true);
                options[i].Configure(HxtendLanguageCode.Portuguese, this);
                SetButtonLabel(options[i].GetComponent<Button>(), "Portuguese");
                LayoutLanguageButtons(buttonParent);
                return;
            }

            if (options[i].name.Contains("EnglishLanguageButton"))
                buttonParent = options[i].transform.parent;

            if (options[i].name.Contains("ChineseLanguageButton"))
                chineseOption = options[i];
        }

        if (chineseOption != null)
        {
            chineseOption.name = "PortugueseLanguageButton";
            chineseOption.gameObject.SetActive(true);
            chineseOption.Configure(HxtendLanguageCode.Portuguese, this);
            SetButtonLabel(chineseOption.GetComponent<Button>(), "Portuguese");
            LayoutLanguageButtons(buttonParent);
            return;
        }

        Button portugueseButton = CreateRuntimeButton(buttonParent, "PortugueseLanguageButton", "Portuguese", new Vector2(0f, -216f), () => SelectLanguage(HxtendLanguageCode.Portuguese));
        HxtendLanguageOptionButton option = portugueseButton.gameObject.AddComponent<HxtendLanguageOptionButton>();
        option.Configure(HxtendLanguageCode.Portuguese, this);
        LayoutLanguageButtons(buttonParent);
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
            "PortugueseLanguageButton"
        };

        string[] labels =
        {
            "English",
            "Spanish",
            "German",
            "Italian",
            "French",
            "Russian",
            "Portuguese"
        };

        float startY = 198f;
        float gap = 64f;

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
                rect.anchoredPosition = new Vector2(0f, startY - gap * i);
                rect.sizeDelta = new Vector2(Mathf.Max(360f, rect.sizeDelta.x), 50f);
            }

            SetButtonLabel(child.GetComponent<Button>(), labels[i]);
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
            RestartStartupPanelPlacement();
        }

        Canvas.ForceUpdateCanvases();
        languageManager?.SetLanguage(language);

        if (languageLoadingText != null && languageManager != null)
            languageLoadingText.text = languageManager.Translate("Setting language") + "\n" + languageManager.Translate("Preparing voice and resources...");

        ConfigureLanguageProgressBar();

        if (syncLanguageToDashboard)
            yield return StartCoroutine(PushLanguageToDashboard(language));

        yield return new WaitForSeconds(Mathf.Max(0.05f, languageSelectionDelay));

        if (languageLoadingPanel != null)
            languageLoadingPanel.SetActive(false);

        yield return StartCoroutine(RunPostLogoTutorialFlow());

        if (profileSelectionPanel != null)
        {
            profileSelectionPanel.SetActive(true);
            RestartStartupPanelPlacement();
        }

        voicePrompts?.PlaySelectProfilePrompt();
        selectingLanguage = false;
        languageRoutine = null;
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
        while (true)
        {
            if (!selectingLanguage && syncLanguageToDashboard)
                yield return StartCoroutine(PullLanguageFromDashboard());

            yield return new WaitForSeconds(Mathf.Max(1f, dashboardLanguagePollSeconds));
        }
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
            if (state != null && !string.IsNullOrWhiteSpace(state.language))
                languageManager.SetLanguageFromCode(state.language);
        }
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
        {
            welcomePanel.SetActive(true);
            RestartStartupPanelPlacement();
        }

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
                voicePrompts = FindObjectOfType<HxtendVoicePromptPlayer>(true);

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
        {
            profileSelectionPanel.SetActive(true);
            RestartStartupPanelPlacement();
        }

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

    private void RestartStartupPanelPlacement()
    {
        if (!placeStartupPanelsInFrontOfCamera)
            return;

        PlaceStartupPanelsInFrontOfCamera();

        if (!isActiveAndEnabled)
            return;

        if (startupPanelPlacementRoutine != null)
            StopCoroutine(startupPanelPlacementRoutine);

        startupPanelPlacementRoutine = StartCoroutine(StartupPanelPlacementSettleRoutine());
    }

    private IEnumerator StartupPanelPlacementSettleRoutine()
    {
        int frames = Mathf.Max(1, startupPanelSettleFrames);
        for (int i = 0; i < frames; i++)
        {
            PlaceStartupPanelsInFrontOfCamera();
            yield return null;
        }

        startupPanelPlacementRoutine = null;
    }

    private void PlaceStartupPanelsInFrontOfCamera()
    {
        if (!placeStartupPanelsInFrontOfCamera)
            return;

        Transform root = ResolveStartupPanelRoot();
        Transform camera = ResolveStartupCamera();
        if (root == null || camera == null)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(camera.rotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        root.position = camera.position + forward * Mathf.Max(0.5f, startupPanelDistanceFromCamera) + Vector3.up * startupPanelVerticalOffset;
        root.rotation = Quaternion.LookRotation(forward, Vector3.up);

        Canvas canvas = root.GetComponent<Canvas>();
        if (canvas != null)
        {
            Camera unityCamera = camera.GetComponent<Camera>() != null ? camera.GetComponent<Camera>() : Camera.main;
            if (unityCamera != null)
                canvas.worldCamera = unityCamera;
        }
    }

    private Transform ResolveStartupPanelRoot()
    {
        GameObject seed = ResolveVisibleStartupPanel();
        if (seed == null)
            seed = initialLoadingPanel != null ? initialLoadingPanel :
                languageSelectionPanel != null ? languageSelectionPanel :
                languageLoadingPanel != null ? languageLoadingPanel :
                tutorialReplayPromptPanel != null ? tutorialReplayPromptPanel :
                profileSelectionPanel != null ? profileSelectionPanel :
                welcomePanel;

        if (seed == null)
            return null;

        Canvas canvas = seed.GetComponentInParent<Canvas>(true);
        if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
            return canvas.transform;

        return seed.transform.parent != null ? seed.transform.parent : seed.transform;
    }

    private GameObject ResolveVisibleStartupPanel()
    {
        if (initialLoadingPanel != null && initialLoadingPanel.activeInHierarchy)
            return initialLoadingPanel;
        if (languageSelectionPanel != null && languageSelectionPanel.activeInHierarchy)
            return languageSelectionPanel;
        if (languageLoadingPanel != null && languageLoadingPanel.activeInHierarchy)
            return languageLoadingPanel;
        if (tutorialReplayPromptPanel != null && tutorialReplayPromptPanel.activeInHierarchy)
            return tutorialReplayPromptPanel;
        if (profileSelectionPanel != null && profileSelectionPanel.activeInHierarchy)
            return profileSelectionPanel;
        if (welcomePanel != null && welcomePanel.activeInHierarchy)
            return welcomePanel;

        return null;
    }

    private static Transform ResolveStartupCamera()
    {
        if (Camera.main != null)
            return Camera.main.transform;

        Camera[] cameras = FindObjectsOfType<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].enabled)
                return cameras[i].transform;
        }

        return cameras.Length > 0 && cameras[0] != null ? cameras[0].transform : null;
    }

    private void EnsureAppVoiceRecognition()
    {
        if (voiceCommandController == null)
            voiceCommandController = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (voiceCommandController == null)
            return;

        voiceCommandController.gameObject.SetActive(true);
        voiceCommandController.ResumeRecognition();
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
