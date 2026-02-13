using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using TMPro;

public class VoiceCalibration : MonoBehaviour
{
    [Header("ROOTS (mismo scene)")]
    [SerializeField] private GameObject profileRoot;
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private GameObject calibrationRoot;

    [Header("TMP Text")]
    [SerializeField] private TMP_Text uiText;

    [Header("Loader opcional")]
    [SerializeField] private GameObject loader;

    [Header("Canvas opcional (si existe, lo forzamos arriba)")]
    [SerializeField] private Canvas calibrationCanvas;
    [SerializeField] private bool forceTopSorting = true;
    [SerializeField] private int topSortingOrder = 20000;

    [Header("XR Visibility (opcional)")]
    [SerializeField] private bool placeInFrontOfCamera = true;
    [SerializeField] private float distanceFromCamera = 1.2f;
    [SerializeField] private float verticalOffset = -0.05f;
    [SerializeField] private bool faceCameraYawOnly = true;

    [Header("Audio (MP3 -> AudioClip)")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip wordOkClip;
    [SerializeField] private AudioClip completeClip;
    [SerializeField] private AudioClip alreadyDoneClip;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;

    [Header("Timing")]
    [SerializeField] private float alreadyDoneSeconds = 2.5f;
    [SerializeField] private float postCompleteSeconds = 2.5f;

    [Header("Reset Calibration")]
    [SerializeField] private bool autoStartAfterReset = false;

    [Header("Text Animation (pro)")]
    [Tooltip("Duración del fade/scale al cambiar texto (pasos, error, completed...).")]
    [SerializeField] private float textAnimDuration = 0.22f;
    [SerializeField] private float textStartScale = 0.92f;
    [SerializeField] private float textEndScale = 1.00f;

    // Orden: 0 TEST, 1 MONITOR, 2 FIVE
    private int step = 0;
    private bool isCalibrating = false;
    private bool isShowingResult = false;

    // Para volver exactamente al estado anterior
    private bool prevProfileActive;
    private bool prevContentActive;

    private Camera cam;

    // Fallback visual hide (cuando calib está dentro de content)
    private readonly List<Renderer> disabledRenderers = new();
    private readonly List<Canvas> disabledCanvases = new();
    private readonly List<Light> disabledLights = new();
    private readonly List<ParticleSystem> stoppedParticles = new();
    private readonly Dictionary<CanvasGroup, float> canvasGroupAlpha = new();
    private bool usedVisualHideFallback = false;

    // Anim helpers
    private Coroutine textAnimRoutine;
    private Vector3 uiTextBaseScale;
    private Color uiTextBaseColor;

    // Colores
    private const string C_TITLE  = "#EAF0FF";
    private const string C_MUTED  = "#9AA7C7";
    private const string C_LINE   = "#2A3357";
    private const string C_ACCENT = "#6AA7FF";
    private const string C_WORD   = "#7CFFB2";
    private const string C_OK     = "#4CFF95";
    private const string C_WARN   = "#FFCC66";

    private string CacheFilePath =>
        Path.Combine(Application.persistentDataPath,
            $"voice_calib_done_{Application.identifier}_{SystemInfo.deviceUniqueIdentifier}.flag");

    private void Awake()
    {
        cam = Camera.main;

        // Asegurar AudioSource
        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        }

        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f; // 2D
    }

    private void Start()
    {
        if (calibrationRoot) calibrationRoot.SetActive(false);
        if (uiText) uiText.gameObject.SetActive(false);
        if (loader) loader.SetActive(false);

        if (calibrationCanvas == null && calibrationRoot != null)
            calibrationCanvas = calibrationRoot.GetComponentInChildren<Canvas>(true);

        if (uiText != null)
        {
            uiTextBaseScale = uiText.transform.localScale;
            uiTextBaseColor = uiText.color;
        }
    }

    // =========================================================
    // BOTONES
    // =========================================================
    public void StartCalibration()
    {
        if (!calibrationRoot || !uiText)
        {
            Debug.LogError("[VoiceCalibration] Asigna calibrationRoot y uiText.");
            return;
        }

        if (isCalibrating || isShowingResult) return;

        StopAllCoroutines();
        if (textAnimRoutine != null) StopCoroutine(textAnimRoutine);
        textAnimRoutine = null;

        if (cam == null) cam = Camera.main;

        // Guardar estado anterior
        prevProfileActive = profileRoot != null && profileRoot.activeSelf;
        prevContentActive = contentRoot != null && contentRoot.activeSelf;

        // Reset fallback state
        usedVisualHideFallback = false;
        RestoreVisuals();

        // 1) Ocultar Profiles
        if (profileRoot) profileRoot.SetActive(false);

        // 2) Ocultar Content (o fallback de visuals si calib está dentro)
        bool calibInsideContent = (contentRoot != null && calibrationRoot != null &&
                                  calibrationRoot.transform.IsChildOf(contentRoot.transform));

        if (contentRoot != null)
        {
            if (calibInsideContent)
            {
                usedVisualHideFallback = true;
                HideVisualsUnderRoot(contentRoot.transform, true, calibrationRoot.transform);
            }
            else
            {
                contentRoot.SetActive(false);
            }
        }

        // 3) Encender calibración y forzar visibilidad
        EnsureCalibrationUIVisible();

        // 4) Si ya estaba calibrado
        if (IsCalibrated())
        {
            isCalibrating = false;
            isShowingResult = true;
            SetLoader(false);
            PlaySfx(alreadyDoneClip != null ? alreadyDoneClip : completeClip);

            StartCoroutine(ShowAlreadyDoneAndReturn());
            return;
        }

        // 5) Iniciar
        isCalibrating = true;
        isShowingResult = false;
        step = 0;

        SetLoader(true);
        SetTextAnimated(BuildStep("Step 1 of 3", "TEST"), true);
    }

    public void CancelCalibration()
    {
        if (isShowingResult) return; // mientras muestra completed/already done, no cancelar
        ReturnToPreviousState();
    }

    public void ResetCalibration()
    {
        StopAllCoroutines();
        if (textAnimRoutine != null) StopCoroutine(textAnimRoutine);
        textAnimRoutine = null;

        isCalibrating = false;
        isShowingResult = false;
        step = 0;

        // Apagar calibración
        if (calibrationRoot) calibrationRoot.SetActive(false);
        if (uiText) uiText.gameObject.SetActive(false);
        SetLoader(false);

        // Restaurar visuals
        if (contentRoot && usedVisualHideFallback)
        {
            HideVisualsUnderRoot(contentRoot.transform, false, calibrationRoot != null ? calibrationRoot.transform : null);
            usedVisualHideFallback = false;
        }
        RestoreVisuals();

        // Restaurar roots
        if (profileRoot) profileRoot.SetActive(prevProfileActive);
        if (contentRoot) contentRoot.SetActive(true);

        // Borrar flag
        try
        {
            if (File.Exists(CacheFilePath))
                File.Delete(CacheFilePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[VoiceCalibration] Could not delete cache file: {e.Message}");
        }

        if (autoStartAfterReset) StartCalibration();
    }

    // =========================================================
    // CALLBACKS VOZ
    // =========================================================
    public void OnTestSpoken()
    {
        if (!isCalibrating || isShowingResult) return;
        if (step != 0) { WrongOrder("TEST"); return; }

        step = 1;
        PlaySfx(wordOkClip);
        SetLoader(true);
        EnsureCalibrationUIVisible();
        SetTextAnimated(BuildStep("Step 2 of 3", "MONITOR"), true);
    }

    public void OnMonitorSpoken()
    {
        if (!isCalibrating || isShowingResult) return;
        if (step != 1) { WrongOrder("MONITOR"); return; }

        step = 2;
        PlaySfx(wordOkClip);
        SetLoader(true);
        EnsureCalibrationUIVisible();
        SetTextAnimated(BuildStep("Step 3 of 3", "FIVE"), true);
    }

    public void OnFiveSpoken()
    {
        if (!isCalibrating || isShowingResult) return;
        if (step != 2) { WrongOrder("FIVE"); return; }

        step = 3;
        PlaySfx(wordOkClip);

        // Mostrar result flow
        isCalibrating = false;
        isShowingResult = true;

        StartCoroutine(CompleteCalibration());
    }

    // =========================================================
    // FLOWS (RESULTADOS)
    // =========================================================
    private IEnumerator ShowAlreadyDoneAndReturn()
    {
        EnsureCalibrationUIVisible();

        float t = alreadyDoneSeconds;
        SetTextAnimated(BuildAlreadyDoneText(Mathf.CeilToInt(t)), true);

        while (t > 0f)
        {
            t -= Time.unscaledDeltaTime;
            EnsureCalibrationUIVisible(); // seguridad por si algo intenta esconderla

            // Actualizar SOLO el contador (sin reanimar cada frame)
            uiText.text = BuildAlreadyDoneText(Mathf.CeilToInt(t));
            yield return null;
        }

        ReturnToPreviousState();
    }

    private IEnumerator CompleteCalibration()
    {
        EnsureCalibrationUIVisible();
        SetLoader(false);

        MarkCalibrated();
        PlaySfx(completeClip);

        float t = postCompleteSeconds;
        SetTextAnimated(BuildCompletedText(Mathf.CeilToInt(t)), true);

        while (t > 0f)
        {
            t -= Time.unscaledDeltaTime;
            EnsureCalibrationUIVisible();

            uiText.text = BuildCompletedText(Mathf.CeilToInt(t));
            yield return null;
        }

        ReturnToPreviousState();
    }

    private void ReturnToPreviousState()
    {
        StopAllCoroutines();
        isCalibrating = false;
        isShowingResult = false;
        step = 0;

        if (calibrationRoot) calibrationRoot.SetActive(false);
        if (uiText) uiText.gameObject.SetActive(false);
        SetLoader(false);

        // Restaurar profile
        if (profileRoot) profileRoot.SetActive(prevProfileActive);

        // Restaurar content
        if (contentRoot)
        {
            if (usedVisualHideFallback)
            {
                HideVisualsUnderRoot(contentRoot.transform, false, calibrationRoot != null ? calibrationRoot.transform : null);
                usedVisualHideFallback = false;
            }
            else
            {
                contentRoot.SetActive(prevContentActive);
            }
        }

        RestoreVisuals();
    }

    private void WrongOrder(string spoken)
    {
        EnsureCalibrationUIVisible();
        SetLoader(true);

        string expected = step == 0 ? "TEST" : step == 1 ? "MONITOR" : "FIVE";

        string msg =
            $"<align=center>" +
            $"<size=42><b><color={C_TITLE}>Voice Calibration</color></b></size>\n" +
            $"<size=18><color={C_LINE}>━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            $"<size=22><color={C_MUTED}>You said:</color> <b><color={C_WARN}>{spoken}</color></b></size>\n" +
            $"<size=22><color={C_MUTED}>Expected:</color> <b><color={C_WORD}>{expected}</color></b></size>\n\n" +
            $"<size=56><b><color={C_WORD}>{expected}</color></b></size>\n" +
            $"<size=18><color={C_MUTED}>Please say the expected word to continue.</color></size>" +
            $"</align>";

        SetTextAnimated(msg, true);
    }

    // =========================================================
    // VISIBILIDAD FUERTE (FIX REAL)
    // =========================================================
    private void EnsureCalibrationUIVisible()
    {
        if (calibrationRoot != null && !calibrationRoot.activeSelf)
            calibrationRoot.SetActive(true);

        if (uiText != null)
        {
            if (!uiText.gameObject.activeSelf) uiText.gameObject.SetActive(true);
            uiText.enabled = true;

            // si alguien alteró alpha/color, lo reponemos a base (manteniendo el alpha que anime)
            if (uiTextBaseColor.a <= 0.001f) uiTextBaseColor = Color.white;
        }

        ApplyTopSorting();
        if (placeInFrontOfCamera) PlaceCalibrationInFrontOfCamera();
    }

    private void ApplyTopSorting()
    {
        if (!forceTopSorting) return;

        if (calibrationCanvas == null && calibrationRoot != null)
            calibrationCanvas = calibrationRoot.GetComponentInChildren<Canvas>(true);

        if (calibrationCanvas != null)
        {
            calibrationCanvas.enabled = true;
            calibrationCanvas.overrideSorting = true;
            calibrationCanvas.sortingOrder = topSortingOrder;
        }
    }

    private void PlaceCalibrationInFrontOfCamera()
    {
        if (cam == null || calibrationRoot == null) return;

        Vector3 forward = cam.transform.forward;
        if (faceCameraYawOnly)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = cam.transform.forward;
            forward.Normalize();
        }

        Vector3 targetPos = cam.transform.position + forward * distanceFromCamera + Vector3.up * verticalOffset;
        calibrationRoot.transform.position = targetPos;

        Vector3 lookDir = (cam.transform.position - calibrationRoot.transform.position);
        if (faceCameraYawOnly) lookDir.y = 0f;

        if (lookDir.sqrMagnitude > 0.001f)
            calibrationRoot.transform.rotation = Quaternion.LookRotation(-lookDir.normalized, Vector3.up);
    }

    private void SetLoader(bool enabled)
    {
        if (loader != null) loader.SetActive(enabled);
    }

    // =========================================================
    // TEXTO + ANIMACIÓN PRO
    // =========================================================
    private void SetTextAnimated(string text, bool animate)
    {
        if (uiText == null) return;

        // Garantizar visible
        EnsureCalibrationUIVisible();

        uiText.text = text;

        if (!animate)
            return;

        if (textAnimRoutine != null)
            StopCoroutine(textAnimRoutine);

        textAnimRoutine = StartCoroutine(AnimateTextPop());
    }

    private IEnumerator AnimateTextPop()
    {
        if (uiText == null) yield break;

        // base values (por si cambió)
        if (uiTextBaseScale == Vector3.zero) uiTextBaseScale = uiText.transform.localScale;
        if (uiTextBaseColor.a <= 0.001f) uiTextBaseColor = uiText.color;

        float dur = Mathf.Max(0.05f, textAnimDuration);
        float t = 0f;

        Vector3 startScale = uiTextBaseScale * textStartScale;
        Vector3 endScale = uiTextBaseScale * textEndScale;

        // alpha desde 0 -> 1
        Color c = uiText.color;
        c.a = 0f;
        uiText.color = c;
        uiText.transform.localScale = startScale;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float x = Mathf.Clamp01(t / dur);
            float eased = EaseOutCubic(x);

            // fade
            Color cc = uiText.color;
            cc.a = Mathf.Lerp(0f, 1f, eased);
            uiText.color = cc;

            // scale
            uiText.transform.localScale = Vector3.LerpUnclamped(startScale, endScale, eased);

            yield return null;
        }

        // snap final
        Color finalC = uiText.color;
        finalC.a = 1f;
        uiText.color = finalC;
        uiText.transform.localScale = endScale;

        textAnimRoutine = null;
    }

    private float EaseOutCubic(float x)
    {
        x = Mathf.Clamp01(x);
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }

    // =========================================================
    // TEXT BUILDERS
    // =========================================================
    private string BuildStep(string stepLabel, string word)
    {
        return
            $"<align=center>" +
            $"<size=42><b><color={C_TITLE}>Voice Calibration</color></b></size>\n" +
            $"<size=18><color={C_LINE}>━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            $"<size=22><b><color={C_ACCENT}>{stepLabel}</color></b></size>\n" +
            $"<size=26><color={C_TITLE}>Say: <b><color={C_WORD}>{word}</color></b></color></size>\n\n" +
            $"<size=56><b><color={C_WORD}>{word}</color></b></size>\n\n" +
            $"<size=18><color={C_MUTED}>Speak clearly in a normal voice.</color></size>" +
            $"</align>";
    }

    private string BuildAlreadyDoneText(int secondsLeft)
    {
        secondsLeft = Mathf.Max(0, secondsLeft);
        return
            $"<align=center>" +
            $"<size=42><b><color={C_TITLE}>Voice Calibration</color></b></size>\n" +
            $"<size=18><color={C_LINE}>━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            $"<size=30><b><color={C_OK}>Calibration already completed ✓</color></b></size>\n" +
            $"<size=20><color={C_MUTED}>This device is ready for voice recognition.</color></size>\n\n" +
            $"<size=18><color={C_MUTED}>Returning in <color={C_ACCENT}><b>{secondsLeft}</b></color>s…</color></size>" +
            $"</align>";
    }

    private string BuildCompletedText(int secondsLeft)
    {
        secondsLeft = Mathf.Max(0, secondsLeft);
        return
            $"<align=center>" +
            $"<size=42><b><color={C_TITLE}>Voice Calibration</color></b></size>\n" +
            $"<size=18><color={C_LINE}>━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━</color></size>\n\n" +
            $"<size=30><b><color={C_OK}>Calibration completed ✓</color></b></size>\n" +
            $"<size=20><color={C_MUTED}>You’re all set.</color></size>\n\n" +
            $"<size=18><color={C_MUTED}>Returning in <color={C_ACCENT}><b>{secondsLeft}</b></color>s…</color></size>" +
            $"</align>";
    }

    // =========================================================
    // VISUAL HIDE FALLBACK (cuando calib está dentro de content)
    // =========================================================
    private void HideVisualsUnderRoot(Transform root, bool hide, Transform excludeSubtree)
    {
        if (root == null) return;

        if (hide)
        {
            disabledRenderers.Clear();
            disabledCanvases.Clear();
            disabledLights.Clear();
            stoppedParticles.Clear();
            canvasGroupAlpha.Clear();

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (excludeSubtree != null && r.transform.IsChildOf(excludeSubtree)) continue;
                if (r.enabled) { r.enabled = false; disabledRenderers.Add(r); }
            }

            foreach (var c in root.GetComponentsInChildren<Canvas>(true))
            {
                if (c == null) continue;
                if (excludeSubtree != null && c.transform.IsChildOf(excludeSubtree)) continue;
                if (c.enabled) { c.enabled = false; disabledCanvases.Add(c); }
            }

            foreach (var g in root.GetComponentsInChildren<CanvasGroup>(true))
            {
                if (g == null) continue;
                if (excludeSubtree != null && g.transform.IsChildOf(excludeSubtree)) continue;

                if (!canvasGroupAlpha.ContainsKey(g))
                {
                    canvasGroupAlpha[g] = g.alpha;
                    g.alpha = 0f;
                }
            }

            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                if (l == null) continue;
                if (excludeSubtree != null && l.transform.IsChildOf(excludeSubtree)) continue;
                if (l.enabled) { l.enabled = false; disabledLights.Add(l); }
            }

            foreach (var p in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (p == null) continue;
                if (excludeSubtree != null && p.transform.IsChildOf(excludeSubtree)) continue;
                if (p.isPlaying) { p.Pause(true); stoppedParticles.Add(p); }
            }
        }
        else
        {
            RestoreVisuals();
        }
    }

    private void RestoreVisuals()
    {
        foreach (var r in disabledRenderers) if (r != null) r.enabled = true;
        foreach (var c in disabledCanvases) if (c != null) c.enabled = true;
        foreach (var l in disabledLights) if (l != null) l.enabled = true;
        foreach (var p in stoppedParticles) if (p != null) p.Play(true);

        foreach (var kv in canvasGroupAlpha)
            if (kv.Key != null) kv.Key.alpha = kv.Value;

        disabledRenderers.Clear();
        disabledCanvases.Clear();
        disabledLights.Clear();
        stoppedParticles.Clear();
        canvasGroupAlpha.Clear();
    }

    // =========================================================
    // AUDIO
    // =========================================================
    private void PlaySfx(AudioClip clip)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume));
    }

    // =========================================================
    // Cache
    // =========================================================
    private bool IsCalibrated() => File.Exists(CacheFilePath);

    private void MarkCalibrated()
    {
        try
        {
            var dir = Path.GetDirectoryName(CacheFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(CacheFilePath, "done");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[VoiceCalibration] Could not write cache file: {e.Message}");
        }
    }
}
