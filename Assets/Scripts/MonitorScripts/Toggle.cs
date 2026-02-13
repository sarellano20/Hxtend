using UnityEngine;

public class Toggle : MonoBehaviour
{
    // Referencia al objeto que quieres mostrar u ocultar
    public GameObject targetObject;

    // OnClick: Mostrar
    public void ShowObject()
    {
        if (targetObject != null)
        {
            targetObject.SetActive(true);
        }
        else
        {
            Debug.LogWarning("No se ha asignado ningún objeto en el Inspector.");
        }
    }

    // OnClick: Esconder
    public void HideObject()
    {
        if (targetObject != null)
        {
            targetObject.SetActive(false);
        }
        else
        {
            Debug.LogWarning("No se ha asignado ningún objeto en el Inspector.");
        }
    }

    // (Opcional) Mantengo el toggle por si también lo quieres
    public void ToggleObject()
    {
        if (targetObject != null)
        {
            targetObject.SetActive(!targetObject.activeSelf);
        }
        else
        {
            Debug.LogWarning("No se ha asignado ningún objeto en el Inspector.");
        }
    }
}
