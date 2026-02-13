using System.Collections;
using UnityEngine;
using Microsoft.MixedReality.Toolkit.UI;
using Microsoft.MixedReality.Toolkit.Extensions.SceneTransitions;

public class PantallaDeCarga : MonoBehaviour
{
    public GameObject loadingPanel;
    public ProgressIndicatorLoadingBar progressIndicator;
    public LoadContentScene loadContentScene;

    private float tiempoCarga = 4f;

    [Header("Audio")]
    [Tooltip("Audio (MP3/WAV) que sonará al empezar la pantalla de carga.")]
    public AudioClip startLoadingClip;

    [Range(0f, 1f)]
    public float startLoadingVolume = 1f;

    [Tooltip("Si está activado, detiene el audio cuando termina la carga.")]
    public bool stopAudioWhenFinished = true;

    // Audio runtime (persistente)
    private GameObject audioGO;
    private AudioSource audioSource;

    void Start()
    {
        if (progressIndicator == null)
        {
            Debug.LogError("El ProgressIndicatorLoadingBar no está asignado.");
            return;
        }

        if (loadContentScene == null)
        {
            loadContentScene = FindObjectOfType<LoadContentScene>();
            if (loadContentScene == null)
            {
                Debug.LogError("No se encontró un objeto con LoadContentScene en la escena.");
                return;
            }
        }

        // Audio al iniciar (en un objeto que NO se desactive)
        StartCoroutine(PlayLoadingAudioSafe());

        StartCoroutine(CargarEscenaConProgreso(tiempoCarga));
    }

    private IEnumerator PlayLoadingAudioSafe()
    {
        // Espera 1 frame para que ya exista cámara/audio listener en XR (a veces aparece después)
        yield return null;

        if (startLoadingClip == null)
        {
            Debug.LogWarning("[PantallaDeCarga] startLoadingClip es null (no hay audio asignado).");
            yield break;
        }

        // Crear GO persistente
        audioGO = new GameObject("LoadingAudio_SFX");
        DontDestroyOnLoad(audioGO);

        audioSource = audioGO.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f; // 2D (importantísimo)
        audioSource.volume = Mathf.Clamp01(startLoadingVolume);

        // Ignorar estados del listener (por si MRTK pausa/mutea)
        audioSource.ignoreListenerPause = true;
        audioSource.ignoreListenerVolume = true;

        // Asegurar que el listener no esté en cero (solo para debug/seguridad)
        if (AudioListener.volume <= 0.0001f)
        {
            Debug.LogWarning("[PantallaDeCarga] AudioListener.volume estaba en 0. Lo subo a 1.");
            AudioListener.volume = 1f;
        }
        AudioListener.pause = false;

        Debug.Log("[PantallaDeCarga] Reproduciendo audio de carga...");
        audioSource.PlayOneShot(startLoadingClip, audioSource.volume);
    }

    IEnumerator CargarEscenaConProgreso(float segundos)
    {
        if (loadingPanel != null)
            loadingPanel.SetActive(true);

        if (progressIndicator != null)
            yield return progressIndicator.OpenAsync();

        float tiempoTranscurrido = 0f;

        while (tiempoTranscurrido < segundos)
        {
            tiempoTranscurrido += Time.deltaTime;
            float progreso = Mathf.Clamp01(tiempoTranscurrido / segundos);

            if (progressIndicator != null)
            {
                progressIndicator.Progress = progreso;
                progressIndicator.Message = $"Cargando... {Mathf.RoundToInt(progreso * 100)}%";
            }

            yield return null;
        }

        if (loadingPanel != null)
            loadingPanel.SetActive(false);

        if (progressIndicator != null)
            yield return progressIndicator.CloseAsync();

        if (stopAudioWhenFinished)
        {
            if (audioSource != null) audioSource.Stop();
            if (audioGO != null) Destroy(audioGO);
        }

        if (loadContentScene != null)
            loadContentScene.LoadContent();
        else
            Debug.LogError("Error: loadContentScene sigue siendo nulo al finalizar la carga.");
    }
}
