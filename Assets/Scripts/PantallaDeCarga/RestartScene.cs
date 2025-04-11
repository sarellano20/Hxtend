using UnityEngine;

public class ResetScene : MonoBehaviour
{
    // Estructura para guardar el estado inicial de cada objeto
    private struct InitialState
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    // Array para guardar los objetos que quieras resetear
    public GameObject[] objectsToReset;

    // Array para guardar el estado inicial de cada objeto
    private InitialState[] initialStates;

    void Start()
    {
        // Guardamos el estado inicial de cada objeto
        initialStates = new InitialState[objectsToReset.Length];
        for (int i = 0; i < objectsToReset.Length; i++)
        {
            initialStates[i] = new InitialState
            {
                position = objectsToReset[i].transform.position,
                rotation = objectsToReset[i].transform.rotation,
                scale = objectsToReset[i].transform.localScale
            };
        }
    }

    // Método que se llamará desde el botón OnClick()
    public void ResetAllObjects()
    {
        // Restauramos el estado inicial de cada objeto
        for (int i = 0; i < objectsToReset.Length; i++)
        {
            objectsToReset[i].transform.position = initialStates[i].position;
            objectsToReset[i].transform.rotation = initialStates[i].rotation;
            objectsToReset[i].transform.localScale = initialStates[i].scale;
        }
    }
}
