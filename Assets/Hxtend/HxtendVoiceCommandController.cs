using System.Collections;
using System.Collections.Generic;
using Recognissimo;
using Recognissimo.Components;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif
#if UNITY_EDITOR
using UnityEditor.Events;
#endif

[ExecuteAlways]
public class HxtendVoiceCommandController : MonoBehaviour
{
    private static HxtendVoiceCommandController activeInstance;

    [SerializeField] private StreamingAssetsLanguageModelProvider languageModelProvider;
    [SerializeField] private MicrophoneSpeechSource microphoneSpeechSource;
    [SerializeField] private VoiceControl voiceControl;
    [SerializeField] private HxtendLanguageManager languageManager;
    [SerializeField] private ResetSceneMRTK3 resetScene;
    [SerializeField] private HxtendMenuBarController menuBar;
    [SerializeField] private HxtendXrealPovStreamController povStreamController;
    [SerializeField] private LED ledController;
    [SerializeField] private HxtendProcessorHandMenu processorHandMenu;
    [SerializeField] private HxtendMonitorVoiceTarget[] monitorTargets;
    [SerializeField] private bool autoStart = true;
    [SerializeField] private bool keepMicrophoneAlive = true;
    [SerializeField] private float keepAliveInterval = 1.4f;
    [SerializeField] private bool includeEnglishFallbackCommands = false;
    [SerializeField] private float suppressFollowAfterStopSeconds = 2.4f;

    private HxtendMonitorVoiceTarget selectedMonitor;
    private bool hasUserSelectedMonitor;
    private int selectedMonitorIndex;
    private bool createdAtRuntime;
    private HxtendLanguageManager subscribedLanguageManager;
    private Coroutine restartRoutine;
    private Coroutine startupPulseRoutine;
    private Coroutine postCommandKeepAliveRoutine;
    private bool recognitionPaused;
    private float nextKeepAliveAt;
    private float lastRecoveryAt = -10f;
    private float lastForcedResumeAt = -10f;
    private float suppressFollowUntil = -10f;
    private SpeechProcessorState lastObservedState = SpeechProcessorState.Inactive;
    private float stateObservedAt;
    private GameObject runtimeRecognizerRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureVoiceCommandsStartWithApp()
    {
        EnsureActiveAndListening();
    }

    public static HxtendVoiceCommandController EnsureActiveAndListening()
    {
        if (activeInstance != null)
        {
            activeInstance.ResumeRecognition(true);
            return activeInstance;
        }

        HxtendVoiceCommandController existing = FindObjectOfType<HxtendVoiceCommandController>(true);
        if (existing == null)
        {
            GameObject voiceRoot = new GameObject("HxtendVoiceCommandController");
            voiceRoot.AddComponent<StreamingAssetsLanguageModelProvider>();
            voiceRoot.AddComponent<MicrophoneSpeechSource>();
            voiceRoot.AddComponent<VoiceControl>();
            existing = voiceRoot.AddComponent<HxtendVoiceCommandController>();
            existing.createdAtRuntime = true;
        }

        existing.gameObject.SetActive(true);
        activeInstance = existing;
        DontDestroyOnLoad(existing.gameObject);
        SceneManager.sceneLoaded -= OnAnySceneLoaded;
        SceneManager.sceneLoaded += OnAnySceneLoaded;
        existing.ResumeRecognition(true);
        return existing;
    }

    private static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (activeInstance == null)
            activeInstance = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (activeInstance == null)
            return;

        activeInstance.gameObject.SetActive(true);
        activeInstance.enabled = true;
        activeInstance.ResolveReferences();
        activeInstance.ResumeRecognition(false);
    }

    private void Awake()
    {
        if (Application.isPlaying)
        {
            if (activeInstance != null && activeInstance != this)
            {
                if (activeInstance.createdAtRuntime && HasPersistentSceneCommandHandlers(GetComponent<VoiceControl>()?.Commands))
                {
                    Destroy(activeInstance.gameObject);
                    activeInstance = this;
                    createdAtRuntime = false;
                    DontDestroyOnLoad(gameObject);
                }
                else
                {
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                activeInstance = this;
                DontDestroyOnLoad(gameObject);
            }

            if (activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }
        }

        ResolveReferences();
        if (Application.isPlaying && voiceControl != null)
            voiceControl.AutoStart = false;

        if (!Application.isPlaying)
        {
            ConfigureInspectorCommands();
            return;
        }
    }

    private void ResolveReferences()
    {
        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();

        if (Application.isPlaying)
        {
            EnsureRuntimeRecognizerComponents();
        }
        else
        {
            if (languageModelProvider == null)
                languageModelProvider = GetComponent<StreamingAssetsLanguageModelProvider>();

            if (microphoneSpeechSource == null)
                microphoneSpeechSource = GetComponent<MicrophoneSpeechSource>();

            if (voiceControl == null)
                voiceControl = GetComponent<VoiceControl>();
        }

        if (resetScene == null)
            resetScene = FindObjectOfType<ResetSceneMRTK3>();

        if (menuBar == null)
            menuBar = FindObjectOfType<HxtendMenuBarController>(true);

        if (povStreamController == null)
            povStreamController = FindObjectOfType<HxtendXrealPovStreamController>(true);

        if (povStreamController == null && Application.isPlaying)
        {
            povStreamController = GetComponent<HxtendXrealPovStreamController>();
            if (povStreamController == null)
                povStreamController = gameObject.AddComponent<HxtendXrealPovStreamController>();
        }

        if (ledController == null)
            ledController = FindObjectOfType<LED>(true);

        if (processorHandMenu == null)
            processorHandMenu = FindObjectOfType<HxtendProcessorHandMenu>(true);

        SubscribeLanguageManagerIfNeeded();
    }

    private void EnsureRuntimeRecognizerComponents()
    {
        if (!Application.isPlaying)
            return;

        if (runtimeRecognizerRoot == null)
        {
            Transform existing = transform.Find("HxtendRuntimeVoiceRecognizer");
            runtimeRecognizerRoot = existing != null ? existing.gameObject : new GameObject("HxtendRuntimeVoiceRecognizer");
            runtimeRecognizerRoot.transform.SetParent(transform, false);
        }

        StreamingAssetsLanguageModelProvider runtimeProvider = runtimeRecognizerRoot.GetComponent<StreamingAssetsLanguageModelProvider>();
        if (runtimeProvider == null)
            runtimeProvider = runtimeRecognizerRoot.AddComponent<StreamingAssetsLanguageModelProvider>();

        MicrophoneSpeechSource runtimeSpeechSource = runtimeRecognizerRoot.GetComponent<MicrophoneSpeechSource>();
        if (runtimeSpeechSource == null)
            runtimeSpeechSource = runtimeRecognizerRoot.AddComponent<MicrophoneSpeechSource>();

        VoiceControl runtimeVoiceControl = runtimeRecognizerRoot.GetComponent<VoiceControl>();
        if (runtimeVoiceControl == null)
            runtimeVoiceControl = runtimeRecognizerRoot.AddComponent<VoiceControl>();

        runtimeProvider.enabled = true;
        runtimeSpeechSource.enabled = true;
        runtimeSpeechSource.IsPaused = false;
        runtimeVoiceControl.enabled = true;
        runtimeVoiceControl.AutoStart = false;
        runtimeVoiceControl.AsapMode = false;

        DisableSerializedSceneVoiceControls(runtimeVoiceControl);

        languageModelProvider = runtimeProvider;
        microphoneSpeechSource = runtimeSpeechSource;
        voiceControl = runtimeVoiceControl;
    }

    private void DisableSerializedSceneVoiceControls(VoiceControl runtimeVoiceControl)
    {
        VoiceControl[] sceneVoiceControls = GetComponents<VoiceControl>();
        for (int i = 0; i < sceneVoiceControls.Length; i++)
        {
            VoiceControl sceneVoiceControl = sceneVoiceControls[i];
            if (sceneVoiceControl == null || sceneVoiceControl == runtimeVoiceControl)
                continue;

            sceneVoiceControl.AutoStart = false;
            sceneVoiceControl.AsapMode = false;

            try
            {
                if (sceneVoiceControl.State != SpeechProcessorState.Inactive)
                    sceneVoiceControl.StopProcessing();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HxtendVoiceCommandController] Serialized VoiceControl could not be stopped: " + ex.Message);
            }

            sceneVoiceControl.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            ConfigureInspectorCommands();
            return;
        }

        ResolveReferences();
        SubscribeLanguageManagerIfNeeded();

        if (autoStart && !recognitionPaused)
        {
            RestartRecognizer(true);
            StartStartupPulse();
        }
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
            ConfigureInspectorCommands();
    }

    private void Start()
    {
        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        ClearSelectedMonitor();
        ConfigureRecognizer();

        if (autoStart)
        {
            RestartRecognizer(true);
            StartStartupPulse();
        }
    }

    private void OnDisable()
    {
        if (Application.isPlaying && subscribedLanguageManager != null)
        {
            subscribedLanguageManager.LanguageChanged -= OnLanguageChanged;
            subscribedLanguageManager = null;
        }

        if (startupPulseRoutine != null)
        {
            StopCoroutine(startupPulseRoutine);
            startupPulseRoutine = null;
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!Application.isPlaying)
            return;

        if (!pauseStatus)
            ResumeRecognition();
    }

    private void Update()
    {
        if (!Application.isPlaying || !keepMicrophoneAlive || recognitionPaused || !autoStart)
            return;

        if (Time.realtimeSinceStartup < nextKeepAliveAt)
            return;

        ResolveReferences();
        if (voiceControl == null)
            return;

        if (voiceControl.State == SpeechProcessorState.Inactive)
        {
            nextKeepAliveAt = Time.realtimeSinceStartup + Mathf.Max(0.5f, keepAliveInterval);
            RestartRecognizer(true);
        }
        else
        {
            KeepSpeechSourceOpen();
            WatchdogRecognizerState();
        }
    }

    private void OnLanguageChanged(HxtendLanguageCode language)
    {
        ConfigureRecognizer();
        RefreshMonitorBadges();

        if (!recognitionPaused)
            RestartRecognizer(true);
    }

    private void SubscribeLanguageManagerIfNeeded()
    {
        if (!Application.isPlaying)
            return;

        if (subscribedLanguageManager == languageManager)
            return;

        if (subscribedLanguageManager != null)
            subscribedLanguageManager.LanguageChanged -= OnLanguageChanged;

        subscribedLanguageManager = languageManager;

        if (subscribedLanguageManager != null)
        {
            subscribedLanguageManager.LanguageChanged -= OnLanguageChanged;
            subscribedLanguageManager.LanguageChanged += OnLanguageChanged;
        }
    }

    private void ConfigureRecognizer()
    {
        if (Application.isPlaying)
            EnsureRuntimeRecognizerComponents();

        if (voiceControl == null || languageModelProvider == null || microphoneSpeechSource == null)
            return;

        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance;

        if (Application.isPlaying)
        {
            includeEnglishFallbackCommands = false;
        }

        HxtendLanguageCode activeLanguage = ResolveActiveVoiceLanguage();
        SystemLanguage recognizerLanguage = ResolveRecognissimoLanguage(HxtendLanguageManager.ToSystemLanguage(activeLanguage));

        languageModelProvider.language = recognizerLanguage;
        languageModelProvider.languageModels = CreateLanguageModels();
        languageModelProvider.enabled = true;
        microphoneSpeechSource.enabled = true;
        microphoneSpeechSource.IsPaused = false;
        microphoneSpeechSource.DeviceName = string.Empty;
        microphoneSpeechSource.TimeSensitivity = 0.12f;
        voiceControl.enabled = true;
        voiceControl.LanguageModelProvider = languageModelProvider;
        voiceControl.SpeechSource = microphoneSpeechSource;
        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;
        if (Application.isPlaying)
        {
            voiceControl.Commands = BuildCommands();
            Debug.Log("[HxtendVoiceCommandController] Runtime voice commands configured: " + voiceControl.Commands.Count + " Language: " + languageModelProvider.language + " Commands: " + activeLanguage);
        }
        else if (!HasPersistentSceneCommandHandlers(voiceControl.Commands))
        {
            voiceControl.Commands = BuildCommands();
        }

        voiceControl.InitializationFailed.RemoveListener(OnInitializationFailed);
        voiceControl.RuntimeFailed.RemoveListener(OnRuntimeFailed);
        voiceControl.InitializationFailed.AddListener(OnInitializationFailed);
        voiceControl.RuntimeFailed.AddListener(OnRuntimeFailed);
        voiceControl.Started.RemoveListener(OnRecognizerStarted);
        voiceControl.Finished.RemoveListener(OnRecognizerFinished);
        voiceControl.Started.AddListener(OnRecognizerStarted);
        voiceControl.Finished.AddListener(OnRecognizerFinished);
    }

    private List<VoiceControlCommand> BuildCommands()
    {
        List<VoiceControlCommand> commands = new List<VoiceControlCommand>();
        HxtendLanguageCode activeLanguage = ResolveActiveVoiceLanguage();

        AddPhraseSet(commands, StrictLanguagePhrases(VoiceCommandPhrases.For(activeLanguage), activeLanguage));
        AddPhraseSet(commands, StrictLanguagePhrases(VoiceCommandPhrases.SupplementsFor(activeLanguage), activeLanguage));

        if (includeEnglishFallbackCommands && activeLanguage != HxtendLanguageCode.English)
            AddPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.English));

        return commands;
    }

    private static VoiceCommandPhrases StrictLanguagePhrases(VoiceCommandPhrases phrases, HxtendLanguageCode language)
    {
        if (language == HxtendLanguageCode.English)
            return phrases;

        phrases.MonitorOne = StripEnglishAliases(phrases.MonitorOne);
        phrases.MonitorTwo = StripEnglishAliases(phrases.MonitorTwo);
        phrases.StopFollowMeAllMonitors = StripEnglishAliases(phrases.StopFollowMeAllMonitors);
        phrases.StopFollowMe = StripEnglishAliases(phrases.StopFollowMe);
        phrases.FollowMeAllMonitors = StripEnglishAliases(phrases.FollowMeAllMonitors);
        phrases.FollowMe = StripEnglishAliases(phrases.FollowMe);
        phrases.Up = StripEnglishAliases(phrases.Up);
        phrases.Down = StripEnglishAliases(phrases.Down);
        phrases.Left = StripEnglishAliases(phrases.Left);
        phrases.Right = StripEnglishAliases(phrases.Right);
        phrases.ZoomIn = StripEnglishAliases(phrases.ZoomIn);
        phrases.ZoomOut = StripEnglishAliases(phrases.ZoomOut);
        phrases.Increase = StripEnglishAliases(phrases.Increase);
        phrases.Decrease = StripEnglishAliases(phrases.Decrease);
        phrases.ResetPosition = StripEnglishAliases(phrases.ResetPosition);
        phrases.RecenterObjects = StripEnglishAliases(phrases.RecenterObjects);
        phrases.LayoutOne = StripEnglishAliases(phrases.LayoutOne);
        phrases.LayoutTwo = StripEnglishAliases(phrases.LayoutTwo);
        phrases.ShowAitrol = StripEnglishAliases(phrases.ShowAitrol);
        phrases.CloseAitrol = StripEnglishAliases(phrases.CloseAitrol);
        phrases.ShowVoiceCommands = StripEnglishAliases(phrases.ShowVoiceCommands);
        phrases.CloseVoiceCommands = StripEnglishAliases(phrases.CloseVoiceCommands);
        phrases.Inch55 = StripEnglishAliases(phrases.Inch55);
        phrases.Inch65 = StripEnglishAliases(phrases.Inch65);
        phrases.Inch75 = StripEnglishAliases(phrases.Inch75);
        phrases.Inch95 = StripEnglishAliases(phrases.Inch95);
        phrases.Inch120 = StripEnglishAliases(phrases.Inch120);
        phrases.Settings = StripEnglishAliases(phrases.Settings);
        phrases.Capture = StripEnglishAliases(phrases.Capture);
        phrases.Stream = StripEnglishAliases(phrases.Stream);
        phrases.Record = StripEnglishAliases(phrases.Record);
        phrases.StopStream = StripEnglishAliases(phrases.StopStream);
        phrases.Stop = StripEnglishAliases(phrases.Stop);
        phrases.ProcessorWhiteBalance = StripEnglishAliases(phrases.ProcessorWhiteBalance);
        phrases.ProcessorFlash = StripEnglishAliases(phrases.ProcessorFlash);
        phrases.ProcessorMoreFlash = StripEnglishAliases(phrases.ProcessorMoreFlash);
        phrases.ProcessorLessFlash = StripEnglishAliases(phrases.ProcessorLessFlash);
        phrases.ProcessorBorderType = StripEnglishAliases(phrases.ProcessorBorderType);
        phrases.ProcessorPowerOn = StripEnglishAliases(phrases.ProcessorPowerOn);
        phrases.ProcessorPowerOff = StripEnglishAliases(phrases.ProcessorPowerOff);
        phrases.ProcessorZoom = StripEnglishAliases(phrases.ProcessorZoom);

        return phrases;
    }

    private static string StripEnglishAliases(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
            return phrase;

        string[] parts = phrase.Split('|');
        List<string> kept = new List<string>(parts.Length);
        foreach (string part in parts)
        {
            string trimmed = part.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || IsEnglishOnlyAlias(trimmed))
                continue;

            kept.Add(trimmed);
        }

        return string.Join("|", kept);
    }

    private static bool IsEnglishOnlyAlias(string phrase)
    {
        switch (phrase.ToLowerInvariant())
        {
            case "up":
            case "down":
            case "left":
            case "right":
            case "zoom in":
            case "zooming":
            case "zoom out":
            case "increase":
            case "decrease":
            case "reset position":
            case "recenter objects":
            case "center objects":
            case "follow me":
            case "follow me all monitors":
            case "follow all monitors":
            case "stop follow me":
            case "stop following":
            case "stop all monitors":
            case "stop follow all monitors":
            case "stop following all monitors":
            case "layout one":
            case "layout two":
            case "layout to":
            case "layout too":
            case "show aitrol":
            case "show a troll":
            case "show atrol":
            case "show a trial":
            case "close aitrol":
            case "close a troll":
            case "close atrol":
            case "close a trial":
            case "show voice commands":
            case "show voice command":
            case "close voice commands":
            case "close voice command":
            case "55 inch":
            case "55 inches":
            case "fifty five inch":
            case "fifty five inches":
            case "fifty-five inch":
            case "fifty-five inches":
            case "65 inch":
            case "65 inches":
            case "sixty five inch":
            case "sixty five inches":
            case "sixty-five inch":
            case "sixty-five inches":
            case "75 inch":
            case "75 inches":
            case "seventy five inch":
            case "seventy five inches":
            case "seventy-five inch":
            case "seventy-five inches":
            case "95 inch":
            case "95 inches":
            case "ninety five inch":
            case "ninety five inches":
            case "ninety-five inch":
            case "ninety-five inches":
            case "120 inch":
            case "120 inches":
            case "one hundred twenty inch":
            case "one hundred twenty inches":
            case "one twenty inch":
            case "one twenty inches":
            case "one hundred and twenty inch":
            case "one hundred and twenty inches":
            case "stream":
            case "start stream":
            case "start streaming":
            case "show stream":
            case "open stream":
            case "stop stream":
            case "stop streaming":
            case "close stream":
            case "end stream":
            case "record":
            case "start record":
            case "start recording":
            case "stop":
            case "stop capture":
            case "stop recording":
            case "white balance":
            case "wb":
            case "more flash":
            case "increase flash":
            case "less flash":
            case "decrease flash":
            case "border type":
            case "boarder type":
            case "frame":
            case "power on":
            case "turn on":
            case "power off":
            case "power of":
            case "turn off":
                return true;
            default:
                return false;
        }
    }

    private HxtendLanguageCode ResolveActiveVoiceLanguage()
    {
        HxtendLanguageCode activeLanguage = languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageCode.English;
        HxtendLanguageCode savedLanguage = HxtendLanguageManager.HasSavedLanguage ? HxtendLanguageManager.SavedLanguage : activeLanguage;

        if (activeLanguage == HxtendLanguageCode.English && savedLanguage != HxtendLanguageCode.English)
            activeLanguage = savedLanguage;

        if (activeLanguage == HxtendLanguageCode.Chinese)
            activeLanguage = HxtendLanguageCode.English;

        return activeLanguage;
    }

    private void AddPhraseSet(List<VoiceControlCommand> commands, VoiceCommandPhrases phrases)
    {
        Add(commands, phrases.MonitorOne, SelectMonitorOne);
        Add(commands, phrases.MonitorTwo, SelectMonitorTwo);
        Add(commands, phrases.StopFollowMeAllMonitors, StopFollowMeAllMonitors);
        Add(commands, phrases.StopFollowMe, StopFollowMe);
        Add(commands, phrases.FollowMeAllMonitors, FollowMeAllMonitors);
        Add(commands, phrases.FollowMe, FollowMe);
        Add(commands, phrases.Up, MoveUp);
        Add(commands, phrases.Down, MoveDown);
        Add(commands, phrases.Left, MoveLeft);
        Add(commands, phrases.Right, MoveRight);
        Add(commands, phrases.ZoomIn, ZoomIn);
        Add(commands, phrases.ZoomOut, ZoomOut);
        Add(commands, phrases.Increase, ZoomIn);
        Add(commands, phrases.Decrease, ZoomOut);
        Add(commands, phrases.ResetPosition, ResetPosition);
        Add(commands, phrases.RecenterObjects, ResetPosition);
        Add(commands, phrases.LayoutOne, LayoutOne);
        Add(commands, phrases.LayoutTwo, LayoutTwo);
        Add(commands, phrases.ShowAitrol, ShowAitrol);
        Add(commands, phrases.CloseAitrol, CloseAitrol);
        Add(commands, phrases.ShowVoiceCommands, ShowVoiceCommands);
        Add(commands, phrases.CloseVoiceCommands, CloseVoiceCommands);
        Add(commands, phrases.Inch55, SetSelectedMonitor55Inches);
        Add(commands, phrases.Inch65, SetSelectedMonitor65Inches);
        Add(commands, phrases.Inch75, SetSelectedMonitor75Inches);
        Add(commands, phrases.Inch95, SetSelectedMonitor95Inches);
        Add(commands, phrases.Inch120, SetSelectedMonitor120Inches);
        Add(commands, phrases.Settings, Settings);
        Add(commands, phrases.Capture, Capture);
        Add(commands, phrases.Stream, Stream);
        Add(commands, phrases.Record, Record);
        Add(commands, phrases.StopStream, StopStream);
        Add(commands, phrases.Stop, Stop);
        Add(commands, phrases.ProcessorWhiteBalance, ProcessorWhiteBalance);
        Add(commands, phrases.ProcessorFlash, ProcessorFlash);
        Add(commands, phrases.ProcessorMoreFlash, ProcessorMoreFlash);
        Add(commands, phrases.ProcessorLessFlash, ProcessorLessFlash);
        Add(commands, phrases.ProcessorBorderType, ProcessorBorderType);
        Add(commands, phrases.ProcessorPowerOn, ProcessorPowerOn);
        Add(commands, phrases.ProcessorPowerOff, ProcessorPowerOff);
        Add(commands, phrases.ProcessorZoom, ProcessorZoom);
    }

    private void Add(List<VoiceControlCommand> commands, string phrase, UnityAction action)
    {
        string normalized = NormalizeCommandPhrase(phrase);
        if (string.IsNullOrWhiteSpace(normalized) || ContainsCommandPhrase(commands, normalized))
            return;

        UnityAction capturedAction = action;
        string capturedPhrase = normalized;
        commands.Add(new VoiceControlCommand(capturedPhrase, () =>
        {
            Debug.Log("[HxtendVoiceCommandController] Voice command spoken: " + capturedPhrase);
            try
            {
                ResolveReferences();
                capturedAction?.Invoke();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
            }
            finally
            {
                SchedulePostCommandKeepAlive();
            }
        }));
    }

    private static bool ContainsCommandPhrase(List<VoiceControlCommand> commands, string phrase)
    {
        if (commands == null)
            return false;

        for (int i = 0; i < commands.Count; i++)
        {
            if (commands[i].phrase == phrase)
                return true;
        }

        return false;
    }

    private static string NormalizeCommandPhrase(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
            return string.Empty;

        string[] alternatives = phrase.Split('|');
        List<string> normalizedAlternatives = new List<string>(alternatives.Length);
        HashSet<string> seen = new HashSet<string>();

        for (int i = 0; i < alternatives.Length; i++)
        {
            string alternative = alternatives[i].Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(alternative) || seen.Contains(alternative))
                continue;

            seen.Add(alternative);
            normalizedAlternatives.Add(alternative);
        }

        return normalizedAlternatives.Count > 0 ? string.Join("|", normalizedAlternatives) : string.Empty;
    }

    private static bool HasPersistentSceneCommandHandlers(List<VoiceControlCommand> commands)
    {
        if (commands == null || commands.Count == 0)
            return false;

        for (int i = 0; i < commands.Count; i++)
        {
            UnityEvent onSpoken = commands[i].onSpoken;
            if (onSpoken != null && onSpoken.GetPersistentEventCount() > 0)
                return true;
        }

        return false;
    }

    private void ConfigureInspectorCommands()
    {
        ResolveReferences();

        if (voiceControl == null)
            return;

        if (languageModelProvider != null)
        {
            languageModelProvider.language = ResolveRecognissimoLanguage(languageManager != null ? languageManager.ToSystemLanguage() : SystemLanguage.English);
            languageModelProvider.languageModels = CreateLanguageModels();
        }

        if (microphoneSpeechSource != null)
        {
            microphoneSpeechSource.IsPaused = false;
            microphoneSpeechSource.DeviceName = string.Empty;
        }

        voiceControl.LanguageModelProvider = languageModelProvider;
        voiceControl.SpeechSource = microphoneSpeechSource;
        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;
        voiceControl.Commands = BuildInspectorCommands();

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(voiceControl);
        UnityEditor.EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private List<VoiceControlCommand> BuildInspectorCommands()
    {
        List<VoiceControlCommand> commands = new List<VoiceControlCommand>();
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.English));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.Spanish));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.German));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.Italian));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.French));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.Russian));
        AddInspectorPhraseSet(commands, VoiceCommandPhrases.For(HxtendLanguageCode.Portuguese));
        return commands;
    }

    private void AddInspectorPhraseSet(List<VoiceControlCommand> commands, VoiceCommandPhrases phrases)
    {
        AddInspector(commands, phrases.MonitorOne, SelectMonitorOne);
        AddInspector(commands, phrases.MonitorTwo, SelectMonitorTwo);
        AddInspector(commands, phrases.StopFollowMeAllMonitors, StopFollowMeAllMonitors);
        AddInspector(commands, phrases.StopFollowMe, StopFollowMe);
        AddInspector(commands, phrases.FollowMeAllMonitors, FollowMeAllMonitors);
        AddInspector(commands, phrases.FollowMe, FollowMe);
        AddInspector(commands, phrases.Left, MoveLeft);
        AddInspector(commands, phrases.Right, MoveRight);
        AddInspector(commands, phrases.Up, MoveUp);
        AddInspector(commands, phrases.Down, MoveDown);
        AddInspector(commands, phrases.ZoomIn, ZoomIn);
        AddInspector(commands, phrases.ZoomOut, ZoomOut);
        AddInspector(commands, phrases.Increase, ZoomIn);
        AddInspector(commands, phrases.Decrease, ZoomOut);
        AddInspector(commands, phrases.RecenterObjects, ResetPosition);
        AddInspector(commands, phrases.ResetPosition, ResetPosition);
        AddInspector(commands, phrases.LayoutOne, LayoutOne);
        AddInspector(commands, phrases.LayoutTwo, LayoutTwo);
        AddInspector(commands, phrases.ShowAitrol, ShowAitrol);
        AddInspector(commands, phrases.CloseAitrol, CloseAitrol);
        AddInspector(commands, phrases.ShowVoiceCommands, ShowVoiceCommands);
        AddInspector(commands, phrases.CloseVoiceCommands, CloseVoiceCommands);
        AddInspector(commands, phrases.Inch55, SetSelectedMonitor55Inches);
        AddInspector(commands, phrases.Inch65, SetSelectedMonitor65Inches);
        AddInspector(commands, phrases.Inch75, SetSelectedMonitor75Inches);
        AddInspector(commands, phrases.Inch95, SetSelectedMonitor95Inches);
        AddInspector(commands, phrases.Inch120, SetSelectedMonitor120Inches);
        AddInspector(commands, phrases.Settings, Settings);
        AddInspector(commands, phrases.Capture, Capture);
        AddInspector(commands, phrases.Stream, Stream);
        AddInspector(commands, phrases.Record, Record);
        AddInspector(commands, phrases.StopStream, StopStream);
        AddInspector(commands, phrases.Stop, Stop);
        AddInspector(commands, phrases.ProcessorWhiteBalance, ProcessorWhiteBalance);
        AddInspector(commands, phrases.ProcessorFlash, ProcessorFlash);
        AddInspector(commands, phrases.ProcessorMoreFlash, ProcessorMoreFlash);
        AddInspector(commands, phrases.ProcessorLessFlash, ProcessorLessFlash);
        AddInspector(commands, phrases.ProcessorBorderType, ProcessorBorderType);
        AddInspector(commands, phrases.ProcessorPowerOn, ProcessorPowerOn);
        AddInspector(commands, phrases.ProcessorPowerOff, ProcessorPowerOff);
        AddInspector(commands, phrases.ProcessorZoom, ProcessorZoom);
    }

    private void AddInspector(List<VoiceControlCommand> commands, string phrase, UnityAction action)
    {
        string normalized = NormalizeCommandPhrase(phrase);
        if (string.IsNullOrWhiteSpace(normalized) || ContainsCommandPhrase(commands, normalized))
            return;

        UnityEvent onSpoken = new UnityEvent();
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEventTools.AddPersistentListener(onSpoken, action);
        else
            onSpoken.AddListener(action);
#else
        onSpoken.AddListener(action);
#endif
        commands.Add(new VoiceControlCommand(normalized, onSpoken));
    }

    private static List<StreamingAssetsLanguageModel> CreateLanguageModels()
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

    private void RestartRecognizer(bool force = false)
    {
        ResolveReferences();

        if (!isActiveAndEnabled || voiceControl == null || recognitionPaused)
            return;

        if (!force && voiceControl.State == SpeechProcessorState.Processing)
            return;

        nextKeepAliveAt = Time.realtimeSinceStartup + Mathf.Max(0.5f, keepAliveInterval);

        if (restartRoutine != null)
            StopCoroutine(restartRoutine);

        restartRoutine = StartCoroutine(RestartRecognizerRoutine(force));
    }

    public void PauseRecognition()
    {
        recognitionPaused = true;

        if (restartRoutine != null)
        {
            StopCoroutine(restartRoutine);
            restartRoutine = null;
        }

        if (voiceControl == null)
            return;

        try
        {
            if (voiceControl.State != SpeechProcessorState.Inactive)
                voiceControl.StopProcessing();

            if (microphoneSpeechSource != null)
            {
                microphoneSpeechSource.IsPaused = true;
                microphoneSpeechSource.enabled = false;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[HxtendVoiceCommandController] Voice control could not pause: " + ex.Message);
        }
    }

    public void ResumeRecognition(bool forceRestart = false)
    {
        recognitionPaused = false;
        autoStart = true;
        keepMicrophoneAlive = true;
        enabled = true;
        gameObject.SetActive(true);
        ResolveReferences();

        bool alreadyProcessing = voiceControl != null && voiceControl.State == SpeechProcessorState.Processing;
        if (forceRestart || !alreadyProcessing)
            ConfigureRecognizer();

        if (voiceControl != null)
            voiceControl.enabled = true;

        if (languageModelProvider != null)
            languageModelProvider.enabled = true;

        if (microphoneSpeechSource != null)
        {
            microphoneSpeechSource.enabled = true;
            microphoneSpeechSource.IsPaused = false;
            microphoneSpeechSource.DeviceName = string.Empty;
            microphoneSpeechSource.TimeSensitivity = 0.12f;
        }

        if (autoStart)
        {
            if (forceRestart || voiceControl == null || voiceControl.State == SpeechProcessorState.Inactive)
                RestartRecognizer(forceRestart);
            else
                KeepSpeechSourceOpen();

            StartStartupPulse();
        }
    }

    private void StartStartupPulse()
    {
        if (!Application.isPlaying || !isActiveAndEnabled)
            return;

        if (startupPulseRoutine != null)
            StopCoroutine(startupPulseRoutine);

        startupPulseRoutine = StartCoroutine(StartupPulseRoutine());
    }

    private void SchedulePostCommandKeepAlive()
    {
        if (!Application.isPlaying || recognitionPaused || !autoStart || !isActiveAndEnabled)
            return;

        nextKeepAliveAt = Time.realtimeSinceStartup + 0.45f;

        if (postCommandKeepAliveRoutine != null)
            StopCoroutine(postCommandKeepAliveRoutine);

        postCommandKeepAliveRoutine = StartCoroutine(PostCommandKeepAliveRoutine());
    }

    private IEnumerator PostCommandKeepAliveRoutine()
    {
        yield return new WaitForSecondsRealtime(0.22f);

        if (recognitionPaused)
        {
            postCommandKeepAliveRoutine = null;
            yield break;
        }

        ResolveReferences();
        KeepSpeechSourceOpen();

        if (voiceControl == null)
        {
            postCommandKeepAliveRoutine = null;
            yield break;
        }

        if (voiceControl.State == SpeechProcessorState.Inactive)
        {
            RestartRecognizer(true);
            postCommandKeepAliveRoutine = null;
            yield break;
        }

        if (voiceControl.State == SpeechProcessorState.Initializing ||
            voiceControl.State == SpeechProcessorState.Finalizing)
        {
            yield return new WaitForSecondsRealtime(0.65f);

            if (!recognitionPaused &&
                voiceControl != null &&
                voiceControl.State != SpeechProcessorState.Processing)
            {
                RestartRecognizer(true);
            }

            postCommandKeepAliveRoutine = null;
            yield break;
        }

        yield return new WaitForSecondsRealtime(0.7f);

        if (!recognitionPaused && voiceControl != null)
        {
            KeepSpeechSourceOpen();

            if (voiceControl.State == SpeechProcessorState.Inactive)
                RestartRecognizer(true);
        }

        postCommandKeepAliveRoutine = null;
    }

    private IEnumerator StartupPulseRoutine()
    {
        float endAt = Time.realtimeSinceStartup + 25f;

        while (Time.realtimeSinceStartup < endAt)
        {
            if (!recognitionPaused)
            {
                ResolveReferences();
                KeepSpeechSourceOpen();

                if (voiceControl != null && voiceControl.State == SpeechProcessorState.Inactive)
                {
                    ConfigureRecognizer();
                    RestartRecognizer(true);
                }
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        startupPulseRoutine = null;
    }

    private IEnumerator RestartRecognizerRoutine(bool force)
    {
        ResolveReferences();
        ConfigureRecognizer();

        if (voiceControl == null)
            yield break;

        if (!force && voiceControl.State == SpeechProcessorState.Processing)
        {
            restartRoutine = null;
            yield break;
        }

        yield return EnsureMicrophonePermission();

        voiceControl.enabled = true;
        if (languageModelProvider != null)
            languageModelProvider.enabled = true;

        if (microphoneSpeechSource != null)
        {
            microphoneSpeechSource.enabled = true;
            microphoneSpeechSource.IsPaused = false;
            microphoneSpeechSource.DeviceName = string.Empty;
            microphoneSpeechSource.TimeSensitivity = 0.12f;
        }

        if (force && voiceControl.State != SpeechProcessorState.Inactive)
        {
            try
            {
                voiceControl.StopProcessing();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HxtendVoiceCommandController] Voice control could not stop before language restart: " + ex.Message);
            }

            float timeoutAt = Time.realtimeSinceStartup + 3.5f;
            while (voiceControl != null &&
                   voiceControl.State != SpeechProcessorState.Inactive &&
                   Time.realtimeSinceStartup < timeoutAt)
            {
                yield return null;
            }

            if (voiceControl != null && voiceControl.State != SpeechProcessorState.Inactive)
            {
                yield return HardResetVoiceControl();
                ResolveReferences();
                ConfigureRecognizer();
            }
        }

        if (voiceControl != null && voiceControl.State == SpeechProcessorState.Inactive)
        {
            ResolveReferences();
            ConfigureRecognizer();
        }

        if (voiceControl != null &&
            (voiceControl.State == SpeechProcessorState.Finalizing || voiceControl.State == SpeechProcessorState.Initializing))
        {
            yield return HardResetVoiceControl();
            ResolveReferences();
            ConfigureRecognizer();
        }

        yield return null;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            bool startAttemptFailed = false;
            try
            {
                if (microphoneSpeechSource != null)
                {
                    microphoneSpeechSource.enabled = true;
                    microphoneSpeechSource.IsPaused = false;
                    microphoneSpeechSource.DeviceName = string.Empty;
                    microphoneSpeechSource.TimeSensitivity = 0.12f;
                }

                Debug.Log("[HxtendVoiceCommandController] Starting Recognissimo voice commands. Commands: " + (voiceControl.Commands != null ? voiceControl.Commands.Count : 0) + " State: " + voiceControl.State);
                voiceControl.StartProcessing();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HxtendVoiceCommandController] Voice control could not start: " + ex.Message);
                startAttemptFailed = true;
            }

            if (startAttemptFailed)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                continue;
            }

            yield return new WaitForSecondsRealtime(0.28f);

            if (voiceControl.State != SpeechProcessorState.Inactive)
                break;
        }

        restartRoutine = null;
    }

    private void KeepSpeechSourceOpen()
    {
        if (microphoneSpeechSource == null)
            return;

        if (!microphoneSpeechSource.enabled)
            microphoneSpeechSource.enabled = true;

        microphoneSpeechSource.IsPaused = false;
        microphoneSpeechSource.DeviceName = string.Empty;
        microphoneSpeechSource.TimeSensitivity = 0.12f;

        if (voiceControl != null &&
            voiceControl.State == SpeechProcessorState.Processing &&
            !microphoneSpeechSource.IsRecording &&
            Time.realtimeSinceStartup - lastForcedResumeAt > 1.5f)
        {
            lastForcedResumeAt = Time.realtimeSinceStartup;
            Debug.LogWarning("[HxtendVoiceCommandController] Recognissimo is processing but microphone is not recording. Forcing restart.");
            RestartRecognizer(true);
        }
    }

    private void WatchdogRecognizerState()
    {
        if (voiceControl == null)
            return;

        SpeechProcessorState state = voiceControl.State;
        if (state != lastObservedState)
        {
            lastObservedState = state;
            stateObservedAt = Time.realtimeSinceStartup;
            Debug.Log("[HxtendVoiceCommandController] Recognissimo state: " + state);
            return;
        }

        if ((state == SpeechProcessorState.Initializing || state == SpeechProcessorState.Finalizing) &&
            Time.realtimeSinceStartup - stateObservedAt > 8f)
        {
            Debug.LogWarning("[HxtendVoiceCommandController] Recognissimo stuck in " + state + ". Restarting.");
            lastObservedState = SpeechProcessorState.Inactive;
            RestartRecognizer(true);
        }
    }

    private IEnumerator HardResetVoiceControl()
    {
        if (voiceControl == null)
            yield break;

        bool wasEnabled = voiceControl.enabled;
        voiceControl.enabled = false;
        yield return null;
        voiceControl.enabled = wasEnabled || autoStart;
        yield return null;
    }

    private IEnumerator EnsureMicrophonePermission()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);

            float timeoutAt = Time.realtimeSinceStartup + 8f;
            while (!Permission.HasUserAuthorizedPermission(Permission.Microphone) && Time.realtimeSinceStartup < timeoutAt)
                yield return null;
        }
#else
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
#endif
    }

    public void ClearSelectedMonitor()
    {
        selectedMonitor = null;
        hasUserSelectedMonitor = false;
        selectedMonitorIndex = 0;

        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        if (monitorTargets == null)
            return;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            if (monitorTargets[i] != null)
                monitorTargets[i].SetSelected(false);
        }
    }

    public void SelectMonitor(int monitorIndex)
    {
        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        selectedMonitor = null;
        bool found = false;

        if (monitorTargets == null)
        {
            hasUserSelectedMonitor = false;
            selectedMonitorIndex = 0;
            return;
        }

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            if (monitorTargets[i] == null)
                continue;

            bool selected = monitorTargets[i].MonitorIndex == monitorIndex;
            monitorTargets[i].SetSelected(selected);

            if (selected)
            {
                selectedMonitor = monitorTargets[i];
                found = true;
            }
        }

        hasUserSelectedMonitor = found;
        selectedMonitorIndex = found ? monitorIndex : 0;
        Debug.Log("[HxtendVoiceCommandController] Voice selected monitor: " + (found ? monitorIndex.ToString() : "none"));
    }

    private ScaleXR SelectedScale()
    {
        RebindSelectedMonitorIfNeeded();
        return selectedMonitor != null ? selectedMonitor.ScaleController : null;
    }

    private void RebindSelectedMonitorIfNeeded()
    {
        if (!hasUserSelectedMonitor || selectedMonitorIndex <= 0)
            return;

        if (selectedMonitor != null && selectedMonitor.MonitorIndex == selectedMonitorIndex && selectedMonitor.ScaleController != null)
            return;

        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        if (monitorTargets == null)
            return;

        HxtendMonitorVoiceTarget rebound = null;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target == null)
                continue;

            bool selected = target.MonitorIndex == selectedMonitorIndex;
            target.SetSelected(selected);

            if (selected)
                rebound = target;
        }

        selectedMonitor = rebound;
        hasUserSelectedMonitor = selectedMonitor != null;

        if (!hasUserSelectedMonitor)
            selectedMonitorIndex = 0;
    }

    public void SelectMonitorOne() => SelectMonitor(1);
    public void SelectMonitorTwo() => SelectMonitor(2);
    public void MoveUp() => SelectedScale()?.MoveUp();
    public void MoveDown() => SelectedScale()?.MoveDown();
    public void MoveLeft() => SelectedScale()?.MoveLeft();
    public void MoveRight() => SelectedScale()?.MoveRight();
    public void ZoomIn() => ChangeSelectedMonitorInches(true);
    public void ZoomOut() => ChangeSelectedMonitorInches(false);
    public void FollowMe()
    {
        if (IsFollowSuppressed())
            return;

        ScaleXR selectedScale = SelectedScale();
        if (selectedScale == null)
            return;

        selectedScale.ResetFollowOffset();
        selectedScale.ResetFollowDistanceFit();
        selectedScale.EnableFollowMe();
    }

    public void FollowMeAllMonitors()
    {
        if (IsFollowSuppressed())
            return;

        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        if (monitorTargets == null)
            return;

        int activeTargets = 0;
        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target != null && target.gameObject.activeInHierarchy && target.ScaleController != null)
                activeTargets++;
        }

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target == null || !target.gameObject.activeInHierarchy)
                continue;

            ScaleXR scale = target.ScaleController;
            if (scale == null)
                continue;

            float xOffset = 0f;
            if (activeTargets > 1)
                xOffset = target.MonitorIndex == 1 ? -1.28f : 1.28f;

            scale.SetFollowDistanceFit(activeTargets > 1 ? 1.72f : 1.0f, activeTargets > 1 ? 0.36f : 0.0f);
            scale.SetFollowOffset(new Vector2(xOffset, 0.015f));
            scale.EnableSharedFollowMe();
        }
    }

    public void StopFollowMe()
    {
        SuppressFollowVoiceCommands();

        if (CountFollowingMonitorTargets() > 1)
        {
            StopFollowMeAllMonitors();
            return;
        }

        ScaleXR selectedScale = SelectedScale();
        if (selectedScale != null)
        {
            jc_api api = RuntimeMonitorApi();
            if (api != null)
                api.StopFollowForVoiceCommand(selectedScale);
            else
            {
                selectedScale.DisableFollowMe();
                selectedScale.ResetFollowOffset();
                selectedScale.ResetFollowDistanceFit();
                selectedScale.ClearPendingFit();
            }

            return;
        }

        StopFollowMeAllMonitors();
    }

    public void StopFollowMeAllMonitors()
    {
        SuppressFollowVoiceCommands();

        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        if (monitorTargets == null)
            return;

        jc_api api = RuntimeMonitorApi();
        if (api != null)
        {
            api.StopAllFollowForVoiceCommand();
            return;
        }

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            ScaleXR scale = monitorTargets[i]?.ScaleController;
            if (scale == null)
                continue;

            scale.DisableFollowMe();
            scale.ResetFollowOffset();
            scale.ResetFollowDistanceFit();
            scale.ClearPendingFit();
        }
    }

    private int CountFollowingMonitorTargets()
    {
        if (ContainsMissingMonitorTarget())
            monitorTargets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);

        if (monitorTargets == null)
            return 0;

        int count = 0;
        for (int i = 0; i < monitorTargets.Length; i++)
        {
            ScaleXR scale = monitorTargets[i]?.ScaleController;
            if (scale != null && scale.IsFollowing())
                count++;
        }

        return count;
    }

    private void SuppressFollowVoiceCommands()
    {
        suppressFollowUntil = Time.realtimeSinceStartup + Mathf.Max(0.4f, suppressFollowAfterStopSeconds);
    }

    private bool IsFollowSuppressed()
    {
        if (Time.realtimeSinceStartup >= suppressFollowUntil)
            return false;

        Debug.Log("[HxtendVoiceCommandController] Ignored follow command because stop follow was just spoken.");
        return true;
    }

    public void ResetPosition()
    {
        if (menuBar != null)
            menuBar.ResetPosition();
        else
            resetScene?.ResetearSoloMonitores();
    }
    public void LayoutOne() => menuBar?.LayoutOne();
    public void LayoutTwo() => menuBar?.LayoutTwo();
    public void ShowAitrol() => menuBar?.ShowAitrol();
    public void CloseAitrol() => menuBar?.CloseAitrol();
    public void ShowVoiceCommands() => menuBar?.ShowVoiceCommands();
    public void CloseVoiceCommands() => menuBar?.CloseVoiceCommands();
    public void SetSelectedMonitor55Inches() => SetSelectedMonitorInches(55);
    public void SetSelectedMonitor65Inches() => SetSelectedMonitorInches(65);
    public void SetSelectedMonitor75Inches() => SetSelectedMonitorInches(75);
    public void SetSelectedMonitor95Inches() => SetSelectedMonitorInches(95);
    public void SetSelectedMonitor120Inches() => SetSelectedMonitorInches(120);

    private void ChangeSelectedMonitorInches(bool increase)
    {
        ScaleXR scale = SelectedScale();
        if (scale == null)
            return;

        if (increase)
            scale.IncreaseInches();
        else
            scale.DecreaseInches();

        RuntimeMonitorApi()?.RestoreVoiceCommandMonitorLayout();
    }

    private void SetSelectedMonitorInches(int inches)
    {
        ScaleXR scale = SelectedScale();
        if (scale == null)
            return;

        scale.SetInches(inches);
        RuntimeMonitorApi()?.RestoreVoiceCommandMonitorLayout();
    }

    private jc_api RuntimeMonitorApi()
    {
        return FindObjectOfType<jc_api>(true);
    }

    public void SetMonitorTargets(params HxtendMonitorVoiceTarget[] targets)
    {
        int selectedIndex = hasUserSelectedMonitor ? selectedMonitorIndex : 0;
        monitorTargets = targets;

        if (selectedIndex > 0)
            SelectMonitor(selectedIndex);
        else
            ClearSelectedMonitor();
    }

    private bool ContainsMissingMonitorTarget()
    {
        if (monitorTargets == null || monitorTargets.Length == 0)
            return true;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            if (monitorTargets[i] == null)
                return true;
        }

        return false;
    }

    public void Settings() => menuBar?.Settings();
    public void Capture() => menuBar?.Capture();
    public void Stream()
    {
        ResolveReferences();
        povStreamController?.StartStream();
        menuBar?.Stream();
    }

    public void Record()
    {
        ResolveReferences();
        povStreamController?.StartRecord();
        menuBar?.Record();
    }

    public void StopStream()
    {
        ResolveReferences();
        povStreamController?.StopStream();
    }

    public void Stop()
    {
        ResolveReferences();
        povStreamController?.StopAllCapture();
        menuBar?.Stop();
    }

    public void ProcessorWhiteBalance() => ExecuteProcessorCommand(controller => controller.PressWhiteBalance(), "white balance");
    public void ProcessorFlash() => ExecuteProcessorCommand(controller => controller.PressLED(), "flash");
    public void ProcessorMoreFlash() => ExecuteProcessorCommand(controller => controller.PressLEDPlus(), "more flash");
    public void ProcessorLessFlash() => ExecuteProcessorCommand(controller => controller.PressLEDMinus(), "less flash");
    public void ProcessorBorderType() => ExecuteProcessorCommand(controller => controller.PressFrame(), "border type");
    public void ProcessorPowerOn() => ExecuteProcessorCommand(controller => controller.PowerOnToggle(), "power on");
    public void ProcessorPowerOff() => ExecuteProcessorCommand(controller => controller.PowerOnToggle(), "power off");
    public void ProcessorZoom() => ExecuteProcessorCommand(controller => controller.PressInOut(), "zoom");

    private void ExecuteProcessorCommand(System.Action<LED> action, string label)
    {
        ResolveReferences();

        bool serverReady = ledController != null && (ledController.IsProcessorOnline || ledController.ForceOnlineForTesting);
        bool panelReady = processorHandMenu != null && processorHandMenu.IsEyeMaxPanelActive;

        if (!serverReady || !panelReady)
        {
            Debug.Log("[HxtendVoiceCommandController] Ignored processor voice command '" + label + "' because EyeMAX is not online and visible.");
            return;
        }

        action?.Invoke(ledController);
    }

    private void RefreshMonitorBadges()
    {
        if (monitorTargets == null)
            return;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            if (monitorTargets[i] != null)
                monitorTargets[i].RefreshLanguage();
        }
    }

    private void OnInitializationFailed(InitializationException exception)
    {
        Debug.LogWarning("[HxtendVoiceCommandController] Recognissimo initialization failed: " + exception.Message);
        RecoverRecognizerSoon();
    }

    private void OnRuntimeFailed(RuntimeException exception)
    {
        Debug.LogWarning("[HxtendVoiceCommandController] Recognissimo runtime failed: " + exception.Message);
        RecoverRecognizerSoon();
    }

    private void OnRecognizerStarted()
    {
        if (IsRuntimeMicrophoneRecording())
        {
            Debug.Log("[HxtendVoiceCommandController] Recognissimo voice commands are listening.");
        }
        else
        {
            Debug.LogWarning("[HxtendVoiceCommandController] Recognissimo started, waiting for microphone recording.");
        }
    }

    private void OnRecognizerFinished()
    {
        Debug.Log("[HxtendVoiceCommandController] Recognissimo voice commands stopped.");
        RecoverRecognizerSoon();
    }

    private bool IsRuntimeMicrophoneRecording()
    {
        return microphoneSpeechSource != null &&
               microphoneSpeechSource.enabled &&
               !microphoneSpeechSource.IsPaused &&
               microphoneSpeechSource.IsRecording;
    }

    private void RecoverRecognizerSoon()
    {
        if (!Application.isPlaying || recognitionPaused)
            return;

        if (Time.realtimeSinceStartup - lastRecoveryAt < 1.25f)
            return;

        lastRecoveryAt = Time.realtimeSinceStartup;
        StartCoroutine(RecoverRecognizerRoutine());
    }

    private IEnumerator RecoverRecognizerRoutine()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        ResolveReferences();
        ConfigureRecognizer();
        RestartRecognizer(true);
    }

    private struct VoiceCommandPhrases
    {
        public string MonitorOne;
        public string MonitorTwo;
        public string Up;
        public string Down;
        public string Left;
        public string Right;
        public string ZoomIn;
        public string ZoomOut;
        public string FollowMe;
        public string FollowMeAllMonitors;
        public string StopFollowMe;
        public string StopFollowMeAllMonitors;
        public string Increase;
        public string Decrease;
        public string ResetPosition;
        public string RecenterObjects;
        public string LayoutOne;
        public string LayoutTwo;
        public string ShowAitrol;
        public string CloseAitrol;
        public string ShowVoiceCommands;
        public string CloseVoiceCommands;
        public string Inch55;
        public string Inch65;
        public string Inch75;
        public string Inch95;
        public string Inch120;
        public string Settings;
        public string Capture;
        public string Stream;
        public string Record;
        public string StopStream;
        public string Stop;
        public string ProcessorWhiteBalance;
        public string ProcessorFlash;
        public string ProcessorMoreFlash;
        public string ProcessorLessFlash;
        public string ProcessorBorderType;
        public string ProcessorPowerOn;
        public string ProcessorPowerOff;
        public string ProcessorZoom;

        public static VoiceCommandPhrases SupplementsFor(HxtendLanguageCode language)
        {
            switch (language)
            {
                case HxtendLanguageCode.Spanish:
                    return new VoiceCommandPhrases
                    {
                        MonitorOne = "pantalla uno|pantalla 1",
                        MonitorTwo = "pantalla dos|pantalla 2",
                        FollowMe = "sigueme|sígueme",
                        FollowMeAllMonitors = "sigueme todos los monitores|sígueme todos los monitores|seguir todos",
                        StopFollowMeAllMonitors = "detener todos los monitores|detener seguimiento de todos|dejar de seguir todos",
                        StopFollowMe = "deja de seguir|parar seguimiento",
                        ZoomIn = "acercar zoom|agrandar",
                        ZoomOut = "alejar zoom|reducir",
                        ResetPosition = "reiniciar posicion|restablecer posicion",
                        RecenterObjects = "centrar objeto|centrar objetos",
                        Settings = "configuracion|ajustes",
                        ProcessorWhiteBalance = "balance de blancos|blancos",
                        ProcessorFlash = "flash|linterna|luz",
                        ProcessorMoreFlash = "mas flash|más flash|subir flash|aumentar luz",
                        ProcessorLessFlash = "menos flash|bajar flash|disminuir luz",
                        ProcessorBorderType = "tipo de borde|borde|marco",
                        ProcessorPowerOn = "encender|prender|power on",
                        ProcessorPowerOff = "apagar|power off",
                        ProcessorZoom = "zoom|acercamiento"
                    };
                case HxtendLanguageCode.German:
                    return new VoiceCommandPhrases
                    {
                        FollowMeAllMonitors = "alle monitore folge mir|alle monitore folgen",
                        StopFollowMeAllMonitors = "alle monitore nicht mehr folgen|stoppe alle monitore",
                        ZoomIn = "zoom hinein|naeher",
                        ZoomOut = "zoom heraus|weiter weg",
                        ResetPosition = "position zuruecksetzen",
                        ProcessorWhiteBalance = "weißabgleich|weissabgleich",
                        ProcessorFlash = "blitz|licht",
                        ProcessorMoreFlash = "mehr blitz|mehr licht",
                        ProcessorLessFlash = "weniger blitz|weniger licht",
                        ProcessorBorderType = "randtyp|rahmen",
                        ProcessorPowerOn = "einschalten",
                        ProcessorPowerOff = "ausschalten",
                        ProcessorZoom = "zoom"
                    };
                case HxtendLanguageCode.Italian:
                    return new VoiceCommandPhrases
                    {
                        FollowMeAllMonitors = "seguimi tutti i monitor|segui tutti i monitor",
                        StopFollowMeAllMonitors = "ferma tutti i monitor|smetti di seguire tutti",
                        ProcessorWhiteBalance = "bilanciamento del bianco|bilanciamento bianco",
                        ProcessorFlash = "flash|luce",
                        ProcessorMoreFlash = "piu flash|più flash|aumenta luce",
                        ProcessorLessFlash = "meno flash|diminuisci luce",
                        ProcessorBorderType = "tipo bordo|cornice",
                        ProcessorPowerOn = "accendi",
                        ProcessorPowerOff = "spegni",
                        ProcessorZoom = "zoom"
                    };
                case HxtendLanguageCode.French:
                    return new VoiceCommandPhrases
                    {
                        FollowMe = "suis-moi|suis moi",
                        FollowMeAllMonitors = "suis moi tous les moniteurs|suivre tous les moniteurs",
                        StopFollowMeAllMonitors = "arreter tous les moniteurs|arrêter tous les moniteurs|arrete de suivre tous",
                        StopFollowMe = "arrete de suivre|arrête de suivre",
                        ZoomOut = "dezoomer|dézoomer",
                        ResetPosition = "reinitialiser position|réinitialiser position",
                        RecenterObjects = "recentre objets|recentrer les objets",
                        Settings = "reglages|réglages|parametres|paramètres",
                        ProcessorWhiteBalance = "balance des blancs",
                        ProcessorFlash = "flash|lumiere|lumière",
                        ProcessorMoreFlash = "plus de flash|augmenter lumiere|augmenter lumière",
                        ProcessorLessFlash = "moins de flash|reduire lumiere|réduire lumière",
                        ProcessorBorderType = "type de bordure|cadre",
                        ProcessorPowerOn = "allumer",
                        ProcessorPowerOff = "eteindre|éteindre",
                        ProcessorZoom = "zoom"
                    };
                case HxtendLanguageCode.Russian:
                    return new VoiceCommandPhrases
                    {
                        FollowMeAllMonitors = "все мониторы следуйте за мной",
                        StopFollowMeAllMonitors = "остановить все мониторы",
                        ProcessorWhiteBalance = "баланс белого",
                        ProcessorFlash = "вспышка|свет",
                        ProcessorMoreFlash = "больше света|ярче",
                        ProcessorLessFlash = "меньше света|темнее",
                        ProcessorBorderType = "тип рамки|рамка",
                        ProcessorPowerOn = "включить",
                        ProcessorPowerOff = "выключить",
                        ProcessorZoom = "зум"
                    };
                case HxtendLanguageCode.Portuguese:
                    return new VoiceCommandPhrases
                    {
                        FollowMe = "siga-me|siga me",
                        FollowMeAllMonitors = "siga me todos os monitores|seguir todos os monitores",
                        StopFollowMeAllMonitors = "parar todos os monitores|parar de seguir todos",
                        ResetPosition = "reiniciar posicao|redefinir posicao",
                        RecenterObjects = "centralizar objeto|centralizar objetos",
                        Settings = "configuracoes|configurações",
                        ProcessorWhiteBalance = "balanco de brancos|balanço de brancos|balanco branco",
                        ProcessorFlash = "flash|luz",
                        ProcessorMoreFlash = "mais flash|aumentar luz",
                        ProcessorLessFlash = "menos flash|diminuir luz",
                        ProcessorBorderType = "tipo de borda|borda|moldura",
                        ProcessorPowerOn = "ligar",
                        ProcessorPowerOff = "desligar",
                        ProcessorZoom = "zoom"
                    };
                default:
                    return new VoiceCommandPhrases();
            }
        }

        public static VoiceCommandPhrases For(HxtendLanguageCode language)
        {
            switch (language)
            {
                case HxtendLanguageCode.Spanish:
                    return new VoiceCommandPhrases { MonitorOne = "monitor uno|monitor 1", MonitorTwo = "monitor dos|monitor 2", Up = "arriba", Down = "abajo", Left = "izquierda", Right = "derecha", ZoomIn = "acercar|aumentar zoom", ZoomOut = "alejar|reducir zoom", FollowMe = "sígueme|seguir", FollowMeAllMonitors = "sígueme todos los monitores|seguir todos los monitores|follow me all monitors", StopFollowMe = "detener seguimiento|deja de seguirme", Increase = "aumentar", Decrease = "disminuir", ResetPosition = "reiniciar posición", RecenterObjects = "recentrar objetos|centrar objetos", LayoutOne = "diseño uno|diseño 1", LayoutTwo = "diseño dos|diseño 2", ShowAitrol = "mostrar aitrol|abrir aitrol", CloseAitrol = "cerrar aitrol", ShowVoiceCommands = "mostrar comandos de voz", CloseVoiceCommands = "cerrar comandos de voz", Inch55 = "55 pulgadas|cincuenta y cinco pulgadas|55 inch|fifty five inch|fifty-five inch", Inch65 = "65 pulgadas|sesenta y cinco pulgadas|65 inch|sixty five inch|sixty-five inch", Inch75 = "75 pulgadas|setenta y cinco pulgadas|75 inch|seventy five inch|seventy-five inch", Inch95 = "95 pulgadas|noventa y cinco pulgadas|95 inch|ninety five inch|ninety-five inch", Inch120 = "120 pulgadas|ciento veinte pulgadas|120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "ajustes|configuración", Capture = "captura", Stream = "transmitir|iniciar stream|iniciar transmisión|comenzar stream|stream|start stream|start streaming", Record = "grabar|iniciar grabación|record|start recording", StopStream = "detener stream|detener transmisión|parar stream|cerrar stream|stop stream|stop streaming", Stop = "detener|stop|stop capture|stop recording" };
                case HxtendLanguageCode.German:
                    return new VoiceCommandPhrases { MonitorOne = "monitor eins|monitor 1", MonitorTwo = "monitor zwei|monitor 2", Up = "hoch", Down = "runter", Left = "links", Right = "rechts", ZoomIn = "vergrößern|zoom rein", ZoomOut = "verkleinern|zoom raus", FollowMe = "folge mir", StopFollowMe = "folge mir nicht mehr", Increase = "erhöhen", Decrease = "verringern", ResetPosition = "position zurücksetzen", RecenterObjects = "objekte zentrieren", LayoutOne = "layout eins|layout 1", LayoutTwo = "layout zwei|layout 2", ShowAitrol = "aitrol anzeigen|aitrol öffnen", CloseAitrol = "aitrol schließen", ShowVoiceCommands = "sprachbefehle anzeigen", CloseVoiceCommands = "sprachbefehle schließen", Inch55 = "55 zoll|fünfundfünfzig zoll|55 inch|fifty five inch|fifty-five inch", Inch65 = "65 zoll|fünfundsechzig zoll|65 inch|sixty five inch|sixty-five inch", Inch75 = "75 zoll|fünfundsiebzig zoll|75 inch|seventy five inch|seventy-five inch", Inch95 = "95 zoll|fünfundneunzig zoll|95 inch|ninety five inch|ninety-five inch", Inch120 = "120 zoll|hundertzwanzig zoll|120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "einstellungen", Capture = "aufnahme", Stream = "stream|stream starten|start stream", Record = "aufnehmen|aufnahme starten|record", StopStream = "stream stoppen|stop stream", Stop = "stopp|stop" };
                case HxtendLanguageCode.Italian:
                    return new VoiceCommandPhrases { MonitorOne = "monitor uno|monitor 1", MonitorTwo = "monitor due|monitor 2", Up = "su", Down = "giù|giu", Left = "sinistra", Right = "destra", ZoomIn = "ingrandisci|zoom avanti", ZoomOut = "riduci|zoom indietro", FollowMe = "seguimi", StopFollowMe = "smetti di seguirmi", Increase = "aumenta", Decrease = "diminuisci", ResetPosition = "ripristina posizione", RecenterObjects = "ricentra oggetti", LayoutOne = "layout uno|layout 1", LayoutTwo = "layout due|layout 2", ShowAitrol = "mostra aitrol|apri aitrol", CloseAitrol = "chiudi aitrol", ShowVoiceCommands = "mostra comandi vocali", CloseVoiceCommands = "chiudi comandi vocali", Inch55 = "55 pollici|cinquantacinque pollici|55 inch|fifty five inch|fifty-five inch", Inch65 = "65 pollici|sessantacinque pollici|65 inch|sixty five inch|sixty-five inch", Inch75 = "75 pollici|settantacinque pollici|75 inch|seventy five inch|seventy-five inch", Inch95 = "95 pollici|novantacinque pollici|95 inch|ninety five inch|ninety-five inch", Inch120 = "120 pollici|centoventi pollici|120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "impostazioni", Capture = "cattura", Stream = "stream|avvia stream|start stream", Record = "registra|avvia registrazione|record", StopStream = "ferma stream|interrompi stream|stop stream", Stop = "stop" };
                case HxtendLanguageCode.French:
                    return new VoiceCommandPhrases { MonitorOne = "moniteur un|moniteur 1", MonitorTwo = "moniteur deux|moniteur 2", Up = "haut", Down = "bas", Left = "gauche", Right = "droite", ZoomIn = "zoomer|agrandir", ZoomOut = "dézoomer|réduire", FollowMe = "suis moi", StopFollowMe = "arrête de suivre", Increase = "augmenter", Decrease = "diminuer", ResetPosition = "réinitialiser position", RecenterObjects = "recentrer objets", LayoutOne = "disposition un|disposition 1", LayoutTwo = "disposition deux|disposition 2", ShowAitrol = "afficher aitrol|ouvrir aitrol", CloseAitrol = "fermer aitrol", ShowVoiceCommands = "afficher commandes vocales", CloseVoiceCommands = "fermer commandes vocales", Inch55 = "55 pouces|cinquante cinq pouces|55 inch|fifty five inch|fifty-five inch", Inch65 = "65 pouces|soixante cinq pouces|65 inch|sixty five inch|sixty-five inch", Inch75 = "75 pouces|soixante quinze pouces|75 inch|seventy five inch|seventy-five inch", Inch95 = "95 pouces|quatre vingt quinze pouces|95 inch|ninety five inch|ninety-five inch", Inch120 = "120 pouces|cent vingt pouces|120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "réglages|paramètres", Capture = "capture", Stream = "diffuser|lancer stream|start stream", Record = "enregistrer|commencer enregistrement|record", StopStream = "arrêter stream|arrêter le stream|stop stream", Stop = "arrêter|stop" };
                case HxtendLanguageCode.Russian:
                    return new VoiceCommandPhrases { MonitorOne = "монитор один|монитор 1", MonitorTwo = "монитор два|монитор 2", Up = "вверх", Down = "вниз", Left = "влево", Right = "вправо", ZoomIn = "увеличить", ZoomOut = "уменьшить", FollowMe = "следуй за мной", StopFollowMe = "остановить слежение", Increase = "увеличить", Decrease = "уменьшить", ResetPosition = "сбросить позицию", RecenterObjects = "центрировать объекты", LayoutOne = "макет один|макет 1", LayoutTwo = "макет два|макет 2", ShowAitrol = "показать aitrol|открыть aitrol", CloseAitrol = "закрыть aitrol", ShowVoiceCommands = "показать голосовые команды", CloseVoiceCommands = "закрыть голосовые команды", Inch55 = "55 inch|fifty five inch|fifty-five inch", Inch65 = "65 inch|sixty five inch|sixty-five inch", Inch75 = "75 inch|seventy five inch|seventy-five inch", Inch95 = "95 inch|ninety five inch|ninety-five inch", Inch120 = "120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "настройки", Capture = "захват", Stream = "стрим|начать стрим|start stream", Record = "запись|начать запись|record", StopStream = "остановить стрим|stop stream", Stop = "стоп|stop" };
                case HxtendLanguageCode.Portuguese:
                    return new VoiceCommandPhrases { MonitorOne = "monitor um|monitor 1", MonitorTwo = "monitor dois|monitor 2", Up = "cima|para cima", Down = "baixo|para baixo", Left = "esquerda", Right = "direita", ZoomIn = "aumentar zoom|aproximar", ZoomOut = "diminuir zoom|afastar", FollowMe = "siga me|seguir", StopFollowMe = "parar de seguir", Increase = "aumentar", Decrease = "diminuir", ResetPosition = "reiniciar posição", RecenterObjects = "recentralizar objetos|centralizar objetos", LayoutOne = "layout um|layout 1", LayoutTwo = "layout dois|layout 2", ShowAitrol = "mostrar aitrol|abrir aitrol", CloseAitrol = "fechar aitrol", ShowVoiceCommands = "mostrar comandos de voz", CloseVoiceCommands = "fechar comandos de voz", Inch55 = "55 polegadas|cinquenta e cinco polegadas|55 inch|fifty five inch|fifty-five inch", Inch65 = "65 polegadas|sessenta e cinco polegadas|65 inch|sixty five inch|sixty-five inch", Inch75 = "75 polegadas|setenta e cinco polegadas|75 inch|seventy five inch|seventy-five inch", Inch95 = "95 polegadas|noventa e cinco polegadas|95 inch|ninety five inch|ninety-five inch", Inch120 = "120 polegadas|cento e vinte polegadas|120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "configurações", Capture = "captura", Stream = "transmitir|iniciar stream|iniciar transmissão|comecar stream|stream|start stream|start streaming", Record = "gravar|iniciar gravação|record|start recording", StopStream = "parar stream|parar transmissão|fechar stream|stop stream|stop streaming", Stop = "parar|stop|stop capture|stop recording" };
                case HxtendLanguageCode.Chinese:
                    return new VoiceCommandPhrases { MonitorOne = "显示器一|显示器 1", MonitorTwo = "显示器二|显示器 2", Up = "向上", Down = "向下", Left = "向左", Right = "向右", ZoomIn = "放大", ZoomOut = "缩小", FollowMe = "跟随我", StopFollowMe = "停止跟随", Increase = "增加", Decrease = "减少", ResetPosition = "重置位置", RecenterObjects = "重新居中对象", LayoutOne = "布局一|布局 1", LayoutTwo = "布局二|布局 2", ShowAitrol = "显示aitrol|打开aitrol", CloseAitrol = "关闭aitrol", ShowVoiceCommands = "显示语音命令", CloseVoiceCommands = "关闭语音命令", Inch55 = "55 inch|fifty five inch|fifty-five inch", Inch65 = "65 inch|sixty five inch|sixty-five inch", Inch75 = "75 inch|seventy five inch|seventy-five inch", Inch95 = "95 inch|ninety five inch|ninety-five inch", Inch120 = "120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", Settings = "设置", Capture = "捕获", Stream = "串流|开始串流|start stream", Record = "录制|开始录制|record", StopStream = "stop stream", Stop = "停止|stop" };
                default:
                    return new VoiceCommandPhrases { MonitorOne = "monitor one|monitor 1|monitor won", MonitorTwo = "monitor two|monitor 2|monitor to|monitor too", Up = "up", Down = "down", Left = "left", Right = "right", ZoomIn = "zoom in|zooming", ZoomOut = "zoom out", FollowMe = "follow me", FollowMeAllMonitors = "follow me all monitors|follow all monitors", StopFollowMe = "stop follow me|stop following", StopFollowMeAllMonitors = "stop all monitors|stop follow all monitors|stop following all monitors", Increase = "increase", Decrease = "decrease", ResetPosition = "reset position", RecenterObjects = "recenter objects|center objects", LayoutOne = "layout one|layout 1", LayoutTwo = "layout two|layout 2|layout to|layout too", ShowAitrol = "show a troll|show aitrol|show atrol|show a trial", CloseAitrol = "close a troll|close aitrol|close atrol|close a trial", ShowVoiceCommands = "show voice commands|show voice command", CloseVoiceCommands = "close voice commands|close voice command", Inch55 = "55 inch|55 inches|fifty five inch|fifty five inches|fifty-five inch|fifty-five inches", Inch65 = "65 inch|65 inches|sixty five inch|sixty five inches|sixty-five inch|sixty-five inches", Inch75 = "75 inch|75 inches|seventy five inch|seventy five inches|seventy-five inch|seventy-five inches", Inch95 = "95 inch|95 inches|ninety five inch|ninety five inches|ninety-five inch|ninety-five inches", Inch120 = "120 inch|120 inches|one hundred twenty inch|one hundred twenty inches|one twenty inch|one twenty inches|one hundred and twenty inch|one hundred and twenty inches", Settings = "settings", Capture = "capture", Stream = "stream|start stream|start streaming|show stream|open stream", Record = "record|start record|start recording", StopStream = "stop stream|stop streaming|close stream|end stream", Stop = "stop|stop capture|stop recording", ProcessorWhiteBalance = "white balance|wb", ProcessorFlash = "flash", ProcessorMoreFlash = "more flash|increase flash", ProcessorLessFlash = "less flash|decrease flash", ProcessorBorderType = "border type|boarder type|frame", ProcessorPowerOn = "power on|turn on", ProcessorPowerOff = "power off|power of|turn off", ProcessorZoom = "zoom" };
            }
        }
    }
}
