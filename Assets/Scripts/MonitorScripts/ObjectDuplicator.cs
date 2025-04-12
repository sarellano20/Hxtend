using UnityEngine;

public class ObjectDuplicator : MonoBehaviour
{
    public GameObject objeto1; // Primer objeto
    public GameObject objeto2; // Segundo objeto
    private bool objetosVisibles = false;

    private Vector3 posicionInicial1, posicionInicial2;
    private Quaternion rotacionInicial1, rotacionInicial2;

    void Start()
    {
        // Guardar la posición y rotación inicial
        posicionInicial1 = objeto1.transform.position;
        posicionInicial2 = objeto2.transform.position;

        rotacionInicial1 = objeto1.transform.rotation;
        rotacionInicial2 = objeto2.transform.rotation;

        // Ocultar los objetos al inicio
        objeto1.SetActive(false);
        objeto2.SetActive(false);
    }

    public void ToggleVisibilidad()
    {
        objetosVisibles = !objetosVisibles;

        if (objetosVisibles)
        {
            // Restaurar posición y rotación exactas antes de activarlos
            objeto1.transform.position = posicionInicial1;
            objeto2.transform.position = posicionInicial2;

            objeto1.transform.rotation = rotacionInicial1;
            objeto2.transform.rotation = rotacionInicial2;

            objeto1.SetActive(true);
            objeto2.SetActive(true);
        }
        else
        {
            // GUARDAR la rotación y posición actual antes de ocultarlos
            posicionInicial1 = objeto1.transform.position;
            posicionInicial2 = objeto2.transform.position;

            rotacionInicial1 = objeto1.transform.rotation;
            rotacionInicial2 = objeto2.transform.rotation;

            objeto1.SetActive(false);
            objeto2.SetActive(false);
        }
    }
}
