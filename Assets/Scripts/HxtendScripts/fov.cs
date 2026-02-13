using UnityEngine;

public class AutoAdjustForXREAL : MonoBehaviour
{
    public Camera mainCamera; // Cámara de XREAL (se detecta automáticamente si no se asigna)
    public float padding = 1.05f; // Margen extra para que no quede en el borde
    private Renderer objRenderer;

    void Start()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main; // Detecta la cámara automáticamente
        }
        objRenderer = GetComponent<Renderer>();
    }

    void Update()
    {
        if (mainCamera == null || objRenderer == null) return;

        if (!IsFullyVisible())
        {
            AdjustPosition();
        }
    }

    bool IsFullyVisible()
    {
        Bounds bounds = objRenderer.bounds;
        Vector3[] corners = new Vector3[8];

        corners[0] = new Vector3(bounds.min.x, bounds.min.y, bounds.min.z);
        corners[1] = new Vector3(bounds.max.x, bounds.min.y, bounds.min.z);
        corners[2] = new Vector3(bounds.min.x, bounds.max.y, bounds.min.z);
        corners[3] = new Vector3(bounds.max.x, bounds.max.y, bounds.min.z);
        corners[4] = new Vector3(bounds.min.x, bounds.min.y, bounds.max.z);
        corners[5] = new Vector3(bounds.max.x, bounds.min.y, bounds.max.z);
        corners[6] = new Vector3(bounds.min.x, bounds.max.y, bounds.max.z);
        corners[7] = new Vector3(bounds.max.x, bounds.max.y, bounds.max.z);

        foreach (Vector3 corner in corners)
        {
            Vector3 viewportPoint = mainCamera.WorldToViewportPoint(corner);
            if (viewportPoint.x < 0 || viewportPoint.x > 1 || viewportPoint.y < 0 || viewportPoint.y > 1 || viewportPoint.z < 0)
            {
                return false; // Alguna parte está fuera de la pantalla
            }
        }
        return true; // Todo el objeto está visible
    }

    void AdjustPosition()
    {
        Vector3 direction = (transform.position - mainCamera.transform.position).normalized;
        
        while (!IsFullyVisible())
        {
            transform.position += direction * 0.01f; // Mueve el objeto hacia atrás poco a poco
        }
    }
}
