using UnityEngine;
using System.Collections.Generic;

public class RecenterObjects : MonoBehaviour
{
    public List<GameObject> objectsToRecenter; // Lista de objetos a reajustar
    private Transform cameraTransform; // Cámara principal (referencia a las XREAL Ultra 2)

    void Start()
    {
        cameraTransform = Camera.main?.transform;
        if (cameraTransform == null)
        {
            Debug.LogWarning("No se encontró la cámara principal en la escena.");
        }
    }

    public void Recenter()
    {
        if (cameraTransform == null || objectsToRecenter.Count == 0)
        {
            Debug.LogWarning("Falta asignar la cámara o los objetos a reajustar.");
            return;
        }

        foreach (GameObject obj in objectsToRecenter)
        {
            // Calcular la distancia horizontal entre la cámara y el objeto (sin contar la altura)
            Vector3 directionToObject = obj.transform.position - cameraTransform.position;
            directionToObject.y = 0; // Ignorar la diferencia en altura

            float distanceToObject = directionToObject.magnitude;
            Vector3 newPosition = cameraTransform.position + cameraTransform.forward * distanceToObject;

            // Mantener la altura original del objeto
            newPosition.y = obj.transform.position.y;

            obj.transform.position = newPosition;
            obj.transform.rotation = Quaternion.LookRotation(cameraTransform.forward, Vector3.up);
        }
    }
}
