using UnityEngine;

public class MenuPosition : MonoBehaviour
{
    [Header("Targets")]
    public GameObject monitor1;
    public GameObject monitor2;
    public GameObject menu;

    [Header("Positioning (from monitors)")]
    public float offsetY = 0.05f;
    public float downOffset = 0.0f;
    public float zOffsetFromMonitors = 0.02f;

    [Header("Keep Close To Camera (Hand Tracking)")]
    [Tooltip("Distancia al frente de la cámara.")]
    public float followDistance = 0.45f;

    [Tooltip("Offset lateral (positivo = a la derecha).")]
    public float cameraRightOffset = 0.08f;

    [Tooltip("Offset vertical (negativo = más abajo).")]
    public float cameraUpOffset = -0.14f;

    [Tooltip("Si es true, el menú siempre se posiciona relativo a la cámara (recomendado).")]
    public bool forceNearCamera = true;

    [Header("Smooth")]
    public float moveSpeed = 10f;
    public float rotateSpeed = 14f;

    private Camera cam;
    private Vector3 targetPosition;
    private Quaternion targetRotation;

    void Start()
    {
        cam = GetMainCameraSmart();

        if (menu)
        {
            targetPosition = menu.transform.position;
            targetRotation = menu.transform.rotation;
        }
    }

    void LateUpdate()
    {
        if (!menu) return;

        if (!cam) cam = GetMainCameraSmart();
        if (!UpdateTargetFromMonitors()) return;

        menu.transform.position = Vector3.Lerp(
            menu.transform.position,
            targetPosition,
            Time.deltaTime * moveSpeed
        );

        menu.transform.rotation = Quaternion.Slerp(
            menu.transform.rotation,
            targetRotation,
            Time.deltaTime * rotateSpeed
        );
    }

    private bool UpdateTargetFromMonitors()
    {
        bool m1Active = monitor1 != null && monitor1.activeInHierarchy;
        bool m2Active = monitor2 != null && monitor2.activeInHierarchy;

        if (!m1Active && !m2Active)
        {
            if (menu.activeSelf) menu.SetActive(false);
            return false;
        }

        if (!menu.activeSelf) menu.SetActive(true);

        // ====== (1) Base debajo de monitores (como antes) ======
        Bounds b1 = default;
        Bounds b2 = default;
        bool hasB1 = false;
        bool hasB2 = false;

        if (m1Active) hasB1 = TryGetWorldBounds(monitor1.transform, out b1);
        if (m2Active) hasB2 = TryGetWorldBounds(monitor2.transform, out b2);

        Vector3 center;
        float bottomY;

        if (hasB1 && hasB2)
        {
            center = (b1.center + b2.center) * 0.5f;
            bottomY = Mathf.Min(b1.min.y, b2.min.y);
        }
        else if (hasB1)
        {
            center = b1.center;
            bottomY = b1.min.y;
        }
        else if (hasB2)
        {
            center = b2.center;
            bottomY = b2.min.y;
        }
        else
        {
            if (m1Active && m2Active) center = (monitor1.transform.position + monitor2.transform.position) * 0.5f;
            else if (m1Active) center = monitor1.transform.position;
            else center = monitor2.transform.position;

            bottomY = center.y;
        }

        Vector3 basePos = new Vector3(center.x, bottomY - offsetY, center.z);

        if (cam)
        {
            basePos += (-cam.transform.up) * downOffset;
            basePos += cam.transform.forward * zOffsetFromMonitors;
        }

        // ====== (2) Near camera con offsets RIGHT/DOWN + sigue al girar ======
        if (cam && forceNearCamera)
        {
            // Anclado a la cámara: siempre al frente + a la derecha + abajo
            Vector3 nearPos =
                cam.transform.position +
                cam.transform.forward * followDistance +
                cam.transform.right * cameraRightOffset +
                cam.transform.up * cameraUpOffset;

            targetPosition = nearPos;
        }
        else
        {
            targetPosition = basePos;
        }

        // Rotación siempre mirando a la cámara (y estable al girar)
        if (cam)
        {
            Vector3 toCam = (cam.transform.position - targetPosition).normalized;
            targetRotation = Quaternion.LookRotation(-toCam, cam.transform.up);
        }

        return true;
    }

    private bool TryGetWorldBounds(Transform root, out Bounds bounds)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs == null || rs.Length == 0)
        {
            bounds = default;
            return false;
        }

        bounds = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
            bounds.Encapsulate(rs[i].bounds);

        return true;
    }

    private Camera GetMainCameraSmart()
    {
        Camera c = Camera.main;
        if (c) return c;

        Camera[] cams = Object.FindObjectsOfType<Camera>(true);

        for (int i = 0; i < cams.Length; i++)
            if (cams[i] && cams[i].enabled && cams[i].CompareTag("MainCamera"))
                return cams[i];

        for (int i = 0; i < cams.Length; i++)
            if (cams[i] && cams[i].enabled)
                return cams[i];

        return null;
    }
}
