using Microsoft.MixedReality.Toolkit.UI;
using UnityEngine;

public class ShowButton : MonoBehaviour
{
    public GameObject[] objects; // Lista de objetos
    private GameObject activeObject = null; // Objeto actualmente activo
    private bool isPressed = false; // Indica si el botón está presionado

    private Vector3 originalScale; // Escala original del objeto
    public float pressedScale = 0.8f; // Escala cuando el botón está presionado
    public float animationDuration = 0.3f; // Duración de la animación

    private void Start()
    {
        // Guardamos la escala original del objeto
        originalScale = transform.localScale;
    }

    private void Update()
    {
        // Verificamos si el botón está presionado
        if (isPressed)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, originalScale * pressedScale, Time.deltaTime * 10f);
        }
        else
        {
            transform.localScale = Vector3.Lerp(transform.localScale, originalScale, Time.deltaTime * 10f);
        }

        // Cambia entre objetos activos
        foreach (GameObject obj in objects)
        {
            if (obj.activeSelf && obj != activeObject)
            {
                if (activeObject != null)
                {
                    activeObject.SetActive(false); // Oculta el objeto activo anterior
                }
                activeObject = obj; // Actualiza el objeto activo
            }
        }
    }

    public void ToggleVisibility(int index)
    {
        if (index < 0 || index >= objects.Length)
        {
            Debug.LogWarning("Índice fuera de rango");
            return;
        }

        if (activeObject != null)
        {
            StartCoroutine(AnimateScale(activeObject, Vector3.zero)); // Oculta con animación
        }

        if (activeObject != objects[index])
        {
            objects[index].SetActive(true);
            StartCoroutine(AnimateScale(objects[index], Vector3.one)); // Muestra con animación
            activeObject = objects[index];
        }
        else
        {
            activeObject = null;
        }
    }

    private System.Collections.IEnumerator AnimateScale(GameObject obj, Vector3 targetScale)
    {
        float timeElapsed = 0;
        Vector3 initialScale = obj.transform.localScale;

        while (timeElapsed < animationDuration)
        {
            obj.transform.localScale = Vector3.Lerp(initialScale, targetScale, timeElapsed / animationDuration);
            timeElapsed += Time.deltaTime;
            yield return null;
        }
        obj.transform.localScale = targetScale; // Asegurar el tamaño final

        if (targetScale == Vector3.zero)
        {
            obj.SetActive(false); // Desactivar el objeto después de la animación
        }
    }

    // Llamado cuando el botón es presionado
    public void OnButtonPressed()
    {
        isPressed = true;
    }

    // Llamado cuando el botón es liberado
    public void OnButtonReleased()
    {
        isPressed = false;
    }
}
