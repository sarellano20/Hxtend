using UnityEngine;

public class ObjectMover : MonoBehaviour
{
    public float moveDistance = 1f; // Distancia a mover cada vez
    public GameObject targetObject; // Objeto a mover

    private void Start()
    {
        // Si no se asigna un objeto, usar el mismo al que está el script
        if (targetObject == null)
            targetObject = this.gameObject;
    }

    // Mover hacia adelante
    public void MoveForward()
    {
        targetObject.transform.Translate(Vector3.forward * moveDistance, Space.World);
    }

    // Mover hacia atrás
    public void MoveBackward()
    {
        targetObject.transform.Translate(Vector3.back * moveDistance, Space.World);
    }

    // Mover a la izquierda
    public void MoveLeft()
    {
        targetObject.transform.Translate(Vector3.left * moveDistance, Space.World);
    }

    // Mover a la derecha
    public void MoveRight()
    {
        targetObject.transform.Translate(Vector3.right * moveDistance, Space.World);
    }

    // Mover hacia arriba
    public void MoveUp()
    {
        targetObject.transform.Translate(Vector3.up * moveDistance, Space.World);
    }

    // Mover hacia abajo
    public void MoveDown()
    {
        targetObject.transform.Translate(Vector3.down * moveDistance, Space.World);
    }
}
