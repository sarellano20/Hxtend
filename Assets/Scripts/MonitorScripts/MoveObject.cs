using UnityEngine;
using UnityEngine.UI;

public class MoveObjectsOnClick : MonoBehaviour
{
    public Transform object1; // Primer objeto a mover
    public Transform object2; // Segundo objeto a mover

    public Vector3 newPosition1; // Nueva posición para el primer objeto
    public Vector3 newPosition2; // Nueva posición para el segundo objeto

    private Vector3 originalPosition1; // Posición original del primer objeto
    private Vector3 originalPosition2; // Posición original del segundo objeto
    private Quaternion originalRotation1; // Rotación original del primer objeto
    private Quaternion originalRotation2; // Rotación original del segundo objeto

    void Start()
    {
        if (object1 != null)
        {
            originalPosition1 = object1.position;
            originalRotation1 = object1.rotation;
        }
        
        if (object2 != null)
        {
            originalPosition2 = object2.position;
            originalRotation2 = object2.rotation;
        }
    }

    void OnEnable()
    {
        // Puedes agregar alguna funcionalidad aquí si es necesario.
    }

    public void MoveObjects()
    {
        if (object1 != null)
        {
            object1.position = newPosition1;
            object1.rotation = originalRotation1; // Restablecer la rotación
        }

        if (object2 != null)
        {
            object2.position = newPosition2;
            object2.rotation = originalRotation2; // Restablecer la rotación
        }
    }

    public void ResetObjects()
    {
        if (object1 != null)
        {
            object1.position = originalPosition1;
            object1.rotation = originalRotation1; // Restablecer la rotación
        }

        if (object2 != null)
        {
            object2.position = originalPosition2;
            object2.rotation = originalRotation2; // Restablecer la rotación
        }
    }
}
