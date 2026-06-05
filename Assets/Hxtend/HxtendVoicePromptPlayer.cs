using System.Collections;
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
    [SerializeField] private float androidPitch = 1.0f;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject androidTextToSpeech;
    private TextToSpeechInitListener androidTextToSpeechListener;
    private AndroidJavaObject androidActivity;
    private AndroidJavaObject androidLocale;
    private bool androidTtsReady;
    private string queuedAndroidMessage;
    private AudioClip queuedAndroidFallbackClip;
#endif
    private Coroutine doctorWelcomeRetryRoutine;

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
        if (androidTextToSpeech != null && androidTtsReady && !string.IsNullOrWhiteSpace(queuedAndroidMessage))
        {
            string message = queuedAndroidMessage;
            AudioClip fallbackClip = queuedAndroidFallbackClip;
            queuedAndroidMessage = null;
            queuedAndroidFallbackClip = null;

            if (!SpeakAndroidNow(message))
                PlayClip(fallbackClip);
        }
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
        if (welcomeToHxtendClip != null)
        {
            PlayClip(welcomeToHxtendClip);
            return;
        }

        if (TrySpeakLocalized("Welcome to Hxtend, your holographic app", welcomeToHxtendClip))
            return;

        PlayClip(welcomeToHxtendClip);
    }

    public void PlaySelectProfilePrompt()
    {
        if (TrySpeakLocalized("Please select your profile", selectProfileClip))
            return;

        PlayClip(selectProfileClip);
    }

    public void PlayDoctorWelcome(string doctorName)
    {
        if (useTextToSpeechForDoctorName && !string.IsNullOrWhiteSpace(doctorName))
        {
            string message = BuildDoctorWelcomeMessage(doctorName);
            if (TrySpeakWithPlatformVoice(message, welcomeDoctorClip))
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!androidTtsReady)
                    ScheduleDoctorWelcomeRetry(message);
#endif
                return;
            }
        }

        PlayClip(welcomeDoctorClip);
    }

    private void ScheduleDoctorWelcomeRetry(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (doctorWelcomeRetryRoutine != null)
            StopCoroutine(doctorWelcomeRetryRoutine);

        doctorWelcomeRetryRoutine = StartCoroutine(DoctorWelcomeRetryRoutine(message));
    }

    private IEnumerator DoctorWelcomeRetryRoutine(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        float timeoutAt = Time.realtimeSinceStartup + 5.0f;
        while (Time.realtimeSinceStartup < timeoutAt)
        {
            WarmPlatformVoice();

            if (androidTextToSpeech != null && androidTtsReady)
            {
                if (!SpeakAndroidNow(message))
                    PlayClip(welcomeDoctorClip);

                doctorWelcomeRetryRoutine = null;
                yield break;
            }

            queuedAndroidMessage = message;
            queuedAndroidFallbackClip = welcomeDoctorClip;
            yield return new WaitForSecondsRealtime(0.25f);
        }
#else
        yield return null;
#endif
        doctorWelcomeRetryRoutine = null;
    }

    public void PlayConnectProcessorPrompt()
    {
        if (TrySpeakLocalized("Please connect a processor", connectProcessorClip))
            return;

        PlayClip(connectProcessorClip);
    }

    private bool TrySpeakLocalized(string key, AudioClip fallbackClip)
    {
        if (!useLocalizedTextToSpeech)
            return false;

        ResolveLanguageManager();

        string message = languageManager != null ? languageManager.Translate(key) : key;
        return TrySpeakWithPlatformVoice(message, fallbackClip);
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

    private bool TrySpeakWithPlatformVoice(string message, AudioClip fallbackClip)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            PlayClip(fallbackClip);
            return fallbackClip != null;
        }

        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            WarmPlatformVoice();

            if (androidTextToSpeech != null && androidTtsReady)
            {
                bool spoken = SpeakAndroidNow(message);
                if (!spoken)
                    PlayClip(fallbackClip);

                return spoken || fallbackClip != null;
            }

            queuedAndroidMessage = message;
            queuedAndroidFallbackClip = fallbackClip;
            if (androidTextToSpeech != null)
            {
                ConfigureAndroidTts();
                return true;
            }

            PlayClip(fallbackClip);
            return true;
#elif UNITY_IOS || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            System.Diagnostics.Process.Start("say", message);
            return true;
#else
            PlayClip(fallbackClip);
            return fallbackClip != null;
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Voice prompt failed: " + e.Message);
            PlayClip(fallbackClip);
            return fallbackClip != null;
        }
    }

    private void WarmPlatformVoice()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech != null)
            return;

        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                androidActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                androidLocale = CreateAndroidLocale();
                androidTextToSpeechListener = new TextToSpeechInitListener(OnAndroidTtsReady, OnAndroidTtsFailed);
                androidTextToSpeech = new AndroidJavaObject("android.speech.tts.TextToSpeech", androidActivity, androidTextToSpeechListener);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS warmup failed: " + e.Message);
            androidTtsReady = false;
        }
#endif
    }

    private void OnLanguageChanged(HxtendLanguageCode language)
    {
        ResolveLanguageManager();
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            androidLocale?.Dispose();
            androidLocale = CreateAndroidLocale();

            if (androidTextToSpeech != null)
            {
                ConfigureAndroidTts();
                androidTtsReady = true;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS language switch failed: " + e.Message);
            androidTtsReady = false;
        }
#endif
    }

    private AndroidJavaObject CreateAndroidLocale()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ResolveLanguageManager();
        using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
        {
            string languageTag = languageManager != null ? languageManager.AndroidLanguageTag() : "en-US";
            try
            {
                string languageCode = languageManager != null ? languageManager.AndroidLanguageCode() : "en";
                string countryCode = languageManager != null ? languageManager.AndroidCountryCode() : "US";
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
                    string localeField = languageManager != null ? languageManager.AndroidLocaleField() : "US";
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
        ConfigureAndroidTts();

        if (!string.IsNullOrWhiteSpace(queuedAndroidMessage))
        {
            // The Android callback can arrive off Unity's main thread. Update() will speak it safely.
        }
#endif
    }

    private void OnAndroidTtsFailed()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTtsReady = false;
        queuedAndroidMessage = null;
        queuedAndroidFallbackClip = null;
#endif
    }

    private void ConfigureAndroidTts()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
            return;

        if (androidLocale != null)
        {
            int result = androidTextToSpeech.Call<int>("setLanguage", androidLocale);
            if (result < 0)
            {
                AndroidJavaObject languageOnlyLocale = CreateAndroidLanguageOnlyLocale();
                if (languageOnlyLocale != null)
                    result = androidTextToSpeech.Call<int>("setLanguage", languageOnlyLocale);

                if (result < 0)
                    Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS locale not fully supported by installed voice engine. Install the matching Google Speech Services voice for native pronunciation.");
            }
        }

        androidTextToSpeech.Call<int>("setSpeechRate", androidSpeechRate);
        androidTextToSpeech.Call<int>("setPitch", androidPitch);
#endif
    }

    private AndroidJavaObject CreateAndroidLanguageOnlyLocale()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ResolveLanguageManager();
        try
        {
            string languageCode = languageManager != null ? languageManager.AndroidLanguageCode() : "en";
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

    private bool SpeakAndroidNow(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null || string.IsNullOrWhiteSpace(message))
            return false;

        ConfigureAndroidTts();
        androidTextToSpeech.Call("stop");
        using (AndroidJavaObject bundle = new AndroidJavaObject("android.os.Bundle"))
        {
            int result = androidTextToSpeech.Call<int>("speak", message, 0, bundle, "hxtend-voice-prompt");
            if (result < 0)
            {
                Debug.LogWarning("[HxtendVoicePromptPlayer] Android TTS rejected prompt: " + message);
                return false;
            }
        }

        return true;
#else
        return false;
#endif
    }

    private string BuildDoctorWelcomeMessage(string doctorName)
    {
        string cleanName = string.IsNullOrWhiteSpace(doctorName) ? "Doctor" : doctorName.Trim();

        ResolveLanguageManager();

        HxtendLanguageCode language = languageManager != null ? languageManager.CurrentLanguage : HxtendLanguageManager.SavedLanguage;

        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                return "Bienvenido doctor " + cleanName;
            case HxtendLanguageCode.German:
                return "Willkommen Doktor " + cleanName;
            case HxtendLanguageCode.Italian:
                return "Benvenuto dottor " + cleanName;
            case HxtendLanguageCode.French:
                return "Bienvenue docteur " + cleanName;
            case HxtendLanguageCode.Russian:
                return "Добро пожаловать доктор " + cleanName;
            case HxtendLanguageCode.Portuguese:
                return "Bem-vindo doutor " + cleanName;
            default:
                return "Welcome doctor " + cleanName;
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
        queuedAndroidMessage = null;
        queuedAndroidFallbackClip = null;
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
