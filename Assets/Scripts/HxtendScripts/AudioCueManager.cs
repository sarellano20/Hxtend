using System.Collections.Generic;
using UnityEngine;

public class AudioCueManager : MonoBehaviour
{
    [System.Serializable]
    public class Cue
    {
        public string id;            // "profile", "welcome", "voice_cmd_1", etc.
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    public static AudioCueManager Instance { get; private set; }

    [Header("Audio Source")]
    [SerializeField] private AudioSource audioSource;

    [Header("Cues")]
    [SerializeField] private List<Cue> cues = new List<Cue>();

    [Header("Persistencia")]
    [Tooltip("Si true, los PlayOnce se recuerdan aunque cierres y abras la app.")]
    [SerializeField] private bool rememberBetweenAppRuns = true;
    [SerializeField] private string prefsPrefix = "AudioCuePlayed_";

    [Header("Tutorial (gating)")]
    [Tooltip("Si false, los audios de tutorial NO suenan aunque se llamen.")]
    [SerializeField] private bool tutorialEnabledThisRun = false;
    public bool TutorialEnabledThisRun => tutorialEnabledThisRun;

    private readonly Dictionary<string, Cue> cueMap = new Dictionary<string, Cue>();
    private readonly HashSet<string> playedThisRun = new HashSet<string>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D

        BuildMap();
    }

    private void BuildMap()
    {
        cueMap.Clear();
        foreach (var c in cues)
        {
            if (c == null || string.IsNullOrWhiteSpace(c.id)) continue;
            cueMap[c.id.Trim()] = c;
        }
    }

    private string Key(string id) => prefsPrefix + id;

    // =========================================================
    // ✅ STOP TOTAL (corta lo que esté sonando)
    // =========================================================
    public void StopAll()
    {
        if (audioSource != null) audioSource.Stop();
    }

    // =========================================================
    // ✅ Reproducir EXCLUSIVO (NO se cruza)
    // =========================================================
    public void Play(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        if (!cueMap.TryGetValue(id, out var cue) || cue.clip == null)
        {
            Debug.LogWarning($"[AudioCueManager] Cue '{id}' no existe o no tiene clip.");
            return;
        }

        // Corta cualquier audio actual y reproduce este (sin overlap)
        audioSource.Stop();
        audioSource.clip = cue.clip;
        audioSource.volume = cue.volume;
        audioSource.Play();
    }

    // =========================================================
    // ✅ Reproducir SOLO UNA VEZ (persistente) - EXCLUSIVO
    // =========================================================
    public void PlayOnce(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        // ya sonó en esta ejecución
        if (playedThisRun.Contains(id)) return;

        // ya sonó en ejecuciones anteriores
        if (rememberBetweenAppRuns && PlayerPrefs.GetInt(Key(id), 0) == 1)
        {
            playedThisRun.Add(id);
            return;
        }

        if (!cueMap.TryGetValue(id, out var cue) || cue.clip == null)
        {
            Debug.LogWarning($"[AudioCueManager] Cue '{id}' no existe o no tiene clip.");
            return;
        }

        // Exclusivo (sin cruce)
        audioSource.Stop();
        audioSource.clip = cue.clip;
        audioSource.volume = cue.volume;
        audioSource.Play();

        playedThisRun.Add(id);

        if (rememberBetweenAppRuns)
        {
            PlayerPrefs.SetInt(Key(id), 1);
            PlayerPrefs.Save();
        }
    }

    // =========================================================
    // ✅ Tutorial (solo si usuario dijo YES)
    // =========================================================
    public void PlayTutorialOnce(string id)
    {
        if (!tutorialEnabledThisRun) return;
        PlayOnce(id);
    }

    public void SetTutorialEnabledThisRun(bool enabled)
    {
        tutorialEnabledThisRun = enabled;
    }

    // =========================================================
    // ✅ Reset de IDs (para que vuelvan a sonar)
    // =========================================================
    public void ResetCue(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        playedThisRun.Remove(id);

        if (rememberBetweenAppRuns)
        {
            PlayerPrefs.DeleteKey(Key(id));
            PlayerPrefs.Save();
        }
    }

    // =========================================================
    // (Opcional) Si algún día quieres mezclar a propósito:
    // =========================================================
    public void PlayOneShotMix(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        if (!cueMap.TryGetValue(id, out var cue) || cue.clip == null)
        {
            Debug.LogWarning($"[AudioCueManager] Cue '{id}' no existe o no tiene clip.");
            return;
        }

        audioSource.PlayOneShot(cue.clip, cue.volume);
    }
}
