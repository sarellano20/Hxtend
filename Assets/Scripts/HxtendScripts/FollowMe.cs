using UnityEngine;
using Microsoft.MixedReality.Toolkit.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class FollowMe : MonoBehaviour
{
    [Header("Monitors (Assign in Inspector)")]
    [SerializeField] private GameObject monitorOne;
    [SerializeField] private GameObject monitorTwo;

    [Header("Follow Settings")]
    [Tooltip("0..1 (Lerp). 0.15 = suave, más alto = más rápido.")]
    [Range(0.01f, 1f)]
    [SerializeField] private float smoothness = 0.15f;

    [Header("FOV Fit (Same as Size)")]
    [SerializeField] private float minDistance = 1.8f;

    [Tooltip("Menor a 1 = más margen (más lejos). Recomendado 0.70 - 0.85")]
    [SerializeField] private float fovPadding = 0.75f;

    [Tooltip("Multiplicador adicional de distancia (por seguridad). 1.10 = +10%")]
    [SerializeField] private float distanceMultiplier = 1.15f;

    [Tooltip("Distancia extra fija en metros (por seguridad). Ej: 0.20")]
    [SerializeField] private float extraDistance = 0.20f;

    [Header("Centering (SUPER centered)")]
    [Tooltip("Si true, cuando activas Follow fuerza offset (0,0) (centrado perfecto).")]
    [SerializeField] private bool forcePerfectCenterOnEnable = true;

    [Tooltip("Snap al centro (sin Lerp) el primer frame al activar follow.")]
    [SerializeField] private bool snapOnEnable = true;

    [Tooltip("Corrige el centrado con precisión extra (más centrado todavía).")]
    [SerializeField] private bool useExtraCenterCorrection = true;

    [Tooltip("Cuántas iteraciones de corrección por frame (1-6). Más = más perfecto.")]
    [Range(1, 6)]
    [SerializeField] private int centerFixIterations = 4;

    [Tooltip("1 = corrige 100% el error de centrado (más agresivo).")]
    [Range(0.1f, 1f)]
    [SerializeField] private float centerCorrectionStrength = 1.0f;

    [Header("Screen Offset (Camera Space)")]
    [Tooltip("Offset en espacio de cámara: X= derecha/izquierda, Y= arriba/abajo (metros).")]
    [SerializeField] private Vector2 screenOffset = Vector2.zero;

    [Tooltip("Límites para no mandar el objeto fuera de pantalla. (metros en espacio cámara)")]
    [SerializeField] private Vector2 maxAbsOffset = new Vector2(0.50f, 0.50f);

    [Header("Perfect Center Fine Tune")]
    [Tooltip("Ajuste fino en metros hacia la derecha (+) o izquierda (-) en espacio de cámara.")]
    [SerializeField] private float centerBiasX = 0.02f; // 0.01 - 0.03 típico

    [Header("Follow Mode")]
    [Tooltip("Si está desactivado, al activar Monitor One apaga Monitor Two y viceversa.")]
    [SerializeField] private bool allowBothAtOnce = false;

    [Header("Facing")]
    [SerializeField] private bool lockRoll = true;

    [Header("Bounds")]
    [Tooltip("Recomendado: true para que quede súper centrado aunque cambie algo en runtime (rotación/manipulación).")]
    [SerializeField] private bool recomputeBoundsEveryFrame = true;

    // =======================
    // ✅ SPECIAL CASE (ALL MONITORS)
    // =======================
    [Header("Special Case: Follow Me All Monitors")]
    [Tooltip("Cuando uses FollowMeAllMonitors(), mantiene EXACTAMENTE la separación/posición relativa inicial entre los DOS monitores.")]
    [SerializeField] private bool keepInitialRelativeLayoutForAllMonitors = true;

    [Tooltip("Solo en modo ALL: empuja ambos monitores un poquito hacia atrás (metros).")]
    [SerializeField] private float allMonitorsPushBack = 0.15f;

    private Camera cam;

    private bool followOne = false;
    private bool followTwo = false;
    private bool followAllSpecial = false;

    private bool isBeingManipulated = false;
    private bool forceSnapThisFrame = false;

    // Preset capturado al iniciar (en espacio de cámara) usando CENTRO real (bounds.center)
    private bool presetCaptured = false;

    // Guardamos un "ancla" de grupo y offsets para que no se muevan uno del otro
    private Vector3 groupAnchorCam;       // centro del grupo en cam space (promedio)
    private Vector3 offsetOneFromAnchor;  // offset monitor1 respecto al ancla (cam space)
    private Vector3 offsetTwoFromAnchor;  // offset monitor2 respecto al ancla (cam space)

    void Start()
    {
        TryFindCamera();
        ClampOffsets();
        AttachManipulators();

        CaptureInitialAllMonitorsPreset();
    }

    void Update()
    {
        if (!cam) TryFindCamera();
    }

    void LateUpdate()
    {
        if (cam == null || isBeingManipulated) return;

        // ✅ Caso especial: "Follow me all monitors"
        if (followAllSpecial && keepInitialRelativeLayoutForAllMonitors && presetCaptured)
        {
            Vector3 anchorTargetCam = groupAnchorCam + new Vector3(0f, 0f, Mathf.Max(0f, allMonitorsPushBack));

            if (monitorOne != null) FollowToPresetCenter(monitorOne, anchorTargetCam + offsetOneFromAnchor);
            if (monitorTwo != null) FollowToPresetCenter(monitorTwo, anchorTargetCam + offsetTwoFromAnchor);

            if (forceSnapThisFrame) forceSnapThisFrame = false;
            return;
        }

        // Normal
        if (followOne && monitorOne != null) FollowPerfectCentered(monitorOne);
        if (followTwo && monitorTwo != null) FollowPerfectCentered(monitorTwo);

        if (forceSnapThisFrame) forceSnapThisFrame = false;
    }

    // =========================================================
    // ✅ PUBLIC METHODS (VOICE COMMANDS / ONCLICK)
    // =========================================================

    public void FollowMonitorOne()
    {
        if (monitorOne == null) return;

        followAllSpecial = false;

        bool newState = !followOne;

        if (!allowBothAtOnce && newState)
            followTwo = false;

        followOne = newState;

        OnFollowStateChanged(newState);
    }

    public void FollowMonitorTwo()
    {
        if (monitorTwo == null) return;

        followAllSpecial = false;

        bool newState = !followTwo;

        if (!allowBothAtOnce && newState)
            followOne = false;

        followTwo = newState;

        OnFollowStateChanged(newState);
    }

    // ✅ TU COMANDO: "follow me all monitors"
    public void FollowMeAllMonitors()
    {
        if (monitorOne == null || monitorTwo == null) return;

        followOne = false;
        followTwo = false;
        followAllSpecial = true;

        if (!cam) TryFindCamera();
        if (!presetCaptured) CaptureInitialAllMonitorsPreset();

        if (snapOnEnable) forceSnapThisFrame = true;
    }

    public void StopFollow()
    {
        followOne = false;
        followTwo = false;
        followAllSpecial = false;
        forceSnapThisFrame = false;
    }

    public void ToggleFollowAll()
    {
        bool any = followOne || followTwo || followAllSpecial;
        if (any) StopFollow();
        else
        {
            if (monitorOne != null && monitorTwo != null) FollowMeAllMonitors();
            else if (monitorOne != null) FollowMonitorOne();
            else if (monitorTwo != null) FollowMonitorTwo();
        }
    }

    private void OnFollowStateChanged(bool turnedOn)
    {
        if (!turnedOn) return;

        if (forcePerfectCenterOnEnable)
        {
            screenOffset = Vector2.zero;
            ClampOffsets();
        }

        if (snapOnEnable)
            forceSnapThisFrame = true;
    }

    // =======================
    // ✅ HELPERS PARA EVITAR PARPADEO CON SCALE
    // =======================
    public bool IsFollowingObject(GameObject obj)
    {
        if (obj == null) return false;

        if (followAllSpecial)
            return obj == monitorOne || obj == monitorTwo;

        if (followOne && obj == monitorOne) return true;
        if (followTwo && obj == monitorTwo) return true;

        return false;
    }

    public void NotifyExternalTransformChanged()
    {
        // Fuerza un snap el siguiente LateUpdate para recalcular centro/distancia
        forceSnapThisFrame = true;
    }

    // =========================================================
    // CAMERA
    // =========================================================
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

    private void ClampOffsets()
    {
        screenOffset.x = Mathf.Clamp(screenOffset.x, -maxAbsOffset.x, maxAbsOffset.x);
        screenOffset.y = Mathf.Clamp(screenOffset.y, -maxAbsOffset.y, maxAbsOffset.y);
    }

    // =========================================================
    // ✅ SPECIAL PRESET CAPTURE (GROUP + OFFSETS)
    // =========================================================
    private void CaptureInitialAllMonitorsPreset()
    {
        if (cam == null) return;

        bool ok1 = CaptureCenterCam(monitorOne, out Vector3 c1);
        bool ok2 = CaptureCenterCam(monitorTwo, out Vector3 c2);

        presetCaptured = ok1 && ok2;
        if (!presetCaptured) return;

        groupAnchorCam = (c1 + c2) * 0.5f;
        offsetOneFromAnchor = c1 - groupAnchorCam;
        offsetTwoFromAnchor = c2 - groupAnchorCam;
    }

    private bool CaptureCenterCam(GameObject obj, out Vector3 centerCam)
    {
        centerCam = Vector3.zero;
        if (obj == null || cam == null) return false;

        if (!TryGetCombinedLocalBounds(obj.transform, out Bounds localB))
            return false;

        Vector3 centerWorld = obj.transform.TransformPoint(localB.center);
        centerCam = cam.transform.InverseTransformPoint(centerWorld);
        return true;
    }

    // =========================================================
    // CORE FOLLOW (PERFECT CENTER) - NORMAL
    // =========================================================
    private void FollowPerfectCentered(GameObject obj)
    {
        if (obj == null || cam == null) return;

        ApplyFacing(obj);

        if (!TryGetCombinedLocalBounds(obj.transform, out Bounds localB))
            return;

        float requiredDistance = GetDistanceToFitLocalBounds(obj.transform, localB, cam, fovPadding);
        requiredDistance = requiredDistance * Mathf.Max(1f, distanceMultiplier) + Mathf.Max(0f, extraDistance);

        float safeNear = cam.nearClipPlane + 0.10f;
        requiredDistance = Mathf.Max(requiredDistance, minDistance, safeNear);

        Vector3 desiredCenterCam = new Vector3(screenOffset.x + centerBiasX, screenOffset.y, requiredDistance);
        Vector3 desiredCenterWorld = cam.transform.TransformPoint(desiredCenterCam);

        Vector3 currentCenterWorld = obj.transform.TransformPoint(localB.center);
        Vector3 delta = desiredCenterWorld - currentCenterWorld;
        Vector3 targetPivotPos = obj.transform.position + delta;

        if (forceSnapThisFrame)
            obj.transform.position = targetPivotPos;
        else
            obj.transform.position = Vector3.Lerp(obj.transform.position, targetPivotPos, smoothness);

        if (useExtraCenterCorrection)
        {
            for (int i = 0; i < centerFixIterations; i++)
            {
                if (recomputeBoundsEveryFrame)
                {
                    if (!TryGetCombinedLocalBounds(obj.transform, out localB))
                        break;
                }

                Vector3 centerW = obj.transform.TransformPoint(localB.center);
                Vector3 centerC = cam.transform.InverseTransformPoint(centerW);

                float targetX = screenOffset.x + centerBiasX;
                float targetY = screenOffset.y;

                float errX = (targetX - centerC.x);
                float errY = (targetY - centerC.y);

                Vector3 correctionCam = new Vector3(errX, errY, 0f) * centerCorrectionStrength;
                Vector3 correctionWorld = cam.transform.TransformVector(correctionCam);

                obj.transform.position += correctionWorld;

                if ((errX * errX + errY * errY) < 0.0000001f) break;
            }
        }
    }

    // =========================================================
    // ✅ FOLLOW TO PRESET CENTER (SPECIAL MODE)
    // =========================================================
    private void FollowToPresetCenter(GameObject obj, Vector3 desiredCenterCam)
    {
        if (obj == null || cam == null) return;

        ApplyFacing(obj);

        if (!TryGetCombinedLocalBounds(obj.transform, out Bounds localB))
            return;

        Vector3 desiredCenterWorld = cam.transform.TransformPoint(desiredCenterCam);

        Vector3 currentCenterWorld = obj.transform.TransformPoint(localB.center);
        Vector3 delta = desiredCenterWorld - currentCenterWorld;
        Vector3 targetPivotPos = obj.transform.position + delta;

        if (forceSnapThisFrame)
            obj.transform.position = targetPivotPos;
        else
            obj.transform.position = Vector3.Lerp(obj.transform.position, targetPivotPos, smoothness);

        for (int i = 0; i < centerFixIterations; i++)
        {
            if (!TryGetCombinedLocalBounds(obj.transform, out localB))
                break;

            Vector3 cW = obj.transform.TransformPoint(localB.center);
            Vector3 cC = cam.transform.InverseTransformPoint(cW);

            float errX = desiredCenterCam.x - cC.x;
            float errY = desiredCenterCam.y - cC.y;

            Vector3 correctionCam = new Vector3(errX, errY, 0f) * centerCorrectionStrength;
            obj.transform.position += cam.transform.TransformVector(correctionCam);

            if ((errX * errX + errY * errY) < 0.0000001f) break;
        }
    }

    // =========================================================
    // ROTATION
    // =========================================================
    private void ApplyFacing(GameObject obj)
    {
        if (obj == null || cam == null) return;

        Vector3 directionToCamera = obj.transform.position - cam.transform.position;
        if (directionToCamera.sqrMagnitude < 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(directionToCamera.normalized);

        if (lockRoll)
        {
            Vector3 euler = targetRotation.eulerAngles;
            targetRotation = Quaternion.Euler(euler.x, euler.y, 0f);
        }

        if (forceSnapThisFrame)
            obj.transform.rotation = targetRotation;
        else
            obj.transform.rotation = Quaternion.Slerp(obj.transform.rotation, targetRotation, smoothness);
    }

    // =========================================================
    // FOV DISTANCE
    // =========================================================
    private float GetDistanceToFitLocalBounds(Transform monitor, Bounds localB, Camera camera, float padding)
    {
        float vFov = camera.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov * 0.5f) * camera.aspect);

        float tanV = Mathf.Tan(vFov * 0.5f);
        float tanH = Mathf.Tan(hFov * 0.5f);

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

        Vector3 centerWorld = monitor.TransformPoint(cL);

        float halfW = 0f, halfH = 0f, halfD = 0f;

        Vector3 right = camera.transform.right;
        Vector3 up = camera.transform.up;
        Vector3 fwd = camera.transform.forward;

        for (int i = 0; i < cornersLocal.Length; i++)
        {
            Vector3 cornerWorld = monitor.TransformPoint(cornersLocal[i]);
            Vector3 d = cornerWorld - centerWorld;

            halfW = Mathf.Max(halfW, Mathf.Abs(Vector3.Dot(d, right)));
            halfH = Mathf.Max(halfH, Mathf.Abs(Vector3.Dot(d, up)));
            halfD = Mathf.Max(halfD, Mathf.Abs(Vector3.Dot(d, fwd)));
        }

        float distByWidth = halfW / tanH;
        float distByHeight = halfH / tanV;

        float required = Mathf.Max(distByWidth, distByHeight) + halfD;

        if (padding <= 0.01f) padding = 0.01f;
        required /= padding;

        return required;
    }

    // =========================================================
    // LOCAL BOUNDS COMBINED
    // =========================================================
    private bool TryGetCombinedLocalBounds(Transform root, out Bounds combinedLocal)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs == null || rs.Length == 0)
        {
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

    // =========================================================
    // MANIPULATION (MRTK)
    // =========================================================
    private void AttachManipulators()
    {
        AttachManipulatorTo(monitorOne);
        AttachManipulatorTo(monitorTwo);
    }

    private void AttachManipulatorTo(GameObject obj)
    {
        if (obj == null) return;

        var manipulator = obj.GetComponent<ObjectManipulator>() ?? obj.AddComponent<ObjectManipulator>();

        manipulator.OnManipulationStarted.AddListener(_ => isBeingManipulated = true);
        manipulator.OnManipulationEnded.AddListener(_ => isBeingManipulated = false);
    }

#if UNITY_EDITOR
    [ContextMenu("Recapture Initial Preset (All Monitors)")]
    private void EditorRecapturePreset()
    {
        TryFindCamera();
        CaptureInitialAllMonitorsPreset();
        Debug.Log("Preset recaptured: group anchor + offsets captured from current positions.");
        EditorUtility.SetDirty(this);
    }
#endif
}
