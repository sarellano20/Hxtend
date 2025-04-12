using System.Collections;
using UnityEngine;
using Microsoft.MixedReality.Toolkit.UI;
using Microsoft.MixedReality.Toolkit.Extensions.SceneTransitions;

public class PantallaDeCarga : MonoBehaviour
{
    public GameObject loadingPanel;
    public ProgressIndicatorLoadingBar progressIndicator;
    public LoadContentScene loadContentScene; // Referencia al script LoadContentScene

    private float tiempoCarga = 4f;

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
            else
            {
                Debug.Log("LoadContentScene encontrado correctamente.");
            }
        }

        StartCoroutine(CargarEscenaConProgreso(tiempoCarga));
    }

    IEnumerator CargarEscenaConProgreso(float segundos)
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        if (progressIndicator != null)
        {
            yield return progressIndicator.OpenAsync();
        }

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
        {
            loadingPanel.SetActive(false);
        }

        if (progressIndicator != null)
        {
            yield return progressIndicator.CloseAsync();
        }

        // Llamar a LoadContent para cambiar de escena automáticamente
        if (loadContentScene != null)
        {
            loadContentScene.LoadContent();
        }
        else
        {
            Debug.LogError("Error: loadContentScene sigue siendo nulo al finalizar la carga.");
        }
    }
}
