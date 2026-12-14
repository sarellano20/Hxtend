using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(8500)]
public sealed class HxtendRuntimeFeatureRestorer : MonoBehaviour
{
    private const int MaxMonitors = 10;
    private const float RadarScale = 0.00088f;
    private const float MonitorWidth = 2.06f;
    private const float MonitorHeight = 1.16f;
    // Base half-width of the visible Steris bezel at the standard 43-inch
    // runtime scale. Keeping this independent from the root collider prevents
    // the last monitor from opening the arc too far.
    private const float RuntimeArcBaseHalfWidth = 0.40f;
    private const float RuntimeArcReferenceRootScale = 0.48f;
    private const float RuntimeArcMinimumSpacing = 1.48f;
    private const float RuntimeArcMonitorGap = 0.44f;
    private const float RuntimeArcCenterDepth = 2.70f;
    private const float RuntimeArcDepthCurve = 0.16f;
    private const float RuntimeArcVertical = 0.18f;
    private const float RuntimeArcVerticalDrop = 0.045f;
    private const float AuxiliaryPanelGap = 0.08f;
    private const float AuxiliaryPanelDepthOffset = 0.085f;
    private const float RadarDepthOffset = 0.075f;
    private const string SterisFrameResource = "HxtendMdconsMonitorFrame";
    private const float SterisFrameVisualWidth = 2.14f;
    private const float SterisFrameVisualHeight = 1.44f;
    private const float SterisFrameCutoutXMin = -0.438f;
    private const float SterisFrameCutoutXMax = 0.438f;
    private const float SterisFrameCutoutYMin = -0.375f;
    private const float SterisFrameCutoutYMax = 0.363f;
    private const float SterisWorldHeaderTitleCenterX = 0f;
    private const float SterisWorldHeaderTitleWidth = 1.42f;
    // Keep all visible labels in the imported bezel's upper band.
    private const float SterisWorldHeaderTextY = 0.64f;
    internal const float SterisCanvasHeaderRootY = 0.637f;
    internal const float SterisCanvasHeaderRootDepth = -0.105f;
    private const float SterisCanvasHeaderTitleCenterX = 0f;
    // The imported monitor header is compact. These values keep the three
    // fields readable without overpowering the bezel or clipping long titles.
    private const float SterisWorldHeaderInchesFontSize = 0.94f;
    private const float SterisWorldHeaderTitleFontSize = 0.74f;
    private const float SterisWorldHeaderCloseFontSize = 0.94f;
    private const float SterisCanvasHeaderInchesFontSize = 112f;
    private const float SterisCanvasHeaderInchesMaxSize = 126f;
    private const float SterisCanvasHeaderInchesMinSize = 76f;
    private const float SterisCanvasHeaderTitleFontSize = 116f;
    private const float SterisCanvasHeaderTitleMaxSize = 132f;
    private const float SterisCanvasHeaderTitleMinSize = 72f;
    private const float SterisCanvasHeaderCloseFontSize = 112f;
    private const float SterisCanvasHeaderCloseMaxSize = 126f;
    private const float SterisCanvasHeaderCloseMinSize = 76f;
    private const FontWeight SterisHeaderFontWeight = FontWeight.Heavy;

    private static readonly string[] MonitorNames =
    {
        "Monitor_One",
        "Monitor_Two",
        "Monitor_Three",
        "Monitor_Four",
        "Monitor_Five",
        "Monitor_Six",
        "Monitor_Seven",
        "Monitor_Eight",
        "Monitor_Nine",
        "Monitor_Ten"
    };

    private static readonly string[] MonitorTitles =
    {
        "Monitor 1",
        "Monitor 2",
        "Fluoroscopy",
        "Eco",
        "Colonoscopy",
        "Multiparameter",
        "Aitrol",
        "Boston Scientific",
        "Monitor 9",
        "Monitor 10"
    };

    private static HxtendRuntimeFeatureRestorer instance;
    private static Mesh sterisReferenceFrameCutoutMesh;
    private static Mesh sterisRoundedReliefMesh;
    private static Material sterisReliefMaterial;
    private readonly Dictionary<int, RadarMonitorVisual> radarVisuals = new Dictionary<int, RadarMonitorVisual>();
    private readonly Dictionary<int, GameObject> runtimeMonitorCache = new Dictionary<int, GameObject>();
    private readonly Dictionary<int, string> lastAppliedDashboardMonitorSignatures = new Dictionary<int, string>();
    private readonly HashSet<int> manuallyPositionedDashboardMonitors = new HashSet<int>();
    private string lastAutomaticDashboardArcPreset = string.Empty;
    private readonly HashSet<int> radarSeenMonitors = new HashSet<int>();
    private readonly HashSet<GameObject> configuredMonitors = new HashSet<GameObject>();

    private GameObject radarRoot;
    private RectTransform radarContent;
    private HxtendRadarConeGraphic radarCone;
    private RectTransform radarGlassesMarker;
    private TextMeshProUGUI radarTitle;
    private RawImage radarUserPhoto;
    private Camera cachedCamera;
    private HxtendMenuBarController cachedMenuBar;
    private Canvas radarCanvas;
    private bool runtimeArcAnchorCaptured;
    private Vector3 runtimeArcAnchorPosition;
    private Vector3 runtimeArcAnchorRight = Vector3.right;
    private Vector3 runtimeArcAnchorForward = Vector3.forward;
    private Coroutine radarProfileRoutine;
    private HxtendMonitorVoiceTarget[] radarTargetsCache;
    private Transform cachedProcessorPanel;
    private float radarYawReference;
    private bool radarYawReferenceCaptured;
    private bool radarPoseLocked;
    private float dashboardAuxiliaryVerticalOffset;
    private float nextRadarTargetScanAt;
    private float nextRadarSnapshotAt;
    private float nextRadarVisualUpdateAt;
    private float nextProcessorPanelScanAt;
    private bool voiceTargetsDirty = true;
    private GameObject sharedFilesRoot;
    private RectTransform sharedFilesContent;
    private ObjectManipulator sharedFilesManipulator;
    private Coroutine sharedFilesRoutine;
    private readonly List<SharedFilePanelVisual> sharedFilePanels = new List<SharedFilePanelVisual>();
    private bool sharedFilesPoseAnchored;
    private float nextRefreshAt;
    private float nextSharedFilesEditorPreviewAt;
    private string lastSharedFilesUpdatedAt = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        EnsureInstance();
    }

    public static HxtendRuntimeFeatureRestorer EnsureInstance()
    {
        if (instance != null)
            return instance;

        GameObject existing = GameObject.Find("HxtendRuntimeFeatureRestorer");
        if (existing != null)
        {
            instance = existing.GetComponent<HxtendRuntimeFeatureRestorer>();
            if (instance != null)
                return instance;
        }

        GameObject root = new GameObject("HxtendRuntimeFeatureRestorer");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<HxtendRuntimeFeatureRestorer>();
        return instance;
    }

    // Keeps scene-authored and dashboard-created monitors on the same visual path.
    // This is idempotent so it is safe to run before the stream handshake finishes.
    public static void NormalizeMonitorPresentation(GameObject monitor, int monitorIndex, string titleOverride = null, int inches = 0)
    {
        if (monitor == null)
            return;

        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        int index = Mathf.Clamp(monitorIndex, 1, MaxMonitors);
        restorer.ConfigureRuntimeMonitor(monitor, index, false);

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        int resolvedInches = inches > 0
            ? Mathf.Clamp(inches, 43, 150)
            : (scale != null ? Mathf.Clamp(scale.CurrentInches, 43, 150) : 43);

        RefreshSterisHeaderText(
            monitor.transform,
            index,
            resolvedInches,
            string.IsNullOrWhiteSpace(titleOverride) ? null : titleOverride.Trim());
        restorer.runtimeMonitorCache[index] = monitor;
    }

    public static void SelectOrShowMonitor(int monitorIndex)
    {
        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        GameObject monitor = restorer.EnsureMonitor(monitorIndex, true);
        if (monitor != null)
            monitor.SetActive(true);

        HxtendVoiceCommandController controller = FindObjectOfType<HxtendVoiceCommandController>(true);
        if (controller == null)
            controller = HxtendVoiceCommandController.EnsureActiveAndListening();

        controller.SelectMonitor(monitorIndex);
        restorer.RebindVoiceTargets();
    }

    public static void HideMonitor(GameObject monitorRoot)
    {
        if (monitorRoot == null)
            return;

        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        HxtendMonitorVoiceTarget target = monitorRoot.GetComponent<HxtendMonitorVoiceTarget>();
        if (target == null)
            target = monitorRoot.GetComponentInChildren<HxtendMonitorVoiceTarget>(true);

        if (target != null)
        {
            int monitorIndex = Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors);
            restorer.lastAppliedDashboardMonitorSignatures.Remove(monitorIndex);
            restorer.manuallyPositionedDashboardMonitors.Remove(monitorIndex);
        }

        monitorRoot.SetActive(false);
        restorer.UpdateRadarMonitors();
        restorer.RebindVoiceTargets();
    }

    public static void MarkMonitorManuallyPositioned(int monitorIndex)
    {
        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, MaxMonitors);
        restorer.manuallyPositionedDashboardMonitors.Add(clampedIndex);
    }

    public static void ClearManualMonitorPlacement(int monitorIndex)
    {
        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        int clampedIndex = Mathf.Clamp(monitorIndex, 1, MaxMonitors);
        restorer.manuallyPositionedDashboardMonitors.Remove(clampedIndex);
    }

    public static void ClearManualMonitorPlacements()
    {
        EnsureInstance().manuallyPositionedDashboardMonitors.Clear();
    }

    public static void ApplyDashboardLayout(DashboardXrLayout layout)
    {
        EnsureInstance().ApplyDashboardLayoutInternal(layout);
    }

    public static void SetDashboardAuxiliaryLayoutOffset(float offset)
    {
        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        restorer.dashboardAuxiliaryVerticalOffset = Mathf.Clamp(offset, -0.9f, 0.35f);
        restorer.FindMenuBarIfNeeded();

        if (restorer.cachedMenuBar != null)
        {
            HxtendMenuBarFovController fov = restorer.cachedMenuBar.GetComponent<HxtendMenuBarFovController>();
            if (fov == null)
                fov = restorer.cachedMenuBar.gameObject.AddComponent<HxtendMenuBarFovController>();

            fov.SetLayoutVerticalOffset(restorer.dashboardAuxiliaryVerticalOffset);
        }

        // The radar and processor panel are locked relative to the menu. Unlock
        // that relationship once so the next LateUpdate places both panels
        // beneath the newly positioned menu.
        restorer.radarPoseLocked = false;
    }

    public static void RefreshRuntimeAuxiliaryPose()
    {
        HxtendRuntimeFeatureRestorer restorer = EnsureInstance();
        restorer.radarPoseLocked = false;
        restorer.FindCameraIfNeeded();
        restorer.FindMenuBarIfNeeded();

        if (restorer.cachedMenuBar != null)
        {
            HxtendMenuBarFovController fov = restorer.cachedMenuBar.GetComponent<HxtendMenuBarFovController>();
            if (fov == null)
                fov = restorer.cachedMenuBar.gameObject.AddComponent<HxtendMenuBarFovController>();

            fov.SetLayoutVerticalOffset(restorer.dashboardAuxiliaryVerticalOffset);
        }

        restorer.UpdateRadarPose();
    }

    public static void SwapMonitors(int firstMonitorIndex, int secondMonitorIndex)
    {
        EnsureInstance().SwapMonitorsInternal(firstMonitorIndex, secondMonitorIndex);
    }

    public static void RefreshSharedFilesFromDashboard()
    {
        EnsureInstance().StartSharedFilesRefresh();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;

        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        RefreshRuntimeFeatures(true);
        StartSharedFilesRefresh();
    }

    private void Update()
    {
        if (!IsRuntimeSceneActive())
        {
            HideRadar();
            HideSharedFiles();
            return;
        }

        if (Time.unscaledTime < nextRefreshAt)
            return;

        // Scene-load and Start perform an immediate repair. Dynamic monitor
        // updates do not need a full hierarchy scan twice per second.
        nextRefreshAt = Time.unscaledTime + 2f;
        RefreshRuntimeFeatures(false);

        if (Application.isEditor && Time.unscaledTime >= nextSharedFilesEditorPreviewAt)
        {
            nextSharedFilesEditorPreviewAt = Time.unscaledTime + 4f;
            StartSharedFilesRefresh();
        }
    }

    private void LateUpdate()
    {
        if (!IsRuntimeSceneActive())
        {
            HideRadar();
            HideSharedFiles();
            return;
        }

        UpdateRadarPose();
        UpdateRadarMonitors();
        UpdateSharedFilesPose();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        cachedCamera = null;
        runtimeArcAnchorCaptured = false;
        cachedMenuBar = null;
        radarRoot = null;
        radarContent = null;
        radarCone = null;
        radarGlassesMarker = null;
        radarTitle = null;
        radarUserPhoto = null;
        radarYawReferenceCaptured = false;
        radarPoseLocked = false;
        dashboardAuxiliaryVerticalOffset = 0f;
        radarTargetsCache = null;
        cachedProcessorPanel = null;
        nextRadarTargetScanAt = 0f;
        nextRadarSnapshotAt = 0f;
        nextRadarVisualUpdateAt = 0f;
        nextProcessorPanelScanAt = 0f;
        radarSeenMonitors.Clear();
        radarVisuals.Clear();
        runtimeMonitorCache.Clear();
        lastAppliedDashboardMonitorSignatures.Clear();
        manuallyPositionedDashboardMonitors.Clear();
        lastAutomaticDashboardArcPreset = string.Empty;
        configuredMonitors.Clear();
        voiceTargetsDirty = true;
        ClearSharedFilePanels();
        RefreshRuntimeFeatures(true);
        StartSharedFilesRefresh();
    }

    private void RefreshRuntimeFeatures(bool createMissing)
    {
        if (!IsRuntimeSceneActive())
        {
            HideRadar();
            HideSharedFiles();
            return;
        }

        FindCameraIfNeeded();
        FindMenuBarIfNeeded();

        ApplySterisFramesToExistingMonitors();
        EnsureRadar();
        if (voiceTargetsDirty)
            RebindVoiceTargets();
    }

    private GameObject EnsureMonitor(int monitorIndex, bool activateWhenCreated)
    {
        if (monitorIndex < 1 || monitorIndex > MaxMonitors)
            return null;

        GameObject cached = null;
        if (runtimeMonitorCache.TryGetValue(monitorIndex, out cached) && cached != null)
            return cached;

        GameObject existing = FindMonitorByIndex(monitorIndex);
        if (existing == null)
            existing = FindObjectByNameInLoadedScenes(MonitorNames[monitorIndex - 1]);

        if (existing == null)
        {
            if (cachedCamera == null)
                FindCameraIfNeeded();

            jc_api owner = FindObjectOfType<jc_api>(true);
            existing = HxtendRuntimeMonitorFactory.Create(
                MonitorNames[monitorIndex - 1],
                jc_api.StoredDashboardMonitorTitle(monitorIndex, string.Empty),
                "43 in",
                cachedCamera,
                owner
            );

            // Cache before layout so a new monitor cannot be placed from a
            // stale slot and then jump when the cache is updated.
            runtimeMonitorCache[monitorIndex] = existing;
            ConfigureRuntimeMonitor(existing, monitorIndex, true);
            if (activateWhenCreated)
            {
                existing.SetActive(true);
                manuallyPositionedDashboardMonitors.Remove(monitorIndex);
                // Preserve monitors that the user already moved. Only the
                // newly activated monitor should receive its automatic slot.
                ApplyAutomaticRuntimeArcLayout(false);
            }
            else
                PlaceNewMonitorInArc(existing, monitorIndex);
        }
        else
        {
            runtimeMonitorCache[monitorIndex] = existing;
            ConfigureRuntimeMonitor(existing, monitorIndex, false);
            if (activateWhenCreated)
            {
                bool wasInactive = !existing.activeSelf;
                existing.SetActive(true);
                if (wasInactive)
                    manuallyPositionedDashboardMonitors.Remove(monitorIndex);
                // Do not reset free movement when another monitor is added.
                ApplyAutomaticRuntimeArcLayout(false);
            }
        }

        runtimeMonitorCache[monitorIndex] = existing;
        return existing;
    }

    private static GameObject FindMonitorByIndex(int monitorIndex)
    {
        if (monitorIndex >= 1 && monitorIndex <= MonitorNames.Length)
        {
            GameObject named = FindObjectByNameInLoadedScenes(MonitorNames[monitorIndex - 1]);
            if (named != null)
                return named;
        }

        HxtendMonitorVoiceTarget[] targets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = targets[i];
            if (target == null)
                continue;

            GameObject root = ResolveStableMonitorRoot(target);
            int stableIndex = StableMonitorIndexFromName(root != null ? root.name : null);
            if (stableIndex == monitorIndex ||
                (stableIndex <= 0 && target.MonitorIndex == monitorIndex))
                return root != null ? root : target.gameObject;
        }

        return null;
    }

    private static GameObject ResolveStableMonitorRoot(HxtendMonitorVoiceTarget target)
    {
        if (target == null)
            return null;

        Transform current = target.transform;
        while (current != null)
        {
            if (StableMonitorIndexFromName(current.name) > 0)
                return current.gameObject;
            current = current.parent;
        }

        return target.gameObject;
    }

    private static GameObject FindObjectByNameInLoadedScenes(string objectName)
    {
        for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
        {
            Scene scene = SceneManager.GetSceneAt(sceneIndex);
            if (!scene.isLoaded)
                continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursive(roots[i].transform, objectName);
                if (found != null)
                    return found.gameObject;
            }
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent == null)
            return null;

        if (parent.name == name)
            return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), name);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void CollectChildrenByName(Transform parent, string name, List<Transform> results)
    {
        if (parent == null || results == null)
            return;

        if (string.Equals(parent.name, name, System.StringComparison.OrdinalIgnoreCase))
            results.Add(parent);

        for (int i = 0; i < parent.childCount; i++)
            CollectChildrenByName(parent.GetChild(i), name, results);
    }

    private static void CollectChildrenByNamePrefix(Transform parent, string prefix, List<Transform> results)
    {
        if (parent == null || results == null || string.IsNullOrWhiteSpace(prefix))
            return;

        if (!string.Equals(parent.name, "SterisDynamicHeaderCanvas", System.StringComparison.OrdinalIgnoreCase) &&
            parent.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
        {
            results.Add(parent);
        }

        for (int i = 0; i < parent.childCount; i++)
            CollectChildrenByNamePrefix(parent.GetChild(i), prefix, results);
    }

    private void ConfigureRuntimeMonitor(GameObject monitor, int monitorIndex, bool refreshStream)
    {
        if (monitor == null)
            return;

        bool firstConfiguration = !configuredMonitors.Contains(monitor);

        jc_api runtimeOwner = FindObjectOfType<jc_api>(true);
        if (runtimeOwner != null)
            runtimeOwner.AnchorRuntimeMonitorToWorldRoot(monitor, monitorIndex);

        HxtendMonitorVoiceTarget target = monitor.GetComponent<HxtendMonitorVoiceTarget>();
        if (target == null)
            target = monitor.AddComponent<HxtendMonitorVoiceTarget>();

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale == null)
            scale = monitor.AddComponent<ScaleXR>();

        // Keep the logical monitor size at 43 in while giving the physical
        // presentation a small, consistent readability boost in the glasses.
        // Refresh ScaleXR's baseline as well so its size commands remain exact.
        if (firstConfiguration && scale.CurrentInches == 43)
        {
            Vector3 baseScale = monitor.transform.localScale;
            if (baseScale.sqrMagnitude > 0.0001f)
            {
                Vector3 presentationScale = baseScale * 1.08f;
                monitor.transform.localScale = presentationScale;
                SetPrivate(scale, "originalLocalScale", presentationScale);
            }
        }

        SetPrivate(target, "monitorIndex", monitorIndex);
        SetPrivate(target, "scaleController", scale);
        HardenScaleForFreeMonitorMovement(scale);

        HxtendMonitorControls controls = monitor.GetComponent<HxtendMonitorControls>();
        if (controls == null)
            controls = monitor.AddComponent<HxtendMonitorControls>();

        SetPrivate(controls, "monitorRoot", monitor);
        SetPrivate(controls, "monitorApi", FindObjectOfType<jc_api>(true));
        ConfigureDashboardFreeMoveSentinel(monitor, monitorIndex);

        if (refreshStream)
        {
            string url = FeedUrlForMonitor(monitorIndex);
            HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(monitor.transform, monitor.name, url, MonitorWidth, MonitorHeight);
        }

        RemoveObsoleteDashboardTitleCanvas(monitor.transform);
        EnsureSterisFrame(monitor.transform);
        RefreshSterisHeaderText(monitor.transform, monitorIndex, scale != null ? scale.CurrentInches : 43);
        HideLegacyHxtendFrame(monitor.transform);
        configuredMonitors.Add(monitor);
        voiceTargetsDirty = true;
    }

    private static void HardenScaleForFreeMonitorMovement(ScaleXR scale)
    {
        if (scale == null)
            return;

        SetPrivate(scale, "fitToFovAfterMove", false);
        SetPrivate(scale, "refitAfterManipulationEnds", false);
        SetPrivate(scale, "followMeEnabled", false);
        SetPrivate(scale, "movementControlsFollowOffset", false);
        SetPrivate(scale, "lockManipulationToScreenPlane", false);
        SetPrivate(scale, "centerWhenScaling", false);
        SetPrivate(scale, "snapOnFollowEnable", false);
        SetPrivate(scale, "separateOnCollision", false);
        scale.PrepareForFreeMove();
        scale.DisableFollowMe();
        scale.ResetFollowOffset();
        scale.ResetFollowDistanceFit();
        scale.ClearPendingFit();
    }

    private static TMP_Text FindTextByName(Transform parent, string name)
    {
        if (parent == null)
            return null;

        TMP_Text[] texts = parent.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].name == name)
                return texts[i];
        }

        return null;
    }

    private static string FeedUrlForMonitor(int monitorIndex)
    {
        // All dashboard monitor feeds are authoritative. Monitors 1 and 2 use
        // the direct HTTP feed while monitors 3-10 use the configured RTSP path.
        return HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
    }

    private static bool HasStoredDashboardFeed(int monitorIndex)
    {
        string storedFeed = HxtendQrPairingClient.GetStoredFeedUrl(Mathf.Clamp(monitorIndex, 1, MaxMonitors), "");
        if (string.IsNullOrWhiteSpace(storedFeed))
            return false;

        return true;
    }

    private void PlaceNewMonitorInArc(GameObject monitor, int monitorIndex)
    {
        if (monitor == null)
            return;

        // A monitor that was previously dragged may still have a stale manual
        // flag after it was removed. A newly visible monitor always starts in
        // the canonical U; subsequent user movement remains free.
        manuallyPositionedDashboardMonitors.Remove(Mathf.Clamp(monitorIndex, 1, MaxMonitors));

        if (cachedCamera == null)
            FindCameraIfNeeded();

        if (cachedCamera == null)
            return;

        Vector3 anchorPosition;
        Vector3 anchorRight;
        Vector3 anchorForward;
        if (!TryGetRuntimeArcAnchor(out anchorPosition, out anchorRight, out anchorForward))
            return;

        monitor.transform.position =
            anchorPosition +
            Vector3.up * RuntimeArcVertical +
            anchorForward * RuntimeArcCenterDepth;

        monitor.transform.rotation = Quaternion.LookRotation(monitor.transform.position - anchorPosition, Vector3.up);
        CaptureDashboardFreeMoveSentinel(monitor, 0.25f);

        // Recompute the visible set after adding a monitor. Existing monitors
        // keep their free positions; only the new monitor fills an automatic
        // slot in the compact U.
        ApplyAutomaticRuntimeArcLayout(false);
    }

    private static float RuntimeArcSpacing(List<GameObject> monitors, Transform cameraTransform)
    {
        if (monitors == null || monitors.Count <= 1)
            return 0f;

        float largestHalfWidth = RuntimeArcLargestHalfWidth(monitors, cameraTransform);
        return Mathf.Max(RuntimeArcMinimumSpacing, largestHalfWidth * 2f + RuntimeArcMonitorGap);
    }

    private static float RuntimeArcLargestHalfWidth(List<GameObject> monitors, Transform cameraTransform)
    {
        float largestHalfWidth = RuntimeArcBaseHalfWidth;
        for (int i = 0; i < monitors.Count; i++)
        {
            GameObject monitor = monitors[i];
            if (monitor == null)
                continue;

            largestHalfWidth = Mathf.Max(largestHalfWidth, RuntimeArcMonitorHalfWidth(monitor));
        }

        return largestHalfWidth;
    }

    private static float RuntimeArcMonitorHalfWidth(GameObject monitor)
    {
        if (monitor == null)
            return RuntimeArcBaseHalfWidth;

        float sizeMultiplier = 1f;
        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            sizeMultiplier = Mathf.Max(sizeMultiplier, scale.CurrentInchesScaleMultiplier);

        float rootScale = Mathf.Abs(monitor.transform.localScale.x);
        if (rootScale > 0.0001f)
            sizeMultiplier = Mathf.Max(sizeMultiplier, rootScale / RuntimeArcReferenceRootScale);

        return RuntimeArcBaseHalfWidth * sizeMultiplier;
    }

    private static float RuntimeArcDepth(float slot, float largestHalfWidth)
    {
        float distanceFromCenter = Mathf.Abs(slot);
        float sizeDepthOffset = Mathf.Max(0f, largestHalfWidth - 0.52f) * 1.55f;
        return RuntimeArcCenterDepth +
               distanceFromCenter * RuntimeArcDepthCurve +
               slot * slot * 0.015f +
               sizeDepthOffset;
    }

    private void ApplyAutomaticRuntimeArcLayout(bool resetManualPositions = false)
    {
        if (cachedCamera == null)
            FindCameraIfNeeded();
        if (cachedCamera == null)
            return;

        if (resetManualPositions)
            manuallyPositionedDashboardMonitors.Clear();
        else
            ClearStaleManualRuntimeMonitorPlacements();
        List<GameObject> activeMonitors = CollectActiveRuntimeMonitors();

        if (activeMonitors.Count == 0)
            return;

        activeMonitors.Sort((a, b) =>
            DashboardMonitorIndexForRuntime(a).CompareTo(DashboardMonitorIndexForRuntime(b)));

        Vector3 anchorPosition;
        Vector3 anchorRight;
        Vector3 anchorForward;
        if (!TryGetRuntimeArcAnchor(out anchorPosition, out anchorRight, out anchorForward))
            return;

        float largestHalfWidth = RuntimeArcLargestHalfWidth(activeMonitors, cachedCamera.transform);
        float spacing = RuntimeArcSpacing(activeMonitors, cachedCamera.transform);
        float centerOffset = (activeMonitors.Count - 1) * 0.5f;
        for (int i = 0; i < activeMonitors.Count; i++)
        {
            GameObject monitor = activeMonitors[i];
            int index = DashboardMonitorIndexForRuntime(monitor);
            if (!resetManualPositions && manuallyPositionedDashboardMonitors.Contains(index))
                continue;

            float slot = i - centerOffset;
            Vector3 local = new Vector3(
                slot * spacing,
                // Keep all monitors on one horizontal datum. The U shape is
                // produced by lateral spacing and camera-relative depth.
                RuntimeArcVertical,
                RuntimeArcDepth(slot, largestHalfWidth));
            Vector3 position = anchorPosition +
                               anchorRight * local.x +
                               Vector3.up * local.y +
                               anchorForward * local.z;
            monitor.transform.SetPositionAndRotation(
                position,
                Quaternion.LookRotation(position - anchorPosition, Vector3.up));
            StopMonitorMotionControllers(monitor);
            CaptureDashboardFreeMoveSentinel(monitor, 0.25f);
        }
    }

    private bool TryGetRuntimeArcAnchor(
        out Vector3 position,
        out Vector3 right,
        out Vector3 forward)
    {
        jc_api owner = FindObjectOfType<jc_api>(true);
        if (owner != null && owner.TryGetRuntimeLayoutAnchor(out position, out right, out forward))
        {
            runtimeArcAnchorPosition = position;
            runtimeArcAnchorRight = right;
            runtimeArcAnchorForward = forward;
            runtimeArcAnchorCaptured = true;
            return true;
        }

        if (!runtimeArcAnchorCaptured)
        {
            FindCameraIfNeeded();
            if (cachedCamera == null)
            {
                position = Vector3.zero;
                right = Vector3.right;
                forward = Vector3.forward;
                return false;
            }

            Transform anchor = cachedCamera.transform;
            Vector3 projectedForward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
            if (projectedForward.sqrMagnitude < 0.0001f)
                projectedForward = Vector3.forward;

            runtimeArcAnchorForward = projectedForward.normalized;
            runtimeArcAnchorRight = Vector3.Cross(Vector3.up, runtimeArcAnchorForward).normalized;
            runtimeArcAnchorPosition = anchor.position;
            runtimeArcAnchorCaptured = true;
        }

        position = runtimeArcAnchorPosition;
        right = runtimeArcAnchorRight;
        forward = runtimeArcAnchorForward;
        return true;
    }

    private static int DashboardMonitorIndexForRuntime(GameObject monitor)
    {
        int namedIndex = StableMonitorIndexFromName(monitor != null ? monitor.name : null);
        if (namedIndex > 0)
            return namedIndex;

        HxtendMonitorVoiceTarget target = monitor != null
            ? monitor.GetComponent<HxtendMonitorVoiceTarget>()
            : null;
        if (target != null)
            return Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors);

        if (monitor != null)
        {
            for (int i = 0; i < MonitorNames.Length; i++)
            {
                if (string.Equals(monitor.name, MonitorNames[i], System.StringComparison.OrdinalIgnoreCase) ||
                    monitor.name.IndexOf(MonitorNames[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return i + 1;
            }
        }

        return int.MaxValue;
    }

    private static int StableMonitorIndexFromName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return 0;

        for (int i = 0; i < MonitorNames.Length; i++)
        {
            if (string.Equals(objectName, MonitorNames[i], System.StringComparison.OrdinalIgnoreCase) ||
                objectName.IndexOf(MonitorNames[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                return i + 1;
        }

        return 0;
    }

    private List<GameObject> CollectActiveRuntimeMonitors()
    {
        Dictionary<int, GameObject> byIndex = new Dictionary<int, GameObject>();

        // Stable scene/factory names are authoritative. A duplicated voice
        // target can carry a stale serialized index and must never win over
        // the real Monitor_One..Monitor_Ten instance.
        for (int i = 1; i <= MaxMonitors; i++)
        {
            GameObject named = FindObjectByNameInLoadedScenes(MonitorNames[i - 1]);
            if (named == null || !named.activeInHierarchy)
                continue;

            byIndex[i] = named;
            runtimeMonitorCache[i] = named;
        }

        HxtendMonitorVoiceTarget[] targets = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = targets[i];
            if (target == null || !target.gameObject.activeInHierarchy)
                continue;

            GameObject targetRoot = ResolveStableMonitorRoot(target);
            if (targetRoot == null || !targetRoot.activeInHierarchy)
                continue;

            int namedIndex = StableMonitorIndexFromName(targetRoot.name);
            bool isCachedObject = false;
            foreach (KeyValuePair<int, GameObject> cachedPair in runtimeMonitorCache)
            {
                if (cachedPair.Value == targetRoot || cachedPair.Value == target.gameObject)
                {
                    isCachedObject = true;
                    break;
                }
            }

            // Only stable scene/factory monitor roots and objects explicitly
            // created by this restorer are valid. Old voice-target objects can
            // survive a dashboard refresh with a stale serialized index; they
            // must not create a second monitor or disturb the U arc.
            if (namedIndex <= 0 && !isCachedObject)
            {
                target.gameObject.SetActive(false);
                continue;
            }

            int index = namedIndex;
            if (index <= 0)
                index = Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors);

            GameObject authoritative = null;
            byIndex.TryGetValue(index, out authoritative);
            if (authoritative != null && authoritative != targetRoot)
            {
                // Keep the stable named monitor. Disable only an unnamed or
                // differently named duplicate, never the real scene object.
                if (namedIndex == 0)
                    target.gameObject.SetActive(false);
                continue;
            }

            if (authoritative == null && runtimeMonitorCache.TryGetValue(index, out GameObject cached) &&
                cached != null && cached.activeInHierarchy)
                authoritative = cached;

            if (authoritative == null)
                authoritative = targetRoot;

            byIndex[index] = authoritative;
            runtimeMonitorCache[index] = authoritative;
        }

        List<GameObject> result = new List<GameObject>(byIndex.Values);
        result.Sort((a, b) => DashboardMonitorIndexForRuntime(a).CompareTo(DashboardMonitorIndexForRuntime(b)));
        return result;
    }

    private void ClearStaleManualRuntimeMonitorPlacements()
    {
        if (manuallyPositionedDashboardMonitors.Count == 0)
            return;

        List<int> stale = null;
        foreach (int index in manuallyPositionedDashboardMonitors)
        {
            GameObject monitor = FindMonitorByIndex(index);
            if (monitor == null && runtimeMonitorCache.TryGetValue(index, out GameObject cachedMonitor))
                monitor = cachedMonitor;

            if (monitor != null && monitor.activeInHierarchy)
                continue;

            if (stale == null)
                stale = new List<int>();
            stale.Add(index);
        }

        if (stale == null)
            return;

        for (int i = 0; i < stale.Count; i++)
            manuallyPositionedDashboardMonitors.Remove(stale[i]);
    }

    private static void StopMonitorMotionControllers(GameObject monitor)
    {
        if (monitor == null)
            return;

        UGUIInputAdapterDraggable draggable = monitor.GetComponent<UGUIInputAdapterDraggable>();
        if (draggable != null)
            draggable.enabled = true;

        ScaleXR scale = monitor.GetComponent<ScaleXR>();
        if (scale != null)
            scale.ClearPendingFit();
    }

    private void ApplySterisFramesToExistingMonitors()
    {
        List<GameObject> activeMonitors = CollectActiveRuntimeMonitors();
        for (int i = 0; i < activeMonitors.Count; i++)
        {
            GameObject monitor = activeMonitors[i];
            if (monitor == null)
                continue;

            int index = Mathf.Clamp(DashboardMonitorIndexForRuntime(monitor), 1, MaxMonitors);
            runtimeMonitorCache[index] = monitor;
            if (!configuredMonitors.Contains(monitor))
            {
                ConfigureRuntimeMonitor(monitor, index, false);
            }
        }

        // Runtime refreshes are presentation-only. Reapplying the automatic
        // arc here made a simple selection or late visual discovery move every
        // monitor for a frame and then snap it back. Creation and explicit
        // dashboard layout commands remain the only sources of auto placement.
    }

    private void ApplyDashboardLayoutInternal(DashboardXrLayout layout)
    {
        if (layout == null || layout.monitors == null)
            return;

        FindCameraIfNeeded();
        if (cachedCamera == null)
            return;

        if (layout.monitors.Length == 0)
        {
            lastAppliedDashboardMonitorSignatures.Clear();
            manuallyPositionedDashboardMonitors.Clear();
            for (int i = 1; i <= MaxMonitors; i++)
            {
                GameObject monitor = FindMonitorByIndex(i);
                if (monitor == null && runtimeMonitorCache.TryGetValue(i, out GameObject cachedMonitor))
                    monitor = cachedMonitor;
                if (monitor != null)
                    monitor.SetActive(false);
            }

            UpdateRadarMonitors();
            RebindVoiceTargets();
            return;
        }

        Vector3 anchorPosition;
        Vector3 anchorRight;
        Vector3 anchorForward;
        if (!TryGetRuntimeArcAnchor(out anchorPosition, out anchorRight, out anchorForward))
            return;

        HideRuntimeMonitorsWithoutDashboardContent();
        HashSet<int> requested = new HashSet<int>();
        // A dashboard layout is authoritative. Sparse pose patches are handled by jc_api;
        // keeping this path partial allows stale monitors to survive and reappear.
        int currentlyVisibleCount = CountActiveRuntimeMonitors();
        bool partialPoseUpdate = false;
        bool automaticArcLayout = IsAutomaticDashboardArcLayout(layout);
        string automaticPreset = layout.preset ?? string.Empty;
        if (automaticArcLayout &&
            !string.Equals(lastAutomaticDashboardArcPreset, automaticPreset, System.StringComparison.OrdinalIgnoreCase))
        {
            // A newly selected canonical preset is a deliberate reset. Keep
            // manual positions only while the same preset is being polled.
            manuallyPositionedDashboardMonitors.Clear();
            lastAutomaticDashboardArcPreset = automaticPreset;
        }
        // A live/default layout is a complete automatic arrangement, even when
        // it currently contains only one or two monitors. Treating it as a
        // remote pose patch preserved stale dashboard coordinates and caused
        // newly added monitors to jump out of the U arc.
        bool remotePosePatch = !automaticArcLayout &&
                               layout.monitors.Length <= 2 &&
                               currentlyVisibleCount > 0;

        if (automaticArcLayout && !remotePosePatch)
            manuallyPositionedDashboardMonitors.Clear();

        for (int i = 0; i < layout.monitors.Length; i++)
        {
            DashboardXrMonitor item = layout.monitors[i];
            int monitorIndex = ParseMonitorId(item != null ? item.id : null);
            if (monitorIndex < 1 || monitorIndex > MaxMonitors)
                continue;

            GameObject monitor = FindMonitorByIndex(monitorIndex);
            if (monitor == null && runtimeMonitorCache.TryGetValue(monitorIndex, out GameObject cachedMonitor))
                monitor = cachedMonitor;

            bool hasStoredFeed = HasStoredDashboardFeed(monitorIndex);
            if (monitor == null && hasStoredFeed)
                monitor = EnsureMonitor(monitorIndex, true);

            if (monitor == null)
                continue;

            if (!hasStoredFeed)
                continue;

            requested.Add(monitorIndex);
            monitor.SetActive(true);
            if (remotePosePatch)
                manuallyPositionedDashboardMonitors.Add(monitorIndex);

            ScaleXR scale = monitor.GetComponent<ScaleXR>();
            int requestedInches = item.inches > 0 ? Mathf.Clamp(item.inches, 43, 150) : (scale != null ? scale.CurrentInches : 43);
            if (scale != null && item.inches > 0 && scale.CurrentInches != requestedInches)
                scale.SetInches(item.inches);

            string signature = DashboardMonitorSignature(item, requestedInches);
            bool preserveManualPose = manuallyPositionedDashboardMonitors.Contains(monitorIndex) &&
                (!remotePosePatch || automaticArcLayout);
            bool signatureChanged = !lastAppliedDashboardMonitorSignatures.TryGetValue(monitorIndex, out string previousSignature) ||
                previousSignature != signature;
            if (signatureChanged)
            {
                RefreshSterisHeaderText(monitor.transform, monitorIndex, requestedInches, item.title);
                if (!preserveManualPose && !automaticArcLayout)
                    ApplyDashboardMonitorPose(
                        monitor.transform,
                        item,
                        requestedInches,
                        anchorPosition,
                        anchorRight,
                        anchorForward);

                lastAppliedDashboardMonitorSignatures[monitorIndex] = signature;
            }

        }

        if (!partialPoseUpdate)
        {
            for (int i = 1; i <= MaxMonitors; i++)
            {
                if (requested.Contains(i))
                    continue;

                GameObject monitor = FindMonitorByIndex(i);
                if (monitor == null && runtimeMonitorCache.TryGetValue(i, out GameObject cachedMonitor))
                    monitor = cachedMonitor;
                if (monitor != null)
                    monitor.SetActive(false);
                lastAppliedDashboardMonitorSignatures.Remove(i);
                manuallyPositionedDashboardMonitors.Remove(i);
            }
        }

        if (automaticArcLayout)
            ApplyAutomaticRuntimeArcLayout();

        UpdateRadarMonitors();
        RebindVoiceTargets();
    }

    private bool HideRuntimeMonitorsWithoutDashboardContent()
    {
        bool hiddenAny = false;
        for (int i = 1; i <= MaxMonitors; i++)
        {
            GameObject monitor = FindMonitorByIndex(i);
            if (monitor == null && runtimeMonitorCache.TryGetValue(i, out GameObject cachedMonitor))
                monitor = cachedMonitor;

            if (monitor == null || !monitor.activeSelf)
                continue;

            if (HasStoredDashboardFeed(i))
                continue;

            monitor.SetActive(false);
            lastAppliedDashboardMonitorSignatures.Remove(i);
            manuallyPositionedDashboardMonitors.Remove(i);
            hiddenAny = true;
        }

        return hiddenAny;
    }

    private static void EnforceRuntimePairSpacing(List<GameObject> monitors, Transform cameraTransform)
    {
        if (monitors == null || monitors.Count != 2 || cameraTransform == null)
            return;

        monitors.Sort((a, b) =>
            CameraLocalPosition(a.transform.position, cameraTransform).x.CompareTo(
                CameraLocalPosition(b.transform.position, cameraTransform).x));

        GameObject left = monitors[0];
        GameObject right = monitors[1];
        if (left == null || right == null)
            return;

        Vector3 leftLocal = CameraLocalPosition(left.transform.position, cameraTransform);
        Vector3 rightLocal = CameraLocalPosition(right.transform.position, cameraTransform);
        float required = ProjectedHalfWidthOnCameraRight(left, cameraTransform) +
                         ProjectedHalfWidthOnCameraRight(right, cameraTransform) +
                         0.22f;
        float current = rightLocal.x - leftLocal.x;
        if (current >= required)
            return;

        float push = (required - current) * 0.5f;
        leftLocal.x -= push;
        rightLocal.x += push;
        left.transform.position = CameraWorldPosition(leftLocal, cameraTransform);
        right.transform.position = CameraWorldPosition(rightLocal, cameraTransform);
        left.transform.rotation = Quaternion.LookRotation(left.transform.position - cameraTransform.position, Vector3.up);
        right.transform.rotation = Quaternion.LookRotation(right.transform.position - cameraTransform.position, Vector3.up);
        CaptureDashboardFreeMoveSentinel(left.transform, 0.25f);
        CaptureDashboardFreeMoveSentinel(right.transform, 0.25f);
    }

    private static Vector3 CameraLocalPosition(Vector3 worldPosition, Transform cameraTransform)
    {
        Vector3 delta = worldPosition - cameraTransform.position;
        return new Vector3(
            Vector3.Dot(delta, cameraTransform.right),
            Vector3.Dot(delta, cameraTransform.up),
            Vector3.Dot(delta, cameraTransform.forward));
    }

    private static Vector3 CameraWorldPosition(Vector3 localPosition, Transform cameraTransform)
    {
        return cameraTransform.position +
               cameraTransform.right * localPosition.x +
               cameraTransform.up * localPosition.y +
               cameraTransform.forward * localPosition.z;
    }

    private static float ProjectedHalfWidthOnCameraRight(GameObject monitor, Transform cameraTransform)
    {
        if (monitor == null || cameraTransform == null)
            return 0.45f;

        Renderer[] renderers = monitor.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        float min = 0f;
        float max = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = renderer.bounds;
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = center + new Vector3(
                    (corner & 1) == 0 ? -extents.x : extents.x,
                    (corner & 2) == 0 ? -extents.y : extents.y,
                    (corner & 4) == 0 ? -extents.z : extents.z);
                float projected = Vector3.Dot(point - cameraTransform.position, cameraTransform.right);
                if (!found)
                {
                    min = projected;
                    max = projected;
                    found = true;
                }
                else
                {
                    min = Mathf.Min(min, projected);
                    max = Mathf.Max(max, projected);
                }
            }
        }

        return found ? Mathf.Clamp((max - min) * 0.5f, 0.42f, 2.4f) : 0.45f;
    }

    private int CountActiveRuntimeMonitors()
    {
        int count = 0;
        for (int i = 1; i <= MaxMonitors; i++)
        {
            GameObject monitor = FindMonitorByIndex(i);
            if (monitor == null && runtimeMonitorCache.TryGetValue(i, out GameObject cachedMonitor))
                monitor = cachedMonitor;

            if (monitor != null && monitor.activeInHierarchy)
                count++;
        }

        return count;
    }

    private static void ApplyDashboardMonitorPose(
        Transform monitor,
        DashboardXrMonitor item,
        int inches,
        Vector3 anchorPosition,
        Vector3 anchorRight,
        Vector3 anchorForward)
    {
        if (monitor == null || item == null)
            return;

        Vector3 local = new Vector3(item.x, item.y, Mathf.Max(1.4f, item.z + DashboardDepthFitOffset(inches)));
        monitor.position = anchorPosition +
                           anchorRight * local.x +
                           Vector3.up * local.y +
                           anchorForward * local.z;
        Quaternion facing = Quaternion.LookRotation(monitor.position - anchorPosition, Vector3.up);
        float roll = item.rotation;
        if (Mathf.Abs(roll) < 0.01f &&
            string.Equals(item.orientation, "portrait", System.StringComparison.OrdinalIgnoreCase))
        {
            roll = 90f;
        }
        monitor.rotation = Mathf.Abs(roll) < 0.01f
            ? facing
            : facing * Quaternion.AngleAxis(roll, Vector3.forward);
        CaptureDashboardFreeMoveSentinel(monitor, 0.2f);
    }

    private static string DashboardMonitorSignature(DashboardXrMonitor item, int inches)
    {
        if (item == null)
            return string.Empty;

        return string.Format(
            "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}",
            item.id ?? string.Empty,
            item.title ?? string.Empty,
            Mathf.RoundToInt(item.x * 1000f),
            Mathf.RoundToInt(item.y * 1000f),
            Mathf.RoundToInt(item.z * 1000f),
            Mathf.Clamp(inches, 43, 150),
            Mathf.RoundToInt(item.rotation * 10f),
            item.orientation ?? string.Empty);
    }

    private static bool IsAutomaticDashboardArcLayout(DashboardXrLayout layout)
    {
        if (layout == null)
            return true;

        string preset = layout.preset ?? string.Empty;
        return string.IsNullOrWhiteSpace(preset) ||
               string.Equals(preset, "live", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(preset, "default", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(preset, "arc", System.StringComparison.OrdinalIgnoreCase) ||
               (preset.StartsWith("layout-", System.StringComparison.OrdinalIgnoreCase) &&
                preset.EndsWith("-a", System.StringComparison.OrdinalIgnoreCase));
    }

    private static float DashboardDepthFitOffset(int inches)
    {
        if (inches <= 43)
            return 0f;

        float scaleMultiplier = DashboardInchesScaleMultiplier(inches);
        return Mathf.Clamp01(scaleMultiplier - 1f) * 1.24f;
    }

    private static float DashboardInchesScaleMultiplier(int inches)
    {
        switch (Mathf.Clamp(inches, 43, 150))
        {
            case 43:
                return 1f;
            case 50:
                return 1.09f;
            case 60:
                return 1.2f;
            case 70:
                return 1.32f;
            case 80:
                return 1.44f;
            case 90:
                return 1.55f;
            case 120:
                return 1.72f;
            case 150:
                return 1.94f;
            default:
                return Mathf.Lerp(1f, 1.94f, Mathf.InverseLerp(43f, 150f, inches));
        }
    }

    private static int ParseMonitorId(string monitorId)
    {
        if (string.IsNullOrWhiteSpace(monitorId))
            return 0;

        string normalized = monitorId.Trim().ToLowerInvariant();
        int dash = normalized.LastIndexOf('-');
        if (dash >= 0 && dash + 1 < normalized.Length &&
            int.TryParse(normalized.Substring(dash + 1), out int parsed))
        {
            return parsed;
        }

        return 0;
    }

    private void SwapMonitorsInternal(int firstMonitorIndex, int secondMonitorIndex)
    {
        if (firstMonitorIndex == secondMonitorIndex)
            return;

        if (firstMonitorIndex < 1 || firstMonitorIndex > MaxMonitors || secondMonitorIndex < 1 || secondMonitorIndex > MaxMonitors)
            return;

        // Resolve already-present displays without invoking the lazy creation
        // path first. That path can place a missing monitor in the automatic
        // arc, which used to make a swap appear to use the startup position.
        GameObject first = FindMonitorByIndex(firstMonitorIndex);
        if (first == null && runtimeMonitorCache.TryGetValue(firstMonitorIndex, out GameObject cachedFirst))
            first = cachedFirst;
        if (first == null)
            first = EnsureMonitor(firstMonitorIndex, false);

        GameObject second = FindMonitorByIndex(secondMonitorIndex);
        if (second == null && runtimeMonitorCache.TryGetValue(secondMonitorIndex, out GameObject cachedSecond))
            second = cachedSecond;
        if (second == null)
            second = EnsureMonitor(secondMonitorIndex, false);
        if (first == null || second == null)
            return;

        Vector3 firstPosition = first.transform.position;
        Quaternion firstRotation = first.transform.rotation;

        first.transform.position = second.transform.position;
        first.transform.rotation = second.transform.rotation;

        second.transform.position = firstPosition;
        second.transform.rotation = firstRotation;

        bool firstActive = first.activeSelf;
        first.SetActive(second.activeSelf);
        second.SetActive(firstActive);
        manuallyPositionedDashboardMonitors.Add(firstMonitorIndex);
        manuallyPositionedDashboardMonitors.Add(secondMonitorIndex);
        CaptureDashboardFreeMoveSentinel(first, 0.25f);
        CaptureDashboardFreeMoveSentinel(second, 0.25f);
        RebindVoiceTargets();
    }

    private static void ConfigureDashboardFreeMoveSentinel(GameObject monitor, int monitorIndex)
    {
        if (monitor == null)
            return;

        HxtendDashboardFreeMoveSentinel sentinel = monitor.GetComponent<HxtendDashboardFreeMoveSentinel>();
        if (sentinel == null)
            sentinel = monitor.AddComponent<HxtendDashboardFreeMoveSentinel>();

        sentinel.Configure(FindObjectOfType<jc_api>(true), Mathf.Clamp(monitorIndex, 1, MaxMonitors));
    }

    private static void CaptureDashboardFreeMoveSentinel(Transform monitor, float suppressSeconds = 0f)
    {
        if (monitor == null)
            return;

        CaptureDashboardFreeMoveSentinel(monitor.gameObject, suppressSeconds);
    }

    private static void CaptureDashboardFreeMoveSentinel(GameObject monitor, float suppressSeconds = 0f)
    {
        HxtendDashboardFreeMoveSentinel sentinel = monitor != null ? monitor.GetComponent<HxtendDashboardFreeMoveSentinel>() : null;
        if (sentinel == null)
            return;

        if (suppressSeconds > 0f)
            sentinel.SuppressFor(suppressSeconds);
        else
            sentinel.Capture();
    }

    private static void EnsureSterisFrame(Transform parent)
    {
        if (parent == null)
            return;

        Transform existingFrame = parent.Find("SterisSurgicalFrame");
        if (existingFrame != null)
        {
            existingFrame.gameObject.SetActive(true);
            HideLegacyHxtendFrame(parent);
            RemoveObsoleteDashboardTitleCanvas(existingFrame);
            if (existingFrame.Find("SterisReferenceFrameQuad") == null)
            {
                Texture2D storedReferenceFrame = Resources.Load<Texture2D>(SterisFrameResource);
                if (storedReferenceFrame != null)
                    CreateSterisReferenceFrame(existingFrame, storedReferenceFrame);
            }
            UpdateSterisReferenceFrame(existingFrame);
            DisableSterisReliefFrame(existingFrame);
            EnsureSterisBezelDepth(existingFrame);
            EnsureSterisDynamicHeader(existingFrame);
            return;
        }

        Transform frameRoot = new GameObject("SterisSurgicalFrame").transform;
        frameRoot.SetParent(parent, false);
        frameRoot.localPosition = Vector3.zero;
        frameRoot.localRotation = Quaternion.identity;
        frameRoot.localScale = Vector3.one;

        Texture2D referenceFrame = Resources.Load<Texture2D>(SterisFrameResource);
        if (referenceFrame != null)
        {
            HideLegacyHxtendFrame(parent);
            CreateSterisReferenceFrame(frameRoot, referenceFrame);
            EnsureSterisBezelDepth(frameRoot);
            EnsureSterisDynamicHeader(frameRoot);
            return;
        }

        Material shell = CreateRuntimeMaterial("SterisSurgicalShell", new Color32(231, 235, 228, 255));
        Material rim = CreateRuntimeMaterial("SterisInnerRim", new Color32(34, 40, 39, 255));
        Material shadow = CreateRuntimeMaterial("SterisSoftShadow", new Color32(132, 140, 134, 255));
        Material accent = CreateRuntimeMaterial("SterisCyanAccent", new Color32(69, 216, 230, 255));

        CreateBar(frameRoot, "OuterTopShell", new Vector3(0f, 0.642f, -0.155f), new Vector3(1.92f, 0.108f, 0.022f), shell);
        CreateBar(frameRoot, "OuterBottomShell", new Vector3(0f, -0.588f, -0.155f), new Vector3(1.92f, 0.16f, 0.022f), shell);
        CreateBar(frameRoot, "OuterLeftShell", new Vector3(-0.91f, 0.018f, -0.155f), new Vector3(0.092f, 1.18f, 0.022f), shell);
        CreateBar(frameRoot, "OuterRightShell", new Vector3(0.91f, 0.018f, -0.155f), new Vector3(0.092f, 1.18f, 0.022f), shell);
        CreateBar(frameRoot, "InnerBottomLip", new Vector3(0f, -0.49f, -0.146f), new Vector3(1.62f, 0.026f, 0.018f), rim);
        CreateBar(frameRoot, "BottomShadow", new Vector3(0f, -0.682f, -0.182f), new Vector3(1.78f, 0.016f, 0.018f), shadow);
        CreateBar(frameRoot, "LogoAccent", new Vector3(-0.11f, -0.595f, -0.136f), new Vector3(0.05f, 0.012f, 0.012f), accent);

        CreateSterisLogo(frameRoot);
        EnsureSterisDynamicHeader(frameRoot);
    }

    internal static void EnsureSterisFrameForAitrol(GameObject panelRoot, string titleValue, string inchesValue)
    {
        if (panelRoot == null)
            return;

        EnsureSterisFrame(panelRoot.transform);

        Transform frame = panelRoot.transform.Find("SterisSurgicalFrame");
        if (frame != null)
            EnsureSterisWorldHeader(frame, titleValue, inchesValue);
    }

    private static void EnsureSterisBezelDepth(Transform frameRoot)
    {
        if (frameRoot == null)
            return;

        DisableSterisReliefFrame(frameRoot);
        Transform reliefRoot = frameRoot.Find("SterisBezelDepth");
        if (reliefRoot == null)
        {
            reliefRoot = new GameObject("SterisBezelDepth").transform;
            reliefRoot.SetParent(frameRoot, false);
        }

        reliefRoot.gameObject.SetActive(true);
        reliefRoot.localPosition = Vector3.zero;
        reliefRoot.localRotation = Quaternion.identity;
        reliefRoot.localScale = Vector3.one;

        MeshFilter filter = reliefRoot.GetComponent<MeshFilter>();
        if (filter == null)
            filter = reliefRoot.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = GetSterisRoundedReliefMesh();

        MeshRenderer renderer = reliefRoot.GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = reliefRoot.gameObject.AddComponent<MeshRenderer>();
        if (sterisReliefMaterial == null)
        {
            sterisReliefMaterial = CreateReliefMaterial(
                "SterisRoundedReliefMaterial",
                new Color32(232, 234, 231, 255),
                0.05f,
                0.78f);
        }
        renderer.sharedMaterial = sterisReliefMaterial;
        // Keep the extra depth visible without the dirty shadow patches that
        // the old relief object produced around the imported bezel.
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = 61;

        DisableLegacyReliefBars(reliefRoot);
        bool bakedFrameContainsLineDetails = Resources.Load<Texture2D>(SterisFrameResource) != null;
        EnsureReliefBar(reliefRoot, "SterisSideLineLeft", new Vector3(-0.955f, -0.055f, -0.158f), new Vector3(0.010f, 0.78f, 0.010f));
        EnsureReliefBar(reliefRoot, "SterisSideLineRight", new Vector3(0.955f, -0.055f, -0.158f), new Vector3(0.010f, 0.78f, 0.010f));
        EnsureReliefBar(reliefRoot, "SterisLowerLineLeft", new Vector3(-0.50f, -0.642f, -0.158f), new Vector3(0.46f, 0.010f, 0.010f));
        EnsureReliefBar(reliefRoot, "SterisLowerLineRight", new Vector3(0.50f, -0.642f, -0.158f), new Vector3(0.46f, 0.010f, 0.010f));

        // The supplied reference already contains these fine details. Keep
        // the physical bevel for depth, but do not draw a second set of bars
        // over the baked side and lower lines.
        SetReliefBarActive(reliefRoot, "SterisSideLineLeft", !bakedFrameContainsLineDetails);
        SetReliefBarActive(reliefRoot, "SterisSideLineRight", !bakedFrameContainsLineDetails);
        SetReliefBarActive(reliefRoot, "SterisLowerLineLeft", !bakedFrameContainsLineDetails);
        SetReliefBarActive(reliefRoot, "SterisLowerLineRight", !bakedFrameContainsLineDetails);
    }

    private static void DisableSterisReliefFrame(Transform frameRoot)
    {
        if (frameRoot == null)
            return;

        Transform reliefRoot = frameRoot.Find("SterisReliefFrame");
        if (reliefRoot != null)
            reliefRoot.gameObject.SetActive(false);
    }

    private static void SetReliefBarActive(Transform parent, string name, bool active)
    {
        Transform child = parent != null ? parent.Find(name) : null;
        if (child != null)
            child.gameObject.SetActive(active);
    }

    private static void EnsureReliefBar(
        Transform parent,
        string name,
        Vector3 localPosition,
        Vector3 localScale)
    {
        Transform existing = parent.Find(name);
        GameObject bar = existing != null
            ? existing.gameObject
            : GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localRotation = Quaternion.identity;
        bar.transform.localScale = localScale;
        bar.SetActive(true);

        MeshRenderer renderer = bar.GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = bar.AddComponent<MeshRenderer>();
        MeshFilter filter = bar.GetComponent<MeshFilter>();
        if (filter == null)
            filter = bar.AddComponent<MeshFilter>();

        if (filter.sharedMesh == null)
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        Collider collider = bar.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        if (sterisReliefMaterial == null)
        {
            sterisReliefMaterial = CreateReliefMaterial(
                "SterisRoundedReliefMaterial",
                new Color32(221, 225, 220, 255),
                0.08f,
                0.84f);
        }
        renderer.sharedMaterial = sterisReliefMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        renderer.receiveShadows = true;
        renderer.sortingOrder = 71;
    }

    private static void DisableLegacyReliefBars(Transform reliefRoot)
    {
        if (reliefRoot == null)
            return;

        string[] legacyNames =
        {
            "RaisedTopShell",
            "RaisedBottomShell",
            "RaisedLeftShell",
            "RaisedRightShell",
            "RecessedTopEdge",
            "RecessedBottomEdge",
            "RecessedLeftEdge",
            "RecessedRightEdge"
        };

        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform legacy = reliefRoot.Find(legacyNames[i]);
            if (legacy != null)
                legacy.gameObject.SetActive(false);
        }
    }

    private static Mesh GetSterisRoundedReliefMesh()
    {
        if (sterisRoundedReliefMesh != null)
            return sterisRoundedReliefMesh;

        const int cornerSegments = 10;
        // The imported reference frame is the visible surface at z=-0.095.
        // Keep this physical bevel behind it so it adds side depth without
        // covering the white bezel, logo, or dynamic header.
        Vector3[] outerBase = CreateRoundedRectangleLoop(1.070f, 0.720f, 0.118f, 0.010f, cornerSegments);
        Vector3[] outerFront = CreateRoundedRectangleLoop(1.038f, 0.690f, 0.098f, -0.075f, cornerSegments);
        Vector3[] innerFront = CreateRoundedRectangleLoop(0.952f, 0.560f, 0.068f, -0.075f, cornerSegments);
        Vector3[] innerBase = CreateRoundedRectangleLoop(0.976f, 0.584f, 0.084f, 0.010f, cornerSegments);

        List<Vector3> vertices = new List<Vector3>(256);
        List<int> triangles = new List<int>(512);
        AddRoundedReliefBand(vertices, triangles, outerBase, outerFront);
        AddRoundedReliefBand(vertices, triangles, outerFront, innerFront);
        AddRoundedReliefBand(vertices, triangles, innerFront, innerBase);

        sterisRoundedReliefMesh = new Mesh
        {
            name = "SterisRoundedReliefMesh",
            hideFlags = HideFlags.DontSave
        };
        sterisRoundedReliefMesh.SetVertices(vertices);
        sterisRoundedReliefMesh.SetTriangles(triangles, 0);
        sterisRoundedReliefMesh.RecalculateNormals();
        sterisRoundedReliefMesh.RecalculateBounds();
        return sterisRoundedReliefMesh;
    }

    private static Vector3[] CreateRoundedRectangleLoop(
        float halfWidth,
        float halfHeight,
        float radius,
        float z,
        int cornerSegments)
    {
        float clampedRadius = Mathf.Clamp(radius, 0.001f, Mathf.Min(halfWidth, halfHeight));
        Vector2[] centers =
        {
            new Vector2(-halfWidth + clampedRadius, halfHeight - clampedRadius),
            new Vector2(halfWidth - clampedRadius, halfHeight - clampedRadius),
            new Vector2(halfWidth - clampedRadius, -halfHeight + clampedRadius),
            new Vector2(-halfWidth + clampedRadius, -halfHeight + clampedRadius)
        };
        float[] startAngles = { 180f, 90f, 0f, -90f };
        List<Vector3> points = new List<Vector3>(cornerSegments * 4 + 4);
        for (int corner = 0; corner < centers.Length; corner++)
        {
            for (int step = 0; step <= cornerSegments; step++)
            {
                float angle = (startAngles[corner] - 90f * step / cornerSegments) * Mathf.Deg2Rad;
                points.Add(new Vector3(
                    centers[corner].x + Mathf.Cos(angle) * clampedRadius,
                    centers[corner].y + Mathf.Sin(angle) * clampedRadius,
                    z));
            }
        }

        return points.ToArray();
    }

    private static void AddRoundedReliefBand(
        List<Vector3> vertices,
        List<int> triangles,
        Vector3[] outer,
        Vector3[] inner)
    {
        if (outer == null || inner == null || outer.Length != inner.Length || outer.Length < 3)
            return;

        int start = vertices.Count;
        vertices.AddRange(outer);
        vertices.AddRange(inner);
        int count = outer.Length;
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            int outerIndex = start + i;
            int outerNext = start + next;
            int innerIndex = start + count + i;
            int innerNext = start + count + next;

            triangles.Add(outerIndex);
            triangles.Add(outerNext);
            triangles.Add(innerNext);
            triangles.Add(outerIndex);
            triangles.Add(innerNext);
            triangles.Add(innerIndex);
        }
    }

    private static void EnsureSterisDynamicHeader(Transform frameRoot)
    {
        if (frameRoot == null)
            return;

        // TMP's Awake defers renderer initialization when its Resources-backed
        // settings asset has not been loaded yet. Load it before adding runtime
        // TMP components so assigning their font cannot call LoadFontAsset with
        // an uninitialized MeshRenderer.
        TMP_Settings.LoadDefaultSettings();

        Transform existing = frameRoot.Find("SterisDynamicHeaderCanvas");
        GameObject canvasObject = existing != null
            ? existing.gameObject
            : new GameObject("SterisDynamicHeaderCanvas", typeof(RectTransform), typeof(Canvas));

        canvasObject.SetActive(true);
        canvasObject.transform.SetParent(frameRoot, false);
        // Keep the runtime labels on the camera-facing side of the imported
        // Steris bezel. The negative local Z is the visible side for this frame.
        canvasObject.transform.localPosition = new Vector3(0f, SterisCanvasHeaderRootY, SterisCanvasHeaderRootDepth);
        // The Steris frame presents its camera-facing surface on local -Z.
        // World-space UI presents its front on local +Z, so flip the canvas
        // once to keep the dynamic header on the visible side of the bezel.
        canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // The frame faces local -Z. Flip X as well as rotating the canvas so
        // it faces the viewer without mirroring the text or the close button.
        canvasObject.transform.localScale = new Vector3(-0.00116f, 0.00116f, 0.00116f);
        canvasObject.transform.SetAsLastSibling();

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        if (canvas == null)
            canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.enabled = true;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 32767;
        canvas.planeDistance = 0.01f;
        Camera headerCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>(true);
        if (headerCamera != null)
            canvas.worldCamera = headerCamera;

        CanvasGroup canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = canvasObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        if (canvasRect != null)
        {
            SetSterisHeaderRect(canvasRect, Vector2.zero, new Vector2(1600f, 132f));
            // Setting the root RectTransform's anchoredPosition to zero also
            // resets localPosition.y. Reapply the bezel-top offset after layout.
            canvasRect.anchoredPosition = new Vector2(0f, SterisCanvasHeaderRootY);
        }

        GraphicRaycaster graphicRaycaster = canvasObject.GetComponent<GraphicRaycaster>();
        if (graphicRaycaster == null)
            graphicRaycaster = canvasObject.AddComponent<GraphicRaycaster>();
        graphicRaycaster.enabled = true;

        UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster trackedRaycaster =
            canvasObject.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        if (trackedRaycaster == null)
            trackedRaycaster = canvasObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        trackedRaycaster.enabled = true;

        Transform monitorRoot = frameRoot.parent != null ? frameRoot.parent : frameRoot;
        RemoveDuplicateSterisDynamicHeaders(monitorRoot, canvasObject.transform);

        EnsureSterisHeaderPanel(canvasObject.transform, "SterisHeaderPatch", new Vector2(0f, 0f), new Vector2(1540f, 118f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderPanel(canvasObject.transform, "SterisHeaderTopGlow", new Vector2(0f, 55f), new Vector2(1440f, 2f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderPanel(canvasObject.transform, "SterisHeaderCyanLine", new Vector2(0f, -57f), new Vector2(1480f, 2f), new Color32(20, 160, 216, 0));
        EnsureSterisHeaderPanel(canvasObject.transform, "SterisTitlePatch", new Vector2(0f, 0f), new Vector2(900f, 114f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderPanel(canvasObject.transform, "SterisInchesPatch", new Vector2(-650f, 0f), new Vector2(260f, 114f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderCloseButton(canvasObject.transform, "SterisCloseButton", new Vector2(715f, 0f), new Vector2(110f, 114f));

        TextMeshProUGUI inches = EnsureSterisHeaderText(canvasObject.transform, "InchesLabel", "43 in", SterisCanvasHeaderInchesFontSize, FontStyles.Bold, new Vector2(-650f, 0f), new Vector2(260f, 114f));
        inches.color = new Color32(0, 0, 0, 255);
        inches.fontSizeMax = SterisCanvasHeaderInchesMaxSize;
        inches.fontSizeMin = SterisCanvasHeaderInchesMinSize;
        inches.alignment = TextAlignmentOptions.Center;
        inches.margin = new Vector4(4f, 0f, 4f, 0f);
        ApplySterisHeaderTextDepth(inches, false);
        inches.transform.SetAsLastSibling();

        TextMeshProUGUI title = EnsureSterisHeaderText(canvasObject.transform, "MonitorTitle", InitialSterisMonitorTitle(frameRoot), SterisCanvasHeaderTitleFontSize, FontStyles.Bold, new Vector2(SterisCanvasHeaderTitleCenterX, 0f), new Vector2(900f, 114f));
        title.color = new Color32(0, 0, 0, 255);
        title.fontSizeMax = SterisCanvasHeaderTitleMaxSize;
        title.fontSizeMin = SterisCanvasHeaderTitleMinSize;
        title.margin = new Vector4(18f, 0f, 18f, 0f);
        ApplySterisHeaderTextDepth(title, true);
        title.transform.SetAsLastSibling();

    }

    internal static void EnsureSterisWorldHeader(Transform frameRoot, string titleValue, string inchesValue)
    {
        if (frameRoot == null)
            return;

        // Keep the runtime header on its world-space Canvas. Creating 3D TMP
        // meshes here can race TMP's resource initialization during scene load;
        // the Canvas labels already provide the same title, size and controls.
        EnsureSterisDynamicHeader(frameRoot);
        Transform legacyWorldHeader = frameRoot.Find("SterisDynamicWorldHeader");
        if (legacyWorldHeader != null)
            legacyWorldHeader.gameObject.SetActive(false);

        Transform canvas = frameRoot.Find("SterisDynamicHeaderCanvas");
        if (canvas == null)
            return;

        HxtendMonitorVoiceTarget target = frameRoot.GetComponentInParent<HxtendMonitorVoiceTarget>(true);
        int monitorIndex = target != null ? Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors) : 1;
        string resolvedTitle = string.IsNullOrWhiteSpace(titleValue)
            ? DefaultMonitorTitle(monitorIndex)
            : titleValue.Trim();
        string resolvedInches = string.IsNullOrWhiteSpace(inchesValue) ? "43 in" : inchesValue.Trim();

        SetSterisCanvasHeaderText(canvas, "InchesLabel", resolvedInches);
        SetSterisCanvasHeaderText(canvas, "MonitorTitle", resolvedTitle);
        SetSterisCanvasHeaderText(canvas, "CloseLabel", "X");
    }

    private static void SetSterisCanvasHeaderText(Transform canvas, string objectName, string value)
    {
        Transform label = canvas != null ? canvas.Find(objectName) : null;
        TMP_Text text = label != null ? label.GetComponent<TMP_Text>() : null;
        if (text == null)
            return;

        label.gameObject.SetActive(true);
        text.enabled = true;
        text.text = value ?? string.Empty;
    }

    private static bool ValidateSterisWorldHeader(Transform header, TextMeshPro inches, TextMeshPro title, TextMeshPro close)
    {
        if (header == null || !header.gameObject.activeSelf || inches == null || title == null || close == null)
            return false;

        return IsVisibleBlackWorldHeaderText(inches) &&
               IsVisibleBlackWorldHeaderText(title) &&
               IsVisibleBlackWorldHeaderText(close) &&
               string.Equals((close.text ?? string.Empty).Trim(), "X", System.StringComparison.Ordinal);
    }

    private static bool IsVisibleBlackWorldHeaderText(TextMeshPro text)
    {
        MeshRenderer renderer = text != null ? text.GetComponent<MeshRenderer>() : null;
        return text != null && text.gameObject.activeSelf && text.enabled &&
               renderer != null && renderer.enabled && text.color.a > 0.99f &&
               text.color.r < 0.01f && text.color.g < 0.01f && text.color.b < 0.01f &&
               !string.IsNullOrWhiteSpace(text.text);
    }

    private static TextMeshPro EnsureSterisWorldHeaderText(Transform parent, string name, string value, Vector3 localPosition, float fontSize, TextAlignmentOptions alignment, Vector2 size)
    {
        TMP_Settings.LoadDefaultSettings();
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        Transform existing = parent != null ? parent.Find(name) : null;
        TextMeshPro text = existing != null ? existing.GetComponent<TextMeshPro>() : null;
        if (text == null)
        {
            GameObject textObject = existing != null ? existing.gameObject : new GameObject(name);
            textObject.transform.SetParent(parent, false);
            text = textObject.AddComponent<TextMeshPro>();
        }

        if (font == null)
            font = text.font;
        if (font == null)
        {
            Debug.LogWarning("[Hxtend] TMP font asset is unavailable for " + name + "; the world-space label remains hidden.");
            text.enabled = false;
            text.gameObject.SetActive(false);
            return null;
        }

        text.font = font;

        text.transform.localPosition = localPosition;
        // The parent frame already presents its camera-facing side. Rotating
        // this child again mirrors every character ("43 in" became "ni 43").
        text.transform.localRotation = Quaternion.identity;
        text.transform.localScale = Vector3.one;
        text.fontSize = fontSize;
        text.fontSizeMax = fontSize;
        text.fontSizeMin = fontSize * 0.55f;
        text.enableAutoSizing = true;
        text.fontStyle = FontStyles.Normal;
        text.fontWeight = SterisHeaderFontWeight;
        text.alignment = alignment;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.color = new Color32(0, 0, 0, 255);
        text.raycastTarget = false;
        text.text = value ?? string.Empty;

        RectTransform rect = text.GetComponent<RectTransform>();
        if (rect != null)
        {
            SetSterisHeaderRect(rect, new Vector2(localPosition.x, localPosition.y), size);
        }

        MeshRenderer renderer = text.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.enabled = true;
            renderer.sortingOrder = 32767;
            renderer.sortingLayerName = "UI";
            Material material = renderer.material;
            if (material != null)
            {
                material.renderQueue = 3500;
                if (material.HasProperty("_ZTest"))
                    material.SetFloat("_ZTest", 8f);
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        text.gameObject.SetActive(true);
        return text;
    }

    private static void ConfigureSterisWorldHeaderText(TextMeshPro text, string value)
    {
        if (text == null)
            return;

        string resolvedValue = value ?? string.Empty;
        bool textChanged = !string.Equals(text.text, resolvedValue, System.StringComparison.Ordinal);
        text.text = resolvedValue;
        // The imported Steris bezel is light; keep every runtime header label
        // solid black so the size, dashboard title and close affordance remain
        // readable at every monitor scale.
        text.color = new Color32(0, 0, 0, 255);
        text.fontStyle = FontStyles.Normal;
        text.fontWeight = SterisHeaderFontWeight;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        // Keep the normal title at the large medical-header size while allowing
        // longer dashboard names to shrink just enough to stay inside the band.
        text.fontSizeMax = Mathf.Max(text.fontSize, 0.72f);
        text.fontSizeMin = Mathf.Max(0.28f, text.fontSizeMax * 0.55f);
        text.enableAutoSizing = true;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.raycastTarget = false;
        text.enabled = true;
        if (textChanged || text.textInfo == null || text.textInfo.characterCount == 0)
            text.ForceMeshUpdate(true, true);
        MeshRenderer renderer = text.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.enabled = true;
            renderer.sortingOrder = 32767;
            renderer.sortingLayerName = "UI";
        }
    }

    private static Image EnsureSterisHeaderPanel(Transform parent, string name, Vector2 position, Vector2 size, Color32 color)
    {
        Transform existing = parent != null ? parent.Find(name) : null;
        Image image = existing != null ? existing.GetComponent<Image>() : null;
        if (image == null)
            image = CreateSterisHeaderPanel(parent, name, position, size, color);

        RectTransform rect = image.GetComponent<RectTransform>();
        if (rect != null)
            SetSterisHeaderRect(rect, position, size);

        image.color = color;
        image.raycastTarget = false;
        image.gameObject.SetActive(true);
        return image;
    }

    private static Button EnsureSterisHeaderCloseButton(Transform parent, string name, Vector2 position, Vector2 size)
    {
        Transform existing = parent != null ? parent.Find(name) : null;
        Button button = existing != null ? existing.GetComponent<Button>() : null;
        if (button == null)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            button = buttonObject.GetComponent<Button>();
        }

        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null)
            SetSterisHeaderRect(rect, position, size);

        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = new Color32(255, 255, 255, 0);
            image.raycastTarget = true;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(255, 255, 255, 0);
        colors.highlightedColor = new Color32(196, 224, 235, 42);
        colors.pressedColor = new Color32(142, 191, 210, 86);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(255, 255, 255, 0);
        button.colors = colors;

        button.onClick.RemoveAllListeners();
        HxtendMonitorControls controls = parent != null ? parent.GetComponentInParent<HxtendMonitorControls>(true) : null;
        if (controls != null)
            button.onClick.AddListener(controls.Close);
        else
        {
            // The header can be rebuilt before the runtime monitor receives
            // its controls component. Resolve it at click time as a fallback
            // so the visible X is never a dead label.
            button.onClick.AddListener(() =>
            {
                HxtendMonitorControls lateControls = parent != null
                    ? parent.GetComponentInParent<HxtendMonitorControls>(true)
                    : null;
                if (lateControls != null)
                    lateControls.Close();
            });
        }

        TextMeshProUGUI closeText = EnsureSterisHeaderText(button.transform, "CloseLabel", "X", SterisCanvasHeaderCloseFontSize, FontStyles.Bold, Vector2.zero, size);
        closeText.text = "X";
        closeText.color = new Color32(0, 0, 0, 255);
        closeText.fontSizeMax = SterisCanvasHeaderCloseMaxSize;
        closeText.fontSizeMin = SterisCanvasHeaderCloseMinSize;
        ApplySterisHeaderTextDepth(closeText, false);
        closeText.raycastTarget = false;
        button.gameObject.SetActive(true);
        return button;
    }

    private static TextMeshProUGUI EnsureSterisHeaderText(Transform parent, string name, string value, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        Transform existing = parent != null ? parent.Find(name) : null;
        TextMeshProUGUI text = existing != null ? existing.GetComponent<TextMeshProUGUI>() : null;
        if (existing != null && text == null)
        {
            // Scene variants may contain a legacy 3D TMP label with the same
            // name. It cannot render correctly inside the world-space Canvas;
            // rename it so the canonical UGUI label can own the slot.
            existing.name = name + "_Legacy";
        }
        if (text == null)
            text = CreateSterisHeaderText(parent, name, value, fontSize, style, position, size);

        // Runtime-created TMP objects do not inherit the font assigned to the
        // scene canvases. Always provide the project font so the header cannot
        // collapse to an empty white strip on a standalone build.
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null)
            text.font = font;

        RectTransform rect = text.GetComponent<RectTransform>();
        if (rect != null)
            SetSterisHeaderRect(rect, position, size);

        if (string.IsNullOrWhiteSpace(text.text))
            text.text = value;

        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMax = fontSize;
        text.fontSizeMin = Mathf.Max(14f, fontSize * 0.62f);
        text.fontStyle = FontStyles.Normal;
        text.fontWeight = SterisHeaderFontWeight;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.margin = new Vector4(6f, 0f, 6f, 0f);
        text.raycastTarget = false;
        text.enabled = true;
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        NormalizeSterisHeaderTextRendering(text);
        text.gameObject.SetActive(true);
        return text;
    }

    private static void SetSterisHeaderRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void ApplySterisHeaderTextDepth(TMP_Text text, bool subtle)
    {
        if (text == null)
            return;

        Outline outline = text.GetComponent<Outline>();
        if (outline != null)
            outline.enabled = false;
    }

    internal static void NormalizeSterisHeaderTextRendering(TMP_Text text)
    {
        if (text == null)
            return;

        text.fontStyle = FontStyles.Normal;
        text.fontWeight = SterisHeaderFontWeight;

        TMP_FontAsset font = text.font != null ? text.font : TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        if (font != null)
        {
            text.font = font;
            if (font.material != null)
                text.fontSharedMaterial = font.material;
        }

        text.color = new Color32(0, 0, 0, 255);
        text.enabled = true;
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        bool missingGeometry = text.textInfo == null || text.textInfo.characterCount == 0;
        text.SetVerticesDirty();
        text.SetLayoutDirty();
        if (missingGeometry)
            text.ForceMeshUpdate(true, true);
    }

    private static Image CreateSterisHeaderPanel(Transform parent, string name, Vector2 position, Vector2 size, Color32 color)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = panel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateSterisHeaderText(Transform parent, string name, string value, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        TMP_Settings.LoadDefaultSettings();
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null)
            text.font = font;
        text.text = value;
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMax = fontSize;
        text.fontSizeMin = Mathf.Max(14f, fontSize * 0.62f);
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.margin = new Vector4(6f, 0f, 6f, 0f);
        text.raycastTarget = false;
        text.enabled = true;
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        textObject.SetActive(font != null);
        return text;
    }

    private static string InitialSterisMonitorTitle(Transform frameRoot)
    {
        HxtendMonitorVoiceTarget target = frameRoot != null ? frameRoot.GetComponentInParent<HxtendMonitorVoiceTarget>(true) : null;
        int index = target != null ? Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors) : 1;
        return jc_api.StoredDashboardMonitorTitle(index, DefaultMonitorTitle(index));
    }

    private static void RefreshSterisHeaderText(Transform monitorRoot, int monitorIndex, int inches, string titleOverride = null)
    {
        if (monitorRoot == null)
            return;

        RemoveObsoleteDashboardTitleCanvas(monitorRoot);
        Transform sterisFrameForCleanup = FindChildRecursive(monitorRoot, "SterisSurgicalFrame");
        if (sterisFrameForCleanup != null)
            RemoveObsoleteDashboardTitleCanvas(sterisFrameForCleanup);

        Transform header = sterisFrameForCleanup != null
            ? sterisFrameForCleanup.Find("SterisDynamicHeaderCanvas")
            : null;
        if (header == null)
            header = FindChildRecursive(monitorRoot, "SterisDynamicHeaderCanvas");
        if (header == null)
        {
            // Some scene instances contain the imported Steris bezel but not the
            // runtime header canvas. Create the canonical overlay here so the
            // dashboard title, size and close button never fall back to baked UI.
            if (sterisFrameForCleanup == null)
            {
                EnsureSterisFrame(monitorRoot);
                sterisFrameForCleanup = FindChildRecursive(monitorRoot, "SterisSurgicalFrame");
            }

            if (sterisFrameForCleanup != null)
            {
                EnsureSterisDynamicHeader(sterisFrameForCleanup);
                header = sterisFrameForCleanup.Find("SterisDynamicHeaderCanvas");
            }
        }
        if (header == null)
            return;

        // Normalize the canonical canvas on every refresh. Scene-authored
        // monitors can contain an older header that exists but is incomplete;
        // keeping this path idempotent guarantees the size, title and close
        // button are restored on every monitor, including newly added ones.
        if (sterisFrameForCleanup != null)
        {
            EnsureSterisDynamicHeader(sterisFrameForCleanup);
            header = sterisFrameForCleanup.Find("SterisDynamicHeaderCanvas");
            if (header == null)
                return;
        }

        if (sterisFrameForCleanup != null && header.parent != sterisFrameForCleanup)
            header.SetParent(sterisFrameForCleanup, false);

        RemoveDuplicateSterisDynamicHeaders(monitorRoot, header);
        header.gameObject.SetActive(true);
        header.localPosition = new Vector3(0f, SterisCanvasHeaderRootY, SterisCanvasHeaderRootDepth);
        header.localRotation = Quaternion.Euler(0f, 180f, 0f);
        header.localScale = new Vector3(-0.00116f, 0.00116f, 0.00116f);
        header.SetAsLastSibling();
        RectTransform headerRect = header.GetComponent<RectTransform>();
        if (headerRect != null)
        {
            SetSterisHeaderRect(headerRect, Vector2.zero, new Vector2(1600f, 132f));
            headerRect.anchoredPosition = new Vector2(0f, SterisCanvasHeaderRootY);
        }

        Canvas headerCanvas = header.GetComponent<Canvas>();
        if (headerCanvas != null)
        {
            headerCanvas.enabled = true;
            headerCanvas.renderMode = RenderMode.WorldSpace;
            headerCanvas.overrideSorting = true;
            headerCanvas.sortingOrder = 32767;
            Camera headerCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>(true);
            if (headerCamera != null)
                headerCanvas.worldCamera = headerCamera;
        }
        CanvasGroup canvasGroup = header.GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        string storedTitle = jc_api.StoredDashboardMonitorTitle(
            Mathf.Clamp(monitorIndex, 1, MaxMonitors),
            "");
        string title = !string.IsNullOrWhiteSpace(titleOverride)
            ? titleOverride.Trim()
            : !string.IsNullOrWhiteSpace(storedTitle)
                ? storedTitle.Trim()
                : DefaultMonitorTitle(monitorIndex);
        string inchText = Mathf.Clamp(inches, 43, 150) + " in";

        EnsureSterisHeaderPanel(header, "SterisTitlePatch", new Vector2(0f, 0f), new Vector2(900f, 114f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderPanel(header, "SterisInchesPatch", new Vector2(-650f, 0f), new Vector2(260f, 114f), new Color32(255, 255, 255, 0));
        EnsureSterisHeaderCloseButton(header, "SterisCloseButton", new Vector2(715f, 0f), new Vector2(110f, 114f));
        ClearSterisHeaderImages(header);
        Button closeButton = header.Find("SterisCloseButton") != null
            ? header.Find("SterisCloseButton").GetComponent<Button>()
            : null;
        if (closeButton != null)
        {
            Image closeImage = closeButton.GetComponent<Image>();
            if (closeImage != null)
                closeImage.raycastTarget = true;
            closeButton.interactable = true;
        }
        TextMeshProUGUI inchesLabel = EnsureSterisHeaderText(header, "InchesLabel", inchText, SterisCanvasHeaderInchesFontSize, FontStyles.Bold, new Vector2(-650f, 0f), new Vector2(260f, 114f));
        inchesLabel.text = inchText;
        inchesLabel.color = new Color32(0, 0, 0, 255);
        inchesLabel.alignment = TextAlignmentOptions.Center;
        inchesLabel.fontStyle = FontStyles.Bold;
        inchesLabel.margin = new Vector4(4f, 0f, 4f, 0f);
        TextMeshProUGUI titleLabel = EnsureSterisHeaderText(header, "MonitorTitle", title, SterisCanvasHeaderTitleFontSize, FontStyles.Bold, new Vector2(SterisCanvasHeaderTitleCenterX, 0f), new Vector2(900f, 114f));
        titleLabel.text = title;
        titleLabel.color = new Color32(0, 0, 0, 255);
        titleLabel.alignment = TextAlignmentOptions.Center;
        titleLabel.fontStyle = FontStyles.Bold;

        Transform canonicalTitleTransform = header.Find("MonitorTitle");
        Transform canonicalInchesTransform = header.Find("InchesLabel");
        Transform canonicalCloseTransform = null;
        Transform closeButtonTransform = header.Find("SterisCloseButton");
        if (closeButtonTransform != null)
            canonicalCloseTransform = closeButtonTransform.Find("CloseLabel");

        TMP_Text[] texts = header.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            string objectName = text.gameObject.name ?? string.Empty;
            if (!string.Equals(objectName, "CloseLabel", System.StringComparison.OrdinalIgnoreCase) &&
                string.Equals((text.text ?? string.Empty).Trim(), "X", System.StringComparison.OrdinalIgnoreCase) &&
                (IsInsideNamedAncestor(text.transform, "SterisCloseButton") || IsInsideNamedAncestor(text.transform, "CloseButton")))
            {
                text.gameObject.name = "CloseLabel";
                objectName = "CloseLabel";
            }

            bool isInches = canonicalInchesTransform != null && text.transform == canonicalInchesTransform;
            bool isTitle = canonicalTitleTransform != null && text.transform == canonicalTitleTransform;
            bool isClose = canonicalCloseTransform != null && text.transform == canonicalCloseTransform;

            if (!isInches && !isTitle && !isClose)
            {
                text.enabled = false;
                text.gameObject.SetActive(false);
                continue;
            }

            if (isInches)
            {
                text.text = inchText;
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisCanvasHeaderInchesFontSize;
                text.fontSizeMax = SterisCanvasHeaderInchesMaxSize;
                text.fontSizeMin = SterisCanvasHeaderInchesMinSize;
                text.enableAutoSizing = true;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.margin = new Vector4(4f, 0f, 4f, 0f);
                ApplySterisHeaderTextDepth(text, false);
                RectTransform rect = text.GetComponent<RectTransform>();
                if (rect != null)
                {
                    SetSterisHeaderRect(rect, new Vector2(-650f, 0f), new Vector2(260f, 114f));
                }
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
                continue;
            }

            if (isTitle)
            {
                text.text = title;
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisCanvasHeaderTitleFontSize;
                text.fontSizeMax = SterisCanvasHeaderTitleMaxSize;
                text.fontSizeMin = SterisCanvasHeaderTitleMinSize;
                text.enableAutoSizing = true;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.margin = new Vector4(18f, 0f, 18f, 0f);
                ApplySterisHeaderTextDepth(text, true);
                RectTransform rect = text.GetComponent<RectTransform>();
                if (rect != null)
                {
                    SetSterisHeaderRect(rect, new Vector2(SterisCanvasHeaderTitleCenterX, 0f), new Vector2(900f, 114f));
                }
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
                continue;
            }

            if (isClose)
            {
                text.text = "X";
                text.enabled = true;
                text.color = new Color32(0, 0, 0, 255);
                text.fontSize = SterisCanvasHeaderCloseFontSize;
                text.fontSizeMax = SterisCanvasHeaderCloseMaxSize;
                text.fontSizeMin = SterisCanvasHeaderCloseMinSize;
                text.enableAutoSizing = true;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                ApplySterisHeaderTextDepth(text, false);
                RectTransform rect = text.GetComponent<RectTransform>();
                if (rect != null)
                {
                SetSterisHeaderRect(rect, Vector2.zero, new Vector2(110f, 114f));
                }
                if (text.canvasRenderer != null)
                    text.canvasRenderer.SetAlpha(1f);
                text.transform.SetAsLastSibling();
                text.gameObject.SetActive(true);
            }
        }

        HideNonSterisHeaderLabels(monitorRoot);
        RestoreCanonicalSterisHeaderText(header, title, inchText);

        EnsureSterisWorldHeader(
            sterisFrameForCleanup != null ? sterisFrameForCleanup : monitorRoot,
            title,
            inchText);
    }

    private static void DisableTextGraphic(Transform textTransform)
    {
        if (textTransform == null)
            return;

        TMP_Text text = textTransform.GetComponent<TMP_Text>();
        if (text == null)
            text = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.enabled = false;
    }

    private static void RestoreCanonicalSterisHeaderText(Transform header, string title, string inchText)
    {
        if (header == null)
            return;

        header.gameObject.SetActive(true);
        Canvas canvas = header.GetComponent<Canvas>();
        if (canvas != null)
            canvas.enabled = true;

        Transform titleTransform = FindChildRecursive(header, "MonitorTitle");
        Transform inchesTransform = FindChildRecursive(header, "InchesLabel");
        Transform closeTransform = FindChildRecursive(header, "CloseLabel");
        RestoreHeaderText(titleTransform, title, TextAlignmentOptions.Center);
        RestoreHeaderText(inchesTransform, inchText, TextAlignmentOptions.Center);
        RestoreHeaderText(closeTransform, "X", TextAlignmentOptions.Center);
    }

    private static void RestoreHeaderText(Transform textTransform, string value, TextAlignmentOptions alignment)
    {
        if (textTransform == null)
            return;

        TMP_Text text = textTransform.GetComponent<TMP_Text>();
        if (text == null)
            text = textTransform.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
            return;

        textTransform.gameObject.SetActive(true);
        text.enabled = true;
        text.text = value ?? string.Empty;
        text.color = new Color32(0, 0, 0, 255);
        text.fontStyle = FontStyles.Bold;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null)
            text.font = font;
        bool isInches = string.Equals(textTransform.name, "InchesLabel", System.StringComparison.OrdinalIgnoreCase);
        bool isClose = string.Equals(textTransform.name, "CloseLabel", System.StringComparison.OrdinalIgnoreCase);
        text.fontSize = isInches
            ? SterisCanvasHeaderInchesFontSize
            : isClose ? SterisCanvasHeaderCloseFontSize : SterisCanvasHeaderTitleFontSize;
        text.fontSizeMax = isInches
            ? SterisCanvasHeaderInchesMaxSize
            : isClose ? SterisCanvasHeaderCloseMaxSize : SterisCanvasHeaderTitleMaxSize;
        text.fontSizeMin = isInches
            ? SterisCanvasHeaderInchesMinSize
            : isClose ? SterisCanvasHeaderCloseMinSize : SterisCanvasHeaderTitleMinSize;
        text.enableAutoSizing = true;
        text.margin = isInches || isClose
            ? new Vector4(4f, 0f, 4f, 0f)
            : new Vector4(18f, 0f, 18f, 0f);
        if (text.canvasRenderer != null)
            text.canvasRenderer.SetAlpha(1f);
        NormalizeSterisHeaderTextRendering(text);
        text.ForceMeshUpdate(true, true);
        text.gameObject.SetActive(true);
    }

    private static void ClearSterisHeaderImages(Transform header)
    {
        if (header == null)
            return;

        Image[] images = header.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null)
                continue;

            // The Steris frame texture is the only visible bezel. Any image inside
            // this dynamic canvas is a patch layer and must stay transparent.
            image.color = new Color32(255, 255, 255, 0);
            image.raycastTarget = false;
        }
    }

    private static void HideNonSterisHeaderLabels(Transform monitorRoot)
    {
        if (monitorRoot == null || FindChildRecursive(monitorRoot, "SterisDynamicHeaderCanvas") == null)
            return;

        Transform preferredHeaderFrame = FindChildRecursive(monitorRoot, "SterisSurgicalFrame");
        Transform preferredHeader = preferredHeaderFrame != null
            ? preferredHeaderFrame.Find("SterisDynamicHeaderCanvas")
            : null;
        if (preferredHeader == null)
            preferredHeader = FindChildRecursive(monitorRoot, "SterisDynamicHeaderCanvas");

        Transform canonicalTitleTransform = preferredHeader != null ? preferredHeader.Find("MonitorTitle") : null;
        Transform canonicalInchesTransform = preferredHeader != null ? preferredHeader.Find("InchesLabel") : null;
        Transform canonicalCloseTransform = null;
        Transform closeButtonTransform = preferredHeader != null ? preferredHeader.Find("SterisCloseButton") : null;
        if (closeButtonTransform != null)
            canonicalCloseTransform = closeButtonTransform.Find("CloseLabel");

        TMP_Text[] texts = monitorRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text == null)
                continue;

            string objectName = text.gameObject.name ?? string.Empty;
            if (IsInsideNamedAncestor(text.transform, "SterisDynamicWorldHeader"))
            {
                text.enabled = true;
                text.gameObject.SetActive(true);
                continue;
            }

            if (IsInsideNamedAncestor(text.transform, "SterisDynamicHeaderCanvas"))
            {
                if (string.Equals((text.text ?? string.Empty).Trim(), "X", System.StringComparison.OrdinalIgnoreCase) &&
                    (IsInsideNamedAncestor(text.transform, "SterisCloseButton") || IsInsideNamedAncestor(text.transform, "CloseButton")))
                {
                    text.gameObject.name = "CloseLabel";
                    objectName = "CloseLabel";
                }

                bool belongsToPreferredHeader = preferredHeader != null &&
                    (text.transform == preferredHeader || text.transform.IsChildOf(preferredHeader));
                bool canonical = belongsToPreferredHeader &&
                    ((canonicalTitleTransform != null && text.transform == canonicalTitleTransform) ||
                     (canonicalInchesTransform != null && text.transform == canonicalInchesTransform) ||
                     (canonicalCloseTransform != null && text.transform == canonicalCloseTransform));
                if (!canonical)
                {
                    text.enabled = false;
                    text.gameObject.SetActive(false);
                }
                continue;
            }

            if (IsInsideNamedAncestor(text.transform, "SterisLogoCanvas"))
                continue;

            text.enabled = false;
            text.gameObject.SetActive(false);
        }

        Transform[] descendants = monitorRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform child = descendants[i];
            bool inSterisHeader = IsInsideNamedAncestor(child, "SterisDynamicHeaderCanvas") ||
                string.Equals(child != null ? child.name : string.Empty, "SterisDynamicHeaderCanvas", System.StringComparison.OrdinalIgnoreCase);
            bool inPreferredHeader = child != null &&
                preferredHeader != null &&
                (child == preferredHeader || child.IsChildOf(preferredHeader));
            if (child == null ||
                child == monitorRoot ||
                (inSterisHeader && inPreferredHeader && IsCanonicalSterisHeaderObject(child)) ||
                string.Equals(child.name, "HxtendManipulationTitleSurface", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(child.name, "CloseButtonHandTarget", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsLegacyHeaderOverlayObject(child))
                child.gameObject.SetActive(false);
        }
    }

    private static bool IsLegacyHeaderOverlayObject(Transform child)
    {
        if (child == null)
            return false;

        string name = child.name ?? string.Empty;
        return name.StartsWith("DashboardMonitorTitle", System.StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("MonitorHeaderCanvas", System.StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("HeaderCanvas", System.StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("HeaderTitle", System.StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("CloseButtonCanvas", System.StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("DashboardMonitorTitle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("MonitorHeader", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("TitleBackground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("InchesBadge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("SizeBadge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("CloseButton", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               string.Equals(name, "MonitorTitleBackground", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "TitleBackground", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "HeaderCanvas", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "HeaderTitle", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "Header", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SizeBadge", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesBadge", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitleText", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitleLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitle", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorName", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesText", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesValue", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "CloseLabel", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "HeaderBackground", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "HeaderBar", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "TopHeader", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "HeaderRule", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "HeaderLeftAccent", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "HeaderRightAccent", System.StringComparison.OrdinalIgnoreCase) ||
	               string.Equals(name, "TopBezel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "TopAccent", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisTitlePatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisInchesPatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderPatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderTopGlow", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderCyanLine", System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCanonicalSterisHeaderObject(Transform child)
    {
        if (child == null)
            return false;

        string name = child.name ?? string.Empty;
        return string.Equals(name, "SterisDynamicHeaderCanvas", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "MonitorTitle", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "InchesLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "CloseLabel", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisCloseButton", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderPatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderTopGlow", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisHeaderCyanLine", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisTitlePatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "SterisInchesPatch", System.StringComparison.OrdinalIgnoreCase);
    }

    private static string DefaultMonitorTitle(int monitorIndex)
    {
        return "Monitor " + Mathf.Clamp(monitorIndex, 1, MaxMonitors);
    }

    private static void RemoveObsoleteDashboardTitleCanvas(Transform frameRoot)
    {
        if (frameRoot == null)
            return;

        List<Transform> obsoleteCanvases = new List<Transform>();
        CollectChildrenByNamePrefix(frameRoot, "DashboardMonitorTitleCanvas", obsoleteCanvases);
        CollectChildrenByNamePrefix(frameRoot, "DashboardMonitorTitle", obsoleteCanvases);
        CollectChildrenByNamePrefix(frameRoot, "MonitorHeaderCanvas", obsoleteCanvases);
        CollectChildrenByNamePrefix(frameRoot, "HeaderCanvas", obsoleteCanvases);
        CollectChildrenByNamePrefix(frameRoot, "HeaderTitle", obsoleteCanvases);
        CollectChildrenByNamePrefix(frameRoot, "CloseButtonCanvas", obsoleteCanvases);
        for (int i = 0; i < obsoleteCanvases.Count; i++)
        {
            Transform obsolete = obsoleteCanvases[i];
            if (obsolete == null)
                continue;

            obsolete.gameObject.SetActive(false);
            if (Application.isPlaying)
                Object.Destroy(obsolete.gameObject);
            else
                Object.DestroyImmediate(obsolete.gameObject);
        }
    }

    private static void RemoveDuplicateSterisDynamicHeaders(Transform frameRoot, Transform preferred)
    {
        if (frameRoot == null)
            return;

        List<Transform> headers = new List<Transform>();
        CollectChildrenByName(frameRoot, "SterisDynamicHeaderCanvas", headers);
        if (headers.Count <= 1)
            return;

        Transform keep = preferred;
        if (keep == null)
        {
            Transform sterisFrame = FindChildRecursive(frameRoot, "SterisSurgicalFrame");
            keep = sterisFrame != null ? sterisFrame.Find("SterisDynamicHeaderCanvas") : null;
        }

        if (keep == null)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (headers[i] != null)
                {
                    keep = headers[i];
                    break;
                }
            }
        }

        for (int i = 0; i < headers.Count; i++)
        {
            Transform header = headers[i];
            if (header == null || header == keep)
                continue;

            header.gameObject.SetActive(false);
            if (Application.isPlaying)
                Object.Destroy(header.gameObject);
            else
                Object.DestroyImmediate(header.gameObject);
        }
    }

    private static void HideLegacyHxtendFrame(Transform monitorRoot)
    {
        if (monitorRoot == null)
            return;

        string[] legacyFrameNames =
        {
            "TopHeader",
            "TopAccent",
            "HeaderRule",
            "HeaderLeftAccent",
            "HeaderRightAccent",
            "TopBezel",
            "BottomBezel",
            "LeftBezel",
            "RightBezel",
            "HeaderStatusLight",
            "HeaderCanvas",
            "Title",
            "TopLeftCorner_Horizontal",
            "TopLeftCorner_Vertical",
            "TopRightCorner_Horizontal",
            "TopRightCorner_Vertical",
            "BottomLeftCorner_Horizontal",
            "BottomLeftCorner_Vertical",
            "BottomRightCorner_Horizontal",
            "BottomRightCorner_Vertical",
            "MonitorHeaderCanvas",
            "MonitorTitleDragTarget",
            "InchesLabel",
            "MonitorTitle",
            "MonitorTitleText",
            "MonitorTitleLabel",
            "MonitorTitleBackground",
            "CloseButton",
            "CloseButtonHandTarget",
            "CloseButtonCanvas",
            "InchesDropdownButton",
            "InchesDropdownMenu",
            "SelectedIndicator",
            "VoiceSelectedIndicator",
            "VoiceSelectedText",
            "TitleBackground",
            "SizeBadge",
            "SterisReferenceTitleMask"
        };

        Transform sterisFrame = FindChildRecursive(monitorRoot, "SterisSurgicalFrame");
        Transform nativeStreamAnchor = monitorRoot.Find(monitorRoot.name + "_NativeStreamAnchor");
        Transform[] descendants = monitorRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform child = descendants[i];
            if (child == null || child == monitorRoot)
                continue;

            if (string.Equals(child.name, "HxtendManipulationTitleSurface", System.StringComparison.OrdinalIgnoreCase))
            {
                child.gameObject.SetActive(true);
                continue;
            }

            if (string.Equals(child.name, "CloseButtonHandTarget", System.StringComparison.OrdinalIgnoreCase))
            {
                child.gameObject.SetActive(true);
                continue;
            }

            if (child.name == "SterisDynamicHeaderCanvas" || IsInsideNamedAncestor(child, "SterisDynamicHeaderCanvas"))
                continue;

            if (sterisFrame != null && child.IsChildOf(sterisFrame))
            {
                if (IsLegacyFrameName(child.name, legacyFrameNames))
                    child.gameObject.SetActive(false);
                continue;
            }

            if (nativeStreamAnchor != null && child.IsChildOf(nativeStreamAnchor))
                continue;

            if (IsLegacyFrameName(child.name, legacyFrameNames))
            {
                child.gameObject.SetActive(false);
                continue;
            }

            if (child.GetComponent<TMP_Text>() != null || child.GetComponent<Button>() != null)
                child.gameObject.SetActive(false);
        }
    }

    private static bool IsInsideNamedAncestor(Transform child, string ancestorName)
    {
        if (child == null || string.IsNullOrWhiteSpace(ancestorName))
            return false;

        Transform current = child.parent;
        while (current != null)
        {
            if (string.Equals(current.name, ancestorName, System.StringComparison.OrdinalIgnoreCase))
                return true;

            current = current.parent;
        }

        return false;
    }

    private static bool IsLegacyFrameName(string objectName, string[] legacyFrameNames)
    {
        if (string.IsNullOrWhiteSpace(objectName) || legacyFrameNames == null)
            return false;

        for (int i = 0; i < legacyFrameNames.Length; i++)
        {
            if (objectName == legacyFrameNames[i])
                return true;
        }

        string lower = objectName.ToLowerInvariant();
        if (lower.Contains("monitortitle") ||
            lower.Contains("monitorheader") ||
            lower.Contains("headercanvas") ||
            lower.Contains("topheader") ||
            lower.Contains("top label") ||
            lower.Contains("toplabel") ||
            lower.Contains("incheslabel") ||
            lower.Contains("closebutton") ||
            lower.Contains("titledrag") ||
            lower.Contains("titlebackground") ||
            lower.Contains("sizebadge"))
        {
            return true;
        }

        return false;
    }

    private static void CreateSterisReferenceFrame(Transform parent, Texture texture)
    {
        DisableLegacyProceduralSterisShell(parent);

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "SterisReferenceFrameQuad";
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = new Vector3(0f, -0.006f, -0.095f);
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(SterisFrameVisualWidth, SterisFrameVisualHeight, 1f);

        Collider collider = quad.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        EnsureSterisReferenceFrameCutout(quad);

        Renderer renderer = quad.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = CreateRuntimeTextureMaterial("SterisReferenceFrameMaterial", texture);
            // Keep the bezel behind the world-space dynamic header. The old
            // queue drew the baked frame over the title, size and close mark.
            renderer.sharedMaterial.renderQueue = 3000;
            renderer.sortingOrder = 60;
        }

        Transform oldTitleMask = parent.Find("SterisReferenceTitleMask");
        if (oldTitleMask != null)
            oldTitleMask.gameObject.SetActive(false);
    }

    private static void DisableLegacyProceduralSterisShell(Transform parent)
    {
        if (parent == null)
            return;

        string[] legacyBars =
        {
            "OuterTopShell",
            "OuterBottomShell",
            "OuterLeftShell",
            "OuterRightShell",
            "InnerBottomLip",
            "BottomShadow",
            "LogoAccent",
            "SterisLogo",
            "SterisReliefFrame"
        };

        for (int i = 0; i < legacyBars.Length; i++)
        {
            Transform child = parent.Find(legacyBars[i]);
            if (child != null)
                child.gameObject.SetActive(false);
        }
    }

    private static void UpdateSterisReferenceFrame(Transform frameRoot)
    {
        if (frameRoot == null)
            return;

        Transform titleMask = frameRoot.Find("SterisReferenceTitleMask");
        if (titleMask != null)
            titleMask.gameObject.SetActive(false);

        Transform referenceQuad = frameRoot.Find("SterisReferenceFrameQuad");
        if (referenceQuad != null)
        {
            referenceQuad.gameObject.SetActive(true);
            referenceQuad.localPosition = new Vector3(0f, -0.006f, -0.095f);
            referenceQuad.localRotation = Quaternion.identity;
            referenceQuad.localScale = new Vector3(SterisFrameVisualWidth, SterisFrameVisualHeight, 1f);
            EnsureSterisReferenceFrameCutout(referenceQuad.gameObject);
            Renderer renderer = referenceQuad.GetComponent<Renderer>();
            Texture2D storedReferenceFrame = Resources.Load<Texture2D>(SterisFrameResource);
            Shader expectedShader = FindRuntimeTextureShader();
            if (renderer != null && storedReferenceFrame != null &&
                (renderer.sharedMaterial == null ||
                 renderer.sharedMaterial.mainTexture != storedReferenceFrame ||
                 renderer.sharedMaterial.shader != expectedShader))
            {
                renderer.sharedMaterial = CreateRuntimeTextureMaterial("SterisReferenceFrameMaterial_Runtime", storedReferenceFrame);
            }

            if (renderer != null && renderer.sharedMaterial != null)
            {
                renderer.enabled = true;
                renderer.sharedMaterial.renderQueue = 3000;
                renderer.sortingOrder = 60;
            }
        }
    }

    private static void EnsureSterisReferenceFrameCutout(GameObject frameObject)
    {
        if (frameObject == null)
            return;

        MeshFilter filter = frameObject.GetComponent<MeshFilter>();
        if (filter == null)
            filter = frameObject.AddComponent<MeshFilter>();

        filter.sharedMesh = GetSterisReferenceFrameCutoutMesh();

        Collider collider = frameObject.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        if (frameObject.GetComponent<MeshRenderer>() == null)
            frameObject.AddComponent<MeshRenderer>();
    }

    private static Mesh GetSterisReferenceFrameCutoutMesh()
    {
        if (sterisReferenceFrameCutoutMesh != null)
            return sterisReferenceFrameCutoutMesh;

        FrameCutoutRect[] cutouts =
        {
            new FrameCutoutRect(SterisFrameCutoutXMin, SterisFrameCutoutXMax, SterisFrameCutoutYMin, SterisFrameCutoutYMax)
        };

        List<float> xBounds = new List<float>(8) { -0.5f, 0.5f };
        List<float> yBounds = new List<float>(8) { -0.5f, 0.5f };
        for (int i = 0; i < cutouts.Length; i++)
            AddFrameCutoutBounds(xBounds, yBounds, cutouts[i]);

        RemoveDuplicateSortedBounds(xBounds);
        RemoveDuplicateSortedBounds(yBounds);

        List<Vector3> vertices = new List<Vector3>(64);
        List<Vector2> uvs = new List<Vector2>(64);
        List<int> triangles = new List<int>(96);

        for (int x = 0; x < xBounds.Count - 1; x++)
        {
            float xMin = xBounds[x];
            float xMax = xBounds[x + 1];
            if (xMax - xMin < 0.0001f)
                continue;

            for (int y = 0; y < yBounds.Count - 1; y++)
            {
                float yMin = yBounds[y];
                float yMax = yBounds[y + 1];
                if (yMax - yMin < 0.0001f)
                    continue;

                float centerX = (xMin + xMax) * 0.5f;
                float centerY = (yMin + yMax) * 0.5f;
                if (IsInsideAnyFrameCutout(cutouts, centerX, centerY))
                    continue;

                AddTexturedFrameRect(vertices, uvs, triangles, xMin, xMax, yMin, yMax);
            }
        }

        sterisReferenceFrameCutoutMesh = new Mesh
        {
            name = "SterisReferenceFrameCutoutMesh",
            hideFlags = HideFlags.DontSave
        };
        sterisReferenceFrameCutoutMesh.SetVertices(vertices);
        sterisReferenceFrameCutoutMesh.SetUVs(0, uvs);
        sterisReferenceFrameCutoutMesh.SetTriangles(triangles, 0);
        sterisReferenceFrameCutoutMesh.RecalculateNormals();
        sterisReferenceFrameCutoutMesh.RecalculateBounds();
        return sterisReferenceFrameCutoutMesh;
    }

    private readonly struct FrameCutoutRect
    {
        public readonly float XMin;
        public readonly float XMax;
        public readonly float YMin;
        public readonly float YMax;

        public FrameCutoutRect(float xMin, float xMax, float yMin, float yMax)
        {
            XMin = Mathf.Clamp(Mathf.Min(xMin, xMax), -0.5f, 0.5f);
            XMax = Mathf.Clamp(Mathf.Max(xMin, xMax), -0.5f, 0.5f);
            YMin = Mathf.Clamp(Mathf.Min(yMin, yMax), -0.5f, 0.5f);
            YMax = Mathf.Clamp(Mathf.Max(yMin, yMax), -0.5f, 0.5f);
        }

        public bool Contains(float x, float y)
        {
            return x > XMin && x < XMax && y > YMin && y < YMax;
        }
    }

    private static void AddFrameCutoutBounds(List<float> xBounds, List<float> yBounds, FrameCutoutRect cutout)
    {
        xBounds.Add(cutout.XMin);
        xBounds.Add(cutout.XMax);
        yBounds.Add(cutout.YMin);
        yBounds.Add(cutout.YMax);
    }

    private static void RemoveDuplicateSortedBounds(List<float> values)
    {
        if (values == null || values.Count <= 1)
            return;

        values.Sort();
        for (int i = values.Count - 1; i > 0; i--)
        {
            if (Mathf.Abs(values[i] - values[i - 1]) < 0.0001f)
                values.RemoveAt(i);
        }
    }

    private static bool IsInsideAnyFrameCutout(FrameCutoutRect[] cutouts, float x, float y)
    {
        if (cutouts == null)
            return false;

        for (int i = 0; i < cutouts.Length; i++)
        {
            if (cutouts[i].Contains(x, y))
                return true;
        }

        return false;
    }

    private static void AddTexturedFrameRect(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, float xMin, float xMax, float yMin, float yMax)
    {
        int start = vertices.Count;
        vertices.Add(new Vector3(xMin, yMin, 0f));
        vertices.Add(new Vector3(xMax, yMin, 0f));
        vertices.Add(new Vector3(xMin, yMax, 0f));
        vertices.Add(new Vector3(xMax, yMax, 0f));

        uvs.Add(new Vector2(xMin + 0.5f, yMin + 0.5f));
        uvs.Add(new Vector2(xMax + 0.5f, yMin + 0.5f));
        uvs.Add(new Vector2(xMin + 0.5f, yMax + 0.5f));
        uvs.Add(new Vector2(xMax + 0.5f, yMax + 0.5f));

        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start + 3);
        triangles.Add(start + 1);
    }

    private static void CreateSterisLogo(Transform parent)
    {
        GameObject canvasObject = new GameObject("SterisLogoCanvas");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, -0.596f, -0.118f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * 0.00105f;

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(520f, 80f);

        TextMeshProUGUI logo = CreateRadarText(canvasObject.transform, "SterisLogoText", "STERIS", 44f, FontStyles.Normal);
        logo.alignment = TextAlignmentOptions.Center;
        logo.color = new Color32(45, 45, 45, 255);
        RectTransform logoRect = logo.rectTransform;
        logoRect.anchoredPosition = new Vector2(48f, 0f);
        logoRect.sizeDelta = new Vector2(330f, 72f);

        for (int i = 0; i < 5; i++)
        {
            GameObject line = new GameObject("SterisWave" + (i + 1), typeof(RectTransform), typeof(Image));
            line.transform.SetParent(canvasObject.transform, false);
            RectTransform rect = line.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(-125f, 20f - i * 8f);
            rect.sizeDelta = new Vector2(54f, 4f);
            line.GetComponent<Image>().color = new Color32(77, 144, 190, 235);
        }
    }

    private static void CreateBar(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localRotation = Quaternion.identity;
        bar.transform.localScale = localScale;

        Collider collider = bar.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        Renderer renderer = bar.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    private static void CreateReliefBar(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localRotation = Quaternion.identity;
        bar.transform.localScale = localScale;

        Collider collider = bar.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        Renderer renderer = bar.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.enabled = true;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.sortingOrder = 70;
        }
    }

    private static Material CreateReliefMaterial(string name, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Standard") ??
                        Shader.Find("Universal Render Pipeline/Lit") ??
                        Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Color");
        Material material = new Material(shader)
        {
            name = name,
            color = color,
            hideFlags = HideFlags.DontSave
        };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);

        return material;
    }

    private static Material CreateRuntimeMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Color") ??
                        Shader.Find("Standard");
        Material material = new Material(shader)
        {
            name = name,
            color = color,
            hideFlags = HideFlags.DontSave
        };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        return material;
    }

    private static Material CreateRuntimeTextureMaterial(string name, Texture texture)
    {
        Shader shader = FindRuntimeTextureShader();
        Material material = new Material(shader)
        {
            name = name,
            mainTexture = texture,
            hideFlags = HideFlags.DontSave
        };

        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0f);
        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend"))
            material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_ZWrite"))
            material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_AlphaClip"))
            material.SetFloat("_AlphaClip", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3000;

        return material;
    }

    private static Shader FindRuntimeTextureShader()
    {
        // The project is currently using the built-in renderer. Selecting an
        // URP shader first makes Unity render the saved Steris PNG magenta in
        // that pipeline. Keep the choice aligned with the active renderer.
        if (GraphicsSettings.currentRenderPipeline != null)
        {
            return Shader.Find("Universal Render Pipeline/Unlit") ??
                   Shader.Find("Unlit/Transparent") ??
                   Shader.Find("Unlit/Texture") ??
                   Shader.Find("Standard");
        }

        return Shader.Find("Unlit/Transparent") ??
               Shader.Find("Unlit/Texture") ??
               Shader.Find("Universal Render Pipeline/Unlit") ??
               Shader.Find("Standard");
    }

    private void EnsureRadar()
    {
        if (radarRoot != null)
        {
            if (!radarRoot.activeSelf)
                radarRoot.SetActive(true);
            NormalizeExistingRadar();
            return;
        }

        radarRoot = new GameObject("HxtendMonitorRadarPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image), typeof(Outline));
        radarCanvas = radarRoot.GetComponent<Canvas>();
        radarCanvas.renderMode = RenderMode.WorldSpace;
        radarCanvas.sortingOrder = 80;
        FindCameraIfNeeded();
        if (cachedCamera != null)
            radarCanvas.worldCamera = cachedCamera;

        CanvasScaler radarScaler = radarRoot.GetComponent<CanvasScaler>();
        radarScaler.dynamicPixelsPerUnit = 12f;

        RectTransform rootRect = radarRoot.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(960f, 532f);

        Image background = radarRoot.GetComponent<Image>();
        background.color = new Color32(2, 18, 31, 255);
        background.raycastTarget = false;

        Outline outline = radarRoot.GetComponent<Outline>();
        outline.effectColor = new Color32(65, 224, 255, 245);
        outline.effectDistance = new Vector2(3f, -3f);

        radarContent = new GameObject("RadarContent", typeof(RectTransform)).GetComponent<RectTransform>();
        radarContent.SetParent(radarRoot.transform, false);
        radarContent.anchorMin = Vector2.zero;
        radarContent.anchorMax = Vector2.one;
        radarContent.offsetMin = new Vector2(24f, 24f);
        radarContent.offsetMax = new Vector2(-24f, -24f);

        CreateRadarFrameChrome();
        CreateRadarGrid();
        CreateRadarArcGuides();

        radarCone = new GameObject("XrealFovCone", typeof(RectTransform), typeof(CanvasRenderer), typeof(HxtendRadarConeGraphic)).GetComponent<HxtendRadarConeGraphic>();
        radarCone.transform.SetParent(radarContent, false);
        RectTransform coneRect = radarCone.rectTransform;
        coneRect.anchorMin = Vector2.zero;
        coneRect.anchorMax = Vector2.one;
        coneRect.offsetMin = Vector2.zero;
        coneRect.offsetMax = Vector2.zero;
        radarCone.color = new Color32(24, 178, 255, 88);
        radarCone.raycastTarget = false;
        radarYawReferenceCaptured = false;

        radarTitle = CreateRadarText(radarContent, "RadarTitle", "Spatial Monitor", 18f, FontStyles.Bold);
        radarTitle.color = new Color32(227, 249, 255, 255);
        radarTitle.fontSize = 24f;
        radarTitle.rectTransform.anchoredPosition = new Vector2(0f, 210f);

        CreateMainCameraMarker();
        EnsureCanvasRenderersForGraphics(radarRoot);
    }

    private void NormalizeExistingRadar()
    {
        if (radarRoot == null)
            return;

        EnsureCanvasRenderersForGraphics(radarRoot);

        RectTransform radarRect = radarRoot.GetComponent<RectTransform>();
        if (radarRect != null)
            radarRect.sizeDelta = new Vector2(960f, 532f);

        if (radarCanvas == null)
            radarCanvas = radarRoot.GetComponent<Canvas>();
        if (radarCanvas != null)
        {
            radarCanvas.renderMode = RenderMode.WorldSpace;
            radarCanvas.sortingOrder = 80;
            FindCameraIfNeeded();
            if (cachedCamera != null)
                radarCanvas.worldCamera = cachedCamera;
        }

        CanvasScaler existingScaler = radarRoot.GetComponent<CanvasScaler>();
        if (existingScaler != null)
            existingScaler.dynamicPixelsPerUnit = 12f;

        Image radarBackground = radarRoot.GetComponent<Image>();
        if (radarBackground != null)
        {
            radarBackground.color = new Color32(2, 18, 31, 255);
            radarBackground.raycastTarget = false;
        }

        if (radarContent == null)
        {
            Transform content = radarRoot.transform.Find("RadarContent");
            radarContent = content != null ? content.GetComponent<RectTransform>() : null;
        }

        if (radarCone == null && radarContent != null)
            radarCone = radarContent.GetComponentInChildren<HxtendRadarConeGraphic>(true);

        if (radarCone != null)
        {
            if (radarCone.GetComponent<CanvasRenderer>() == null)
                radarCone.gameObject.AddComponent<CanvasRenderer>();

            radarCone.gameObject.SetActive(true);
            radarCone.color = new Color32(24, 178, 255, 88);
            radarCone.raycastTarget = false;
        }

        if (radarTitle == null && radarContent != null)
        {
            Transform titleTransform = radarContent.Find("RadarTitle");
            radarTitle = titleTransform != null ? titleTransform.GetComponent<TextMeshProUGUI>() : null;
        }

        if (radarTitle != null)
        {
            radarTitle.text = "Spatial Monitor";
            radarTitle.color = new Color32(227, 249, 255, 255);
            radarTitle.fontSize = 24f;
            radarTitle.rectTransform.anchoredPosition = new Vector2(0f, 210f);
        }

        NormalizeRadarLineDensity();

        TMP_Text[] labels = radarRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null)
                continue;

            string text = label.text == null ? string.Empty : label.text.Trim();
            if (text.Equals("XR MONITOR RADAR", System.StringComparison.OrdinalIgnoreCase) ||
                text.Equals("FOV 52°", System.StringComparison.OrdinalIgnoreCase) ||
                text.Equals("FOV 52", System.StringComparison.OrdinalIgnoreCase) ||
                text.Equals("XR", System.StringComparison.OrdinalIgnoreCase) ||
                text.Equals("MAIN CAMERA", System.StringComparison.OrdinalIgnoreCase) ||
                text.Equals("Main Camera", System.StringComparison.OrdinalIgnoreCase))
            {
                if (label.name == "RadarTitle")
                    label.text = "Spatial Monitor";
                else
                    label.gameObject.SetActive(false);
            }
        }
    }

    private static void EnsureCanvasRenderersForGraphics(GameObject root)
    {
        if (root == null)
            return;

        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic != null && graphic.GetComponent<CanvasRenderer>() == null)
                graphic.gameObject.AddComponent<CanvasRenderer>();
        }
    }

    private void CreateRadarGrid()
    {
        for (int x = -2; x <= 2; x++)
            CreateRadarLine("RadarMinimalVertical" + x, new Vector2(x * 132f, 8f), new Vector2(1f, 276f), new Color32(74, 180, 220, 30));

        for (int y = -1; y <= 1; y++)
            CreateRadarLine("RadarMinimalHorizontal" + y, new Vector2(0f, -70f + y * 72f), new Vector2(650f, 1f), new Color32(74, 180, 220, 30));

        CreateRadarLine("CenterLine", new Vector2(0f, 8f), new Vector2(2f, 342f), new Color32(118, 237, 255, 118));
        CreateRadarLine("HorizonLine", new Vector2(0f, -98f), new Vector2(700f, 1.8f), new Color32(118, 237, 255, 86));
        

        CreateRadarAngleLabel("-60°", new Vector2(-330f, 88f));
        CreateRadarAngleLabel("-30°", new Vector2(-172f, 160f));
        CreateRadarAngleLabel("0°", new Vector2(0f, 176f));
        CreateRadarAngleLabel("30°", new Vector2(172f, 160f));
        CreateRadarAngleLabel("60°", new Vector2(330f, 88f));
        CreateRadarSideLabel("LEFT", new Vector2(-392f, 4f), 90f);
        CreateRadarSideLabel("RIGHT", new Vector2(392f, 4f), -90f);
    }

    private void CreateRadarArcGuides()
    {
        CreateRadarArc("OuterMonitorArcGlow", 374f, 48, new Color32(0, 136, 255, 40), 5.2f);
        CreateRadarArc("OuterMonitorArc", 368f, 48, new Color32(42, 201, 255, 218), 2.4f);
        CreateRadarArc("MiddleMonitorArc", 286f, 42, new Color32(42, 201, 255, 126), 1.8f);
        CreateRadarArc("InnerMonitorArc", 204f, 34, new Color32(42, 201, 255, 78), 1.35f);
        CreateRadarLine("FovLeftEdge", new Vector2(-120f, -50f), new Vector2(2f, 340f), new Color32(88, 227, 255, 152), -26f);
        CreateRadarLine("FovRightEdge", new Vector2(120f, -50f), new Vector2(2f, 340f), new Color32(88, 227, 255, 152), 26f);
    }

    private void CreateRadarFrameChrome()
    {
        CreateRadarLine("RadarTopRule", new Vector2(0f, 216f), new Vector2(790f, 2.4f), new Color32(72, 225, 255, 188));
        CreateRadarLine("RadarBottomRule", new Vector2(0f, -214f), new Vector2(790f, 2.2f), new Color32(50, 202, 244, 132));
        CreateRadarLine("RadarTitleGlow", new Vector2(0f, 178f), new Vector2(292f, 17f), new Color32(24, 158, 226, 42));
        CreateRadarLine("RadarLeftTopCorner", new Vector2(-368f, 198f), new Vector2(108f, 2.3f), new Color32(100, 237, 255, 166));
        CreateRadarLine("RadarRightTopCorner", new Vector2(368f, 198f), new Vector2(108f, 2.3f), new Color32(100, 237, 255, 166));
        CreateRadarLine("RadarLeftBottomCorner", new Vector2(-368f, -198f), new Vector2(108f, 2.3f), new Color32(100, 237, 255, 118));
        CreateRadarLine("RadarRightBottomCorner", new Vector2(368f, -198f), new Vector2(108f, 2.3f), new Color32(100, 237, 255, 118));
    }

    private void CreateRadarArc(string name, float radius, int segments, Color32 color, float thickness)
    {
        Vector2 origin = new Vector2(0f, -184f);
        float start = -72f;
        float end = 72f;
        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.Lerp(start, end, i / (float)segments) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(start, end, (i + 1) / (float)segments) * Mathf.Deg2Rad;
            Vector2 p0 = origin + new Vector2(Mathf.Sin(a0) * radius, Mathf.Cos(a0) * radius);
            Vector2 p1 = origin + new Vector2(Mathf.Sin(a1) * radius, Mathf.Cos(a1) * radius);
            Vector2 mid = (p0 + p1) * 0.5f;
            float length = Vector2.Distance(p0, p1);
            float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
            CreateRadarLine(name + i, mid, new Vector2(length, thickness), color, angle);
        }
    }

    private void CreateRadarAngleLabel(string value, Vector2 position)
    {
        TextMeshProUGUI label = CreateRadarText(radarContent, "RadarAngle" + value, value, 13f, FontStyles.Bold);
        label.color = new Color32(214, 245, 255, 235);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = new Vector2(72f, 28f);
    }

    private void CreateRadarSideLabel(string value, Vector2 position, float rotation)
    {
        TextMeshProUGUI label = CreateRadarText(radarContent, "RadarSide" + value, value, 11f, FontStyles.Bold);
        label.color = new Color32(122, 234, 255, 214);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = new Vector2(86f, 24f);
        label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }

    private void NormalizeRadarLineDensity()
    {
        if (radarContent == null)
            return;

        Transform[] children = radarContent.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child == radarContent)
                continue;

            string name = child.name ?? string.Empty;
            if (name.StartsWith("GridVertical", System.StringComparison.Ordinal) ||
                name.StartsWith("GridHorizontal", System.StringComparison.Ordinal) ||
                name.StartsWith("Perspective", System.StringComparison.Ordinal) ||
                name.StartsWith("NearReferenceArc", System.StringComparison.Ordinal) ||
                name == "FovLeftGlow" || name == "FovRightGlow" ||
                name == "RadarLeftDepth" || name == "RadarRightDepth")
            {
                child.gameObject.SetActive(false);
            }
        }

        for (int x = -2; x <= 2; x++)
        {
            RectTransform line = EnsureRadarLine("RadarMinimalVertical" + x);
            line.anchoredPosition = new Vector2(x * 132f, 8f);
            line.sizeDelta = new Vector2(1f, 276f);
            line.gameObject.SetActive(true);
            line.GetComponent<Image>().color = new Color32(74, 180, 220, 30);
        }

        for (int y = -1; y <= 1; y++)
        {
            RectTransform line = EnsureRadarLine("RadarMinimalHorizontal" + y);
            line.anchoredPosition = new Vector2(0f, -70f + y * 72f);
            line.sizeDelta = new Vector2(650f, 1f);
            line.gameObject.SetActive(true);
            line.GetComponent<Image>().color = new Color32(74, 180, 220, 30);
        }
    }

    private RectTransform EnsureRadarLine(string name)
    {
        Transform existing = radarContent != null ? radarContent.Find(name) : null;
        RectTransform rect = existing as RectTransform;
        if (rect != null)
            return rect;

        return CreateRadarLine(name, Vector2.zero, Vector2.one, new Color32(74, 180, 220, 30));
    }

    private RectTransform CreateRadarLine(string name, Vector2 position, Vector2 size, Color32 color)
    {
        return CreateRadarLine(name, position, size, color, 0f);
    }

    private RectTransform CreateRadarLine(string name, Vector2 position, Vector2 size, Color32 color, float zRotation)
    {
        GameObject line = new GameObject(name, typeof(RectTransform), typeof(Image));
        line.transform.SetParent(radarContent, false);
        RectTransform rect = line.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, zRotation);
        line.GetComponent<Image>().color = color;
        return rect;
    }

    private void CreateMainCameraMarker()
    {
        GameObject marker = new GameObject("UserPositionMarker", typeof(RectTransform));
        marker.transform.SetParent(radarContent, false);
        RectTransform rect = marker.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(0f, -186f);
        rect.sizeDelta = new Vector2(150f, 94f);
        radarGlassesMarker = rect;

        GameObject halo = new GameObject("UserPositionHalo", typeof(RectTransform), typeof(Image), typeof(Outline));
        halo.transform.SetParent(marker.transform, false);
        RectTransform haloRect = halo.GetComponent<RectTransform>();
        haloRect.anchoredPosition = new Vector2(0f, 22f);
        haloRect.sizeDelta = new Vector2(72f, 72f);
        halo.GetComponent<Image>().color = new Color32(2, 34, 49, 238);
        Outline haloOutline = halo.GetComponent<Outline>();
        haloOutline.effectColor = new Color32(90, 235, 255, 230);
        haloOutline.effectDistance = new Vector2(2f, -2f);

        GameObject photoObject = new GameObject("UserProfilePhoto", typeof(RectTransform), typeof(RawImage));
        photoObject.transform.SetParent(halo.transform, false);
        radarUserPhoto = photoObject.GetComponent<RawImage>();
        radarUserPhoto.color = new Color32(135, 232, 247, 245);
        RectTransform photoRect = radarUserPhoto.rectTransform;
        photoRect.anchoredPosition = Vector2.zero;
        photoRect.sizeDelta = new Vector2(58f, 58f);

        TextMeshProUGUI label = CreateRadarText(marker.transform, "UserPositionLabel", "USER POSITION", 15f, FontStyles.Bold);
        label.color = new Color32(166, 247, 255, 255);
        label.rectTransform.anchoredPosition = new Vector2(0f, -34f);
        label.rectTransform.sizeDelta = new Vector2(190f, 30f);

        StartRadarProfilePhotoRefresh();
    }

    private static void CreateGlassesPart(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject part = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        part.transform.SetParent(parent, false);
        RectTransform rect = part.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = part.GetComponent<Image>();
        image.color = new Color32(138, 210, 220, 238);
        Outline outline = part.GetComponent<Outline>();
        outline.effectColor = new Color32(68, 224, 255, 240);
        outline.effectDistance = new Vector2(1.4f, -1.4f);
    }

    private void UpdateRadarPose()
    {
        if (radarRoot == null)
            return;

        FindCameraIfNeeded();
        FindMenuBarIfNeeded();

        Transform anchor = cachedMenuBar != null ? cachedMenuBar.transform : (cachedCamera != null ? cachedCamera.transform : null);
        if (anchor == null)
            return;

        // The radar is a world-space panel. Capture its relationship to the
        // menu once; recomputing it from the head pose every frame makes the
        // whole panel follow head movement instead of staying below the menu.
        if (!radarPoseLocked)
        {
            radarRoot.transform.rotation = anchor.rotation;

            if (cachedMenuBar != null)
            {
                RectTransform radarRect = radarRoot.GetComponent<RectTransform>();
                RectTransform menuRect = cachedMenuBar.GetComponent<RectTransform>();
                float radarHalfHeight = ((radarRect != null && radarRect.sizeDelta.y > 0f) ? radarRect.sizeDelta.y : 508f) * RadarScale * 0.5f;
                float radarHalfWidth = ((radarRect != null && radarRect.sizeDelta.x > 0f) ? radarRect.sizeDelta.x : 920f) * RadarScale * 0.5f;
                float menuHalfHeight = ((menuRect != null && menuRect.sizeDelta.y > 0f) ? menuRect.sizeDelta.y : 154f) *
                    Mathf.Max(0.0005f, Mathf.Abs(cachedMenuBar.transform.lossyScale.y)) * 0.5f;
                float verticalOffset = Mathf.Max(0.36f, radarHalfHeight + menuHalfHeight + 0.075f);
                cachedProcessorPanel = FindActiveProcessorPanel();

                Transform processorPanel = cachedProcessorPanel;
                float radarSideOffset = 0f;
                if (processorPanel != null && !IsVisibleProcessorPanel(processorPanel))
                {
                    cachedProcessorPanel = null;
                    processorPanel = null;
                }

                if (processorPanel != null)
                {
                    // Balance the radar and processor panel around the menu bar
                    // while keeping both panels slightly farther in depth.
                    float processorHalfWidth = EstimateWorldHalfWidth(
                        processorPanel,
                        cachedMenuBar.transform.right,
                        0.31f);
                    radarSideOffset = -(processorHalfWidth + AuxiliaryPanelGap * 0.5f);
                    Vector3 processorPosition =
                        cachedMenuBar.transform.position -
                        cachedMenuBar.transform.up * verticalOffset +
                        cachedMenuBar.transform.right * (radarHalfWidth + AuxiliaryPanelGap * 0.5f) +
                        cachedMenuBar.transform.forward * AuxiliaryPanelDepthOffset;
                    PositionProcessorPanel(processorPanel, processorPosition, cachedMenuBar.transform.rotation);
                }

                radarRoot.transform.position =
                    cachedMenuBar.transform.position -
                    cachedMenuBar.transform.up * verticalOffset +
                    cachedMenuBar.transform.right * radarSideOffset +
                    cachedMenuBar.transform.forward * RadarDepthOffset;
            }
            else
            {
                radarRoot.transform.position =
                    cachedCamera.transform.position +
                    cachedCamera.transform.forward * 1.82f -
                    cachedCamera.transform.up * 0.52f;
            }

            radarPoseLocked = true;
        }

        UpdateRadarFovConePose();
        radarRoot.transform.localScale = Vector3.one * RadarScale;
    }

    private static Transform FindActiveProcessorPanel()
    {
        Transform[] transforms = FindObjectsOfType<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];
            if (candidate == null || !candidate.gameObject.activeInHierarchy)
                continue;

            string name = candidate.gameObject.name ?? string.Empty;
            HxtendProcessorHandMenu menu = candidate.GetComponentInParent<HxtendProcessorHandMenu>(true);
            if (string.Equals(name, "EyeMaxProcessorPanel", System.StringComparison.OrdinalIgnoreCase) &&
                menu != null &&
                menu.gameObject.activeInHierarchy &&
                candidate.parent == menu.transform &&
                menu.ShouldShowEyeMaxPanel &&
                IsVisibleProcessorPanel(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsVisibleProcessorPanel(Transform panel)
    {
        if (panel == null || !panel.gameObject.activeInHierarchy)
            return false;

        CanvasGroup group = panel.GetComponent<CanvasGroup>();
        if (group != null && group.alpha <= 0.02f)
            return false;

        Graphic[] graphics = panel.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic != null && graphic.enabled && graphic.gameObject.activeInHierarchy && graphic.color.a > 0.02f)
                return true;
        }

        Renderer[] renderers = panel.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
                return true;
        }

        return false;
    }

    private static float EstimateWorldHalfWidth(Transform transform, Vector3 axis, float fallback)
    {
        if (transform == null)
            return fallback;

        if (axis.sqrMagnitude < 0.0001f)
            axis = Vector3.right;
        axis.Normalize();

        RectTransform rect = transform as RectTransform;
        if (rect != null)
        {
            float width = rect.rect.width > 0f ? rect.rect.width : 620f;
            float height = rect.rect.height > 0f ? rect.rect.height : 385f;
            float worldWidth = width * Mathf.Abs(rect.lossyScale.x);
            float worldHeight = height * Mathf.Abs(rect.lossyScale.y);
            float projectedHalfWidth =
                (Mathf.Abs(Vector3.Dot(rect.right.normalized, axis)) * worldWidth +
                 Mathf.Abs(Vector3.Dot(rect.up.normalized, axis)) * worldHeight) * 0.5f;
            return Mathf.Max(0.22f, projectedHalfWidth);
        }

        Renderer[] renderers = transform.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (!hasBounds)
            return fallback;

        float projectedBoundsExtent =
            Mathf.Abs(axis.x) * bounds.extents.x +
            Mathf.Abs(axis.y) * bounds.extents.y +
            Mathf.Abs(axis.z) * bounds.extents.z;
        return Mathf.Max(0.22f, projectedBoundsExtent);
    }

    private static void PositionProcessorPanel(Transform panel, Vector3 position, Quaternion rotation)
    {
        if (panel == null)
            return;

        panel.position = position;
        panel.rotation = rotation;
    }

    private void UpdateRadarFovConePose()
    {
        if (radarCone == null || cachedCamera == null)
            return;

        if (!radarYawReferenceCaptured)
        {
            radarYawReference = cachedCamera.transform.eulerAngles.y;
            radarYawReferenceCaptured = true;
        }

        float yawDelta = Mathf.Clamp(Mathf.DeltaAngle(radarYawReference, cachedCamera.transform.eulerAngles.y), -72f, 72f);
        radarCone.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -yawDelta);
    }

    private void UpdateRadarMonitors()
    {
        if (radarContent == null)
            return;

        // Radar motion remains fluid at 30 Hz while avoiding a full canvas
        // rebuild and transform pass on every render frame.
        if (Time.unscaledTime < nextRadarVisualUpdateAt)
            return;
        nextRadarVisualUpdateAt = Time.unscaledTime + 0.033f;

        FindCameraIfNeeded();
        if (cachedCamera == null)
            return;

        if (radarTargetsCache == null || Time.unscaledTime >= nextRadarTargetScanAt)
        {
            radarTargetsCache = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
            nextRadarTargetScanAt = Time.unscaledTime + 0.25f;
        }

        HxtendMonitorVoiceTarget[] targets = radarTargetsCache;
        float minimumMonitorHeight = float.MaxValue;
        float maximumMonitorHeight = float.MinValue;
        for (int i = 0; i < targets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = targets[i];
            if (target == null || !target.gameObject.activeInHierarchy)
                continue;

            GameObject stableRoot = ResolveStableMonitorRoot(target);
            Transform monitorTransform = stableRoot != null ? stableRoot.transform : target.transform;
            float monitorHeight = Vector3.Dot(
                monitorTransform.position - cachedCamera.transform.position,
                Vector3.up);
            minimumMonitorHeight = Mathf.Min(minimumMonitorHeight, monitorHeight);
            maximumMonitorHeight = Mathf.Max(maximumMonitorHeight, monitorHeight);
        }

        bool hasVerticalLayout = maximumMonitorHeight - minimumMonitorHeight > 0.04f;
        float verticalLayoutRange = Mathf.Max(0.04f, maximumMonitorHeight - minimumMonitorHeight);
        radarSeenMonitors.Clear();
        int snapshotBudget = Time.unscaledTime >= nextRadarSnapshotAt ? 1 : 0;

        for (int i = 0; i < targets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = targets[i];
            if (target == null || !target.gameObject.activeInHierarchy)
                continue;

            int monitorIndex = Mathf.Clamp(target.MonitorIndex, 1, MaxMonitors);
            radarSeenMonitors.Add(monitorIndex);
            RadarMonitorVisual visual = EnsureRadarVisual(monitorIndex);
            visual.Root.gameObject.SetActive(true);
            if (visual.DepthLine != null)
                // The monitor cards and their top identifiers already convey
                // position; individual rays from the user made the panel noisy.
                visual.DepthLine.gameObject.SetActive(false);

            if (visual.OffscreenArrow != null)
                visual.OffscreenArrow.gameObject.SetActive(false);

            if (visual.TopLabel != null)
                visual.TopLabel.gameObject.SetActive(true);

            // The number above each monitor is the single source of identity;
            // remove the duplicate number printed inside the monitor tile.
            if (visual.Label != null)
                visual.Label.gameObject.SetActive(false);

            visual.Label.text = monitorIndex.ToString();
            if (visual.TopLabel != null)
                visual.TopLabel.text = monitorIndex.ToString();

            GameObject stableRoot = ResolveStableMonitorRoot(target);
            Transform monitorTransform = stableRoot != null ? stableRoot.transform : target.transform;
            Vector3 delta = monitorTransform.position - cachedCamera.transform.position;
            float x = Vector3.Dot(delta, cachedCamera.transform.right);
            float z = Vector3.Dot(delta, cachedCamera.transform.forward);
            float angle = Mathf.Atan2(x, Mathf.Max(0.1f, z)) * Mathf.Rad2Deg;
            float xNormRaw = x / 3.25f;
            float zNormRaw = (z - 0.75f) / 4.75f;
            float xNorm = Mathf.Clamp(xNormRaw, -1f, 1f);
            float zNorm = Mathf.Clamp(zNormRaw, 0f, 1f);
            float layoutVerticalNorm = 0f;
            if (hasVerticalLayout)
            {
                float monitorHeight = Vector3.Dot(delta, Vector3.up);
                layoutVerticalNorm = Mathf.Lerp(-1f, 1f, Mathf.Clamp01(
                    (monitorHeight - minimumMonitorHeight) / verticalLayoutRange));
            }

            // Keep the depth arc, then add the active layout's actual vertical
            // ordering so stacked/grid presets do not collapse into one row.
            Vector2 monitorPosition = new Vector2(
                xNorm * 390f,
                -148f + zNorm * 335f + layoutVerticalNorm * 78f);
            visual.Root.anchoredPosition = monitorPosition;
            visual.Root.localRotation = Quaternion.identity;
            float depthScale = Mathf.Lerp(1.14f, 0.78f, zNorm);
            visual.Root.localScale = new Vector3(depthScale, depthScale, 1f);
            if (visual.TopLabel != null)
                visual.TopLabel.rectTransform.anchoredPosition = monitorPosition + new Vector2(0f, 34f);

            UpdateRadarDepthLine(visual.DepthLine, radarGlassesMarker != null ? radarGlassesMarker.anchoredPosition : new Vector2(0f, -186f), monitorPosition);
            UpdateOffscreenArrow(visual, monitorIndex, angle, xNormRaw, zNormRaw);
            if (snapshotBudget > 0)
            {
                UpdateRadarSnapshot(monitorTransform, visual);
                snapshotBudget = 0;
                nextRadarSnapshotAt = Time.unscaledTime + 0.08f;
            }
        }

        foreach (KeyValuePair<int, RadarMonitorVisual> pair in radarVisuals)
        {
            if (!radarSeenMonitors.Contains(pair.Key))
            {
                if (pair.Value.Root != null)
                    pair.Value.Root.gameObject.SetActive(false);
                if (pair.Value.TopLabel != null)
                    pair.Value.TopLabel.gameObject.SetActive(false);
                if (pair.Value.DepthLine != null)
                    pair.Value.DepthLine.gameObject.SetActive(false);
                if (pair.Value.OffscreenArrow != null)
                    pair.Value.OffscreenArrow.gameObject.SetActive(false);
            }
        }
    }

    private static void UpdateRadarDepthLine(RectTransform line, Vector2 from, Vector2 to)
    {
        if (line == null)
            return;

        Vector2 delta = to - from;
        line.anchoredPosition = from + delta * 0.5f;
        line.sizeDelta = new Vector2(Mathf.Max(1f, delta.magnitude), 1.2f);
        line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private static void UpdateOffscreenArrow(RadarMonitorVisual visual, int monitorIndex, float angle, float xNormRaw, float zNormRaw)
    {
        if (visual == null || visual.OffscreenArrow == null)
            return;

        visual.OffscreenArrow.gameObject.SetActive(false);
        if (visual.TopLabel != null)
            visual.TopLabel.gameObject.SetActive(true);
    }

    private RadarMonitorVisual EnsureRadarVisual(int monitorIndex)
    {
        RadarMonitorVisual visual = null;
        if (radarVisuals.TryGetValue(monitorIndex, out visual) && visual != null && visual.Root != null)
            return visual;

        RectTransform depthLine = CreateRadarLine("RadarMonitorDepth" + monitorIndex, Vector2.zero, new Vector2(1f, 1f), new Color32(66, 209, 255, 82));
        depthLine.SetSiblingIndex(4);

        GameObject root = new GameObject("RadarMonitor" + monitorIndex, typeof(RectTransform), typeof(Image), typeof(Outline));
        root.transform.SetParent(radarContent, false);
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(82f, 46f);

        Image image = root.GetComponent<Image>();
        image.color = new Color32(2, 20, 30, 250);

        Outline outline = root.GetComponent<Outline>();
        outline.effectColor = new Color32(63, 218, 246, 235);
        outline.effectDistance = new Vector2(2f, -2f);

        RawImage preview = CreateRadarPreview(root.transform);

        TextMeshProUGUI label = CreateRadarText(root.transform, "MonitorNumber", monitorIndex.ToString(), 16f, FontStyles.Bold);
        label.color = new Color32(215, 252, 255, 255);
        label.rectTransform.sizeDelta = new Vector2(82f, 46f);
        label.rectTransform.anchoredPosition = Vector2.zero;
        label.gameObject.SetActive(false);

        TextMeshProUGUI topLabel = CreateRadarText(radarContent, "RadarMonitorTopNumber" + monitorIndex, monitorIndex.ToString(), 17f, FontStyles.Bold);
        topLabel.color = new Color32(232, 250, 255, 255);
        topLabel.rectTransform.sizeDelta = new Vector2(42f, 30f);

        TextMeshProUGUI arrow = CreateRadarText(radarContent, "RadarMonitorArrow" + monitorIndex, ">", 28f, FontStyles.Bold);
        arrow.color = new Color32(120, 231, 255, 245);
        arrow.rectTransform.sizeDelta = new Vector2(72f, 42f);
        arrow.gameObject.SetActive(false);

        visual = new RadarMonitorVisual
        {
            Root = rect,
            Preview = preview,
            Label = label,
            TopLabel = topLabel,
            DepthLine = depthLine,
            OffscreenArrow = arrow.rectTransform
        };
        radarVisuals[monitorIndex] = visual;
        return visual;
    }

    private static RawImage CreateRadarPreview(Transform parent)
    {
        GameObject previewObject = new GameObject("MonitorSnapshot", typeof(RectTransform), typeof(RawImage));
        previewObject.transform.SetParent(parent, false);

        RawImage preview = previewObject.GetComponent<RawImage>();
        preview.color = new Color32(255, 255, 255, 230);

        RectTransform rect = preview.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(74f, 38f);
        return preview;
    }

    private static void UpdateRadarSnapshot(Transform monitorRoot, RadarMonitorVisual visual)
    {
        if (monitorRoot == null || visual == null || visual.Preview == null)
            return;

        HxtendBeamMjpegStreamView streamView = monitorRoot.GetComponentInChildren<HxtendBeamMjpegStreamView>(true);
        HxtendRtspVideoPlayerStreamView rtspView = monitorRoot.GetComponentInChildren<HxtendRtspVideoPlayerStreamView>(true);
        HxtendWhepVideoStreamView whepView = monitorRoot.GetComponentInChildren<HxtendWhepVideoStreamView>(true);
        if (streamView != null)
            visual.Preview.uvRect = streamView.CurrentUvRect;
        else
            visual.Preview.uvRect = new Rect(0f, 0f, 1f, 1f);

        if (Time.unscaledTime < visual.NextSnapshotAt && visual.Preview.texture != null)
            return;

        Texture source = streamView != null ? streamView.CurrentTexture : null;
        if (source == null && rtspView != null)
            source = rtspView.CurrentTexture;
        if (source == null && whepView != null)
            source = whepView.CurrentTexture;
        if (source == null)
            source = FindMonitorTexture(monitorRoot);
        if (source == null)
            return;

        if (visual.Snapshot == null)
        {
            visual.Snapshot = new Texture2D(96, 54, TextureFormat.RGBA32, false)
            {
                name = monitorRoot.name + "_RadarSnapshot",
                hideFlags = HideFlags.DontSave
            };
        }

        RenderTexture previous = RenderTexture.active;
        RenderTexture temp = RenderTexture.GetTemporary(96, 54, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, temp);
        RenderTexture.active = temp;
        visual.Snapshot.ReadPixels(new Rect(0f, 0f, 96f, 54f), 0, 0, false);
        visual.Snapshot.Apply(false, false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(temp);

        visual.Preview.texture = visual.Snapshot;
        visual.NextSnapshotAt = Time.unscaledTime + 120f;
    }

    private static Texture FindMonitorTexture(Transform monitorRoot)
    {
        Transform sterisFrame = monitorRoot.Find("SterisSurgicalFrame");
        Renderer[] renderers = monitorRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            if (sterisFrame != null && renderer.transform.IsChildOf(sterisFrame))
                continue;

            Texture texture = renderer.sharedMaterial != null ? renderer.sharedMaterial.mainTexture : null;
            if (texture == null && renderer.material != null)
                texture = renderer.material.mainTexture;

            if (texture != null)
                return texture;
        }

        return null;
    }

    private static bool IsRuntimeSceneActive()
    {
        for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
        {
            Scene scene = SceneManager.GetSceneAt(sceneIndex);
            if (!scene.isLoaded)
                continue;

            string sceneName = scene.name;
            if (!string.IsNullOrEmpty(sceneName) &&
                sceneName.IndexOf("Runtime", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    private void HideRadar()
    {
        if (radarRoot != null)
            radarRoot.SetActive(false);
    }

    private void HideSharedFiles()
    {
        if (sharedFilesRoot != null)
            sharedFilesRoot.SetActive(false);
    }

    private void StartSharedFilesRefresh()
    {
        if (!Application.isPlaying)
            return;

        if (sharedFilesRoutine != null)
            StopCoroutine(sharedFilesRoutine);

        sharedFilesRoutine = StartCoroutine(SharedFilesRefreshRoutine());
    }

    private IEnumerator SharedFilesRefreshRoutine()
    {
        if (!IsRuntimeSceneActive())
        {
            ClearSharedFilePanels(false);
            yield break;
        }

        string baseUrl = ResolveDashboardBaseUrlForRuntime();
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = "http://127.0.0.1:3000";

        string url = baseUrl.TrimEnd('/') + "/api/hxtend/shared-files?t=" + Mathf.RoundToInt(Time.realtimeSinceStartup * 1000f);
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 8;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success || string.IsNullOrWhiteSpace(request.downloadHandler.text))
            {
                Debug.LogWarning("[HxtendRuntimeFeatureRestorer] Shared files refresh failed: " + request.error);
                yield break;
            }

            SharedFilesResponse response = null;
            try
            {
                response = JsonUtility.FromJson<SharedFilesResponse>(request.downloadHandler.text);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HxtendRuntimeFeatureRestorer] Shared files JSON parse failed: " + ex.Message);
            }

            string incomingUpdatedAt = response != null && response.updatedAt != null ? response.updatedAt : string.Empty;
            bool sharedFilesChanged = !string.Equals(incomingUpdatedAt, lastSharedFilesUpdatedAt, System.StringComparison.Ordinal);
            if (!sharedFilesChanged && sharedFilesRoot != null)
                yield break;

            lastSharedFilesUpdatedAt = incomingUpdatedAt;

            if (response == null || !response.ok || response.cases == null || response.cases.Length == 0)
            {
                ClearSharedFilePanels(false);
                yield break;
            }

            BuildSharedFilesPanels(response.cases[0]);
        }
    }

    private void BuildSharedFilesPanels(SharedFileCase sharedCase)
    {
        ClearSharedFilePanels(false);

        if (sharedCase == null || sharedCase.files == null || sharedCase.files.Length == 0)
            return;

        EnsureSharedFilesRoot();
        if (sharedFilesRoot == null || sharedFilesContent == null)
            return;

        sharedFilesRoot.SetActive(true);

        int count = Mathf.Min(sharedCase.files.Length, 5);
        float spacing = 398f;
        for (int i = 0; i < count; i++)
        {
            SharedFileEntry file = sharedCase.files[i];
            if (file == null || file.pages == null || file.pages.Length == 0)
                continue;

            SharedFilePanelVisual visual = CreateSharedFilePanel(sharedCase, file, i, count, spacing);
            if (visual == null)
                continue;

            sharedFilePanels.Add(visual);
            StartCoroutine(LoadSharedPanelPages(file, visual));
        }

        UpdateSharedFilesPose();
    }

    private void EnsureSharedFilesRoot()
    {
        if (sharedFilesRoot != null)
            return;

        sharedFilesRoot = new GameObject("HxtendSharedFilesPanelRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        sharedFilesRoot.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        RectTransform rootRect = sharedFilesRoot.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(1960f, 640f);

        Canvas canvas = sharedFilesRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 96;

        CanvasScaler scaler = sharedFilesRoot.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 30f;

        Rigidbody body = sharedFilesRoot.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        sharedFilesRoot.AddComponent<ConstraintManager>();
        sharedFilesManipulator = sharedFilesRoot.AddComponent<ObjectManipulator>();
        sharedFilesManipulator.interactionLayers = -1;
        sharedFilesManipulator.AllowedInteractionTypes = InteractionFlags.Near | InteractionFlags.Ray | InteractionFlags.Gaze | InteractionFlags.Generic;
        sharedFilesManipulator.SelectThreshold = 0.42f;
        sharedFilesManipulator.DeselectThreshold = 0.05f;
        sharedFilesManipulator.TriggerOnRelease = false;

        sharedFilesContent = new GameObject("SharedFilesContent", typeof(RectTransform)).GetComponent<RectTransform>();
        sharedFilesContent.SetParent(sharedFilesRoot.transform, false);
        sharedFilesContent.sizeDelta = new Vector2(1960f, 640f);
    }

    private SharedFilePanelVisual CreateSharedFilePanel(SharedFileCase sharedCase, SharedFileEntry file, int index, int count, float spacing)
    {
        if (sharedFilesContent == null)
            return null;

        GameObject panel = new GameObject("SharedFilePanel_" + index, typeof(RectTransform), typeof(Image), typeof(Outline));
        panel.transform.SetParent(sharedFilesContent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(360f, 520f);
        rect.anchoredPosition = new Vector2((index - (count - 1) * 0.5f) * spacing, 0f);

        Image background = panel.GetComponent<Image>();
        background.color = new Color32(1, 15, 26, 244);
        Outline outline = panel.GetComponent<Outline>();
        outline.effectColor = new Color32(78, 225, 255, 205);
        outline.effectDistance = new Vector2(2f, -2f);

        CreateSharedFileLine(rect, "TopLine", new Vector2(0f, 248f), new Vector2(314f, 2f), new Color32(66, 220, 250, 212));
        CreateSharedFileLine(rect, "BottomLine", new Vector2(0f, -248f), new Vector2(314f, 2f), new Color32(66, 220, 250, 128));
        CreateSharedFileLine(rect, "LeftAccent", new Vector2(-178f, 0f), new Vector2(2f, 480f), new Color32(66, 220, 250, 84));
        CreateSharedFileLine(rect, "RightAccent", new Vector2(178f, 0f), new Vector2(2f, 480f), new Color32(66, 220, 250, 84));
        AddSharedFileManipulatorCollider(CreateSharedFileGrabSurface(rect, "SharedFileTitleDragTarget", new Vector3(-18f, 220f, -18f), new Vector3(286f, 74f, 26f)));

        TextMeshProUGUI patient = CreateRadarText(rect, "PatientName", string.IsNullOrWhiteSpace(sharedCase.patientName) ? "Patient" : sharedCase.patientName, 16f, FontStyles.Bold);
        patient.color = new Color32(228, 252, 255, 255);
        patient.alignment = TextAlignmentOptions.Left;
        patient.enableWordWrapping = false;
        patient.overflowMode = TextOverflowModes.Ellipsis;
        patient.maxVisibleLines = 1;
        patient.rectTransform.anchoredPosition = new Vector2(-20f, 224f);
        patient.rectTransform.sizeDelta = new Vector2(260f, 30f);

        TextMeshProUGUI title = CreateRadarText(rect, "FileName", file.name, 12f, FontStyles.Bold);
        title.color = new Color32(124, 226, 244, 255);
        title.alignment = TextAlignmentOptions.Left;
        title.enableWordWrapping = false;
        title.overflowMode = TextOverflowModes.Ellipsis;
        title.maxVisibleLines = 1;
        title.rectTransform.anchoredPosition = new Vector2(-20f, 197f);
        title.rectTransform.sizeDelta = new Vector2(260f, 28f);

        Button closeButton = CreateSharedCloseButton(rect, sharedCase.id);

        GameObject previewObject = new GameObject("SharedFilePreview", typeof(RectTransform), typeof(RawImage), typeof(Outline));
        previewObject.transform.SetParent(rect, false);
        RawImage preview = previewObject.GetComponent<RawImage>();
        preview.color = new Color32(255, 255, 255, 255);
        RectTransform previewRect = preview.rectTransform;
        previewRect.anchoredPosition = new Vector2(-18f, -8f);
        previewRect.sizeDelta = new Vector2(282f, 370f);
        Outline previewOutline = previewObject.GetComponent<Outline>();
        previewOutline.effectColor = new Color32(36, 191, 220, 170);
        previewOutline.effectDistance = new Vector2(1.2f, -1.2f);

        Slider slider = null;
        if (file.pages.Length > 1)
        {
            GameObject sliderObject = new GameObject("PageSlider", typeof(RectTransform), typeof(Slider), typeof(Image));
            sliderObject.transform.SetParent(rect, false);
            RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
            sliderRect.anchoredPosition = new Vector2(156f, -8f);
            sliderRect.sizeDelta = new Vector2(24f, 370f);
            Image sliderBackground = sliderObject.GetComponent<Image>();
            sliderBackground.color = new Color32(4, 32, 43, 42);
            sliderBackground.raycastTarget = true;

            slider = sliderObject.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = file.pages.Length - 1;
            slider.wholeNumbers = true;
            slider.value = 0f;
            slider.direction = Slider.Direction.TopToBottom;

            CreateSharedFileLine(
                sliderObject.transform,
                "Track",
                Vector2.zero,
                new Vector2(5f, 354f),
                new Color32(50, 211, 235, 138));

            int tickCount = Mathf.Clamp(file.pages.Length, 2, 48);
            float tickHeight = 354f;
            for (int tickIndex = 0; tickIndex < tickCount; tickIndex++)
            {
                float t = tickCount <= 1 ? 0f : tickIndex / (float)(tickCount - 1);
                float y = Mathf.Lerp(tickHeight * 0.5f, -tickHeight * 0.5f, t);
                CreateSharedFileLine(
                    sliderObject.transform,
                    "PageTick_" + (tickIndex + 1),
                    new Vector2(0f, y),
                    new Vector2(tickIndex == 0 || tickIndex == tickCount - 1 ? 16f : 10f, 2f),
                    new Color32(118, 237, 255, 150));
            }

            RectTransform handleRect = CreateSharedFileLine(
                sliderObject.transform,
                "Handle",
                new Vector2(0f, tickHeight * 0.5f),
                new Vector2(22f, 12f),
                new Color32(116, 237, 255, 245));
            Image handleImage = handleRect.GetComponent<Image>();
            handleImage.raycastTarget = true;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
        }

        TextMeshProUGUI pageLabel = CreateRadarText(rect, "PageLabel", "Loading", 12f, FontStyles.Bold);
        pageLabel.color = new Color32(149, 236, 248, 255);
        pageLabel.rectTransform.anchoredPosition = new Vector2(0f, -222f);
        pageLabel.rectTransform.sizeDelta = new Vector2(210f, 24f);

        SharedFilePanelVisual visual = new SharedFilePanelVisual
        {
            Root = panel,
            Preview = preview,
            PageLabel = pageLabel,
            Slider = slider,
            CloseButton = closeButton,
            CaseId = sharedCase.id,
            Textures = new List<Texture2D>(),
            FilePageCount = file.pages.Length
        };

        if (slider != null)
        {
            slider.onValueChanged.AddListener(value => SetSharedPanelPage(visual, Mathf.RoundToInt(value)));
        }

        return visual;
    }

    private void AddSharedFileManipulatorCollider(Collider collider)
    {
        if (sharedFilesManipulator == null || collider == null)
            return;

        collider.enabled = true;
        collider.isTrigger = false;
        collider.gameObject.layer = sharedFilesRoot != null ? sharedFilesRoot.layer : 0;

        if (!sharedFilesManipulator.colliders.Contains(collider))
            sharedFilesManipulator.colliders.Add(collider);
    }

    private static BoxCollider CreateSharedFileGrabSurface(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        GameObject target = new GameObject(name);
        target.transform.SetParent(parent, false);
        target.transform.localPosition = localPosition;
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = Vector3.one;

        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = size;
        collider.center = Vector3.zero;
        collider.isTrigger = false;
        collider.enabled = true;
        return collider;
    }

    private static RectTransform CreateSharedFileLine(Transform parent, string name, Vector2 position, Vector2 size, Color32 color)
    {
        GameObject line = new GameObject(name, typeof(RectTransform), typeof(Image));
        line.transform.SetParent(parent, false);
        RectTransform rect = line.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = line.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Button CreateSharedCloseButton(Transform parent, string caseId)
    {
        GameObject buttonObject = new GameObject("CloseSharedFileButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(158f, 222f);
        rect.sizeDelta = new Vector2(32f, 32f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color32(20, 4, 8, 236);
        Outline outline = buttonObject.GetComponent<Outline>();
        outline.effectColor = new Color32(95, 224, 255, 160);
        outline.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI label = CreateRadarText(buttonObject.transform, "CloseLabel", "X", 16f, FontStyles.Bold);
        label.color = new Color32(255, 236, 236, 255);
        label.rectTransform.sizeDelta = new Vector2(32f, 32f);

        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(() =>
        {
            StartCoroutine(DeleteSharedCaseRoutine(caseId));
        });
        return button;
    }

    private IEnumerator LoadSharedPanelPages(SharedFileEntry file, SharedFilePanelVisual visual)
    {
        if (file == null || file.pages == null || visual == null)
            yield break;

        int pageCount = Mathf.Min(file.pages.Length, 24);
        for (int i = 0; i < pageCount; i++)
        {
            SharedFilePage page = file.pages[i];
            if (page == null || string.IsNullOrWhiteSpace(page.url))
                continue;

            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(page.url))
            {
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[HxtendRuntimeFeatureRestorer] Shared file page failed: " + request.error);
                    continue;
                }

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null)
                    continue;

                texture.name = file.name + "_SharedPage_" + (i + 1);
                texture.hideFlags = HideFlags.DontSave;
                visual.Textures.Add(texture);

                if (visual.Textures.Count == 1)
                    SetSharedPanelPage(visual, 0);
            }
        }

        if (visual.Textures.Count == 0 && visual.PageLabel != null)
            visual.PageLabel.text = "No preview";
    }

    private void SetSharedPanelPage(SharedFilePanelVisual visual, int pageIndex)
    {
        if (visual == null || visual.Preview == null || visual.Textures == null || visual.Textures.Count == 0)
            return;

        int index = Mathf.Clamp(pageIndex, 0, visual.Textures.Count - 1);
        Texture2D texture = visual.Textures[index];
        visual.Preview.texture = texture;
        visual.Preview.uvRect = new Rect(0f, 0f, 1f, 1f);
        FitRawImageToTexture(visual.Preview, texture, new Vector2(282f, 370f));

        if (visual.Slider != null)
            visual.Slider.SetValueWithoutNotify(index);

        if (visual.PageLabel != null)
            visual.PageLabel.text = (index + 1) + " / " + Mathf.Max(visual.FilePageCount, visual.Textures.Count);
    }

    private static void FitRawImageToTexture(RawImage image, Texture texture, Vector2 maxSize)
    {
        if (image == null || texture == null)
            return;

        float aspect = texture.height > 0 ? texture.width / (float)texture.height : 1f;
        float width = maxSize.x;
        float height = width / Mathf.Max(0.01f, aspect);

        if (height > maxSize.y)
        {
            height = maxSize.y;
            width = height * aspect;
        }

        image.rectTransform.sizeDelta = new Vector2(width, height);
    }

    private IEnumerator DeleteSharedCaseRoutine(string caseId)
    {
        if (string.IsNullOrWhiteSpace(caseId))
            yield break;

        string baseUrl = ResolveDashboardBaseUrlForRuntime();
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = "http://127.0.0.1:3000";

        string url = baseUrl.TrimEnd('/') + "/api/hxtend/shared-files?id=" + UnityWebRequest.EscapeURL(caseId);
        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbDELETE))
        {
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 8;
            yield return request.SendWebRequest();
        }

        StartSharedFilesRefresh();
    }

    private void UpdateSharedFilesPose()
    {
        if (sharedFilesRoot == null || !sharedFilesRoot.activeSelf)
            return;

        FindCameraIfNeeded();
        if (cachedCamera == null)
            return;

        Transform cameraTransform = cachedCamera.transform;
        if (!sharedFilesPoseAnchored)
        {
            sharedFilesRoot.transform.position =
                cameraTransform.position +
                cameraTransform.forward * 1.82f +
                cameraTransform.right * 1.16f +
                cameraTransform.up * 0.02f;
            sharedFilesRoot.transform.localScale = Vector3.one * 0.00108f;
            sharedFilesPoseAnchored = true;
        }

        Vector3 directionToPanel = sharedFilesRoot.transform.position - cameraTransform.position;
        if (directionToPanel.sqrMagnitude > 0.0001f)
            sharedFilesRoot.transform.rotation = Quaternion.LookRotation(directionToPanel.normalized, Vector3.up);
    }

    private void ClearSharedFilePanels(bool stopRoutine = true)
    {
        if (stopRoutine && sharedFilesRoutine != null)
        {
            StopCoroutine(sharedFilesRoutine);
            sharedFilesRoutine = null;
        }

        for (int i = 0; i < sharedFilePanels.Count; i++)
        {
            SharedFilePanelVisual visual = sharedFilePanels[i];
            if (visual == null)
                continue;

            if (visual.Textures != null)
            {
                for (int t = 0; t < visual.Textures.Count; t++)
                {
                    if (visual.Textures[t] != null)
                        Destroy(visual.Textures[t]);
                }
            }
        }

        sharedFilePanels.Clear();

        if (sharedFilesRoot != null)
            Destroy(sharedFilesRoot);

        sharedFilesRoot = null;
        sharedFilesContent = null;
        sharedFilesManipulator = null;
        sharedFilesPoseAnchored = false;
    }

    private static string ResolveDashboardBaseUrlForRuntime()
    {
        string storedBaseUrl = PlayerPrefs.GetString("HxtendDashboardBaseUrl", string.Empty);
        if (!string.IsNullOrWhiteSpace(storedBaseUrl))
            return storedBaseUrl.TrimEnd('/');

        jc_api api = FindObjectOfType<jc_api>(true);
        if (api != null)
        {
            string baseUrl = api.ResolveDashboardBaseUrl();
            if (!string.IsNullOrWhiteSpace(baseUrl))
                return baseUrl.TrimEnd('/');
        }

        return "http://127.0.0.1:3000";
    }

    private void StartRadarProfilePhotoRefresh()
    {
        if (!Application.isPlaying || radarUserPhoto == null)
            return;

        if (radarProfileRoutine != null)
            StopCoroutine(radarProfileRoutine);

        radarProfileRoutine = StartCoroutine(LoadRadarProfilePhotoRoutine());
    }

    private IEnumerator LoadRadarProfilePhotoRoutine()
    {
        if (radarUserPhoto == null)
            yield break;

        string baseUrl = ResolveDashboardBaseUrlForRuntime();
        string profileId = PlayerPrefs.GetString("SelectedDashboardProfileId", "carlos-robles");
        string[] urls =
        {
            baseUrl.TrimEnd('/') + "/api/hxtend/profile-photo?id=" + UnityWebRequest.EscapeURL(profileId),
            baseUrl.TrimEnd('/') + "/carlos-robles-profile.png"
        };

        for (int i = 0; i < urls.Length; i++)
        {
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(urls[i]))
            {
                request.timeout = 5;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                    continue;

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null)
                    continue;

                texture.hideFlags = HideFlags.DontSave;
                radarUserPhoto.texture = texture;
                radarUserPhoto.color = Color.white;
                yield break;
            }
        }
    }

    private static TextMeshProUGUI CreateRadarText(Transform parent, string name, string value, float fontSize, FontStyles style)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.color = new Color32(229, 247, 255, 255);

        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(240f, 36f);
        rect.anchoredPosition = Vector2.zero;
        return text;
    }

    private void RebindVoiceTargets()
    {
        HxtendVoiceCommandController controller = FindObjectOfType<HxtendVoiceCommandController>(true);
        if (controller == null)
            return;

        controller.SetMonitorTargets(FindObjectsOfType<HxtendMonitorVoiceTarget>(true));
        voiceTargetsDirty = false;
    }

    private void FindCameraIfNeeded()
    {
        if (cachedCamera != null)
            return;

        cachedCamera = Camera.main;
        if (cachedCamera == null)
            cachedCamera = FindObjectOfType<Camera>(true);
    }

    private void FindMenuBarIfNeeded()
    {
        if (cachedMenuBar != null && cachedMenuBar.gameObject != null)
            return;

        cachedMenuBar = FindObjectOfType<HxtendMenuBarController>(true);
        if (cachedMenuBar == null && Application.isPlaying && IsRuntimeSceneActive())
            cachedMenuBar = HxtendMenuBarController.CreateRuntimeMenuBar();

        if (cachedMenuBar != null)
        {
            if (!cachedMenuBar.gameObject.activeSelf)
                cachedMenuBar.gameObject.SetActive(true);

            HxtendMenuBarFovController fov = cachedMenuBar.GetComponent<HxtendMenuBarFovController>();
            if (fov == null)
                fov = cachedMenuBar.gameObject.AddComponent<HxtendMenuBarFovController>();
            fov.SetLayoutVerticalOffset(dashboardAuxiliaryVerticalOffset);
        }
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        if (target == null)
            return;

        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field != null)
            field.SetValue(target, value);
    }

    private sealed class RadarMonitorVisual
    {
        public RectTransform Root;
        public RawImage Preview;
        public TextMeshProUGUI Label;
        public TextMeshProUGUI TopLabel;
        public RectTransform DepthLine;
        public RectTransform OffscreenArrow;
        public Texture2D Snapshot;
        public float NextSnapshotAt;
    }

    private sealed class SharedFilePanelVisual
    {
        public GameObject Root;
        public RawImage Preview;
        public TextMeshProUGUI PageLabel;
        public Slider Slider;
        public Button CloseButton;
        public string CaseId;
        public List<Texture2D> Textures;
        public int FilePageCount;
    }

    [System.Serializable]
    private sealed class SharedFilesResponse
    {
        public bool ok;
        public string updatedAt;
        public SharedFileCase[] cases;
    }

    [System.Serializable]
    private sealed class SharedFileCase
    {
        public string id;
        public string patientName;
        public SharedFileEntry[] files;
    }

    [System.Serializable]
    private sealed class SharedFileEntry
    {
        public string id;
        public string name;
        public string type;
        public SharedFilePage[] pages;
    }

    [System.Serializable]
    private sealed class SharedFilePage
    {
        public string id;
        public string url;
        public int width;
        public int height;
        public int pageNumber;
    }
}

[RequireComponent(typeof(CanvasRenderer))]
public sealed class HxtendRadarConeGraphic : MaskableGraphic
{
    [SerializeField] private float fovDegrees = 52f;
    [SerializeField] private int segments = 18;

    protected override void OnEnable()
    {
        if (GetComponent<CanvasRenderer>() == null)
            gameObject.AddComponent<CanvasRenderer>();

        raycastTarget = false;
        base.OnEnable();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        Vector2 origin = new Vector2(0f, rect.yMin + 86f);
        float radius = Mathf.Min(rect.width * 0.34f, rect.height * 0.66f);
        float half = fovDegrees * 0.5f;

        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = origin;
        vh.AddVert(vertex);

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = Mathf.Lerp(-half, half, t) * Mathf.Deg2Rad;
            Vector2 point = origin + new Vector2(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius);
            vertex.position = point;
            vh.AddVert(vertex);
        }

        for (int i = 1; i <= segments; i++)
            vh.AddTriangle(0, i, i + 1);
    }
}
