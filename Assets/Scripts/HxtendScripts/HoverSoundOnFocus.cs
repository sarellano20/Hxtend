using UnityEngine;
using Microsoft.MixedReality.Toolkit.Input;
using System.Collections;

public class HoverSoundOnFocus : MonoBehaviour, IMixedRealityFocusHandler
{
    [Header("Hover SFX")]
    [Tooltip("Sonido que se reproduce cuando el puntero entra encima del botón.")]
    public AudioClip hoverClip;

    [Range(0f, 1f)]
    public float volume = 0.9f;

    [Tooltip("AudioSource compartido (recomendado). Si se deja vacío, intenta buscar uno en la escena; si no hay, crea uno.")]
    public AudioSource sharedSource;

    [Header("Play Once (Persistente)")]
    [Tooltip("Si está activo, este botón solo sonará UNA VEZ (incluso si cierras y vuelves a abrir la app).")]
    public bool playOnlyOnceEver = true;

    [Tooltip("ID único para este botón. Si lo dejas vacío, se genera con el nombre del GameObject + escena.")]
    public string persistentId = "";

    [Tooltip("Prefijo del PlayerPrefs key.")]
    public string prefsPrefix = "HoverSfxPlayed_";

    [Header("Anti-Spam (por si el foco tiembla)")]
    [Tooltip("Tiempo mínimo entre reproducciones (solo aplica si NO es playOnlyOnceEver). 0 = sin límite.")]
    public float minInterval = 0.05f;

    [Header("Global Lock (No Queue)")]
    [Tooltip("Si está activo, mientras un hover esté sonando, se ignoran los demás (no hay cola).")]
    public bool blockWhileAnyHoverIsPlaying = true;

    private float _lastPlayTime = -999f;
    private bool _isFocused = false;
    private string _prefsKey;

    // ======= LOCK GLOBAL =======
    private static bool s_hoverSfxPlaying = false;
    private static Coroutine s_unlockRoutine = null;
    private static HoverSfxRunner s_runner = null;

    private void Awake()
    {
        // AudioSource compartido
        if (sharedSource == null)
        {
            sharedSource = FindObjectOfType<AudioSource>();

            if (sharedSource == null)
            {
                var go = new GameObject("UI_SFX_AudioSource");
                sharedSource = go.AddComponent<AudioSource>();
                sharedSource.playOnAwake = false;
                sharedSource.spatialBlend = 0f; // 2D
            }
        }

        // Key persistente
        _prefsKey = prefsPrefix + GetStableId();

        // Runner global para coroutines (1 sola instancia)
        EnsureRunner();
    }

    private static void EnsureRunner()
    {
        if (s_runner != null) return;

        var go = GameObject.Find("HoverSfxRunner");
        if (go == null) go = new GameObject("HoverSfxRunner");

        Object.DontDestroyOnLoad(go);
        s_runner = go.GetComponent<HoverSfxRunner>();
        if (s_runner == null) s_runner = go.AddComponent<HoverSfxRunner>();
    }

    private string GetStableId()
    {
        if (!string.IsNullOrWhiteSpace(persistentId))
            return persistentId.Trim();

        string scene = gameObject.scene.name;
        return $"{scene}_{gameObject.name}";
    }

    public void OnFocusEnter(FocusEventData eventData)
    {
        if (_isFocused) return; // evita doble enter raro
        _isFocused = true;

        if (hoverClip == null || sharedSource == null) return;

        // Si hay lock global y ya hay un hover sonando -> IGNORAR (no cola)
        if (blockWhileAnyHoverIsPlaying && s_hoverSfxPlaying) return;

        // ✅ SOLO UNA VEZ, incluso tras reiniciar app
        if (playOnlyOnceEver)
        {
            if (PlayerPrefs.GetInt(_prefsKey, 0) == 1) return;

            PlayWithOptionalGlobalLock(hoverClip);

            PlayerPrefs.SetInt(_prefsKey, 1);
            PlayerPrefs.Save();
            return;
        }

        // Modo repetible (con anti-spam)
        if (minInterval > 0f && Time.unscaledTime - _lastPlayTime < minInterval) return;

        PlayWithOptionalGlobalLock(hoverClip);
        _lastPlayTime = Time.unscaledTime;
    }

    public void OnFocusExit(FocusEventData eventData)
    {
        _isFocused = false;
    }

    private void PlayWithOptionalGlobalLock(AudioClip clip)
    {
        if (!blockWhileAnyHoverIsPlaying)
        {
            sharedSource.PlayOneShot(clip, volume);
            return;
        }

        // Activar lock global
        s_hoverSfxPlaying = true;

        // Reproducir (sin cola)
        sharedSource.PlayOneShot(clip, volume);

        // Reprogramar unlock para cuando termine el clip
        if (s_unlockRoutine != null && s_runner != null)
            s_runner.StopCoroutine(s_unlockRoutine);

        s_unlockRoutine = s_runner.StartCoroutine(UnlockAfter(clip.length));
    }

    private static IEnumerator UnlockAfter(float seconds)
    {
        // Espera real (no depende de Time.timeScale)
        yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, seconds));
        s_hoverSfxPlaying = false;
        s_unlockRoutine = null;
    }

    // Runner oculto para coroutines estáticas
    private class HoverSfxRunner : MonoBehaviour { }

    // --- Opcional: helpers para testing/debug ---
    [ContextMenu("Reset This Button Hover SFX")]
    public void ResetThisButton()
    {
        PlayerPrefs.DeleteKey(_prefsKey);
        PlayerPrefs.Save();
    }

    [ContextMenu("Force Unlock Hover Lock")]
    public void ForceUnlockHoverLock()
    {
        s_hoverSfxPlaying = false;
        if (s_unlockRoutine != null && s_runner != null)
        {
            s_runner.StopCoroutine(s_unlockRoutine);
            s_unlockRoutine = null;
        }
    }
}
