using UnityEngine;
using System.Collections;

public class Scale : MonoBehaviour
{
    [Header("Scale")]
    public float scaleFactor = 1.2f;
    public float shrinkFactor = 0.8f;

    [Header("Collision Separation")]
    public float separationDistance = 1f;
    public string targetTag = "Growable";

    [Header("Collider")]
    public bool keepColliderSizeOriginal = true;

    [Header("Centered Fit (ONLY for the 2 special objects)")]
    public bool fitToFov = true;
    [SerializeField] private float minDistance = 1.8f;
    [SerializeField] private float fovPadding = 0.75f;
    [SerializeField] private float distanceMultiplier = 1.15f;
    [SerializeField] private float extraDistance = 0.20f;

    [Header("Centering (ONLY for the 2 special objects)")]
    [SerializeField] private bool centerOnGrow = true;

    [Header("KeepPosition Push/Pull (for ALL other objects)")]
    [SerializeField] private float pushPullStrength = 1.0f;
    [SerializeField] private float minCamZ = 0.6f;
    [SerializeField] private float maxCamZ = 0f;

    [Header("Optional: Face Camera only when resizing")]
    [SerializeField] private bool alwaysFaceCameraOnResize = false;
    [SerializeField] private bool lockRoll = true;

    [Header("Smoothing")]
    [SerializeField] private float moveLerpSpeed = 12f;
    [SerializeField] private float rotSlerpSpeed = 12f;

    [Header("Optional: FollowMe reference (to avoid flicker)")]
    [SerializeField] private FollowMe followMe;

    private Camera cam;

    private BoxCollider boxCollider;
    private Vector3 originalColliderSize;

    private bool hasMoveTarget;
    private Vector3 moveTargetPos;

    private bool hasRotTarget;
    private Quaternion rotTarget;

    private Coroutine resizeRoutine;

    // Manager (global)
    private ScaleCenterManager manager;

    // Estado inicial para “perfecto”: nunca ir más adelante que el inicio
    private Vector3 initialLocalScale;
    private float initialCenterDepth; // profundidad inicial respecto a cámara (dot con forward)

    void Start()
    {
        TryFindCamera();

        manager = FindObjectOfType<ScaleCenterManager>();

        if (followMe == null) followMe = FindObjectOfType<FollowMe>();

        boxCollider = GetComponent<BoxCollider>();
        if (boxCollider != null) originalColliderSize = boxCollider.size;

        initialLocalScale = transform.localScale;
        initialCenterDepth = GetCenterDepth();
    }

    void Update()
    {
        if (!cam) TryFindCamera();

        if (hasMoveTarget)
        {
            transform.position = (moveLerpSpeed > 0f)
                ? Vector3.Lerp(transform.position, moveTargetPos, Time.deltaTime * moveLerpSpeed)
                : moveTargetPos;

            if ((transform.position - moveTargetPos).sqrMagnitude < 0.00001f)
                hasMoveTarget = false;
        }

        if (hasRotTarget)
        {
            transform.rotation = (rotSlerpSpeed > 0f)
                ? Quaternion.Slerp(transform.rotation, rotTarget, Time.deltaTime * rotSlerpSpeed)
                : rotTarget;

            if (Quaternion.Angle(transform.rotation, rotTarget) < 0.05f)
                hasRotTarget = false;
        }
    }

    // ===== BOTONES =====
    public void OnClickGrow()
    {
        transform.localScale *= scaleFactor;
        UpdateColliderSize();

        if (resizeRoutine != null) StopCoroutine(resizeRoutine);
        resizeRoutine = StartCoroutine(AfterResize(isGrow: true));
    }

    public void OnClickShrink()
    {
        transform.localScale *= shrinkFactor;
        UpdateColliderSize();

        if (resizeRoutine != null) StopCoroutine(resizeRoutine);
        resizeRoutine = StartCoroutine(AfterResize(isGrow: false));
    }

    private IEnumerator AfterResize(bool isGrow)
    {
        yield return new WaitForEndOfFrame();
        if (!cam) TryFindCamera();

        // ✅ FIX PARPADEO:
        // Si FollowMe está siguiendo ESTE objeto, Scale NO debe mover/rotar.
        // Deja que FollowMe recalcule el centro/distancia con un snap 1 frame.
        if (followMe != null && followMe.IsFollowingObject(gameObject))
        {
            hasMoveTarget = false;
            hasRotTarget = false;

            // Snap 1 frame para reajustar bounds después de cambiar escala
            followMe.NotifyExternalTransformChanged();
            yield break;
        }

        if (alwaysFaceCameraOnResize)
            FaceCameraNoFlip(transform);

        if (IsSpecialCenteredObject())
        {
            if (fitToFov) MoveCenterAndBackToFitFOV_OnlyBack_AndNeverForward();
        }
        else
        {
            PushPull_KeepXY(isGrow);
        }
    }

    // =========================
    // ✅ Detecta los 2 especiales desde el MANAGER (no por instancia)
    // =========================
    private bool IsSpecialCenteredObject()
    {
        if (!manager || manager.centeredObjects == null) return false;
        for (int i = 0; i < manager.centeredObjects.Length; i++)
        {
            if (manager.centeredObjects[i] == transform) return true;
        }
        return false;
    }

    private void UpdateColliderSize()
    {
        if (boxCollider == null) return;

        if (keepColliderSizeOriginal)
            boxCollider.size = originalColliderSize;
        else
        {
            boxCollider.size = new Vector3(
                originalColliderSize.x * transform.localScale.x,
                originalColliderSize.y * transform.localScale.y,
                originalColliderSize.z * transform.localScale.z
            );
        }
    }

    // ===== COLISIONES =====
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag(targetTag))
            SeparateObjects(collision.gameObject);
    }

    private void SeparateObjects(GameObject otherObject)
    {
        Vector3 direction = (otherObject.transform.position - transform.position).normalized;
        transform.position -= direction * separationDistance;
        otherObject.transform.position += direction * separationDistance;
    }

    // ===== CAMARA AUTO =====
    private void TryFindCamera()
    {
        if (cam) return;

        cam = Camera.main;

        if (!cam)
        {
            Camera[] cams = FindObjectsOfType<Camera>();
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null && cams[i].enabled)
                {
                    cam = cams[i];
                    break;
                }
            }
        }
    }

    // =========================================================
    // ✅ NO especiales: misma posición (X/Y), solo push/pull:
    // Grow => atrás, Shrink => adelante.
    // =========================================================
    private void PushPull_KeepXY(bool isGrow)
    {
        if (!cam) return;

        float ratio = (initialLocalScale.x != 0f) ? (transform.localScale.x / initialLocalScale.x) : 1f;

        // deseado: si crece (ratio>1) => más lejos, si shrink (ratio<1) => más cerca
        float desiredDepth = initialCenterDepth * Mathf.Lerp(1f, ratio, pushPullStrength);

        desiredDepth = Mathf.Max(desiredDepth, minCamZ);
        if (maxCamZ > 0f) desiredDepth = Mathf.Min(desiredDepth, maxCamZ);

        float currentDepth = GetCenterDepth();
        float delta = desiredDepth - currentDepth;

        // ✅ signo correcto: +forward = más lejos / -forward = más cerca
        Vector3 move = cam.transform.forward * delta;

        moveTargetPos = transform.position + move;
        hasMoveTarget = true;
    }

    // =========================================================
    // ✅ Especiales: centrar + SOLO atrás, y además NUNCA más adelante que al inicio
    // =========================================================
    private void MoveCenterAndBackToFitFOV_OnlyBack_AndNeverForward()
    {
        if (!cam) return;
        if (!TryGetCombinedLocalBounds_NoCache(transform, out Bounds localB)) return;

        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * cam.aspect);
        float tanV = Mathf.Tan(vFov * 0.5f);
        float tanH = Mathf.Tan(hFov * 0.5f);

        float pad = Mathf.Clamp(fovPadding, 0.01f, 1f);

        Vector3 currentCenterWorld = transform.TransformPoint(localB.center);
        Vector3 currentCenterCam = cam.transform.InverseTransformPoint(currentCenterWorld);

        Vector3 cL = localB.center;
        Vector3 eL = localB.extents;

        Vector3[] cornersLocal = new Vector3[8]
        {
            cL + new Vector3( eL.x,  eL.y,  eL.z),
            cL + new Vector3( eL.x,  eL.y, -eL.z),
            cL + new Vector3( eL.x, -eL.y,  eL.z),
            cL + new Vector3( eL.x, -eL.y, -eL.z),
            cL + new Vector3(-eL.x,  eL.y,  eL.z),
            cL + new Vector3(-eL.x,  eL.y, -eL.z),
            cL + new Vector3(-eL.x, -eL.y,  eL.z),
            cL + new Vector3(-eL.x, -eL.y, -eL.z),
        };

        float targetX = centerOnGrow ? 0f : currentCenterCam.x;
        float targetY = centerOnGrow ? 0f : currentCenterCam.y;

        float requiredZ = 0f;
        float safeNear = cam.nearClipPlane + 0.10f;

        for (int i = 0; i < cornersLocal.Length; i++)
        {
            Vector3 cornerWorld = transform.TransformPoint(cornersLocal[i]);
            Vector3 cornerCam = cam.transform.InverseTransformPoint(cornerWorld);

            Vector3 rel = cornerCam - currentCenterCam;

            float needZByX = (Mathf.Abs(targetX + rel.x) / (tanH * pad)) - rel.z;
            float needZByY = (Mathf.Abs(targetY + rel.y) / (tanV * pad)) - rel.z;
            float needZNear = safeNear - rel.z;

            requiredZ = Mathf.Max(requiredZ, needZByX, needZByY, needZNear);
        }

        requiredZ = requiredZ * Mathf.Max(1f, distanceMultiplier) + Mathf.Max(0f, extraDistance);
        requiredZ = Mathf.Max(requiredZ, minDistance, safeNear);

        // ✅ SOLO atrás + ✅ NUNCA más adelante que el inicio
        float currentDepth = GetCenterDepth();
        float minAllowedDepth = Mathf.Max(initialCenterDepth, currentDepth);
        float targetZ = Mathf.Max(minAllowedDepth, requiredZ);

        Vector3 targetCenterCam = new Vector3(targetX, targetY, targetZ);
        Vector3 targetCenterWorld = cam.transform.TransformPoint(targetCenterCam);

        Vector3 pivotNow = transform.position;
        Vector3 centerToPivotWorld = pivotNow - currentCenterWorld;

        Vector3 targetPivotPos = targetCenterWorld + centerToPivotWorld;

        moveTargetPos = targetPivotPos;
        hasMoveTarget = true;
    }

    private float GetCenterDepth()
    {
        if (!cam) return 0f;

        Vector3 centerWorld = GetCurrentCenterWorld();
        Vector3 camToCenter = centerWorld - cam.transform.position;

        return Vector3.Dot(camToCenter, cam.transform.forward);
    }

    private Vector3 GetCurrentCenterWorld()
    {
        if (TryGetCombinedLocalBounds_NoCache(transform, out Bounds localB))
            return transform.TransformPoint(localB.center);

        return transform.position;
    }

    private void FaceCameraNoFlip(Transform t)
    {
        if (!cam) return;

        Vector3 toCam = cam.transform.position - t.position;
        if (toCam.sqrMagnitude < 0.0001f) return;

        Vector3 up = lockRoll ? Vector3.up : cam.transform.up;
        rotTarget = Quaternion.LookRotation(toCam.normalized, up);
        hasRotTarget = true;
    }

    // ===== BOUNDS LOCAL COMBINADO (SIN CACHE) =====
    private bool TryGetCombinedLocalBounds_NoCache(Transform root, out Bounds combinedLocal)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);

        if (rs == null || rs.Length == 0)
        {
            if (boxCollider != null)
            {
                combinedLocal = new Bounds(boxCollider.center, boxCollider.size);
                return true;
            }

            combinedLocal = default;
            return false;
        }

        bool hasAny = false;
        Bounds b = default;

        for (int i = 0; i < rs.Length; i++)
        {
            Renderer r = rs[i];
            if (!r) continue;

            Bounds lb = r.localBounds;
            Vector3 c = lb.center;
            Vector3 e = lb.extents;

            Vector3[] corners = new Vector3[8]
            {
                c + new Vector3( e.x,  e.y,  e.z),
                c + new Vector3( e.x,  e.y, -e.z),
                c + new Vector3( e.x, -e.y,  e.z),
                c + new Vector3( e.x, -e.y, -e.z),
                c + new Vector3(-e.x,  e.y,  e.z),
                c + new Vector3(-e.x,  e.y, -e.z),
                c + new Vector3(-e.x, -e.y,  e.z),
                c + new Vector3(-e.x, -e.y, -e.z),
            };

            for (int k = 0; k < corners.Length; k++)
            {
                Vector3 world = r.transform.TransformPoint(corners[k]);
                Vector3 rootLocal = root.InverseTransformPoint(world);

                if (!hasAny)
                {
                    b = new Bounds(rootLocal, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    b.Encapsulate(rootLocal);
                }
            }
        }

        combinedLocal = b;
        return hasAny;
    }
}
