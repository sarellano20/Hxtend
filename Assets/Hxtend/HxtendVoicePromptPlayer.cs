using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

public class HxtendVoicePromptPlayer : MonoBehaviour
{
    private static HxtendVoicePromptPlayer persistentInstance;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip welcomeToHxtendClip;
    [SerializeField] private AudioClip selectProfileClip;
    [SerializeField] private AudioClip welcomeDoctorClip;
    [SerializeField] private AudioClip connectProcessorClip;
    [SerializeField] private bool useTextToSpeechForDoctorName = true;
    [SerializeField] private bool useLocalizedTextToSpeech = false;
    [SerializeField] private HxtendLanguageManager languageManager;
    [SerializeField] private float androidSpeechRate = 0.92f;
    [SerializeField] private float androidPitch = 1.08f;
    [SerializeField] private string preferredAndroidVoiceName = "";

    private const float AndroidTtsWarmupRetrySeconds = 0.75f;
    private const float AndroidTtsInitializationTimeoutSeconds = 8.0f;
    private const float AndroidFallbackTimeoutSeconds = 3.0f;
    private const float AndroidNameFallbackTimeoutSeconds = 14.0f;
    // Patient answers must interrupt any welcome/prompt that is still queued.
    // TextToSpeech.QUEUE_FLUSH is the same mode used by the working tutorial
    // voice in this project and avoids answers waiting forever behind old audio.
    private const int AndroidQueueFlush = 0;
    private const int AndroidQueueAdd = 1;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject androidTextToSpeech;
    private TextToSpeechInitListener androidTextToSpeechListener;
    private AndroidJavaObject androidActivity;
    private AndroidJavaObject androidLocale;
    private bool androidTtsReady;
    private bool androidTtsConfigurePending;
    private bool androidAudioAttributesConfigured;
    private bool hasAndroidConfiguredLanguage;
    private HxtendLanguageCode androidConfiguredLanguage;
    private float nextAndroidTtsWarmupAt;
    private float androidTtsInitializationStartedAt;
    private int androidUtteranceSequence;
    private readonly Queue<AndroidSpeechRequest> androidSpeechQueue = new Queue<AndroidSpeechRequest>();
#endif
    private Coroutine androidSpeechRetryRoutine;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private object windowsSpeechSynthesizer;
    private System.Type windowsSpeechSynthesizerType;
#if UNITY_EDITOR_WIN
    private System.Diagnostics.Process windowsPowerShellSpeechProcess;
#endif
#endif

    private struct AndroidSpeechRequest
    {
        public string Message;
        public AudioClip FallbackClip;
        public bool AllowFallbackClip;
        public bool FlushExistingAudio;
        public HxtendLanguageCode Language;
        public float QueuedAt;
    }

    public static HxtendVoicePromptPlayer EnsureInstance()
    {
        if (persistentInstance != null)
            return persistentInstance;

        HxtendVoicePromptPlayer existing = FindObjectOfType<HxtendVoicePromptPlayer>(true);
        if (existing != null)
            return existing;

        GameObject host = new GameObject("HxtendVoicePrompts_Runtime");
        return host.AddComponent<HxtendVoicePromptPlayer>();
    }

    private void Awake()
    {
        if (persistentInstance != null && persistentInstance != this)
        {
            Destroy(gameObject);
            return;
        }

        persistentInstance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        useLocalizedTextToSpeech = true;
        useTextToSpeechForDoctorName = true;

        ResolveLanguageManager();

        ConfigureAudioSource();
        PreloadClips();
        WarmPlatformVoice();
    }

    private void OnValidate()
    {
        useLocalizedTextToSpeech = true;
        useTextToSpeechForDoctorName = true;
    }

    private void OnEnable()
    {
        ResolveLanguageManager();
    }

    private void Start()
    {
        ResolveLanguageManager();
        WarmPlatformVoice();
    }

    private void Update()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        FlushAndroidSpeechQueue();
#endif
    }

    private void OnDisable()
    {
        if (languageManager != null)
            languageManager.LanguageChanged -= OnLanguageChanged;
    }

    private void ResolveLanguageManager()
    {
        HxtendLanguageManager nextManager = HxtendLanguageManager.Instance != null
            ? HxtendLanguageManager.Instance
            : FindObjectOfType<HxtendLanguageManager>();

        if (languageManager != nextManager)
        {
            if (languageManager != null)
                languageManager.LanguageChanged -= OnLanguageChanged;

            languageManager = nextManager;

            if (languageManager != null)
            {
                languageManager.LanguageChanged -= OnLanguageChanged;
                languageManager.LanguageChanged += OnLanguageChanged;
            }
        }

        if (languageManager != null &&
            HxtendLanguageManager.HasSavedLanguage &&
            languageManager.CurrentLanguage != HxtendLanguageManager.SavedLanguage)
        {
            languageManager.SetLanguage(HxtendLanguageManager.SavedLanguage);
        }
    }

    private void ConfigureAudioSource()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 1f;
        audioSource.priority = 16;
        audioSource.dopplerLevel = 0f;
        audioSource.ignoreListenerPause = true;
    }

    private void PreloadClips()
    {
        PreloadClip(welcomeToHxtendClip);
        PreloadClip(selectProfileClip);
        PreloadClip(welcomeDoctorClip);
        PreloadClip(connectProcessorClip);
    }

    private static void PreloadClip(AudioClip clip)
    {
        if (clip == null)
            return;

        if (clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
    }

    public void PlayStartupPrompt()
    {
        if (TrySpeakLocalized("Welcome to Hxtend, your holographic app", welcomeToHxtendClip))
            return;

        PlayClip(welcomeToHxtendClip);
    }

    public void PlaySelectLanguagePrompt()
    {
        TrySpeakLocalized("Please select your language", null);
    }

    public void PlayLanguageSelectedPrompt()
    {
        TrySpeakLocalized("Language selected", null);
    }

    public void PlaySelectProfilePrompt()
    {
        if (TrySpeakLocalized("Please select your profile", selectProfileClip))
            return;

        PlayClip(selectProfileClip);
    }

    public void PlayDoctorWelcome(string doctorName)
    {
        if (useTextToSpeechForDoctorName)
        {
            HxtendLanguageCode promptLanguage = ResolvePromptLanguage();
            string message = BuildDoctorWelcomeMessage(doctorName, promptLanguage);
            if (TrySpeakWithPlatformVoice(message, welcomeDoctorClip, false, promptLanguage))
                return;
        }

        PlayClip(welcomeDoctorClip);
    }

    private void ScheduleAndroidSpeechRetry()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidSpeechRetryRoutine != null || !isActiveAndEnabled)
            return;

        androidSpeechRetryRoutine = StartCoroutine(AndroidSpeechRetryRoutine());
#endif
    }

    private IEnumerator AndroidSpeechRetryRoutine()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        while (androidSpeechQueue.Count > 0)
        {
            WarmPlatformVoice();
            FlushAndroidSpeechQueue();
            ExpireAndroidSpeechQueue();
            yield return new WaitForSecondsRealtime(0.25f);
        }
#else
        yield return null;
#endif
        androidSpeechRetryRoutine = null;
    }

    public void PlayConnectProcessorPrompt()
    {
        if (TrySpeakLocalized("Please connect a processor", connectProcessorClip))
            return;

        PlayClip(connectProcessorClip);
    }

    public bool SpeakRuntimeText(string message, string languageCode = "es")
    {
#if !UNITY_ANDROID || UNITY_EDITOR
        Debug.Log("[HxtendVoicePromptPlayer] Patient answer audio is Android/XREAL only; skipped outside the glasses runtime.");
        return false;
#else
        string normalizedMessage = (message ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedMessage))
            return false;

        HxtendLanguageCode language = ResolveSpeechLanguage(languageCode);
        List<string> chunks = SplitSpeechText(normalizedMessage, 3500);
        bool spoken = false;
        bool flushExistingAudio = true;
        for (int i = 0; i < chunks.Count; i++)
        {
            spoken = TrySpeakWithPlatformVoice(chunks[i], null, false, language, flushExistingAudio) || spoken;
            flushExistingAudio = false;
        }

        if (!spoken)
            Debug.LogError("[HxtendVoicePromptPlayer] Runtime voice could not be started. Check the Windows voice engine or the Android TTS engine.");

        return spoken;
#endif
    }

    public void StopRuntimeSpeech()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidSpeechQueue.Clear();
        androidTextToSpeech?.Call("stop");
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        StopWindowsSpeech();
#endif
        if (audioSource != null)
            audioSource.Stop();
    }

    private bool TrySpeakLocalized(string key, AudioClip fallbackClip)
    {
        if (!useLocalizedTextToSpeech)
            return false;

        ResolveLanguageManager();

        HxtendLanguageCode promptLanguage = ResolvePromptLanguage();
        string message = languageManager != null ? languageManager.Translate(key) : key;
        return TrySpeakWithPlatformVoice(message, fallbackClip, true, promptLanguage);
    }

    private HxtendLanguageCode ResolveSpeechLanguage(string languageCode)
    {
        string normalized = (languageCode ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.StartsWith("es")) return HxtendLanguageCode.Spanish;
        if (normalized.StartsWith("de")) return HxtendLanguageCode.German;
        if (normalized.StartsWith("it")) return HxtendLanguageCode.Italian;
        if (normalized.StartsWith("fr")) return HxtendLanguageCode.French;
        if (normalized.StartsWith("ru")) return HxtendLanguageCode.Russian;
        if (normalized.StartsWith("pt")) return HxtendLanguageCode.Portuguese;
        if (normalized.StartsWith("zh")) return HxtendLanguageCode.Chinese;
        if (normalized.StartsWith("ja")) return HxtendLanguageCode.Japanese;
        return ResolvePromptLanguage();
    }

    private static List<string> SplitSpeechText(string message, int maxLength)
    {
        List<string> chunks = new List<string>();
        string remaining = message ?? string.Empty;

        while (remaining.Length > maxLength)
        {
            int splitAt = remaining.LastIndexOfAny(new[] { '.', '!', '?', ';', '\n' }, maxLength - 1);
            if (splitAt < maxLength / 2)
                splitAt = remaining.LastIndexOf(' ', maxLength - 1);
            if (splitAt <= 0)
                splitAt = maxLength - 1;

            chunks.Add(remaining.Substring(0, splitAt + 1).Trim());
            remaining = remaining.Substring(splitAt + 1).TrimStart();
        }

        if (!string.IsNullOrWhiteSpace(remaining))
            chunks.Add(remaining);

        return chunks;
    }

    private HxtendLanguageCode ResolvePromptLanguage()
    {
        ResolveLanguageManager();
        return languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageManager.SavedLanguage;
    }

    private void PlayClip(AudioClip clip)
    {
        if (audioSource == null || clip == null)
            return;

        if (clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();

        audioSource.Stop();
        audioSource.PlayOneShot(clip);
    }

    private bool TrySpeakWithPlatformVoice(
        string message,
        AudioClip fallbackClip,
        bool allowFallbackClip,
        HxtendLanguageCode promptLanguage,
        bool flushExistingAudio = false)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            if (allowFallbackClip)
                PlayClip(fallbackClip);
            return allowFallbackClip && fallbackClip != null;
        }

        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            WarmPlatformVoice();
            QueueAndroidSpeech(message, fallbackClip, allowFallbackClip, promptLanguage, flushExistingAudio);
            FlushAndroidSpeechQueue();
            return true;
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            SpeakWithMacOSVoice(message);
            return true;
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (SpeakWithWindowsVoice(message, promptLanguage))
                return true;

#if UNITY_EDITOR_WIN
            if (SpeakWithWindowsPowerShellVoice(message, promptLanguage))
                return true;
#endif

            if (allowFallbackClip)
                PlayClip(fallbackClip);
            return allowFallbackClip && fallbackClip != null;
#else
            if (allowFallbackClip)
                PlayClip(fallbackClip);
            return allowFallbackClip && fallbackClip != null;
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Voice prompt failed: " + e.Message);
            if (allowFallbackClip)
                PlayClip(fallbackClip);
            return allowFallbackClip && fallbackClip != null;
        }
    }

    private void QueueAndroidSpeech(
        string message,
        AudioClip fallbackClip,
        bool allowFallbackClip,
        HxtendLanguageCode promptLanguage,
        bool flushExistingAudio)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidSpeechQueue.Enqueue(new AndroidSpeechRequest
        {
            Message = message,
            FallbackClip = fallbackClip,
            AllowFallbackClip = allowFallbackClip,
            Language = promptLanguage,
            FlushExistingAudio = flushExistingAudio,
            QueuedAt = Time.realtimeSinceStartup
        });
        ScheduleAndroidSpeechRetry();
#endif
    }

    private void SpeakWithMacOSVoice(string message)
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        string voiceName = ResolveMacOSVoiceName();
        string arguments = string.IsNullOrWhiteSpace(voiceName)
            ? QuoteProcessArgument(message)
            : "-v " + QuoteProcessArgument(voiceName) + " " + QuoteProcessArgument(message);

        System.Diagnostics.Process.Start("say", arguments);
#endif
    }

    private bool SpeakWithWindowsVoice(string message, HxtendLanguageCode language)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            EnsureWindowsSpeechSynthesizer();
            if (windowsSpeechSynthesizer == null || windowsSpeechSynthesizerType == null)
                return false;

            windowsSpeechSynthesizerType
                .GetMethod("SpeakAsyncCancelAll", System.Type.EmptyTypes)
                ?.Invoke(windowsSpeechSynthesizer, null);

            SelectWindowsFemaleVoice(language);
            windowsSpeechSynthesizerType.GetProperty("Rate")?.SetValue(windowsSpeechSynthesizer, 0, null);
            windowsSpeechSynthesizerType.GetProperty("Volume")?.SetValue(windowsSpeechSynthesizer, 100, null);

            MethodInfo speakAsync = windowsSpeechSynthesizerType.GetMethod(
                "SpeakAsync",
                new[] { typeof(string) });
            if (speakAsync == null)
                return false;

            speakAsync.Invoke(windowsSpeechSynthesizer, new object[] { message });
            Debug.Log("[HxtendVoicePromptPlayer] Windows Editor TTS started through the Unity runtime.");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Windows editor TTS failed: " + e.Message);
            return false;
        }
#else
        return false;
#endif
    }

#if UNITY_EDITOR_WIN
    private bool SpeakWithWindowsPowerShellVoice(string message, HxtendLanguageCode language)
    {
        try
        {
            StopWindowsPowerShellSpeech();

            string textBase64 = System.Convert.ToBase64String(
                System.Text.Encoding.UTF8.GetBytes(message ?? string.Empty));
            string cultureName = WindowsSpeechCultureName(language);
            string script =
                "$ErrorActionPreference = 'Stop'; " +
                "Add-Type -AssemblyName System.Speech; " +
                "$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                "try { " +
                "$synth.Rate = 0; $synth.Volume = 100; " +
                "$culture = New-Object System.Globalization.CultureInfo -ArgumentList '" + cultureName + "'; " +
                "try { $synth.SelectVoiceByHints([System.Speech.Synthesis.VoiceGender]::Female, [System.Speech.Synthesis.VoiceAge]::Adult, 1, $culture) } catch {} " +
                "$text = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('" + textBase64 + "')); " +
                "$synth.Speak($text) " +
                "} finally { $synth.Dispose() }";
            string encodedCommand = System.Convert.ToBase64String(
                System.Text.Encoding.Unicode.GetBytes(script));
            string systemDirectory = System.Environment.GetFolderPath(
                System.Environment.SpecialFolder.System);
            string powerShellPath = System.IO.Path.Combine(
                systemDirectory,
                "WindowsPowerShell\\v1.0\\powershell.exe");

            if (!System.IO.File.Exists(powerShellPath))
                powerShellPath = "powershell.exe";

            windowsPowerShellSpeechProcess = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo
                {
                    FileName = powerShellPath,
                    Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encodedCommand,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                });

            if (windowsPowerShellSpeechProcess == null)
                return false;

            Debug.Log("[HxtendVoicePromptPlayer] Windows Editor TTS started through System.Speech.");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Windows Editor TTS fallback failed: " + e.Message);
            StopWindowsPowerShellSpeech();
            return false;
        }
    }

    private void StopWindowsPowerShellSpeech()
    {
        if (windowsPowerShellSpeechProcess == null)
            return;

        try
        {
            if (!windowsPowerShellSpeechProcess.HasExited)
                windowsPowerShellSpeechProcess.Kill();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Could not stop Windows Editor TTS: " + e.Message);
        }
        finally
        {
            windowsPowerShellSpeechProcess.Dispose();
            windowsPowerShellSpeechProcess = null;
        }
    }
#endif

    private void EnsureWindowsSpeechSynthesizer()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (windowsSpeechSynthesizer != null && windowsSpeechSynthesizerType != null)
            return;

        Assembly speechAssembly = null;
        try
        {
            speechAssembly = Assembly.Load("System.Speech");
        }
        catch
        {
            // Unity may already have loaded the assembly under its full name.
            Assembly[] loadedAssemblies = System.AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loadedAssemblies.Length; i++)
            {
                if (loadedAssemblies[i].GetType("System.Speech.Synthesis.SpeechSynthesizer") != null)
                {
                    speechAssembly = loadedAssemblies[i];
                    break;
                }
            }
        }

        if (speechAssembly == null)
            throw new System.InvalidOperationException("System.Speech is not available in this Windows editor.");

        windowsSpeechSynthesizerType = speechAssembly.GetType(
            "System.Speech.Synthesis.SpeechSynthesizer");
        if (windowsSpeechSynthesizerType == null)
            throw new System.InvalidOperationException("SpeechSynthesizer type is not available.");

        windowsSpeechSynthesizer = System.Activator.CreateInstance(windowsSpeechSynthesizerType);
#endif
    }

    private void SelectWindowsFemaleVoice(HxtendLanguageCode language)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (windowsSpeechSynthesizer == null || windowsSpeechSynthesizerType == null)
            return;

        System.Type voiceGenderType = windowsSpeechSynthesizerType.Assembly.GetType(
            "System.Speech.Synthesis.VoiceGender");
        System.Type voiceAgeType = windowsSpeechSynthesizerType.Assembly.GetType(
            "System.Speech.Synthesis.VoiceAge");
        CultureInfo culture = new CultureInfo(WindowsSpeechCultureName(language));

        MethodInfo selectVoice = windowsSpeechSynthesizerType.GetMethod(
            "SelectVoice",
            new[] { typeof(string) });
        MethodInfo getInstalledVoices = windowsSpeechSynthesizerType.GetMethod(
            "GetInstalledVoices",
            System.Type.EmptyTypes);

        if (selectVoice != null && getInstalledVoices != null)
        {
            IEnumerable installedVoices = getInstalledVoices.Invoke(
                windowsSpeechSynthesizer,
                null) as IEnumerable;
            if (installedVoices != null)
            {
                foreach (object installedVoice in installedVoices)
                {
                    if (installedVoice == null)
                        continue;

                    PropertyInfo voiceInfoProperty = installedVoice.GetType().GetProperty("VoiceInfo");
                    object voiceInfo = voiceInfoProperty?.GetValue(installedVoice, null);
                    string voiceName = voiceInfo?.GetType().GetProperty("Name")?.GetValue(voiceInfo, null) as string;
                    string gender = voiceInfo?.GetType().GetProperty("Gender")?.GetValue(voiceInfo, null)?.ToString();
                    CultureInfo voiceCulture = voiceInfo?.GetType().GetProperty("Culture")?.GetValue(voiceInfo, null) as CultureInfo;
                    bool spanish = voiceCulture != null &&
                        voiceCulture.Name.StartsWith(culture.TwoLetterISOLanguageName, System.StringComparison.OrdinalIgnoreCase);
                    bool likelyFemale = string.Equals(gender, "Female", System.StringComparison.OrdinalIgnoreCase) ||
                        IsLikelyFemaleVoice(voiceName);

                    if (spanish && likelyFemale && !string.IsNullOrWhiteSpace(voiceName))
                    {
                        selectVoice.Invoke(windowsSpeechSynthesizer, new object[] { voiceName });
                        return;
                    }
                }
            }
        }

        // If a localized female voice is not installed, still ask Windows for
        // the best available female voice instead of silently losing speech.
        MethodInfo selectVoiceByHints = windowsSpeechSynthesizerType.GetMethod(
            "SelectVoiceByHints",
            new[] { voiceGenderType, voiceAgeType, typeof(int), typeof(CultureInfo) });
        if (selectVoiceByHints != null && voiceGenderType != null && voiceAgeType != null)
        {
            object female = System.Enum.Parse(voiceGenderType, "Female");
            object adult = System.Enum.Parse(voiceAgeType, "Adult");
            selectVoiceByHints.Invoke(
                windowsSpeechSynthesizer,
                new[] { female, adult, (object)1, culture });
        }
#endif
    }

    private static string WindowsSpeechCultureName(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.German: return "de-DE";
            case HxtendLanguageCode.Italian: return "it-IT";
            case HxtendLanguageCode.French: return "fr-FR";
            case HxtendLanguageCode.Russian: return "ru-RU";
            case HxtendLanguageCode.Portuguese: return "pt-PT";
            case HxtendLanguageCode.Chinese: return "zh-CN";
            case HxtendLanguageCode.Japanese: return "ja-JP";
            default: return "es-ES";
        }
    }

    private void StopWindowsSpeech()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
#if UNITY_EDITOR_WIN
        StopWindowsPowerShellSpeech();
#endif
        try
        {
            windowsSpeechSynthesizerType
                ?.GetMethod("SpeakAsyncCancelAll", System.Type.EmptyTypes)
                ?.Invoke(windowsSpeechSynthesizer, null);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Windows editor TTS stop failed: " + e.Message);
        }
#endif
    }

    private string ResolveMacOSVoiceName()
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        ResolveLanguageManager();
        HxtendLanguageCode language = languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageManager.SavedLanguage;

        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                return "Mónica";
            case HxtendLanguageCode.German:
                return "Anna";
            case HxtendLanguageCode.Italian:
                return "Alice";
            case HxtendLanguageCode.French:
                return "Thomas";
            case HxtendLanguageCode.Russian:
                return "Milena";
            case HxtendLanguageCode.Portuguese:
                return "Joana";
            case HxtendLanguageCode.Chinese:
                return "Tingting";
            case HxtendLanguageCode.Japanese:
                return "Kyoko";
            default:
                return "Samantha";
        }
#else
        return null;
#endif
    }

    private static string QuoteProcessArgument(string value)
    {
        return "\"" + (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private void WarmPlatformVoice()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech != null)
        {
            if (androidTtsReady)
                return;

            // A Beam can report a stale TextToSpeech object when the speech
            // engine is still starting. Recreate it after a bounded timeout so
            // the patient answer is not left in the queue forever.
            if (Time.realtimeSinceStartup - androidTtsInitializationStartedAt < AndroidTtsInitializationTimeoutSeconds)
                return;

            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TextToSpeech initialization timed out; restarting the speech engine.");
            try
            {
                androidTextToSpeech.Call("shutdown");
            }
            catch
            {
                // The Java object may already have been released.
            }

            androidTextToSpeech.Dispose();
            androidTextToSpeech = null;
        }

        if (Time.realtimeSinceStartup < nextAndroidTtsWarmupAt)
            return;

        nextAndroidTtsWarmupAt = Time.realtimeSinceStartup + AndroidTtsWarmupRetrySeconds;

        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                androidActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                Debug.Log("[HxtendVoicePromptPlayer] Initializing Android TextToSpeech for the XREAL runtime.");
                androidTextToSpeechListener = new TextToSpeechInitListener(OnAndroidTtsReady, OnAndroidTtsFailed);
                androidTextToSpeech = new AndroidJavaObject("android.speech.tts.TextToSpeech", androidActivity, androidTextToSpeechListener);
                androidTtsInitializationStartedAt = Time.realtimeSinceStartup;
                androidTtsConfigurePending = true;
                androidAudioAttributesConfigured = false;
                hasAndroidConfiguredLanguage = false;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS warmup failed: " + e.Message);
            androidTtsReady = false;
            androidTtsConfigurePending = false;
            androidAudioAttributesConfigured = false;
            hasAndroidConfiguredLanguage = false;
            androidTtsInitializationStartedAt = 0f;
            androidTextToSpeech = null;
        }
#endif
    }

    private void OnLanguageChanged(HxtendLanguageCode language)
    {
        ResolveLanguageManager();
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (androidTextToSpeech != null)
            {
                androidTtsConfigurePending = true;
                hasAndroidConfiguredLanguage = false;
            }
            else
            {
                WarmPlatformVoice();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS language switch failed: " + e.Message);
            androidTtsReady = false;
            androidTtsConfigurePending = false;
        }
#endif
    }

    private AndroidJavaObject CreateAndroidLocale(HxtendLanguageCode language)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
        {
            string languageTag = AndroidLanguageTagFor(language);
            try
            {
                string languageCode = AndroidLanguageCodeFor(language);
                string countryCode = AndroidCountryCodeFor(language);
                return new AndroidJavaObject("java.util.Locale", languageCode, countryCode);
            }
            catch
            {
                try
                {
                    return localeClass.CallStatic<AndroidJavaObject>("forLanguageTag", languageTag);
                }
                catch
                {
                    string localeField = AndroidLocaleFieldFor(language);
                    return localeClass.GetStatic<AndroidJavaObject>(localeField);
                }
            }
        }
#else
        return null;
#endif
    }

    private void OnAndroidTtsReady()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTtsReady = true;
        androidTtsConfigurePending = true;
        androidTtsInitializationStartedAt = 0f;
        Debug.Log("[HxtendVoicePromptPlayer] Android TextToSpeech is ready; queued patient answers can now be spoken through the device audio route.");
#endif
    }

    private void OnAndroidTtsFailed()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Debug.LogError("[HxtendVoicePromptPlayer] Android TextToSpeech initialization failed. Install/enable an Android speech engine (for example Google Speech Services) on the Beam/phone.");
        androidTtsReady = false;
        androidTtsConfigurePending = false;
        androidAudioAttributesConfigured = false;
        hasAndroidConfiguredLanguage = false;
        androidTtsInitializationStartedAt = 0f;
        androidTextToSpeech?.Dispose();
        androidTextToSpeech = null;
#endif
    }

    private void FlushAndroidSpeechQueue()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
        {
            if (androidSpeechQueue.Count > 0)
                WarmPlatformVoice();

            return;
        }

        if (!androidTtsReady)
            return;

        if (androidSpeechQueue.Count == 0)
            return;

        while (androidSpeechQueue.Count > 0)
        {
            AndroidSpeechRequest request = androidSpeechQueue.Peek();
            if (string.IsNullOrWhiteSpace(request.Message))
            {
                androidSpeechQueue.Dequeue();
                continue;
            }

            bool spoken = SpeakAndroidNow(request);
            androidSpeechQueue.Dequeue();

            if (!spoken && request.AllowFallbackClip)
                PlayClip(request.FallbackClip);
            else if (!spoken)
                Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS request could not be started; no fallback clip was configured.");
        }
#endif
    }

    private void ExpireAndroidSpeechQueue()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        while (androidSpeechQueue.Count > 0)
        {
            AndroidSpeechRequest request = androidSpeechQueue.Peek();
            float timeout = request.AllowFallbackClip ? AndroidFallbackTimeoutSeconds : AndroidNameFallbackTimeoutSeconds;

            if (Time.realtimeSinceStartup - request.QueuedAt < timeout)
                break;

            androidSpeechQueue.Dequeue();

            if (request.AllowFallbackClip)
            {
                PlayClip(request.FallbackClip);
            }
            else
            {
                Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS was not ready; kept doctor name from being replaced by a generic clip.");
            }
        }
#endif
    }

    private void ConfigureAndroidTts(HxtendLanguageCode language)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
            return;

        if (!androidAudioAttributesConfigured)
        {
            ConfigureAndroidAudioAttributes();
            androidAudioAttributesConfigured = true;
        }

        bool languageChanged = !hasAndroidConfiguredLanguage || androidConfiguredLanguage != language || androidTtsConfigurePending;
        if (languageChanged)
        {
            androidLocale?.Dispose();
            androidLocale = CreateAndroidLocale(language);

            int result = androidLocale != null ? androidTextToSpeech.Call<int>("setLanguage", androidLocale) : -1;
            if (result < 0)
            {
                AndroidJavaObject languageOnlyLocale = CreateAndroidLanguageOnlyLocale(language);
                if (languageOnlyLocale != null)
                {
                    result = androidTextToSpeech.Call<int>("setLanguage", languageOnlyLocale);
                    languageOnlyLocale.Dispose();
                }

                if (result < 0)
                    Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS locale not fully supported by installed voice engine. Install the matching Google Speech Services voice for native pronunciation.");
            }

            TrySelectBestAndroidVoice(language);
            androidConfiguredLanguage = language;
            hasAndroidConfiguredLanguage = true;
            androidTtsConfigurePending = false;
        }

        androidTextToSpeech.Call<int>("setSpeechRate", androidSpeechRate);
        androidTextToSpeech.Call<int>("setPitch", androidPitch);
#endif
    }

    private void ConfigureAndroidAudioAttributes()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
            return;

        try
        {
            using (AndroidJavaObject builder = new AndroidJavaObject("android.media.AudioAttributes$Builder"))
            {
                builder.Call<AndroidJavaObject>("setUsage", 1);
                builder.Call<AndroidJavaObject>("setContentType", 1);
                using (AndroidJavaObject attributes = builder.Call<AndroidJavaObject>("build"))
                {
                    androidTextToSpeech.Call<int>("setAudioAttributes", attributes);
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS audio attributes skipped: " + e.Message);
        }
#endif
    }

    private void TrySelectBestAndroidVoice(HxtendLanguageCode languageCode)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
            return;

        try
        {
            AndroidJavaObject voices = androidTextToSpeech.Call<AndroidJavaObject>("getVoices");
            if (voices == null)
                return;

            string targetLanguage = AndroidLanguageCodeFor(languageCode);
            string targetCountry = AndroidCountryCodeFor(languageCode);
            AndroidJavaObject preferredVoice = null;
            AndroidJavaObject femaleExactLocal = null;
            AndroidJavaObject femaleExactAny = null;
            AndroidJavaObject femaleLanguageLocal = null;
            AndroidJavaObject femaleLanguageAny = null;
            AndroidJavaObject bestExactLocal = null;
            AndroidJavaObject bestExactAny = null;
            AndroidJavaObject bestLanguageLocal = null;
            AndroidJavaObject bestLanguageAny = null;

            AndroidJavaObject iterator = voices.Call<AndroidJavaObject>("iterator");
            while (iterator != null && iterator.Call<bool>("hasNext"))
            {
                AndroidJavaObject voice = iterator.Call<AndroidJavaObject>("next");
                if (voice == null)
                    continue;

                AndroidJavaObject locale = voice.Call<AndroidJavaObject>("getLocale");
                if (locale == null)
                    continue;

                string language = locale.Call<string>("getLanguage");
                string country = locale.Call<string>("getCountry");
                bool matchesLanguage = string.Equals(language, targetLanguage, System.StringComparison.OrdinalIgnoreCase);
                if (!matchesLanguage)
                    continue;

                string voiceName = string.Empty;
                try
                {
                    voiceName = voice.Call<string>("getName") ?? string.Empty;
                }
                catch
                {
                    // Older voice engines may not expose a readable voice name.
                }

                if (!string.IsNullOrWhiteSpace(preferredAndroidVoiceName) &&
                    voiceName.IndexOf(preferredAndroidVoiceName.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferredVoice = voice;
                }

                bool matchesCountry = string.Equals(country, targetCountry, System.StringComparison.OrdinalIgnoreCase);
                bool isLikelyFemale = IsLikelyFemaleVoice(voiceName);
                bool requiresNetwork = false;
                try
                {
                    requiresNetwork = voice.Call<bool>("isNetworkConnectionRequired");
                }
                catch
                {
                    requiresNetwork = false;
                }

                if (matchesCountry && !requiresNetwork && isLikelyFemale && femaleExactLocal == null)
                    femaleExactLocal = voice;
                else if (matchesCountry && isLikelyFemale && femaleExactAny == null)
                    femaleExactAny = voice;
                else if (!requiresNetwork && isLikelyFemale && femaleLanguageLocal == null)
                    femaleLanguageLocal = voice;
                else if (isLikelyFemale && femaleLanguageAny == null)
                    femaleLanguageAny = voice;

                if (matchesCountry && !requiresNetwork && bestExactLocal == null)
                    bestExactLocal = voice;
                else if (matchesCountry && bestExactAny == null)
                    bestExactAny = voice;
                else if (!requiresNetwork && bestLanguageLocal == null)
                    bestLanguageLocal = voice;
                else if (bestLanguageAny == null)
                    bestLanguageAny = voice;
            }

            AndroidJavaObject bestVoice = preferredVoice ??
                femaleExactLocal ?? femaleExactAny ?? femaleLanguageLocal ?? femaleLanguageAny ??
                bestExactLocal ?? bestExactAny ?? bestLanguageLocal ?? bestLanguageAny;
            if (bestVoice != null)
                androidTextToSpeech.Call<int>("setVoice", bestVoice);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS voice selection skipped: " + e.Message);
        }
#endif
    }

    private static bool IsLikelyFemaleVoice(string voiceName)
    {
        string normalized = (voiceName ?? string.Empty).ToLowerInvariant();
        return normalized.Contains("female") ||
            normalized.Contains("woman") ||
            normalized.Contains("mujer") ||
            normalized.Contains("femen") ||
            normalized.Contains("monica") ||
            normalized.Contains("mónica") ||
            normalized.Contains("sofia") ||
            normalized.Contains("sofía") ||
            normalized.Contains("lucia") ||
            normalized.Contains("lucía") ||
            normalized.Contains("paulina") ||
            normalized.Contains("maria") ||
            normalized.Contains("maría");
    }

    private AndroidJavaObject CreateAndroidLanguageOnlyLocale(HxtendLanguageCode language)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            string languageCode = AndroidLanguageCodeFor(language);
            return new AndroidJavaObject("java.util.Locale", languageCode);
        }
        catch
        {
            return null;
        }
#else
        return null;
#endif
    }

    private bool SpeakAndroidNow(AndroidSpeechRequest request)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null || string.IsNullOrWhiteSpace(request.Message))
            return false;

        if (audioSource != null)
            audioSource.Stop();

        AndroidJavaObject textToSpeech = androidTextToSpeech;
        AndroidJavaObject activity = androidActivity;
        string message = request.Message;
        HxtendLanguageCode language = request.Language;
        string utteranceId = "hxtend-voice-prompt-" + (++androidUtteranceSequence);

        System.Action speakAction = () =>
        {
            try
            {
                ConfigureAndroidTts(language);
                // Stop and flush only the first chunk of a patient answer.
                // Remaining chunks are appended so a long JSON answer is not
                // truncated by a second QUEUE_FLUSH call.
                int queueMode = request.FlushExistingAudio ? AndroidQueueFlush : AndroidQueueAdd;
                if (request.FlushExistingAudio)
                    textToSpeech.Call("stop");

                // This direct Android overload is already used by the working
                // tutorial in this project and is more reliable across
                // Beam/XREAL builds than relying on a Bundle stream override.
                int result = textToSpeech.Call<int>("speak", message, queueMode, null, utteranceId);
                if (result < 0)
                {
                    Debug.LogError("[HxtendVoicePromptPlayer] Android TextToSpeech rejected the patient answer (result=" + result + ").");
                    return;
                }

                Debug.Log("[HxtendVoicePromptPlayer] Android patient answer accepted by TextToSpeech: " + message);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS speak failed: " + e.Message);
            }
        };

        try
        {
            if (activity != null)
                activity.Call("runOnUiThread", new AndroidJavaRunnable(speakAction));
            else
                speakAction();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS UI dispatch failed: " + e.Message);
            return false;
        }

        return true;
#else
        return false;
#endif
    }

    private static string AndroidLanguageTagFor(HxtendLanguageCode language)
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

    private static string AndroidLanguageCodeFor(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish: return "es";
            case HxtendLanguageCode.German: return "de";
            case HxtendLanguageCode.Italian: return "it";
            case HxtendLanguageCode.French: return "fr";
            case HxtendLanguageCode.Russian: return "ru";
            case HxtendLanguageCode.Portuguese: return "pt";
            case HxtendLanguageCode.Chinese: return "zh";
            case HxtendLanguageCode.Japanese: return "ja";
            default: return "en";
        }
    }

    private static string AndroidCountryCodeFor(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish: return "ES";
            case HxtendLanguageCode.German: return "DE";
            case HxtendLanguageCode.Italian: return "IT";
            case HxtendLanguageCode.French: return "FR";
            case HxtendLanguageCode.Russian: return "RU";
            case HxtendLanguageCode.Portuguese: return "PT";
            case HxtendLanguageCode.Chinese: return "CN";
            case HxtendLanguageCode.Japanese: return "JP";
            default: return "US";
        }
    }

    private static string AndroidLocaleFieldFor(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish: return "SPANISH";
            case HxtendLanguageCode.German: return "GERMAN";
            case HxtendLanguageCode.Italian: return "ITALIAN";
            case HxtendLanguageCode.French: return "FRENCH";
            case HxtendLanguageCode.Chinese: return "CHINESE";
            case HxtendLanguageCode.Japanese: return "JAPAN";
            default: return "US";
        }
    }

    private string BuildDoctorWelcomeMessage(string doctorName, HxtendLanguageCode language)
    {
        bool hasName = !string.IsNullOrWhiteSpace(doctorName);
        string cleanName = hasName ? doctorName.Trim() : string.Empty;

        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                return hasName ? "Bienvenido, doctor " + cleanName + "." : "Bienvenido, doctor.";
            case HxtendLanguageCode.German:
                return hasName ? "Willkommen, Doktor " + cleanName + "." : "Willkommen, Doktor.";
            case HxtendLanguageCode.Italian:
                return hasName ? "Benvenuto, dottor " + cleanName + "." : "Benvenuto, dottore.";
            case HxtendLanguageCode.French:
                return hasName ? "Bienvenue, docteur " + cleanName + "." : "Bienvenue, docteur.";
            case HxtendLanguageCode.Russian:
                return hasName ? "Добро пожаловать, доктор " + cleanName + "." : "Добро пожаловать, доктор.";
            case HxtendLanguageCode.Portuguese:
                return hasName ? "Bem-vindo, doutor " + cleanName + "." : "Bem-vindo, doutor.";
            case HxtendLanguageCode.Chinese:
                return hasName ? "欢迎，" + cleanName + " 医生。" : "欢迎，医生。";
            case HxtendLanguageCode.Japanese:
                return hasName ? "ようこそ、" + cleanName + "先生。" : "ようこそ、先生。";
            default:
                return hasName ? "Welcome, Doctor " + cleanName + "." : "Welcome, Doctor.";
        }
    }

    private void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTextToSpeech?.Call("stop");
        androidTextToSpeech?.Call("shutdown");
        androidTextToSpeech?.Dispose();
        androidActivity?.Dispose();
        androidLocale?.Dispose();
        androidTextToSpeech = null;
        androidActivity = null;
        androidLocale = null;
        androidTextToSpeechListener = null;
        androidTtsReady = false;
        androidTtsConfigurePending = false;
        androidAudioAttributesConfigured = false;
        hasAndroidConfiguredLanguage = false;
        androidSpeechQueue.Clear();
#endif
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        StopWindowsSpeech();
        try
        {
            windowsSpeechSynthesizerType
                ?.GetMethod("Dispose", System.Type.EmptyTypes)
                ?.Invoke(windowsSpeechSynthesizer, null);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Windows editor TTS dispose failed: " + e.Message);
        }

        windowsSpeechSynthesizer = null;
        windowsSpeechSynthesizerType = null;
#if UNITY_EDITOR_WIN
        windowsPowerShellSpeechProcess = null;
#endif
#endif
        if (persistentInstance == this)
            persistentInstance = null;
    }

    private sealed class TextToSpeechInitListener : AndroidJavaProxy
    {
        private readonly System.Action onReady;
        private readonly System.Action onFailed;

        public TextToSpeechInitListener(System.Action onReadyCallback, System.Action onFailedCallback) : base("android.speech.tts.TextToSpeech$OnInitListener")
        {
            onReady = onReadyCallback;
            onFailed = onFailedCallback;
        }

        public void onInit(int status)
        {
            if (status == 0)
                onReady?.Invoke();
            else
                onFailed?.Invoke();
        }
    }
}
