using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MonitorMenuDock : MonoBehaviour
{
    [Header("Monitor")]
    public Transform monitorRoot;

    [Tooltip("Anchor recomendado: Empty con scale (1,1,1) dentro del monitor. Si no, usa monitorRoot.")]
    public Transform anchor;

    [Header("Layout Detector (other monitor)")]
    public Transform secondaryMonitor;
    public float belowThreshold = 0.08f;
    public float sideThreshold = 0.08f;

    [Header("Two Menus (already positioned in the scene)")]
    [Tooltip("Menú que tú dejaste colocado para el caso 'a un lado' (usualmente abajo).")]
    public Transform commandsBelowRig;

    [Tooltip("Menú que tú dejaste colocado para el caso 'debajo' (usualmente a la izquierda).")]
    public Transform commandsLeftRig;

    [Header("Face Camera (Perfect Billboard)")]
    [Tooltip("Si está activo, el menú SIEMPRE mirará a la cámara (recomendado).")]
    public bool faceCamera = true;

    [Tooltip("Si true, solo rota en Y (yaw) para evitar que el menú se incline (ideal en XR).")]
    public bool faceCameraYawOnly = true;

    [Header("Auto Camera Detection")]
    [Tooltip("Si true, el script detecta la cámara automáticamente aunque esté en otra escena o aparezca después.")]
    public bool autoDetectCamera = true;

    [Tooltip("Cada cuántos segundos reintenta buscar cámara si no existe aún.")]
    public float cameraSearchInterval = 0.35f;

    // Opcional: si algún día quieres forzar manualmente, puedes asignarla aquí.
    // Si está en null, se detecta sola.
    public Camera targetCamera;

    [Header("Fade")]
    public float fadeDuration = 0.20f;
    public AnimationCurve ease;

    [Tooltip("Si tus menús ya tienen CanvasGroup, perfecto. Si no, el script lo agrega.")]
    public bool autoAddCanvasGroup = true;

    private enum Mode { Below, Left }
    private Mode currentMode = Mode.Below;
    private bool visible = false;
    private Coroutine routine;

    // Offsets guardados en ESPACIO LOCAL del anchor
    private Vector3 belowOffsetLocal;
    private Vector3 leftOffsetLocal;

    // CanvasGroups (fade)
    private CanvasGroup cgBelow;
    private CanvasGroup cgLeft;

    // Para “mirar a cámara” respetando tu rotación inicial:
    private Quaternion belowFacingOffset = Quaternion.identity;
    private Quaternion leftFacingOffset  = Quaternion.identity;

    private Coroutine cameraRoutine;
    private bool facingOffsetsCached = false;

    private void Reset()
    {
        ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    }

    private void Awake()
    {
        if (ease == null || ease.length == 0)
            ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;

        if (autoDetectCamera)
            StartAutoCameraRoutine();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;

        if (cameraRoutine != null) StopCoroutine(cameraRoutine);
        cameraRoutine = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (autoDetectCamera)
        {
            targetCamera = null;
            facingOffsetsCached = false;
            StartAutoCameraRoutine();
        }
    }

    private void OnActiveSceneChanged(Scene oldScene, Scene newScene)
    {
        if (autoDetectCamera)
        {
            targetCamera = null;
            facingOffsetsCached = false;
            StartAutoCameraRoutine();
        }
    }

    private void Start()
    {
        if (monitorRoot == null || commandsBelowRig == null || commandsLeftRig == null)
        {
            Debug.LogWarning("[MonitorMenuDock] Asigna monitorRoot, commandsBelowRig y commandsLeftRig.");
            return;
        }

        if (anchor == null) anchor = monitorRoot;

        // CanvasGroups (fade)
        cgBelow = GetOrCreateCanvasGroup(commandsBelowRig);
        cgLeft  = GetOrCreateCanvasGroup(commandsLeftRig);

        // Offset local EXACTO desde tu placement inicial
        belowOffsetLocal = anchor.InverseTransformPoint(commandsBelowRig.position);
        leftOffsetLocal  = anchor.InverseTransformPoint(commandsLeftRig.position);

        // Estado inicial: ocultos
        commandsBelowRig.gameObject.SetActive(false);
        commandsLeftRig.gameObject.SetActive(false);
        SetAlpha(Mode.Below, 0f);
        SetAlpha(Mode.Left, 0f);

        currentMode = ChooseMode();

        // Intento inicial de cámara (por si ya existe)
        if (autoDetectCamera && targetCamera == null)
            TryResolveCamera();

        // Si ya hay cámara, cachea offsets (para respetar tu rotación inicial al mirar cámara)
        if (faceCamera && targetCamera != null && !facingOffsetsCached)
            CacheFacingOffsets();
    }

    private void LateUpdate()
    {
        if (!visible) return;

        // Asegurar cámara durante ejecución (por si se creó después)
        if (autoDetectCamera && targetCamera == null)
            TryResolveCamera();

        // Si ya apareció la cámara, cachear offsets una sola vez
        if (faceCamera && targetCamera != null && !facingOffsetsCached)
            CacheFacingOffsets();

        Mode newMode = ChooseMode();
        if (newMode != currentMode)
            SwitchMode(newMode);

        ApplyNow(currentMode);
    }

    // =========================
    // OnClick API
    // =========================
    public void ShowVoiceCommands_OnClick()
    {
        SetVisible(true);
    }

    public void HideVoiceCommands_OnClick()
    {
        SetVisible(false);
    }

    public void RefreshLayoutNow()
    {
        if (!visible) return;
        Mode newMode = ChooseMode();
        if (newMode != currentMode) SwitchMode(newMode);
    }

    // =========================
    // Visible logic
    // =========================
    private void SetVisible(bool show)
    {
        if (visible == show) return;
        visible = show;

        if (routine != null) StopCoroutine(routine);

        if (show)
        {
            currentMode = ChooseMode();
            SetActiveOnly(currentMode);

            // Si al mostrar todavía no hay cámara, intentamos (y el routine la seguirá buscando)
            if (autoDetectCamera && targetCamera == null) TryResolveCamera();
            if (faceCamera && targetCamera != null && !facingOffsetsCached) CacheFacingOffsets();

            ApplyNow(currentMode);

            SetAlpha(currentMode, 0f);
            routine = StartCoroutine(FadeRoutine(currentMode, 0f, 1f, fadeDuration));
        }
        else
        {
            routine = StartCoroutine(HideRoutine(currentMode));
        }
    }

    private IEnumerator HideRoutine(Mode mode)
    {
        yield return FadeRoutine(mode, 1f, 0f, fadeDuration);

        commandsBelowRig.gameObject.SetActive(false);
        commandsLeftRig.gameObject.SetActive(false);
        routine = null;
    }

    private void SwitchMode(Mode newMode)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(SwitchRoutine(currentMode, newMode));
        currentMode = newMode;
    }

    private IEnumerator SwitchRoutine(Mode from, Mode to)
    {
        commandsBelowRig.gameObject.SetActive(true);
        commandsLeftRig.gameObject.SetActive(true);

        ApplyNow(Mode.Below);
        ApplyNow(Mode.Left);

        SetAlpha(from, 1f);
        SetAlpha(to, 0f);

        float t = 0f;
        float d = Mathf.Max(0.01f, fadeDuration);

        while (t < 1f)
        {
            t += Time.deltaTime / d;
            float e = ease.Evaluate(Mathf.Clamp01(t));

            SetAlpha(from, Mathf.Lerp(1f, 0f, e));
            SetAlpha(to,   Mathf.Lerp(0f, 1f, e));

            ApplyNow(Mode.Below);
            ApplyNow(Mode.Left);

            yield return null;
        }

        SetActiveOnly(to);
        SetAlpha(to, 1f);

        routine = null;
    }

    private IEnumerator FadeRoutine(Mode mode, float a, float b, float duration)
    {
        float t = 0f;
        float d = Mathf.Max(0.01f, duration);

        while (t < 1f)
        {
            t += Time.deltaTime / d;
            float e = ease.Evaluate(Mathf.Clamp01(t));

            SetAlpha(mode, Mathf.Lerp(a, b, e));
            ApplyNow(mode);

            yield return null;
        }

        SetAlpha(mode, b);
    }

    // =========================
    // Apply follow (position + face camera)
    // =========================
    private void ApplyNow(Mode mode)
    {
        if (monitorRoot == null || anchor == null) return;

        if (mode == Mode.Below)
        {
            if (commandsBelowRig == null || !commandsBelowRig.gameObject.activeSelf) return;

            commandsBelowRig.position = anchor.TransformPoint(belowOffsetLocal);

            if (faceCamera)
                ApplyFaceCamera(commandsBelowRig, belowFacingOffset);
        }
        else
        {
            if (commandsLeftRig == null || !commandsLeftRig.gameObject.activeSelf) return;

            commandsLeftRig.position = anchor.TransformPoint(leftOffsetLocal);

            if (faceCamera)
                ApplyFaceCamera(commandsLeftRig, leftFacingOffset);
        }
    }

    private void ApplyFaceCamera(Transform rig, Quaternion facingOffset)
    {
        Camera cam = GetResolvedCamera();
        if (cam == null) return;

        Vector3 camPos = cam.transform.position;
        Vector3 pos = rig.position;
        Vector3 dir = (camPos - pos);

        if (faceCameraYawOnly)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.000001f) return;

            Quaternion face = Quaternion.LookRotation(dir.normalized, Vector3.up);
            rig.rotation = face * facingOffset;
        }
        else
        {
            if (dir.sqrMagnitude < 0.000001f) return;

            Quaternion face = Quaternion.LookRotation(dir.normalized, Vector3.up);
            rig.rotation = face * facingOffset;
        }
    }

    // =========================
    // Camera auto-detection
    // =========================
    private void StartAutoCameraRoutine()
    {
        if (cameraRoutine != null) StopCoroutine(cameraRoutine);
        cameraRoutine = StartCoroutine(AutoCameraRoutine());
    }

    private IEnumerator AutoCameraRoutine()
    {
        // Busca hasta que exista una cámara válida
        while (targetCamera == null)
        {
            TryResolveCamera();
            yield return new WaitForSeconds(cameraSearchInterval);
        }

        // Cuando la encuentra, cachea offsets para que se vea idéntico a tu setup inicial
        if (faceCamera && !facingOffsetsCached)
            CacheFacingOffsets();

        cameraRoutine = null;
    }

    private Camera GetResolvedCamera()
    {
        if (targetCamera != null && targetCamera.isActiveAndEnabled)
            return targetCamera;

        if (autoDetectCamera)
        {
            TryResolveCamera();
            if (targetCamera != null && targetCamera.isActiveAndEnabled)
                return targetCamera;
        }

        return null;
    }

    private void TryResolveCamera()
    {
        // 1) Camera.main (si hay una MainCamera bien tageada)
        if (Camera.main != null && Camera.main.isActiveAndEnabled)
        {
            targetCamera = Camera.main;
            return;
        }

        // 2) Buscar cámaras activas (incluye XR cameras aunque no sean main)
        Camera[] cams = FindObjectsOfType<Camera>(true); // true incluye inactivos
        Camera best = null;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < cams.Length; i++)
        {
            var c = cams[i];
            if (c == null) continue;
            if (!c.isActiveAndEnabled) continue;

            // Heurística: preferir cámaras con mayor depth y que rendericen a pantalla (targetTexture null)
            float score = 0f;
            score += c.depth * 10f;
            if (c.targetTexture == null) score += 100f;

            // Si está tageada como MainCamera, súper preferida
            if (c.CompareTag("MainCamera")) score += 1000f;

            if (score > bestScore)
            {
                bestScore = score;
                best = c;
            }
        }

        if (best != null)
            targetCamera = best;
    }

    // Guardar offsets para respetar la rotación inicial mientras mira la cámara
    private void CacheFacingOffsets()
    {
        Camera cam = GetResolvedCamera();
        if (cam == null) return;

        // Below
        Quaternion faceBelow = ComputeFacingRotation(cam, commandsBelowRig.position);
        if (faceBelow != Quaternion.identity)
            belowFacingOffset = Quaternion.Inverse(faceBelow) * commandsBelowRig.rotation;

        // Left
        Quaternion faceLeft = ComputeFacingRotation(cam, commandsLeftRig.position);
        if (faceLeft != Quaternion.identity)
            leftFacingOffset = Quaternion.Inverse(faceLeft) * commandsLeftRig.rotation;

        facingOffsetsCached = true;
    }

    private Quaternion ComputeFacingRotation(Camera cam, Vector3 rigPosition)
    {
        if (cam == null) return Quaternion.identity;

        Vector3 dir = (cam.transform.position - rigPosition);

        if (faceCameraYawOnly)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.000001f) return Quaternion.identity;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
        else
        {
            if (dir.sqrMagnitude < 0.000001f) return Quaternion.identity;
            return Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }

    // =========================
    // Mode decision
    // =========================
    private Mode ChooseMode()
    {
        if (secondaryMonitor == null) return Mode.Below;

        Vector3 delta = secondaryMonitor.position - monitorRoot.position;

        bool isBelow = delta.y < -belowThreshold;
        bool isSide  = Mathf.Abs(delta.x) > sideThreshold;

        if (isBelow) return Mode.Left;
        if (isSide)  return Mode.Below;

        return Mode.Below;
    }

    private void SetActiveOnly(Mode mode)
    {
        if (mode == Mode.Below)
        {
            commandsBelowRig.gameObject.SetActive(true);
            commandsLeftRig.gameObject.SetActive(false);
        }
        else
        {
            commandsBelowRig.gameObject.SetActive(false);
            commandsLeftRig.gameObject.SetActive(true);
        }
    }

    // =========================
    // Fade helpers
    // =========================
    private CanvasGroup GetOrCreateCanvasGroup(Transform root)
    {
        if (root == null) return null;

        var cg = root.GetComponentInChildren<CanvasGroup>(true);
        if (cg == null && autoAddCanvasGroup)
            cg = root.gameObject.AddComponent<CanvasGroup>();

        return cg;
    }

    private void SetAlpha(Mode mode, float alpha)
    {
        if (mode == Mode.Below && cgBelow != null) cgBelow.alpha = alpha;
        if (mode == Mode.Left  && cgLeft  != null) cgLeft.alpha = alpha;
    }
}
