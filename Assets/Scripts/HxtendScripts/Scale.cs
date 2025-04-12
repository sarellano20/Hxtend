using UnityEngine;

public class Scale : MonoBehaviour
{
    public float scaleFactor = 1.2f; // Factor de crecimiento
    public float shrinkFactor = 0.8f; // Factor de reducción
    public float separationDistance = 1f; // Distancia de separación
    public string targetTag = "Growable"; // Tag de los objetos a separar

    private BoxCollider boxCollider;
    private Vector3 originalColliderSize;

    private void Start()
    {
        // Obtener la referencia al BoxCollider
        boxCollider = GetComponent<BoxCollider>();
        if (boxCollider != null)
        {
            originalColliderSize = boxCollider.size;
        }
        else
        {
            Debug.LogWarning("No se encontró un BoxCollider en el objeto.");
        }
    }

    public void OnClickGrow()
    {
        transform.localScale *= scaleFactor;
        UpdateColliderSize();
    }

    public void OnClickShrink()
    {
        transform.localScale *= shrinkFactor;
        UpdateColliderSize();
    }

    private void UpdateColliderSize()
    {
        if (boxCollider != null)
        {
            // Ajusta el tamaño del collider en la misma proporción que la escala
            boxCollider.size = new Vector3(
                originalColliderSize.x * transform.localScale.x,
                originalColliderSize.y * transform.localScale.y,
                originalColliderSize.z * transform.localScale.z
            );
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag(targetTag))
        {
            Debug.Log("¡Colisión detectada con: " + collision.gameObject.name + "!");
            SeparateObjects(collision.gameObject);
        }
    }

    private void SeparateObjects(GameObject otherObject)
    {
        Vector3 direction = (otherObject.transform.position - transform.position).normalized;

        // Mueve los objetos directamente en direcciones opuestas
        transform.position -= direction * separationDistance;
        otherObject.transform.position += direction * separationDistance;

        Debug.Log("¡Objetos separados!");
    }
}
