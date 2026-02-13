using UnityEngine;
using System.Collections;

public class MenuScriptCir : MonoBehaviour
{
    public GameObject[] circles; // Asigna los círculos en el Inspector
    public float animationDuration = 0.3f; // Duración de la animación
    public float dropDistance = 0.2f; // Distancia de caída
    public float delayBetweenCircles = 0.1f; // Retraso entre animaciones

    private Vector3[] originalPositions;
    private bool isMenuVisible = false;

    void Start()
    {
        // Guardar posiciones originales
        originalPositions = new Vector3[circles.Length];

        // Tomar la posición del PRIMER botón como referencia
        Vector3 referencePosition = circles[0].transform.localPosition;

        for (int i = 0; i < circles.Length; i++)
        {
            originalPositions[i] = circles[i].transform.localPosition;

            // Ahora todos los botones empiezan desde la posición del PRIMER botón
            circles[i].transform.localPosition = referencePosition;
            circles[i].SetActive(false);
        }
    }

    public void ToggleMenu()
    {
        StopAllCoroutines(); // Detener cualquier animación previa
        if (isMenuVisible)
        {
            StartCoroutine(HideCircles()); // Ocultar con efecto hacia arriba
        }
        else
        {
            StartCoroutine(ShowCircles()); // Mostrar con efecto hacia abajo
        }
        isMenuVisible = !isMenuVisible;
    }

    private IEnumerator ShowCircles()
    {
        for (int i = 0; i < circles.Length; i++)
        {
            circles[i].SetActive(true); // Activar el botón antes de animarlo
            StartCoroutine(MoveCircle(circles[i], originalPositions[i]));
            yield return new WaitForSeconds(delayBetweenCircles);
        }
    }

    private IEnumerator HideCircles()
    {
        for (int i = circles.Length - 1; i >= 0; i--) // Ocultar en orden inverso
        {
            StartCoroutine(MoveCircle(circles[i], originalPositions[0], true));
            yield return new WaitForSeconds(delayBetweenCircles);
        }
    }

    private IEnumerator MoveCircle(GameObject circle, Vector3 targetPosition, bool disableAfter = false)
    {
        float timeElapsed = 0;
        Vector3 initialPosition = circle.transform.localPosition;

        while (timeElapsed < animationDuration)
        {
            circle.transform.localPosition = Vector3.Lerp(initialPosition, targetPosition, timeElapsed / animationDuration);
            timeElapsed += Time.deltaTime;
            yield return null;
        }
        circle.transform.localPosition = targetPosition;

        if (disableAfter)
        {
            circle.SetActive(false); // Desactivar después de ocultarse
        }
    }
}
