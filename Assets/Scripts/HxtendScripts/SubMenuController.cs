using UnityEngine;
using TMPro;
using Microsoft.MixedReality.Toolkit.UI;

public class SubmenuController : MonoBehaviour
{
    public GameObject submenu; // Asigna el panel del submenu en el inspector
    public float animationDuration = 0.3f; // Duración de la animación

    private bool isOpen = false;
    private Vector3 hiddenScale = Vector3.zero;
    private Vector3 originalScale;

    void Start()
    {
        originalScale = submenu.transform.localScale; // Guardar el tamaño original
        submenu.transform.localScale = hiddenScale; // Inicia oculto
    }

    public void ToggleSubmenu()
    {
        StopAllCoroutines(); // Detiene cualquier animación en curso
        StartCoroutine(AnimateSubmenu(isOpen ? hiddenScale : originalScale));
        isOpen = !isOpen;
    }

    private System.Collections.IEnumerator AnimateSubmenu(Vector3 targetScale)
    {
        float timeElapsed = 0;
        Vector3 initialScale = submenu.transform.localScale;

        while (timeElapsed < animationDuration)
        {
            submenu.transform.localScale = Vector3.Lerp(initialScale, targetScale, timeElapsed / animationDuration);
            timeElapsed += Time.deltaTime;
            yield return null;
        }
        submenu.transform.localScale = targetScale; // Asegurar el tamaño final
    }
}
