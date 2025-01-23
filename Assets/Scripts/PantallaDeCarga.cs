using System.Collections;
using UnityEngine;
using Microsoft.MixedReality.Toolkit.UI; // Asegúrate de tener la referencia a MRTK

public class PantallaDeCarga : MonoBehaviour
{
    public GameObject loadingPanel;  // El panel de carga que quieres mostrar durante la espera (opcional)
    public ProgressIndicatorLoadingBar progressIndicator;  // Referencia al indicador de progreso
    public GameObject botonContinuar;  // El botón de "Continuar" que se mostrará al final de la carga

    private float tiempoCarga = 4f;  // Tiempo total de espera

    void Start()
    {
        // Asegúrate de que el progressIndicator esté asignado
        if (progressIndicator == null)
        {
            Debug.LogError("El ProgressIndicatorLoadingBar no está asignado.");
            return;
        }

        // Inicia la pantalla de carga
        StartCoroutine(CargarEscenaConProgreso(tiempoCarga));

        // Oculta el botón de "Continuar" al principio
        if (botonContinuar != null)
        {
            botonContinuar.SetActive(false);
        }
    }

    IEnumerator CargarEscenaConProgreso(float segundos)
    {
        // Mostrar el panel de carga (opcional)
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        // Iniciar el Progress Indicator
        if (progressIndicator != null)
        {
            // Abre el Progress Indicator (lo hace visible)
            yield return progressIndicator.OpenAsync();
        }

        float tiempoTranscurrido = 0f;

        // Actualizar el progreso durante el tiempo de carga
        while (tiempoTranscurrido < segundos)
        {
            tiempoTranscurrido += Time.deltaTime;  // Incrementa el tiempo transcurrido

            // Calcular el progreso en función del tiempo transcurrido
            float progreso = Mathf.Clamp01(tiempoTranscurrido / segundos);

            // Actualiza el Progress Indicator
            if (progressIndicator != null)
            {
                progressIndicator.Progress = progreso;
                progressIndicator.Message = $"Cargando... {Mathf.RoundToInt(progreso * 100)}%";
            }

            yield return null;  // Esperar al siguiente frame
        }

        // Ocultar el panel de carga
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }

        // Mostrar el botón de "Continuar"
        if (botonContinuar != null)
        {
            botonContinuar.SetActive(true);
        }

        // Cerrar el Progress Indicator
        if (progressIndicator != null)
        {
            yield return progressIndicator.CloseAsync();
        }
    }

    // Método vacío para el botón "Continuar"
    public void OnContinueButtonPressed()
    {
        // Aquí no haremos nada cuando el botón sea presionado
        Debug.Log("El botón 'Continuar' ha sido presionado.");
    }
}

