using UnityEngine;

public class Toggle : MonoBehaviour
{
    // Referencia al objeto que quieres mostrar u ocultar
    public GameObject targetObject;

    // Método que alterna la visibilidad del objeto
    public void ToggleObject()
    {
        if (targetObject != null)
        {
            // Cambiar el estado de "active" del objeto
            targetObject.SetActive(!targetObject.activeSelf);
        }
        else
        {
            Debug.LogWarning("No se ha asignado ningún objeto en el Inspector.");
        }
    }
}
