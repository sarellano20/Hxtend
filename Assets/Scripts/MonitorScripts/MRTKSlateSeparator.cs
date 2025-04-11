using UnityEngine;

public class MRTKSlateSeparator : MonoBehaviour
{
    public Transform otherSlate; // Otro Slate con el que evitar superposición
    public float separationSpeed = 2f; // Velocidad de separación
    public float minSeparationFactor = 1.05f; // Factor de separación basado en escala

    void Update()
    {
        if (otherSlate == null) return;

        // Obtiene tamaños reales en base a escala global (lossyScale)
        Vector3 mySize = transform.lossyScale;
        Vector3 otherSize = otherSlate.lossyScale;

        // Calcula la distancia mínima permitida para evitar superposición en X
        float minDistX = (mySize.x + otherSize.x) * minSeparationFactor / 2;

        // Obtiene la distancia actual entre los objetos en X y Y
        Vector3 direction = transform.position - otherSlate.position;
        float distX = Mathf.Abs(direction.x);
        float distY = Mathf.Abs(direction.y);

        // Si hay superposición en X pero no en Y, separarlos SOLO en X
        if (distX < minDistX && distY < (mySize.y / 2 + otherSize.y / 2)) 
        {
            float moveDirectionX = Mathf.Sign(direction.x); // Determina la dirección de separación en X

            // Mover solo en X, sin afectar Y ni Z
            transform.position += new Vector3(moveDirectionX * separationSpeed * Time.deltaTime, 0, 0);
            otherSlate.position -= new Vector3(moveDirectionX * separationSpeed * Time.deltaTime, 0, 0);
        }
    }
}
