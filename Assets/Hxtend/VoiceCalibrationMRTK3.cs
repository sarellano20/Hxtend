using System.Collections;
using System.Collections.Generic;
using System.IO;
using Recognissimo;
using Recognissimo.Components;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
public class VoiceCalibrationMRTK3 : MonoBehaviour
{
    [Header("SCENE ROOTS")]
    [SerializeField] private GameObject profileRoot;
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private GameObject calibrationRoot;

    [Tooltip("Otros roots de escena que quieras ocultar durante la calibración.")]
    [SerializeField] private List<GameObject> extraRootsToHide = new List<GameObject>();

    [Header("TMP Text")]
    [SerializeField] private TMP_Text uiText;

    [Header("Loader opcional")]
    [SerializeField] private GameObject loader;

    [Header("Recognissimo")]
    [SerializeField] private HxtendVoiceCommandController appVoiceCommands;
    [SerializeField] private StreamingAssetsLanguageModelProvider languageModelProvider;
    [SerializeField] private MicrophoneSpeechSource microphoneSpeechSource;
    [SerializeField] private VoiceControl calibrationVoiceControl;
    [SerializeField] private HxtendLanguageManager languageManager;
    [SerializeField] private bool useRecognissimo = true;
    [SerializeField] private bool pauseAppVoiceCommands = true;
    [SerializeField] private bool forceRecalibrationOnPress = false;

    [Header("Canvas opcional")]
    [SerializeField] private Canvas calibrationCanvas;
    [SerializeField] private bool forceTopSorting = true;
    [SerializeField] private int topSortingOrder = 30000;

    [Header("MRTK3 / XR Placement")]
    [SerializeField] private bool placeInFrontOfCamera = true;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float distanceFromCamera = 1.7f;
    [SerializeField] private float verticalOffset = -0.06f;
    [SerializeField] private bool faceCameraYawOnly = true;

    [Header("Calibration Words")]
    [SerializeField] private string[] calibrationWords = new string[]
    {
        "MONITOR ONE",
        "UP",
        "STOP"
    };

    [Header("Timing")]
    [SerializeField] private float alreadyDoneSeconds = 2.5f;
    [SerializeField] private float postCompleteSeconds = 2.5f;
    [SerializeField] private float readyPauseSeconds = 0.55f;

    [Header("Reset Calibration")]
    [SerializeField] private bool autoStartAfterReset = false;
    [SerializeField] private bool resetCalibrationInInspector = false;

    [Header("Text Animation")]
    [SerializeField] private float textAnimDuration = 0.22f;
    [SerializeField] private float textStartScale = 0.92f;
    [SerializeField] private float textEndScale = 1.00f;

    private int currentStep = 0;
    private bool isCalibrating = false;
    private bool isShowingResult = false;
    private bool isAcceptingWord = false;
    private bool microphoneStarted = false;
    private bool calibrationPlaced = false;
    private bool languageValidationMode = false;

    private readonly Dictionary<GameObject, bool> previousActiveStates = new Dictionary<GameObject, bool>();

    private readonly List<Renderer> disabledRenderers = new List<Renderer>();
    private readonly List<Canvas> disabledCanvases = new List<Canvas>();
    private readonly List<Light> disabledLights = new List<Light>();
    private readonly List<ParticleSystem> pausedParticles = new List<ParticleSystem>();
    private readonly Dictionary<CanvasGroup, float> canvasGroupAlpha = new Dictionary<CanvasGroup, float>();

    private Coroutine textAnimRoutine;
    private Coroutine calibrationRestartRoutine;
    private Vector3 uiTextBaseScale;
    private Color uiTextBaseColor;

    private const string C_TITLE = "#EAF0FF";
    private const string C_MUTED = "#9AA7C7";
    private const string C_LINE = "#2A3357";
    private const string C_ACCENT = "#6AA7FF";
    private const string C_WORD = "#7CFFB2";
    private const string C_OK = "#4CFF95";
    private const string C_WARN = "#FFCC66";

    public bool IsConfigured => calibrationRoot != null && uiText != null;
    public bool IsRunning => isCalibrating || isShowingResult;

    public static VoiceCalibrationMRTK3 CreateRuntimeCalibration(GameObject menuBarRoot = null)
    {
        VoiceCalibrationMRTK3 existing = FindObjectOfType<VoiceCalibrationMRTK3>(true);
        if (existing != null && existing.IsConfigured)
            return existing;

        Camera camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();

        GameObject panel = new GameObject("VoiceCalibrationPanel", typeof(RectTransform));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(820f, 520f);
        panel.transform.localScale = Vector3.one * 0.00095f;

        Canvas canvas = panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30000;
        panel.AddComponent<GraphicRaycaster>();
        panel.AddComponent<TrackedDeviceGraphicRaycaster>();

        Image background = panel.AddComponent<Image>();
        background.color = new Color32(2, 12, 16, 238);

        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color32(92, 236, 248, 58);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        CreateRuntimeLine(panel.transform, "CalibrationTopAccent", new Vector2(0f, 234f), new Vector2(520f, 2f), new Color32(90, 236, 248, 118));
        CreateRuntimeLine(panel.transform, "CalibrationBottomAccent", new Vector2(0f, -232f), new Vector2(330f, 2f), new Color32(90, 236, 248, 70));
        CreateRuntimeLine(panel.transform, "CalibrationLeftGuide", new Vector2(-372f, 0f), new Vector2(2f, 330f), new Color32(90, 236, 248, 38));
        CreateRuntimeLine(panel.transform, "CalibrationRightGuide", new Vector2(372f, 0f), new Vector2(2f, 330f), new Color32(90, 236, 248, 38));

        TMP_Text text = CreateRuntimeText(panel.transform, "VoiceCalibrationText", new Vector2(0f, 12f), new Vector2(720f, 398f));
        GameObject loader = CreateRuntimeVoiceListeningIndicator(panel.transform, "VoiceCalibrationListeningLoader", new Vector2(0f, -194f));
        loader.SetActive(false);
        panel.SetActive(false);

        GameObject recognizer = new GameObject("HxtendVoiceCalibrationRecognizer");
        StreamingAssetsLanguageModelProvider provider = recognizer.AddComponent<StreamingAssetsLanguageModelProvider>();
        provider.language = SystemLanguage.English;
        provider.languageModels = CreateRuntimeLanguageModels();
        MicrophoneSpeechSource microphone = recognizer.AddComponent<MicrophoneSpeechSource>();
        VoiceControl voiceControl = recognizer.AddComponent<VoiceControl>();
        voiceControl.LanguageModelProvider = provider;
        voiceControl.SpeechSource = microphone;
        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;

        VoiceCalibrationMRTK3 calibration = recognizer.AddComponent<VoiceCalibrationMRTK3>();
        calibration.profileRoot = GameObject.Find("ProfileSelectionPanel");
        calibration.contentRoot = GameObject.Find("HxtendAppRoot");
        calibration.calibrationRoot = panel;
        calibration.uiText = text;
        calibration.loader = loader;
        calibration.calibrationCanvas = canvas;
        calibration.cameraTransform = camera != null ? camera.transform : null;
        calibration.appVoiceCommands = FindObjectOfType<HxtendVoiceCommandController>(true);
        calibration.languageModelProvider = provider;
        calibration.microphoneSpeechSource = microphone;
        calibration.calibrationVoiceControl = voiceControl;
        calibration.languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>(true);
        calibration.distanceFromCamera = 1.7f;
        calibration.verticalOffset = -0.06f;
        calibration.readyPauseSeconds = 0.48f;
        calibration.alreadyDoneSeconds = 1.35f;
        calibration.postCompleteSeconds = 1.55f;
        calibration.forceRecalibrationOnPress = false;

        if (menuBarRoot != null)
            calibration.extraRootsToHide.Add(menuBarRoot);

        return calibration;
    }

    private string CacheFilePath
    {
        get
        {
            return Path.Combine(
                Application.persistentDataPath,
                "voice_calibration_mrtk3_done.flag"
            );
        }
    }

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        if (appVoiceCommands == null)
            appVoiceCommands = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (languageModelProvider == null)
            languageModelProvider = GetComponent<StreamingAssetsLanguageModelProvider>();

        if (microphoneSpeechSource == null)
            microphoneSpeechSource = GetComponent<MicrophoneSpeechSource>();

        if (calibrationVoiceControl == null)
            calibrationVoiceControl = GetComponent<VoiceControl>();
    }

    private void OnValidate()
    {
        ApplyXrealCalibrationDefaults();

        if (resetCalibrationInInspector)
        {
            resetCalibrationInInspector = false;
            ResetCalibration();
        }

        if (!Application.isPlaying)
            ConfigureCalibrationInspectorCommands();
    }

    private void OnEnable()
    {
        ApplyXrealCalibrationDefaults();

        if (!Application.isPlaying)
            ConfigureCalibrationInspectorCommands();
    }

    private void ApplyXrealCalibrationDefaults()
    {
        forceRecalibrationOnPress = languageValidationMode;
        distanceFromCamera = 1.7f;
        verticalOffset = -0.06f;
    }

    private void Start()
    {
        if (calibrationRoot != null && !isCalibrating && !isShowingResult)
            calibrationRoot.SetActive(false);

        if (uiText != null && !isCalibrating && !isShowingResult)
        {
            uiText.gameObject.SetActive(false);
            uiTextBaseScale = uiText.transform.localScale;
            uiTextBaseColor = uiText.color;
        }

        if (loader != null && !isCalibrating && !isShowingResult)
            loader.SetActive(false);

        if (calibrationCanvas == null && calibrationRoot != null)
            calibrationCanvas = calibrationRoot.GetComponentInChildren<Canvas>(true);

        RefreshWordsForCurrentLanguage();
        ValidateWords();
    }

    private void Update()
    {
        if (!Application.isPlaying || !isCalibrating || isShowingResult || calibrationVoiceControl == null)
            return;

        if (calibrationVoiceControl.State != SpeechProcessorState.Processing)
            return;

        bool isRecording = IsCalibrationMicrophoneRecording();
        if (isRecording == microphoneStarted)
            return;

        microphoneStarted = isRecording;
        SetLoader(true);

        if (isAcceptingWord)
            return;

        if (microphoneStarted)
            ShowCurrentStep();
        else
            ShowStartingMicrophone();
    }

    // =========================================================
    // MRTK3 BUTTONS / EVENTS
    // =========================================================

    public void StartCalibration()
    {
        if (calibrationRoot == null || uiText == null)
        {
            Debug.LogError("[VoiceCalibrationMRTK3] Asigna calibrationRoot y uiText.");
            return;
        }

        if (isCalibrating || isShowingResult)
            return;

        ApplyXrealCalibrationDefaults();
        StopAllCoroutines();

        if (textAnimRoutine != null)
            StopCoroutine(textAnimRoutine);

        textAnimRoutine = null;

        RefreshWordsForCurrentLanguage();
        ValidateWords();

        if (appVoiceCommands == null)
            appVoiceCommands = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (!languageValidationMode && !forceRecalibrationOnPress && IsCalibrated())
        {
            SaveSceneState();
            HideSceneForCalibration();
            calibrationPlaced = false;
            EnsureCalibrationVisible();
            isShowingResult = true;
            SetLoader(false);
            StartCoroutine(ShowAlreadyDoneAndReturn());
            appVoiceCommands?.ResumeRecognition();
            return;
        }

        if (pauseAppVoiceCommands)
            appVoiceCommands?.PauseRecognition();

        SaveSceneState();
        HideSceneForCalibration();
        calibrationPlaced = false;
        EnsureCalibrationVisible();

        currentStep = 0;
        isCalibrating = true;
        isShowingResult = false;
        isAcceptingWord = false;
        microphoneStarted = false;

        SetLoader(true);
        ShowStartingMicrophone();
        StartCalibrationRecognition();
    }

    public void StartLanguageCalibration()
    {
        languageValidationMode = true;
        forceRecalibrationOnPress = true;
        StartCalibration();
    }

    public void CancelCalibration()
    {
        if (isShowingResult)
            return;

        ReturnToScene();
    }

    [ContextMenu("Reset Voice Calibration")]
    public void ResetCalibration()
    {
        StopAllCoroutines();

        if (textAnimRoutine != null)
            StopCoroutine(textAnimRoutine);

        textAnimRoutine = null;

        isCalibrating = false;
        isShowingResult = false;
        isAcceptingWord = false;
        languageValidationMode = false;
        calibrationPlaced = false;
        currentStep = 0;

        StopCalibrationRecognition();

        if (calibrationRoot != null)
            calibrationRoot.SetActive(false);

        if (uiText != null)
            uiText.gameObject.SetActive(false);

        SetLoader(false);
        RestoreHiddenVisuals();
        RestoreSceneState();
        appVoiceCommands?.ResumeRecognition();

        try
        {
            if (File.Exists(CacheFilePath))
                File.Delete(CacheFilePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] No se pudo borrar la calibración: " + e.Message);
        }

        if (autoStartAfterReset)
            StartCalibration();
    }

    // =========================================================
    // VOICE CALLBACKS
    // Conecta estos métodos desde Recognissimo, Wit.ai, botones MRTK3, etc.
    // =========================================================

    public void OnTestSpoken()
    {
        ProcessSpokenWord("TEST");
    }

    public void OnMonitorSpoken()
    {
        ProcessSpokenWord("MONITOR");
    }

    public void OnFiveSpoken()
    {
        ProcessSpokenWord("FIVE");
    }

    public void OnReadySpoken()
    {
        ProcessSpokenWord("READY");
    }

    public void OnWord1Spoken()
    {
        ProcessCurrentExpectedWord(0);
    }

    public void OnWord2Spoken()
    {
        ProcessCurrentExpectedWord(1);
    }

    public void OnWord3Spoken()
    {
        ProcessCurrentExpectedWord(2);
    }

    public void OnWord4Spoken()
    {
        ProcessCurrentExpectedWord(3);
    }

    public void OnWord5Spoken()
    {
        ProcessCurrentExpectedWord(4);
    }

    public void ProcessSpokenWord(string spokenWord)
    {
        if (!isCalibrating || isShowingResult || isAcceptingWord)
            return;

        if (calibrationWords == null || calibrationWords.Length == 0)
            return;

        string expected = calibrationWords[currentStep].Trim();
        string spoken = spokenWord.Trim();

        if (string.Equals(spoken, expected, System.StringComparison.OrdinalIgnoreCase))
        {
            StartCoroutine(AcceptWordAndContinue(expected));
        }
        else
        {
            WrongOrder(spoken);
        }
    }

    private void ProcessCurrentExpectedWord(int wordIndex)
    {
        if (calibrationWords == null)
            return;

        if (wordIndex < 0 || wordIndex >= calibrationWords.Length)
            return;

        ProcessSpokenWord(calibrationWords[wordIndex]);
    }

    private IEnumerator AcceptWordAndContinue(string acceptedWord)
    {
        isAcceptingWord = true;
        EnsureCalibrationVisible();
        SetLoader(false);
        SetTextAnimated(BuildReadyStep(currentStep + 1, calibrationWords.Length, acceptedWord), true);

        yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, readyPauseSeconds));

        currentStep++;
        isAcceptingWord = false;

        if (currentStep >= calibrationWords.Length)
        {
            isCalibrating = false;
            isShowingResult = true;
            StopCalibrationRecognition();
            StartCoroutine(CompleteCalibration());
        }
        else
        {
            SetLoader(true);
            EnsureCalibrationVisible();
            ShowCurrentStep();
        }
    }

    private void StartCalibrationRecognition()
    {
        if (!useRecognissimo || calibrationVoiceControl == null || languageModelProvider == null || microphoneSpeechSource == null)
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo calibration is missing VoiceControl, provider, or speech source.");
            return;
        }

        gameObject.SetActive(true);
        calibrationVoiceControl.enabled = true;
        languageModelProvider.enabled = true;
        microphoneSpeechSource.enabled = true;
        microphoneSpeechSource.IsPaused = false;

        ConfigureCalibrationRecognizer();

        if (calibrationRestartRoutine != null)
            StopCoroutine(calibrationRestartRoutine);

        calibrationRestartRoutine = StartCoroutine(RestartCalibrationRecognizerRoutine());
    }

    private void ConfigureCalibrationRecognizer()
    {
        if (calibrationVoiceControl == null || languageModelProvider == null || microphoneSpeechSource == null)
            return;

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance;

        languageModelProvider.language = ResolveRecognissimoLanguage(languageManager != null ? languageManager.ToSystemLanguage() : SystemLanguage.English);
        microphoneSpeechSource.DeviceName = string.Empty;
        microphoneSpeechSource.TimeSensitivity = 0.12f;
        calibrationVoiceControl.LanguageModelProvider = languageModelProvider;
        calibrationVoiceControl.SpeechSource = microphoneSpeechSource;
        calibrationVoiceControl.AsapMode = false;
        calibrationVoiceControl.AutoStart = false;

        List<VoiceControlCommand> commands = new List<VoiceControlCommand>();
        for (int i = 0; i < calibrationWords.Length; i++)
        {
            string capturedWord = calibrationWords[i];
            string phrase = GetCalibrationCommandPhrase(i);
            commands.Add(new VoiceControlCommand(phrase, () => ProcessSpokenWord(capturedWord)));
        }

        calibrationVoiceControl.Commands = commands;
        calibrationVoiceControl.Started.RemoveListener(OnCalibrationStarted);
        calibrationVoiceControl.Finished.RemoveListener(OnCalibrationFinished);
        calibrationVoiceControl.InitializationFailed.RemoveListener(OnCalibrationInitializationFailed);
        calibrationVoiceControl.RuntimeFailed.RemoveListener(OnCalibrationRuntimeFailed);
        calibrationVoiceControl.Started.AddListener(OnCalibrationStarted);
        calibrationVoiceControl.Finished.AddListener(OnCalibrationFinished);
        calibrationVoiceControl.InitializationFailed.AddListener(OnCalibrationInitializationFailed);
        calibrationVoiceControl.RuntimeFailed.AddListener(OnCalibrationRuntimeFailed);
    }

    private void ConfigureCalibrationInspectorCommands()
    {
        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        if (languageModelProvider == null)
            languageModelProvider = GetComponent<StreamingAssetsLanguageModelProvider>();

        if (microphoneSpeechSource == null)
            microphoneSpeechSource = GetComponent<MicrophoneSpeechSource>();

        if (calibrationVoiceControl == null)
            calibrationVoiceControl = GetComponent<VoiceControl>();

        if (languageModelProvider != null)
        {
            languageModelProvider.language = ResolveRecognissimoLanguage(languageManager != null ? languageManager.ToSystemLanguage() : SystemLanguage.English);
            languageModelProvider.languageModels = CreateRuntimeLanguageModels();
        }

        if (microphoneSpeechSource != null)
        {
            microphoneSpeechSource.IsPaused = false;
            microphoneSpeechSource.DeviceName = string.Empty;
        }

        if (calibrationVoiceControl == null)
            return;

        calibrationVoiceControl.LanguageModelProvider = languageModelProvider;
        calibrationVoiceControl.SpeechSource = microphoneSpeechSource;
        calibrationVoiceControl.AsapMode = false;
        calibrationVoiceControl.AutoStart = false;

        RefreshWordsForCurrentLanguage();
        ValidateWords();

        List<VoiceControlCommand> commands = new List<VoiceControlCommand>();
        for (int i = 0; i < calibrationWords.Length; i++)
        {
            UnityAction action = GetCalibrationWordAction(i);
            if (action != null)
                commands.Add(CreateInspectorCommand(GetCalibrationCommandPhrase(i), action));
        }

        calibrationVoiceControl.Commands = commands;

#if UNITY_EDITOR
        EditorUtility.SetDirty(calibrationVoiceControl);
        EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private VoiceControlCommand CreateInspectorCommand(string phrase, UnityAction action)
    {
        UnityEvent onSpoken = new UnityEvent();
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEventTools.AddPersistentListener(onSpoken, action);
        else
            onSpoken.AddListener(action);
#else
        onSpoken.AddListener(action);
#endif
        return new VoiceControlCommand(phrase, onSpoken);
    }

    private UnityAction GetCalibrationWordAction(int index)
    {
        switch (index)
        {
            case 0:
                return OnWord1Spoken;
            case 1:
                return OnWord2Spoken;
            case 2:
                return OnWord3Spoken;
            case 3:
                return OnWord4Spoken;
            case 4:
                return OnWord5Spoken;
            default:
                return null;
        }
    }

    private string GetCalibrationCommandPhrase(int index)
    {
        HxtendLanguageCode language = languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageCode.English;

        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                if (index == 0) return "monitor uno|monitor 1";
                if (index == 1) return "arriba";
                if (index == 2) return "detener|stop";
                break;
            case HxtendLanguageCode.German:
                if (index == 0) return "monitor eins|monitor 1";
                if (index == 1) return "hoch";
                if (index == 2) return "stopp|stop";
                break;
            case HxtendLanguageCode.Italian:
                if (index == 0) return "monitor uno|monitor 1";
                if (index == 1) return "su";
                if (index == 2) return "stop";
                break;
            case HxtendLanguageCode.French:
                if (index == 0) return "moniteur un|moniteur 1";
                if (index == 1) return "haut";
                if (index == 2) return "arreter|arrêter|stop";
                break;
            case HxtendLanguageCode.Russian:
                if (index == 0) return "монитор один|монитор 1";
                if (index == 1) return "вверх";
                if (index == 2) return "стоп|stop";
                break;
            case HxtendLanguageCode.Portuguese:
                if (index == 0) return "monitor um|monitor 1";
                if (index == 1) return "cima|para cima";
                if (index == 2) return "parar|stop";
                break;
        }

        if (index == 0) return "monitor one|monitor 1";
        if (index == 1) return "up";
        if (index == 2) return "stop";

        return calibrationWords != null && index >= 0 && index < calibrationWords.Length
            ? calibrationWords[index].ToLowerInvariant()
            : string.Empty;
    }

    private HxtendLanguageCode ActiveLanguage()
    {
        return languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageCode.English;
    }

    private string CalibrationTitle()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Calibrando idioma";
            case HxtendLanguageCode.German: return "Sprache kalibrieren";
            case HxtendLanguageCode.Italian: return "Calibrazione lingua";
            case HxtendLanguageCode.French: return "Calibration de la langue";
            case HxtendLanguageCode.Russian: return "Калибровка языка";
            case HxtendLanguageCode.Portuguese: return "Calibrando idioma";
            case HxtendLanguageCode.Chinese: return "正在校准语言";
            default: return "Calibrating language";
        }
    }

    private IEnumerator RestartCalibrationRecognizerRoutine()
    {
        if (calibrationVoiceControl.State != SpeechProcessorState.Inactive)
            calibrationVoiceControl.StopProcessing();

        yield return null;

        try
        {
            calibrationVoiceControl.LanguageModelProvider = languageModelProvider;
            calibrationVoiceControl.SpeechSource = microphoneSpeechSource;
            calibrationVoiceControl.StartProcessing();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo calibration could not start: " + ex.Message);
            SetTextAnimated(BuildMicrophoneErrorText(), true);
            SetLoader(false);
        }

        calibrationRestartRoutine = null;
    }

    private void StopCalibrationRecognition()
    {
        if (calibrationRestartRoutine != null)
        {
            StopCoroutine(calibrationRestartRoutine);
            calibrationRestartRoutine = null;
        }

        if (calibrationVoiceControl == null)
            return;

        try
        {
            if (calibrationVoiceControl.State != SpeechProcessorState.Inactive)
                calibrationVoiceControl.StopProcessing();

            if (microphoneSpeechSource != null)
            {
                microphoneSpeechSource.IsPaused = true;
                microphoneSpeechSource.enabled = false;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo calibration could not stop: " + ex.Message);
        }
    }

    private void OnCalibrationInitializationFailed(InitializationException exception)
    {
        Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo initialization failed: " + exception.Message);
        SetTextAnimated(BuildMicrophoneErrorText(), true);
        SetLoader(false);
    }

    private void OnCalibrationRuntimeFailed(RuntimeException exception)
    {
        Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo runtime failed: " + exception.Message);
        SetTextAnimated(BuildMicrophoneErrorText(), true);
        SetLoader(false);
    }

    private void OnCalibrationStarted()
    {
        microphoneStarted = IsCalibrationMicrophoneRecording();
        SetLoader(true);

        if (microphoneStarted)
        {
            Debug.Log("[VoiceCalibrationMRTK3] Calibration microphone active.");
            ShowCurrentStep();
        }
        else
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] Recognissimo calibration started, waiting for microphone recording.");
            ShowStartingMicrophone();
        }
    }

    private void OnCalibrationFinished()
    {
        microphoneStarted = false;
    }

    private bool IsCalibrationMicrophoneRecording()
    {
        return microphoneSpeechSource != null &&
               microphoneSpeechSource.enabled &&
               !microphoneSpeechSource.IsPaused &&
               microphoneSpeechSource.IsRecording;
    }

    // =========================================================
    // RESULT FLOWS
    // =========================================================

    private IEnumerator ShowAlreadyDoneAndReturn()
    {
        EnsureCalibrationVisible();

        float t = alreadyDoneSeconds;
        SetTextAnimated(BuildAlreadyDoneText(Mathf.CeilToInt(t)), true);

        while (t > 0f)
        {
            t -= Time.unscaledDeltaTime;
            EnsureCalibrationVisible();

            if (uiText != null)
                uiText.text = BuildAlreadyDoneText(Mathf.CeilToInt(t));

            yield return null;
        }

        ReturnToScene();
    }

    private IEnumerator CompleteCalibration()
    {
        EnsureCalibrationVisible();
        SetLoader(false);
        StopCalibrationRecognition();

        if (!languageValidationMode)
            MarkCalibrated();

        float t = postCompleteSeconds;
        SetTextAnimated(BuildCompletedText(Mathf.CeilToInt(t)), true);

        while (t > 0f)
        {
            t -= Time.unscaledDeltaTime;
            EnsureCalibrationVisible();

            if (uiText != null)
                uiText.text = BuildCompletedText(Mathf.CeilToInt(t));

            yield return null;
        }

        ReturnToScene();
    }

    private void ReturnToScene()
    {
        StopAllCoroutines();
        StopCalibrationRecognition();

        isCalibrating = false;
        isShowingResult = false;
        isAcceptingWord = false;
        languageValidationMode = false;
        calibrationPlaced = false;
        currentStep = 0;

        if (calibrationRoot != null)
            calibrationRoot.SetActive(false);

        if (uiText != null)
            uiText.gameObject.SetActive(false);

        SetLoader(false);

        RestoreHiddenVisuals();
        RestoreSceneState();
        StartCoroutine(ResumeAppVoiceAfterCalibration());
    }

    private IEnumerator ResumeAppVoiceAfterCalibration()
    {
        float timeoutAt = Time.realtimeSinceStartup + 2.0f;

        if (appVoiceCommands == null)
            appVoiceCommands = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (appVoiceCommands != null)
            appVoiceCommands.gameObject.SetActive(true);

        while (appVoiceCommands != null && !appVoiceCommands.isActiveAndEnabled && Time.realtimeSinceStartup < timeoutAt)
            yield return null;

        appVoiceCommands?.ResumeRecognition();

        yield return new WaitForSecondsRealtime(0.5f);
        appVoiceCommands?.ResumeRecognition();
    }

    // =========================================================
    // SCENE STATE
    // =========================================================

    private void SaveSceneState()
    {
        previousActiveStates.Clear();
        RestoreHiddenVisuals();

        SaveActiveState(profileRoot);
        SaveActiveState(contentRoot);

        for (int i = 0; i < extraRootsToHide.Count; i++)
            SaveActiveState(extraRootsToHide[i]);
    }

    private void SaveActiveState(GameObject obj)
    {
        if (obj == null)
            return;

        if (!previousActiveStates.ContainsKey(obj))
            previousActiveStates.Add(obj, obj.activeSelf);
    }

    private void RestoreSceneState()
    {
        foreach (var kv in previousActiveStates)
        {
            if (kv.Key != null)
                kv.Key.SetActive(kv.Value);
        }

        previousActiveStates.Clear();
    }

    private void HideSceneForCalibration()
    {
        HideRoot(profileRoot);
        HideRoot(contentRoot);

        for (int i = 0; i < extraRootsToHide.Count; i++)
            HideRoot(extraRootsToHide[i]);

        HideAllSceneVisualsExceptCalibration();
    }

    private void HideRoot(GameObject root)
    {
        if (root == null)
            return;

        if (calibrationRoot != null && calibrationRoot.transform.IsChildOf(root.transform))
        {
            HideVisualsUnderRoot(root.transform, calibrationRoot.transform);
        }
        else
        {
            root.SetActive(false);
        }
    }

    private void HideAllSceneVisualsExceptCalibration()
    {
        foreach (Renderer r in FindObjectsOfType<Renderer>(true))
        {
            if (r == null || ShouldKeepVisibleDuringCalibration(r.transform))
                continue;

            if (r.enabled)
            {
                r.enabled = false;
                disabledRenderers.Add(r);
            }
        }

        foreach (Canvas c in FindObjectsOfType<Canvas>(true))
        {
            if (c == null || ShouldKeepVisibleDuringCalibration(c.transform))
                continue;

            if (c.enabled)
            {
                c.enabled = false;
                disabledCanvases.Add(c);
            }
        }

        foreach (CanvasGroup g in FindObjectsOfType<CanvasGroup>(true))
        {
            if (g == null || ShouldKeepVisibleDuringCalibration(g.transform))
                continue;

            if (!canvasGroupAlpha.ContainsKey(g))
            {
                canvasGroupAlpha.Add(g, g.alpha);
                g.alpha = 0f;
            }
        }

        foreach (Light l in FindObjectsOfType<Light>(true))
        {
            if (l == null || ShouldKeepVisibleDuringCalibration(l.transform))
                continue;

            if (l.enabled)
            {
                l.enabled = false;
                disabledLights.Add(l);
            }
        }

        foreach (ParticleSystem p in FindObjectsOfType<ParticleSystem>(true))
        {
            if (p == null || ShouldKeepVisibleDuringCalibration(p.transform))
                continue;

            if (p.isPlaying)
            {
                p.Pause(true);
                pausedParticles.Add(p);
            }
        }
    }

    private bool ShouldKeepVisibleDuringCalibration(Transform candidate)
    {
        if (candidate == null)
            return false;

        if (calibrationRoot != null && candidate.IsChildOf(calibrationRoot.transform))
            return true;

        if (candidate.IsChildOf(transform))
            return true;

        return false;
    }

    // =========================================================
    // MRTK3 / XR VISIBILITY
    // =========================================================

    private void EnsureCalibrationVisible()
    {
        if (calibrationRoot != null && !calibrationRoot.activeSelf)
            calibrationRoot.SetActive(true);

        if (calibrationRoot != null)
            calibrationRoot.transform.localScale = Vector3.one * 0.00095f;

        if (uiText != null)
        {
            if (!uiText.gameObject.activeSelf)
                uiText.gameObject.SetActive(true);

            uiText.enabled = true;
        }

        ApplyTopSorting();

        if (placeInFrontOfCamera)
            PlaceCalibrationInFrontOfCamera();
    }

    private void ApplyTopSorting()
    {
        if (!forceTopSorting)
            return;

        if (calibrationCanvas == null && calibrationRoot != null)
            calibrationCanvas = calibrationRoot.GetComponentInChildren<Canvas>(true);

        if (calibrationCanvas != null)
        {
            calibrationCanvas.enabled = true;
            calibrationCanvas.overrideSorting = true;
            calibrationCanvas.sortingOrder = topSortingOrder;
        }
    }

    private void PlaceCalibrationInFrontOfCamera()
    {
        if (cameraTransform == null || calibrationRoot == null || calibrationPlaced)
            return;

        Vector3 forward = cameraTransform.forward;

        if (faceCameraYawOnly)
        {
            forward.y = 0f;

            if (forward.sqrMagnitude < 0.001f)
                forward = cameraTransform.forward;

            forward.Normalize();
        }

        Vector3 targetPos =
            cameraTransform.position +
            forward * distanceFromCamera +
            Vector3.up * verticalOffset;

        calibrationRoot.transform.position = targetPos;

        Vector3 lookDir = cameraTransform.position - calibrationRoot.transform.position;

        if (faceCameraYawOnly)
            lookDir.y = 0f;

        if (lookDir.sqrMagnitude > 0.001f)
        {
            calibrationRoot.transform.rotation =
                Quaternion.LookRotation(-lookDir.normalized, Vector3.up);
        }

        calibrationPlaced = true;
    }

    private void SetLoader(bool enabled)
    {
        if (loader == null)
            return;

        EnsureVoiceListeningIndicator();
        loader.SetActive(enabled);

        HxtendVoiceListeningIndicator indicator = loader.GetComponent<HxtendVoiceListeningIndicator>();
        if (indicator != null)
            indicator.SetListening(enabled && microphoneStarted);
    }

    // =========================================================
    // TEXT
    // =========================================================

    private void ShowCurrentStep()
    {
        string word = calibrationWords[currentStep];
        string stepLabel = StepLabel(currentStep + 1, calibrationWords.Length);

        SetTextAnimated(BuildStep(stepLabel, word), true);
    }

    private void ShowStartingMicrophone()
    {
        SetTextAnimated(BuildStartingMicrophoneText(), true);
    }

    private void WrongOrder(string spoken)
    {
        EnsureCalibrationVisible();
        SetLoader(true);

        string expected = calibrationWords[currentStep];

        string msg =
            "<align=center>" +
            "<size=42><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=18><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=22><color=" + C_MUTED + ">" + YouSaidText() + ":</color> <b><color=" + C_WARN + ">" + spoken + "</color></b></size>\n" +
            "<size=22><color=" + C_MUTED + ">" + ExpectedText() + ":</color> <b><color=" + C_WORD + ">" + expected + "</color></b></size>\n\n" +
            "<size=56><b><color=" + C_WORD + ">" + expected + "</color></b></size>\n" +
            "<size=18><color=" + C_MUTED + ">" + SayExpectedText() + "</color></size>" +
            "</align>";

        SetTextAnimated(msg, true);
    }

    private void SetTextAnimated(string text, bool animate)
    {
        if (uiText == null)
            return;

        EnsureCalibrationVisible();

        uiText.text = text;

        if (!animate)
            return;

        if (textAnimRoutine != null)
            StopCoroutine(textAnimRoutine);

        textAnimRoutine = StartCoroutine(AnimateTextPop());
    }

    private IEnumerator AnimateTextPop()
    {
        if (uiText == null)
            yield break;

        if (uiTextBaseScale == Vector3.zero)
            uiTextBaseScale = uiText.transform.localScale;

        if (uiTextBaseColor.a <= 0.001f)
            uiTextBaseColor = Color.white;

        float dur = Mathf.Max(0.05f, textAnimDuration);
        float t = 0f;

        Vector3 startScale = uiTextBaseScale * textStartScale;
        Vector3 endScale = uiTextBaseScale * textEndScale;

        Color c = uiTextBaseColor;
        c.a = 0f;

        uiText.color = c;
        uiText.transform.localScale = startScale;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;

            float x = Mathf.Clamp01(t / dur);
            float eased = EaseOutCubic(x);

            Color cc = uiTextBaseColor;
            cc.a = Mathf.Lerp(0f, 1f, eased);

            uiText.color = cc;
            uiText.transform.localScale = Vector3.LerpUnclamped(startScale, endScale, eased);

            yield return null;
        }

        Color finalColor = uiTextBaseColor;
        finalColor.a = 1f;

        uiText.color = finalColor;
        uiText.transform.localScale = endScale;

        textAnimRoutine = null;
    }

    private float EaseOutCubic(float x)
    {
        x = Mathf.Clamp01(x);
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }

    private string StepLabel(int step, int total)
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Paso " + step + " de " + total;
            case HxtendLanguageCode.German: return "Schritt " + step + " von " + total;
            case HxtendLanguageCode.Italian: return "Passo " + step + " di " + total;
            case HxtendLanguageCode.French: return "Étape " + step + " sur " + total;
            case HxtendLanguageCode.Russian: return "Шаг " + step + " из " + total;
            case HxtendLanguageCode.Portuguese: return "Passo " + step + " de " + total;
            case HxtendLanguageCode.Chinese: return "第 " + step + " 步，共 " + total + " 步";
            default: return "Step " + step + " of " + total;
        }
    }

    private string MicrophoneActiveText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Micrófono activo";
            case HxtendLanguageCode.German: return "Mikrofon aktiv";
            case HxtendLanguageCode.Italian: return "Microfono attivo";
            case HxtendLanguageCode.French: return "Microphone actif";
            case HxtendLanguageCode.Russian: return "Микрофон активен";
            case HxtendLanguageCode.Portuguese: return "Microfone ativo";
            case HxtendLanguageCode.Chinese: return "麦克风已启用";
            default: return "Microphone active";
        }
    }

    private string StartingMicrophoneShortText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Iniciando micrófono";
            case HxtendLanguageCode.German: return "Mikrofon startet";
            case HxtendLanguageCode.Italian: return "Avvio microfono";
            case HxtendLanguageCode.French: return "Démarrage micro";
            case HxtendLanguageCode.Russian: return "Запуск микрофона";
            case HxtendLanguageCode.Portuguese: return "Iniciando microfone";
            case HxtendLanguageCode.Chinese: return "正在启动麦克风";
            default: return "Starting microphone";
        }
    }

    private string StartingMicrophoneText()
    {
        return StartingMicrophoneShortText();
    }

    private string SayWordInstructionText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Di la palabra con voz normal y estable.";
            case HxtendLanguageCode.German: return "Sag das Wort ruhig und gleichmäßig.";
            case HxtendLanguageCode.Italian: return "Pronuncia la parola con voce normale e stabile.";
            case HxtendLanguageCode.French: return "Prononcez le mot d'une voix normale et stable.";
            case HxtendLanguageCode.Russian: return "Произнесите слово обычным ровным голосом.";
            case HxtendLanguageCode.Portuguese: return "Diga a palavra com voz normal e estável.";
            case HxtendLanguageCode.Chinese: return "请用正常、稳定的声音说出这个词。";
            default: return "Say the word in a normal, steady voice.";
        }
    }

    private string LoadingSpeechModelText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Cargando modelo de voz y abriendo entrada de audio.";
            case HxtendLanguageCode.German: return "Sprachmodell wird geladen und Audioeingang geöffnet.";
            case HxtendLanguageCode.Italian: return "Caricamento modello vocale e apertura audio.";
            case HxtendLanguageCode.French: return "Chargement du modèle vocal et ouverture de l'audio.";
            case HxtendLanguageCode.Russian: return "Загрузка голосовой модели и открытие аудиовхода.";
            case HxtendLanguageCode.Portuguese: return "Carregando modelo de voz e abrindo entrada de áudio.";
            case HxtendLanguageCode.Chinese: return "正在加载语音模型并打开音频输入。";
            default: return "Loading speech model and opening audio input.";
        }
    }

    private string AllowMicrophoneText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Permite acceso al micrófono si aparece el aviso.";
            case HxtendLanguageCode.German: return "Bitte Mikrofonzugriff erlauben, falls gefragt.";
            case HxtendLanguageCode.Italian: return "Consenti l'accesso al microfono se richiesto.";
            case HxtendLanguageCode.French: return "Autorisez le microphone si la demande apparaît.";
            case HxtendLanguageCode.Russian: return "Разрешите доступ к микрофону, если появится запрос.";
            case HxtendLanguageCode.Portuguese: return "Permita acesso ao microfone se aparecer o aviso.";
            case HxtendLanguageCode.Chinese: return "如出现提示，请允许麦克风访问。";
            default: return "Please allow microphone access if prompted.";
        }
    }

    private string SampleCapturedText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Muestra capturada";
            case HxtendLanguageCode.German: return "Probe erfasst";
            case HxtendLanguageCode.Italian: return "Campione acquisito";
            case HxtendLanguageCode.French: return "Échantillon capturé";
            case HxtendLanguageCode.Russian: return "Образец принят";
            case HxtendLanguageCode.Portuguese: return "Amostra capturada";
            case HxtendLanguageCode.Chinese: return "样本已捕获";
            default: return "Sample captured";
        }
    }

    private string ReadyNextText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Listo para la siguiente palabra.";
            case HxtendLanguageCode.German: return "Bereit für das nächste Wort.";
            case HxtendLanguageCode.Italian: return "Pronto per la prossima parola.";
            case HxtendLanguageCode.French: return "Prêt pour le mot suivant.";
            case HxtendLanguageCode.Russian: return "Готово к следующему слову.";
            case HxtendLanguageCode.Portuguese: return "Pronto para a próxima palavra.";
            case HxtendLanguageCode.Chinese: return "准备进入下一个词。";
            default: return "Ready for the next word.";
        }
    }

    private string YouSaidText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Dijiste";
            case HxtendLanguageCode.German: return "Gesagt";
            case HxtendLanguageCode.Italian: return "Hai detto";
            case HxtendLanguageCode.French: return "Vous avez dit";
            case HxtendLanguageCode.Russian: return "Вы сказали";
            case HxtendLanguageCode.Portuguese: return "Você disse";
            case HxtendLanguageCode.Chinese: return "你说了";
            default: return "You said";
        }
    }

    private string ExpectedText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Esperado";
            case HxtendLanguageCode.German: return "Erwartet";
            case HxtendLanguageCode.Italian: return "Atteso";
            case HxtendLanguageCode.French: return "Attendu";
            case HxtendLanguageCode.Russian: return "Ожидалось";
            case HxtendLanguageCode.Portuguese: return "Esperado";
            case HxtendLanguageCode.Chinese: return "应为";
            default: return "Expected";
        }
    }

    private string SayExpectedText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Di la palabra esperada para continuar.";
            case HxtendLanguageCode.German: return "Sag das erwartete Wort, um fortzufahren.";
            case HxtendLanguageCode.Italian: return "Pronuncia la parola attesa per continuare.";
            case HxtendLanguageCode.French: return "Prononcez le mot attendu pour continuer.";
            case HxtendLanguageCode.Russian: return "Произнесите нужное слово, чтобы продолжить.";
            case HxtendLanguageCode.Portuguese: return "Diga a palavra esperada para continuar.";
            case HxtendLanguageCode.Chinese: return "请说出指定词以继续。";
            default: return "Please say the expected word to continue.";
        }
    }

    private string WaitingForVoiceText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Esperando voz";
            case HxtendLanguageCode.German: return "Warte auf Stimme";
            case HxtendLanguageCode.Italian: return "In attesa della voce";
            case HxtendLanguageCode.French: return "En attente de la voix";
            case HxtendLanguageCode.Russian: return "Ожидание голоса";
            case HxtendLanguageCode.Portuguese: return "Aguardando voz";
            case HxtendLanguageCode.Chinese: return "等待语音";
            default: return "Waiting for voice";
        }
    }

    private string MicrophonePermissionText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Permiso de micrófono";
            case HxtendLanguageCode.German: return "Mikrofonberechtigung";
            case HxtendLanguageCode.Italian: return "Permesso microfono";
            case HxtendLanguageCode.French: return "Autorisation micro";
            case HxtendLanguageCode.Russian: return "Разрешение микрофона";
            case HxtendLanguageCode.Portuguese: return "Permissão do microfone";
            case HxtendLanguageCode.Chinese: return "麦克风权限";
            default: return "Microphone permission";
        }
    }

    private string WaitingPermissionText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Esperando permiso del sistema.";
            case HxtendLanguageCode.German: return "Warte auf Systemberechtigung.";
            case HxtendLanguageCode.Italian: return "In attesa del permesso di sistema.";
            case HxtendLanguageCode.French: return "En attente de l'autorisation système.";
            case HxtendLanguageCode.Russian: return "Ожидание системного разрешения.";
            case HxtendLanguageCode.Portuguese: return "Aguardando permissão do sistema.";
            case HxtendLanguageCode.Chinese: return "正在等待系统权限。";
            default: return "Waiting for system permission.";
        }
    }

    private string PermissionDeniedText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Permiso denegado";
            case HxtendLanguageCode.German: return "Berechtigung verweigert";
            case HxtendLanguageCode.Italian: return "Permesso negato";
            case HxtendLanguageCode.French: return "Autorisation refusée";
            case HxtendLanguageCode.Russian: return "Разрешение отклонено";
            case HxtendLanguageCode.Portuguese: return "Permissão negada";
            case HxtendLanguageCode.Chinese: return "权限被拒绝";
            default: return "Permission denied";
        }
    }

    private string EnableMicrophoneText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Activa el micrófono para Unity e intenta de nuevo.";
            case HxtendLanguageCode.German: return "Aktiviere das Mikrofon für Unity und versuche es erneut.";
            case HxtendLanguageCode.Italian: return "Abilita il microfono per Unity e riprova.";
            case HxtendLanguageCode.French: return "Activez le micro pour Unity puis réessayez.";
            case HxtendLanguageCode.Russian: return "Включите микрофон для Unity и попробуйте снова.";
            case HxtendLanguageCode.Portuguese: return "Ative o microfone para Unity e tente novamente.";
            case HxtendLanguageCode.Chinese: return "请为 Unity 启用麦克风后重试。";
            default: return "Enable microphone access for Unity and try again.";
        }
    }

    private string MicrophoneUnavailableText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Micrófono no disponible";
            case HxtendLanguageCode.German: return "Mikrofon nicht verfügbar";
            case HxtendLanguageCode.Italian: return "Microfono non disponibile";
            case HxtendLanguageCode.French: return "Micro indisponible";
            case HxtendLanguageCode.Russian: return "Микрофон недоступен";
            case HxtendLanguageCode.Portuguese: return "Microfone indisponível";
            case HxtendLanguageCode.Chinese: return "麦克风不可用";
            default: return "Microphone unavailable";
        }
    }

    private string CheckMicrophoneText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Revisa Recognissimo y los permisos del micrófono, luego intenta de nuevo.";
            case HxtendLanguageCode.German: return "Prüfe Recognissimo und Mikrofonrechte, dann versuche es erneut.";
            case HxtendLanguageCode.Italian: return "Controlla Recognissimo e i permessi del microfono, poi riprova.";
            case HxtendLanguageCode.French: return "Vérifiez Recognissimo et les autorisations micro, puis réessayez.";
            case HxtendLanguageCode.Russian: return "Проверьте Recognissimo и разрешения микрофона, затем повторите.";
            case HxtendLanguageCode.Portuguese: return "Verifique o Recognissimo e as permissões do microfone, depois tente novamente.";
            case HxtendLanguageCode.Chinese: return "请检查 Recognissimo 和麦克风权限，然后重试。";
            default: return "Check Recognissimo and microphone permissions, then try again.";
        }
    }

    private string CalibrationCompletedText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Calibración completada";
            case HxtendLanguageCode.German: return "Kalibrierung abgeschlossen";
            case HxtendLanguageCode.Italian: return "Calibrazione completata";
            case HxtendLanguageCode.French: return "Calibration terminée";
            case HxtendLanguageCode.Russian: return "Калибровка завершена";
            case HxtendLanguageCode.Portuguese: return "Calibração concluída";
            case HxtendLanguageCode.Chinese: return "校准完成";
            default: return "Calibration completed";
        }
    }

    private string AllSetText()
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Todo listo.";
            case HxtendLanguageCode.German: return "Alles bereit.";
            case HxtendLanguageCode.Italian: return "Tutto pronto.";
            case HxtendLanguageCode.French: return "Tout est prêt.";
            case HxtendLanguageCode.Russian: return "Всё готово.";
            case HxtendLanguageCode.Portuguese: return "Tudo pronto.";
            case HxtendLanguageCode.Chinese: return "一切就绪。";
            default: return "You're all set.";
        }
    }

    private string ReturningInText(int secondsLeft)
    {
        switch (ActiveLanguage())
        {
            case HxtendLanguageCode.Spanish: return "Volviendo en <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
            case HxtendLanguageCode.German: return "Zurück in <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
            case HxtendLanguageCode.Italian: return "Ritorno tra <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
            case HxtendLanguageCode.French: return "Retour dans <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
            case HxtendLanguageCode.Russian: return "Возврат через <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>с...";
            case HxtendLanguageCode.Portuguese: return "Voltando em <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
            case HxtendLanguageCode.Chinese: return "<color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color> 秒后返回...";
            default: return "Returning in <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s...";
        }
    }

    private string BuildStep(string stepLabel, string word)
    {
        int progress = Mathf.Clamp(currentStep, 0, Mathf.Max(0, calibrationWords.Length));
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=20><b><color=" + C_ACCENT + ">" + stepLabel + "</color></b></size>\n" +
            "<size=17><color=" + C_MUTED + ">" + (microphoneStarted ? MicrophoneActiveText() : StartingMicrophoneShortText()) + "</color>  <color=" + (microphoneStarted ? C_OK : C_WARN) + ">●</color></size>\n\n" +
            "<size=74><b><color=" + C_WORD + ">" + word + "</color></b></size>\n\n" +
            "<size=18><color=" + C_MUTED + ">" + SayWordInstructionText() + "</color></size>\n\n" +
            "<size=17><color=" + C_LINE + ">" + BuildProgressDots(progress, calibrationWords.Length) + "</color></size>" +
            "</align>";
    }

    private string BuildReadyStep(int step, int total, string word)
    {
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=20><b><color=" + C_ACCENT + ">" + StepLabel(step, total) + "</color></b></size>\n" +
            "<size=34><b><color=" + C_OK + ">" + SampleCapturedText() + "</color></b></size>\n\n" +
            "<size=60><b><color=" + C_WORD + ">" + word + "</color></b></size>\n\n" +
            "<size=18><color=" + C_MUTED + ">" + ReadyNextText() + "</color></size>\n\n" +
            "<size=17><color=" + C_LINE + ">" + BuildProgressDots(step, total) + "</color></size>" +
            "</align>";
    }

    private string BuildStartingMicrophoneText()
    {
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_TITLE + ">" + StartingMicrophoneText() + "</color></b></size>\n" +
            "<size=18><color=" + C_MUTED + ">" + LoadingSpeechModelText() + "</color></size>\n\n" +
            "<size=17><color=" + C_ACCENT + ">" + AllowMicrophoneText() + "</color></size>" +
            "</align>";
    }

    private void EnsureVoiceListeningIndicator()
    {
        if (loader == null)
            return;

        HxtendSpinner spinner = loader.GetComponent<HxtendSpinner>();
        if (spinner != null)
            spinner.enabled = false;

        HxtendVoiceListeningIndicator indicator = loader.GetComponent<HxtendVoiceListeningIndicator>();
        if (indicator != null)
            return;

        for (int i = loader.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = loader.transform.GetChild(i);
            if (child != null && child.name.StartsWith("Segment_"))
                child.gameObject.SetActive(false);
        }

        RectTransform[] bars = new RectTransform[5];
        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = CreateRuntimeRect(loader.transform, "VoiceBar_" + i, new Vector2((i - 2) * 18f, 18f), new Vector2(9f, 22f + (i % 2) * 5f));
            Image image = bar.gameObject.AddComponent<Image>();
            image.color = new Color32(91, 235, 248, 210);
            image.raycastTarget = false;
            bars[i] = bar;
        }

        TMP_Text status = CreateRuntimeText(loader.transform, "VoiceStatus", new Vector2(0f, -18f), new Vector2(260f, 32f));
        status.text = WaitingForVoiceText();
        status.fontSize = 18f;
        status.fontStyle = FontStyles.Bold;
        status.color = new Color32(184, 244, 255, 255);

        indicator = loader.AddComponent<HxtendVoiceListeningIndicator>();
        indicator.Configure(bars, status);
    }

    private string BuildPermissionText()
    {
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_TITLE + ">" + MicrophonePermissionText() + "</color></b></size>\n" +
            "<size=18><color=" + C_MUTED + ">" + WaitingPermissionText() + "</color></size>" +
            "</align>";
    }

    private string BuildMicrophonePermissionDeniedText()
    {
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_WARN + ">" + PermissionDeniedText() + "</color></b></size>\n" +
            "<size=18><color=" + C_MUTED + ">" + EnableMicrophoneText() + "</color></size>" +
            "</align>";
    }

    private string BuildMicrophoneErrorText()
    {
        return
            "<align=center>" +
            "<size=38><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=16><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_WARN + ">" + MicrophoneUnavailableText() + "</color></b></size>\n" +
            "<size=20><color=" + C_MUTED + ">" + CheckMicrophoneText() + "</color></size>" +
            "</align>";
    }

    private string BuildProgressDots(int completed, int total)
    {
        total = Mathf.Max(1, total);
        completed = Mathf.Clamp(completed, 0, total);

        string result = string.Empty;
        for (int i = 0; i < total; i++)
        {
            if (i > 0)
                result += "  ";

            result += i < completed ? "<color=" + C_OK + ">●</color>" : "<color=" + C_LINE + ">●</color>";
        }

        return result;
    }

    private string BuildAlreadyDoneText(int secondsLeft)
    {
        secondsLeft = Mathf.Max(0, secondsLeft);

        return
            "<align=center>" +
            "<size=42><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=18><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_OK + ">Calibration already completed ✓</color></b></size>\n" +
            "<size=20><color=" + C_MUTED + ">This device is already ready for voice recognition.</color></size>\n\n" +
            "<size=18><color=" + C_MUTED + ">Returning in <color=" + C_ACCENT + "><b>" + secondsLeft + "</b></color>s…</color></size>" +
            "</align>";
    }

    private string BuildCompletedText(int secondsLeft)
    {
        secondsLeft = Mathf.Max(0, secondsLeft);

        return
            "<align=center>" +
            "<size=42><b><color=" + C_TITLE + ">" + CalibrationTitle() + "</color></b></size>\n" +
            "<size=18><color=" + C_LINE + ">━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            "<size=30><b><color=" + C_OK + ">" + CalibrationCompletedText() + " ✓</color></b></size>\n" +
            "<size=20><color=" + C_MUTED + ">" + AllSetText() + "</color></size>\n\n" +
            "<size=18><color=" + C_MUTED + ">" + ReturningInText(secondsLeft) + "</color></size>" +
            "</align>";
    }

    // =========================================================
    // VISUAL FALLBACK
    // Sirve cuando calibrationRoot está dentro de contentRoot.
    // En vez de apagar el padre completo, oculta renderers/canvas/lights.
    // =========================================================

    private void HideVisualsUnderRoot(Transform root, Transform excludeSubtree)
    {
        if (root == null)
            return;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null)
                continue;

            if (excludeSubtree != null && r.transform.IsChildOf(excludeSubtree))
                continue;

            if (r.enabled)
            {
                r.enabled = false;
                disabledRenderers.Add(r);
            }
        }

        foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
        {
            if (c == null)
                continue;

            if (excludeSubtree != null && c.transform.IsChildOf(excludeSubtree))
                continue;

            if (c.enabled)
            {
                c.enabled = false;
                disabledCanvases.Add(c);
            }
        }

        foreach (CanvasGroup g in root.GetComponentsInChildren<CanvasGroup>(true))
        {
            if (g == null)
                continue;

            if (excludeSubtree != null && g.transform.IsChildOf(excludeSubtree))
                continue;

            if (!canvasGroupAlpha.ContainsKey(g))
            {
                canvasGroupAlpha.Add(g, g.alpha);
                g.alpha = 0f;
            }
        }

        foreach (Light l in root.GetComponentsInChildren<Light>(true))
        {
            if (l == null)
                continue;

            if (excludeSubtree != null && l.transform.IsChildOf(excludeSubtree))
                continue;

            if (l.enabled)
            {
                l.enabled = false;
                disabledLights.Add(l);
            }
        }

        foreach (ParticleSystem p in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (p == null)
                continue;

            if (excludeSubtree != null && p.transform.IsChildOf(excludeSubtree))
                continue;

            if (p.isPlaying)
            {
                p.Pause(true);
                pausedParticles.Add(p);
            }
        }
    }

    private void RestoreHiddenVisuals()
    {
        for (int i = 0; i < disabledRenderers.Count; i++)
        {
            if (disabledRenderers[i] != null)
                disabledRenderers[i].enabled = true;
        }

        for (int i = 0; i < disabledCanvases.Count; i++)
        {
            if (disabledCanvases[i] != null)
                disabledCanvases[i].enabled = true;
        }

        for (int i = 0; i < disabledLights.Count; i++)
        {
            if (disabledLights[i] != null)
                disabledLights[i].enabled = true;
        }

        for (int i = 0; i < pausedParticles.Count; i++)
        {
            if (pausedParticles[i] != null)
                pausedParticles[i].Play(true);
        }

        foreach (var kv in canvasGroupAlpha)
        {
            if (kv.Key != null)
                kv.Key.alpha = kv.Value;
        }

        disabledRenderers.Clear();
        disabledCanvases.Clear();
        disabledLights.Clear();
        pausedParticles.Clear();
        canvasGroupAlpha.Clear();
    }

    // =========================================================
    // CACHE
    // =========================================================

    private bool IsCalibrated()
    {
        return File.Exists(CacheFilePath);
    }

    private void MarkCalibrated()
    {
        try
        {
            string dir = Path.GetDirectoryName(CacheFilePath);

            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(CacheFilePath, "done");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[VoiceCalibrationMRTK3] No se pudo guardar la calibración: " + e.Message);
        }
    }

    private void ValidateWords()
    {
        if (calibrationWords == null || calibrationWords.Length == 0)
        {
            calibrationWords = new string[]
            {
                "MONITOR ONE",
                "UP",
                "STOP"
            };
        }

        for (int i = 0; i < calibrationWords.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(calibrationWords[i]))
                calibrationWords[i] = "WORD " + (i + 1);

            calibrationWords[i] = calibrationWords[i].Trim().ToUpper();
        }
    }

    private void RefreshWordsForCurrentLanguage()
    {
        HxtendLanguageCode language = languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageCode.English;

        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                calibrationWords = new[] { "MONITOR UNO", "ARRIBA", "DETENER" };
                break;
            case HxtendLanguageCode.German:
                calibrationWords = new[] { "MONITOR EINS", "HOCH", "STOPP" };
                break;
            case HxtendLanguageCode.Italian:
                calibrationWords = new[] { "MONITOR UNO", "SU", "STOP" };
                break;
            case HxtendLanguageCode.French:
                calibrationWords = new[] { "MONITEUR UN", "HAUT", "ARRETER" };
                break;
            case HxtendLanguageCode.Russian:
                calibrationWords = new[] { "МОНИТОР ОДИН", "ВВЕРХ", "СТОП" };
                break;
            case HxtendLanguageCode.Portuguese:
                calibrationWords = new[] { "MONITOR UM", "CIMA", "PARAR" };
                break;
            default:
                calibrationWords = new[] { "MONITOR ONE", "UP", "STOP" };
                break;
        }
    }

    private static RectTransform CreateRuntimeRect(Transform parent, string name, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text CreateRuntimeText(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, size);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = string.Empty;
        text.richText = true;
        text.fontSize = 24f;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = true;
        text.color = new Color32(235, 250, 255, 255);
        text.raycastTarget = false;
        return text;
    }

    private static void CreateRuntimeLine(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static GameObject CreateRuntimeSegmentedLoader(Transform parent, string name, Vector2 position, float size, int segments, float speed)
    {
        RectTransform root = CreateRuntimeRect(parent, name, position, new Vector2(size, size));
        HxtendSpinner spinner = root.gameObject.AddComponent<HxtendSpinner>();
        SetPrivateFloat(spinner, "degreesPerSecond", speed);

        float radius = size * 0.38f;
        Vector2 segmentSize = new Vector2(size * 0.035f, size * 0.18f);

        for (int i = 0; i < segments; i++)
        {
            float normalized = (float)i / Mathf.Max(1, segments - 1);
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 segmentPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
            RectTransform segment = CreateRuntimeRect(root, "Segment_" + i.ToString("00"), segmentPosition, segmentSize);
            segment.localRotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);

            Image image = segment.gameObject.AddComponent<Image>();
            byte alpha = (byte)Mathf.Lerp(55f, 255f, normalized);
            image.color = new Color32(88, 235, 255, alpha);
            image.raycastTarget = false;
        }

        return root.gameObject;
    }

    private static GameObject CreateRuntimeVoiceListeningIndicator(Transform parent, string name, Vector2 position)
    {
        RectTransform root = CreateRuntimeRect(parent, name, position, new Vector2(260f, 94f));
        RectTransform[] bars = new RectTransform[5];

        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = CreateRuntimeRect(root, "VoiceBar_" + i, new Vector2((i - 2) * 18f, 18f), new Vector2(9f, 22f + (i % 2) * 5f));
            Image image = bar.gameObject.AddComponent<Image>();
            image.color = new Color32(91, 235, 248, 210);
            image.raycastTarget = false;
            bars[i] = bar;
        }

        TMP_Text status = CreateRuntimeText(root, "VoiceStatus", new Vector2(0f, -18f), new Vector2(260f, 32f));
        status.text = "Waiting for voice";
        status.fontSize = 18f;
        status.fontStyle = FontStyles.Bold;
        status.color = new Color32(184, 244, 255, 255);

        HxtendVoiceListeningIndicator indicator = root.gameObject.AddComponent<HxtendVoiceListeningIndicator>();
        indicator.Configure(bars, status);
        return root.gameObject;
    }

    private static List<StreamingAssetsLanguageModel> CreateRuntimeLanguageModels()
    {
        return new List<StreamingAssetsLanguageModel>
        {
            new StreamingAssetsLanguageModel { language = SystemLanguage.English, path = "Language/en-US" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Spanish, path = "Language/es-ES" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.German, path = "Language/de-DE" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Italian, path = "Language/it-IT" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.French, path = "Language/fr-FR" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Russian, path = "Language/ru-RU" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Portuguese, path = "Language/pt-PT" }
        };
    }

    private static SystemLanguage ResolveRecognissimoLanguage(SystemLanguage language)
    {
        switch (language)
        {
            case SystemLanguage.English:
            case SystemLanguage.Spanish:
            case SystemLanguage.German:
            case SystemLanguage.Italian:
            case SystemLanguage.French:
            case SystemLanguage.Russian:
            case SystemLanguage.Portuguese:
                return language;
            default:
                return SystemLanguage.English;
        }
    }

    private static void SetPrivateFloat(Object target, string fieldName, float value)
    {
        if (target == null)
            return;

        System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field != null)
            field.SetValue(target, value);
    }
}
