using UnityEngine;

public class SceneReloader : MonoBehaviour
{
    [SerializeField] private GameObject[] objetosAReubicar;
    [SerializeField] private float distanciaFrontal = 2f; // Distancia frente al usuario

    private Camera mainCamera;

    void Start()
    {
        mainCamera = Camera.main;
    }

    public void VolverAlFrente()
    {
        foreach (GameObject obj in objetosAReubicar)
        {
            if (obj == null) continue;

            Vector3 nuevaPosicion = mainCamera.transform.position + mainCamera.transform.forward * distanciaFrontal;
            Quaternion nuevaRotacion = Quaternion.LookRotation(nuevaPosicion - mainCamera.transform.position);

            obj.transform.position = nuevaPosicion;
            obj.transform.rotation = nuevaRotacion;
        }
    }
}