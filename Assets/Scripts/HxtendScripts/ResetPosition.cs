using UnityEngine;

public class ResetPosition : MonoBehaviour
{
    [SerializeField] private GameObject[] objetos; // Asigna los objetos desde el Inspector
    private Vector3[] posicionesOriginales;
    private Quaternion[] rotacionesOriginales;

    void Start()
    {
        // Guardar la posición y rotación inicial de los objetos
        posicionesOriginales = new Vector3[objetos.Length];
        rotacionesOriginales = new Quaternion[objetos.Length];

        for (int i = 0; i < objetos.Length; i++)
        {
            posicionesOriginales[i] = objetos[i].transform.position;
            rotacionesOriginales[i] = objetos[i].transform.rotation;
        }
    }

    public void ResetearTransform()
    {
        // Restaurar la posición y rotación de los objetos
        for (int i = 0; i < objetos.Length; i++)
        {
            objetos[i].transform.position = posicionesOriginales[i];
            objetos[i].transform.rotation = rotacionesOriginales[i];
        }
    }
}
