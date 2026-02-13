using UnityEngine;
using System.Collections.Generic;

public class Size : MonoBehaviour
{
    [Header("Monitors")]
    public Transform monitor1;
    public Transform monitor2;
    public Transform monitor3;

    private Camera cam;

    [Header("AR Scale Steps (5 Buttons)")]
    public float size1 = 1f;
    public float size2 = 2f;
    public float size3 = 2.7f;
    public float size4 = 3.5f;
    public float size5 = 4f;

    [Header("FOV Fit")]
    [SerializeField] private float minDistance = 1.8f;

    [Tooltip("Menor a 1 = más margen (más lejos). Recomendado 0.70 - 0.85")]
    [SerializeField] private float fovPadding = 0.75f;

    [Tooltip("Multiplicador adicional de distancia (por seguridad). 1.10 = +10%")]
    [SerializeField] private float distanceMultiplier = 1.15f;

    [Tooltip("Distancia extra fija en metros (por seguridad). Ej: 0.20")]
    [SerializeField] private float extraDistance = 0.20f;

    [Header("Always Face Camera")]
    [SerializeField] private bool alwaysFaceCamera = true;

    [Tooltip("Evita roll. Usa Vector3.up como 'arriba'.")]
    [SerializeField] private bool lockRoll = true;

    [Header("Smoothing")]
    [Tooltip("0 = sin suavizado. Ej: 10-15 para suave.")]
    [SerializeField] private float moveLerpSpeed = 12f;

    [Tooltip("0 = sin suavizado. Ej: 10-15 para suave.")]
    [SerializeField] private float rotSlerpSpeed = 12f;

    // Cache original
    private Vector3 originalScale1, originalScale2, originalScale3;
    private Vector3 originalPos1, originalPos2, originalPos3;
    private Quaternion originalRot1, originalRot2, originalRot3;

    // ✅ Bounds local (ESTABLE) + anchor XY (ESTABLE)
    private readonly Dictionary<Transform, Bounds> localBoundsCache = new();
    private readonly Dictionary<Transform, Vector2> anchorXY = new();

    void Start()
    {
        TryFindCamera();

        Cache(monitor1, ref originalScale1, ref originalPos1, ref originalRot1);
        Cache(monitor2, ref originalScale2, ref originalPos2, ref originalRot2);
        Cache(monitor3, ref originalScale3, ref originalPos3, ref originalRot3);
    }

    void Update()
    {
        if (!cam) TryFindCamera();
    }

    // ===== BUSCAR CAMARA DINAMICAMENTE =====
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

        if (cam)
            Debug.Log("[Size] Cámara detectada automáticamente: " + cam.name);
    }

    // ===== BOTONES =====
    public void ChangeSize1() => ApplySize(size1);
    public void ChangeSize2() => ApplySize(size2);
    public void ChangeSize3() => ApplySize(size3);
    public void ChangeSize4() => ApplySize(size4);
    public void ChangeSize5() => ApplySize(size5);

    public void ResetSize()
    {
        Restore(monitor1, originalScale1, originalPos1, originalRot1);
        Restore(monitor2, originalScale2, originalPos2, originalRot2);
        Restore(monitor3, originalScale3, originalPos3, originalRot3);

        // Reanclar desde cero
        anchorXY.Clear();
        localBoundsCache.Clear();
    }

    // ===== CORE =====
    private void ApplySize(float uniformScale)
    {
        ScaleAndCorrect(monitor1, originalScale1, uniformScale);
        ScaleAndCorrect(monitor2, originalScale2, uniformScale);
        ScaleAndCorrect(monitor3, originalScale3, uniformScale);
    }

    private void ScaleAndCorrect(Transform monitor, Vector3 originalScale, float uniformScale)
    {
        if (!monitor || !cam) return;

        // 1) Escala respetando la escala original
        monitor.localScale = originalScale * uniformScale;

        // 2) Rotación de frente a cámara (TU LÍNEA)
        if (alwaysFaceCamera)
            FaceCameraNoFlip(monitor);

        // 3) Ajuste: visible completo y MISMA POSICIÓN (solo cambia distancia)
        KeepVisible_SameXYOnlyChangeZ(monitor);
    }

    // ===== ROTACIÓN (TU LÍNEA) =====
    private void FaceCameraNoFlip(Transform monitor)
    {
        if (!cam) return;

        Vector3 toCam = cam.transform.position - monitor.position;
        if (toCam.sqrMagnitude < 0.0001f) return;

        Vector3 up = lockRoll ? Vector3.up : cam.transform.up;

        // ✅ Tal cual lo pediste:
        Quaternion targetRot = Quaternion.LookRotation(-toCam.normalized, up);

        if (rotSlerpSpeed > 0f)
            monitor.rotation = Quaternion.Slerp(monitor.rotation, targetRot, Time.deltaTime * rotSlerpSpeed);
        else
            monitor.rotation = targetRot;
    }

    // ===== CLAVE: NO SE MUEVE A IZQ/ABAJO, SOLO CAMBIA DISTANCIA =====
    private void KeepVisible_SameXYOnlyChangeZ(Transform monitor)
    {
        if (!monitor || !cam) return;

        // Bounds LOCAL estable (no se “desplaza” al rotar)
        if (!TryGetCombinedLocalBounds(monitor, out Bounds localB))
            return;

        // Cache bounds local por monitor (por performance)
        localBoundsCache[monitor] = localB;

        Vector3 localCenter = localB.center;

        // Center real en camera-space
        Vector3 centerWorld = monitor.TransformPoint(localCenter);
        Vector3 centerCam = cam.transform.InverseTransformPoint(centerWorld);

        // Anchor XY (se toma una sola vez: mantiene el mismo lugar)
        if (!anchorXY.TryGetValue(monitor, out Vector2 xy))
        {
            xy = new Vector2(centerCam.x, centerCam.y);
            anchorXY[monitor] = xy;
        }

        // Distancia requerida para que se vea completo (usando bounds LOCAL real, no AABB)
        float requiredDistance = GetDistanceToFitLocalBounds(monitor, localB, cam, fovPadding);

        requiredDistance = requiredDistance * Mathf.Max(1f, distanceMultiplier) + Mathf.Max(0f, extraDistance);

        float safeNear = cam.nearClipPlane + 0.10f;
        requiredDistance = Mathf.Max(requiredDistance, minDistance, safeNear);

        // Objetivo: MISMO XY en cámara, solo cambia Z
        Vector3 targetCenterCam = new Vector3(xy.x, xy.y, requiredDistance);
        Vector3 targetCenterWorld = cam.transform.TransformPoint(targetCenterCam);

        // Convertimos el offset centro (local) a world (vector), y posicionamos pivot exacto:
        Vector3 centerOffsetWorld = monitor.TransformVector(localCenter);
        Vector3 targetPivotPos = targetCenterWorld - centerOffsetWorld;

        if (moveLerpSpeed > 0f)
            monitor.position = Vector3.Lerp(monitor.position, targetPivotPos, Time.deltaTime * moveLerpSpeed);
        else
            monitor.position = targetPivotPos;
    }

    // ===== DISTANCIA para que el bounds LOCAL real entre completo =====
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

        // Centro real en world (del bounds local)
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

    // ===== BOUNDS LOCAL COMBINADO (ESTABLE) =====
    private bool TryGetCombinedLocalBounds(Transform root, out Bounds combinedLocal)
    {
        // Si ya está cacheado, úsalo
        if (localBoundsCache.TryGetValue(root, out combinedLocal))
            return true;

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

            // 8 corners en local del renderer, convertidas al local de root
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
        localBoundsCache[root] = combinedLocal;
        return hasAny;
    }

    // ===== UTIL =====
    private void Cache(Transform monitor, ref Vector3 scale, ref Vector3 pos, ref Quaternion rot)
    {
        if (!monitor) return;
        scale = monitor.localScale;
        pos = monitor.position;
        rot = monitor.rotation;
    }

    private void Restore(Transform monitor, Vector3 scale, Vector3 pos, Quaternion rot)
    {
        if (!monitor) return;
        monitor.localScale = scale;
        monitor.position = pos;
        monitor.rotation = rot;
    }
}
