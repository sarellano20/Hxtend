using System;
using System.Collections.Generic;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
public sealed class HxtendProcessorHandMenu : MonoBehaviour
{
    private const string HandMenuName = "ProcessorPalmHandMenu";
    private const string LedControllerName = "HxtendLEDController";
    private const float ProcessorToggleTapCooldown = 0.58f;
    private const float ProcessorPanelTapCooldown = 0.58f;
    private const float MinimumIntentionalPressSeconds = 0.12f;
    private const float EyeButtonColliderScale = 0.82f;
    private static readonly Vector2 EyeMaxPanelSize = new Vector2(1040f, 385f);
    private static readonly Vector2 EyeMaxImageSize = new Vector2(1020f, 356f);

    [SerializeField] private LED ledController;
    [SerializeField] private Sprite eyeMaxSprite;
    [SerializeField] private GameObject eyeMacPanelPrefab;
    [SerializeField] private Vector2 processorPanelOffset = new Vector2(0f, -300f);
    [SerializeField] private bool eyeMaxEnabled;
    [SerializeField] private bool allowRuntimeProcessorPanelFallback = true;

    private RectTransform handMenuRoot;
    private RectTransform eyeMaxPanel;
    private GameObject eyeMacPanelInstance;
    private Canvas handMenuCanvas;
    private CanvasGroup handMenuCanvasGroup;
    private TMP_Text statusText;
    private Image statusDot;
    private StatefulInteractable eyeMaxToggle;
    private StatefulInteractable pentaxToggle;
    private StatefulInteractable endoSoundToggle;
    private UserProfileSelectorMRTK3 profileSelector;
    private jc_api runtimeApi;
    private SolverHandler handMenuSolver;
    private float lastEyeMaxToggleTime = -10f;
    private float nextRuntimeRefreshAt;
    private float nextHandMenuVisibilityCheckAt;
    private bool lastRuntimeFlowReady;
    private bool missingEyeMaxPanelWarningLogged;
    private GameObject visualsSuppressedForPanel;
    private readonly Dictionary<StatefulInteractable, Handedness> lastToggleSelectionHand = new Dictionary<StatefulInteractable, Handedness>();
    private readonly Dictionary<StatefulInteractable, float> lastToggleSelectionTime = new Dictionary<StatefulInteractable, float>();

    public bool IsEyeMaxPanelActive =>
        (eyeMacPanelInstance != null && eyeMacPanelInstance.activeInHierarchy) ||
        (eyeMaxPanel != null && eyeMaxPanel.gameObject.activeInHierarchy);

    public bool ShouldShowEyeMaxPanel =>
        eyeMaxEnabled &&
        IsProfileFlowReadyForProcessorPanel() &&
        IsEyeMaxPanelActive;

    public bool CanUseEyeMaxControls =>
        IsEyeMaxPanelActive &&
        ledController != null &&
        (ledController.IsProcessorOnline || ledController.ForceOnlineForTesting);

    public void EnableRuntimeProcessorPanelFallback(bool enabled = true)
    {
        if (allowRuntimeProcessorPanelFallback == enabled)
            return;

        allowRuntimeProcessorPanelFallback = enabled;
        MarkSelfDirty();

        if (enabled && Application.isPlaying && eyeMacPanelInstance == null && eyeMaxPanel == null)
            EnsureEyeMacPanel();
    }

    public void SetLedController(LED controller)
    {
        if (ledController == controller)
            return;

        if (Application.isPlaying && ledController != null)
            ledController.ProcessorConnectionChanged -= OnConnectionChanged;

        ledController = controller;

        if (Application.isPlaying && ledController != null)
            ledController.ProcessorConnectionChanged += OnConnectionChanged;

        MarkSelfDirty();
        Refresh();
    }

    private void Awake()
    {
        if (Application.isPlaying)
            eyeMaxEnabled = false;

        EnsureReferences();
        EnsureUi();
        Refresh();
    }

    private void OnEnable()
    {
        EnsureReferences();
        EnsureUi();

        if (ledController != null)
            ledController.ProcessorConnectionChanged += OnConnectionChanged;

        Refresh();
    }

    private void OnDisable()
    {
        if (ledController != null)
            ledController.ProcessorConnectionChanged -= OnConnectionChanged;
    }

    private void OnValidate()
    {
        EnsureEditorSprite();
        EnsureReferences();
        EnsureUi();
        Refresh();
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        if (Time.unscaledTime >= nextRuntimeRefreshAt)
        {
            nextRuntimeRefreshAt = Time.unscaledTime + 0.5f;
            EnsureReferences();
            bool flowReady = IsProfileFlowReadyForProcessorPanel();
            if (!flowReady)
            {
                if (lastRuntimeFlowReady)
                {
                    HidePalmHandMenu();
                    SetEyeMaxPanelActive(false);
                    lastRuntimeFlowReady = false;
                }
                return;
            }

            lastRuntimeFlowReady = true;
            Refresh();
        }

        if (lastRuntimeFlowReady && Time.unscaledTime >= nextHandMenuVisibilityCheckAt)
        {
            nextHandMenuVisibilityCheckAt = Time.unscaledTime + 0.1f;
            HidePalmMenuWhenHandIsGone();
        }

        SuppressEyeMacPrefabButtonVisuals();
    }

    private void LateUpdate()
    {
        FacePalmMenuToCamera();
    }

    private void EnsureReferences()
    {
        if (ledController == null)
            ledController = LED.EnsureRemoteController();

        if (ledController == null)
            ledController = EnsureSceneLedController();

        if (profileSelector == null)
            profileSelector = FindObjectOfType<UserProfileSelectorMRTK3>(true);

        if (runtimeApi == null)
            runtimeApi = FindObjectOfType<jc_api>(true);

        if (ledController != null)
        {
            if (!ledController.gameObject.activeSelf)
                ledController.gameObject.SetActive(true);

            if (!ledController.enabled)
                ledController.enabled = true;
        }

        MarkSelfDirty();
    }

    private LED EnsureSceneLedController()
    {
        GameObject existing = GameObject.Find(LedControllerName);
        if (existing == null)
            existing = new GameObject(LedControllerName);

        LED led = existing.GetComponent<LED>();
        if (led == null)
            led = existing.AddComponent<LED>();

#if UNITY_EDITOR
        if (!Application.isPlaying && existing.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(existing.scene);
#endif

        return led;
    }

    private void EnsureUi()
    {
        EnsureEditorSprite();
        RemoveLegacyMenuBarProcessorMenu();

        if (handMenuRoot == null)
        {
            GameObject existingMenu = GameObject.Find(HandMenuName);
            if (existingMenu != null)
                handMenuRoot = existingMenu.GetComponent<RectTransform>();
        }

        if (handMenuRoot == null)
            BuildPalmHandMenu();
        else
            BindPalmHandMenuReferences();

        // The EyeMac processor panel should live in the scene hierarchy. Runtime
        // fallback stays opt-in so one touch cannot bind through two routes.
    }

    private void RemoveLegacyMenuBarProcessorMenu()
    {
        Transform legacyMenu = transform.Find("ProcessorHandMenu");
        if (legacyMenu == null)
            return;

        if (Application.isPlaying)
            Destroy(legacyMenu.gameObject);
        else
            DestroyImmediate(legacyMenu.gameObject);

        MarkSelfDirty();
    }

    private void BuildPalmHandMenu()
    {
        GameObject rootObject = new GameObject(HandMenuName, typeof(RectTransform));
        handMenuRoot = rootObject.GetComponent<RectTransform>();
        handMenuRoot.sizeDelta = new Vector2(220f, 252f);
        rootObject.transform.localScale = Vector3.one * 0.00062f;

        Canvas canvas = rootObject.AddComponent<Canvas>();
        handMenuCanvas = canvas;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;

        CanvasScaler scaler = rootObject.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 16f;
        rootObject.AddComponent<GraphicRaycaster>();
        rootObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        SolverHandler solverHandler = rootObject.AddComponent<SolverHandler>();
        handMenuSolver = solverHandler;
        solverHandler.TrackedTargetType = TrackedObjectType.HandJoint;
        solverHandler.TrackedHandedness = Handedness.Both;
        solverHandler.PreferredTrackedHandedness = Handedness.Right;
        solverHandler.TrackedHandJoint = TrackedHandJoint.Palm;
        solverHandler.AdditionalOffset = new Vector3(0.032f, 0.012f, 0.048f);
        solverHandler.AdditionalRotation = Vector3.zero;
        HandConstraintPalmUp handConstraint = rootObject.AddComponent<HandConstraintPalmUp>();
        handConstraint.FacingCameraTrackingThreshold = 72f;
        handConstraint.OnHandActivate.AddListener(ShowPalmHandMenu);
        handConstraint.OnHandDeactivate.AddListener(HidePalmHandMenu);
        handConstraint.OnLastHandLost.AddListener(HidePalmHandMenu);

        handMenuCanvasGroup = rootObject.AddComponent<CanvasGroup>();
        HidePalmHandMenu();

        Image background = rootObject.AddComponent<Image>();
        background.color = new Color32(3, 15, 18, 232);
        Outline outline = rootObject.AddComponent<Outline>();
        outline.effectColor = new Color32(88, 232, 244, 86);
        outline.effectDistance = new Vector2(1f, -1f);

        CreateLine(handMenuRoot, "TopAccent", new Vector2(0f, 108f), new Vector2(158f, 2f), new Color32(90, 236, 248, 110));
        CreateText(handMenuRoot, "Title", "Processor", 17f, FontStyles.Bold, new Vector2(0f, 84f), new Vector2(190f, 30f));

        statusDot = CreateImage(handMenuRoot, "ServerStatusDot", new Vector2(-66f, 55f), new Vector2(11f, 11f));
        statusText = CreateText(handMenuRoot, "ServerStatusText", "SERVER\nDISCONNECTED", 7.8f, FontStyles.Bold, new Vector2(12f, 55f), new Vector2(142f, 30f));

        eyeMaxToggle = CreateProcessorToggle(handMenuRoot, "EyeMaxToggle", "EyeMAX", new Vector2(0f, 19f), OnEyeMaxToggle, true);
        pentaxToggle = CreateProcessorToggle(handMenuRoot, "PentaxToggle", "Pentax", new Vector2(0f, -38f), OnPentaxToggle, false);
        endoSoundToggle = CreateProcessorToggle(handMenuRoot, "EndoSoundToggle", "EndoSound", new Vector2(0f, -95f), OnEndoSoundToggle, false);

        MarkObjectDirty(rootObject);
    }

    private void BindPalmHandMenuReferences()
    {
        if (handMenuRoot == null)
            return;

        handMenuRoot.sizeDelta = new Vector2(220f, 252f);
        handMenuRoot.localScale = Vector3.one * 0.00062f;

        statusDot = FindChildComponent<Image>(handMenuRoot, "ServerStatusDot");
        statusText = FindChildComponent<TMP_Text>(handMenuRoot, "ServerStatusText");
        eyeMaxToggle = FindChildComponent<StatefulInteractable>(handMenuRoot, "EyeMaxToggle");
        pentaxToggle = FindChildComponent<StatefulInteractable>(handMenuRoot, "PentaxToggle");
        endoSoundToggle = FindChildComponent<StatefulInteractable>(handMenuRoot, "EndoSoundToggle");
        NormalizePalmMenuVisualLayout();
        handMenuCanvasGroup = handMenuRoot.GetComponent<CanvasGroup>();
        if (handMenuCanvasGroup == null)
            handMenuCanvasGroup = handMenuRoot.gameObject.AddComponent<CanvasGroup>();

        handMenuCanvas = handMenuRoot.GetComponent<Canvas>();

        RebindToggle(eyeMaxToggle, OnEyeMaxToggle, true);
        RebindToggle(pentaxToggle, OnPentaxToggle, false);
        RebindToggle(endoSoundToggle, OnEndoSoundToggle, false);

        HandConstraintPalmUp handConstraint = handMenuRoot.GetComponent<HandConstraintPalmUp>();
        if (handConstraint != null)
        {
            handConstraint.FacingCameraTrackingThreshold = 72f;
            handConstraint.OnHandActivate.RemoveListener(ShowPalmHandMenu);
            handConstraint.OnHandDeactivate.RemoveListener(HidePalmHandMenu);
            handConstraint.OnLastHandLost.RemoveListener(HidePalmHandMenu);
            handConstraint.OnHandActivate.AddListener(ShowPalmHandMenu);
            handConstraint.OnHandDeactivate.AddListener(HidePalmHandMenu);
            handConstraint.OnLastHandLost.AddListener(HidePalmHandMenu);
        }

        SolverHandler solverHandler = handMenuRoot.GetComponent<SolverHandler>();
        if (solverHandler != null)
        {
            handMenuSolver = solverHandler;
            solverHandler.AdditionalOffset = new Vector3(0.032f, 0.012f, 0.048f);
            solverHandler.AdditionalRotation = Vector3.zero;
        }
    }

    private void NormalizePalmMenuVisualLayout()
    {
        SetRect(handMenuRoot.Find("TopAccent"), new Vector2(0f, 108f), new Vector2(158f, 2f));
        SetRect(handMenuRoot.Find("Title"), new Vector2(0f, 84f), new Vector2(190f, 30f));
        SetRect(handMenuRoot.Find("ServerStatusDot"), new Vector2(-66f, 55f), new Vector2(11f, 11f));
        SetRect(handMenuRoot.Find("ServerStatusText"), new Vector2(12f, 55f), new Vector2(142f, 30f));
        SetRect(handMenuRoot.Find("EyeMaxToggle"), new Vector2(0f, 19f), new Vector2(176f, 44f));
        SetRect(handMenuRoot.Find("PentaxToggle"), new Vector2(0f, -38f), new Vector2(176f, 44f));
        SetRect(handMenuRoot.Find("EndoSoundToggle"), new Vector2(0f, -95f), new Vector2(176f, 44f));

        NormalizeToggleVisual(handMenuRoot.Find("EyeMaxToggle"));
        NormalizeToggleVisual(handMenuRoot.Find("PentaxToggle"));
        NormalizeToggleVisual(handMenuRoot.Find("EndoSoundToggle"));
    }

    private static void NormalizeToggleVisual(Transform toggle)
    {
        if (toggle == null)
            return;

        SetRect(toggle.Find("LeftAccent"), new Vector2(-81f, 0f), new Vector2(3f, 24f));
        SetRect(toggle.Find("Label"), new Vector2(-22f, 0f), new Vector2(112f, 24f));
        TMP_Text label = toggle.Find("Label") != null ? toggle.Find("Label").GetComponent<TMP_Text>() : null;
        if (label != null)
            label.fontSize = 12f;

        Transform oldDot = toggle.Find("ToggleDot");
        if (oldDot != null)
            oldDot.gameObject.SetActive(false);

        Transform stateTransform = toggle.Find("ActionState");
        TMP_Text state = stateTransform != null ? stateTransform.GetComponent<TMP_Text>() : null;
        if (state == null)
            state = CreateText(toggle, "ActionState", "READY", 8.5f, FontStyles.Bold, new Vector2(58f, 0f), new Vector2(48f, 20f));

        SetRect(state.transform, new Vector2(58f, 0f), new Vector2(48f, 20f));
        if (state != null)
            state.fontSize = 8.5f;

        BoxCollider collider = toggle.GetComponent<BoxCollider>();
        if (collider != null)
        {
            collider.size = new Vector3(186f, 52f, 44f);
            collider.center = new Vector3(0f, 0f, -6f);
        }
    }

    private static void SetRect(Transform target, Vector2 position, Vector2 size)
    {
        if (target is RectTransform rect)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }

    private void BindEyeMaxPanelReferences()
    {
        if (eyeMaxPanel == null)
            return;

        eyeMaxPanel.anchoredPosition = processorPanelOffset;
        eyeMaxPanel.sizeDelta = EyeMaxPanelSize;

        Image panelImage = FindChildComponent<Image>(eyeMaxPanel, "EyeMaxImage");
        if (panelImage == null)
        {
            panelImage = CreateImage(eyeMaxPanel, "EyeMaxImage", Vector2.zero, new Vector2(1048f, 356f));
            panelImage.transform.SetAsFirstSibling();
        }

        RectTransform imageRect = panelImage.GetComponent<RectTransform>();
        if (imageRect != null)
        {
            imageRect.anchoredPosition = Vector2.zero;
            imageRect.sizeDelta = EyeMaxImageSize;
        }

        panelImage.sprite = eyeMaxSprite;
        panelImage.preserveAspect = true;
        panelImage.color = Color.white;
        panelImage.raycastTarget = false;

        RebindEyeButton("EyeMaxPowerButton", new Vector2(-177f, -8f), 58f, () => ledController?.PowerOnToggle());
        RebindEyeButton("EyeMaxWhiteBalanceButton", new Vector2(225f, 61f), 48f, () => ledController?.PressWhiteBalance());
        RebindEyeButton("EyeMaxFrameButton", new Vector2(318f, 61f), 48f, () => ledController?.PressFrame());
        RebindEyeButton("EyeMaxInOutButton", new Vector2(413f, 61f), 48f, () => ledController?.PressInOut());
        RebindEyeButton("EyeMaxLedButton", new Vector2(225f, -63f), 48f, () => ledController?.PressLED());
        RebindEyeButton("EyeMaxMinusButton", new Vector2(318f, -63f), 48f, () => ledController?.PressLEDMinus());
        RebindEyeButton("EyeMaxPlusButton", new Vector2(413f, -63f), 48f, () => ledController?.PressLEDPlus());
    }

    private void EnsureEyeMacPanel()
    {
        EnsureEditorSprite();

        if (eyeMacPanelInstance == null)
        {
            Transform existingPanel = FindDeepChild(transform, "EyeMaxProcessorPanel");
            if (existingPanel == null)
                existingPanel = FindSceneObjectByExactName("EyeMaxProcessorPanel");

            if (existingPanel != null)
            {
                existingPanel.SetParent(transform, false);
                eyeMacPanelInstance = existingPanel.gameObject;
                eyeMacPanelInstance.SetActive(false);
                missingEyeMaxPanelWarningLogged = false;
            }
            else if (allowRuntimeProcessorPanelFallback)
            {
                if (eyeMacPanelPrefab == null)
                    eyeMacPanelPrefab = Resources.Load<GameObject>("EyeMac");

                if (eyeMacPanelPrefab != null)
                {
                    eyeMacPanelInstance = Instantiate(eyeMacPanelPrefab, transform);
                    eyeMacPanelInstance.name = "EyeMaxProcessorPanel";
                    eyeMacPanelInstance.SetActive(false);
                    MarkObjectDirty(eyeMacPanelInstance);
                }
                else
                {
                    EnsureLegacyEyeMaxPanel();
                    return;
                }
            }
            else
            {
                EnsureLegacyEyeMaxPanel();
                return;
            }
        }

        eyeMaxPanel = null;
        PositionEyeMacPrefabPanel();
        ConfigureEyeMacPrefabPanel();
        if (!eyeMaxEnabled && eyeMacPanelInstance != null)
            eyeMacPanelInstance.SetActive(false);
    }

    private static Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child != null && child.name == childName)
                return child;

            Transform nested = FindDeepChild(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static Transform FindSceneObjectByExactName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        Transform[] transforms = FindObjectsOfType<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];
            if (candidate != null && string.Equals(candidate.name, objectName, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        return null;
    }

    private bool IsCurrentEyeMacPrefabInstance(GameObject candidate)
    {
        if (candidate == null)
            return false;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(candidate);
            return prefabPath == "Assets/Hxtend/EyeMac.prefab";
        }
#endif

        return candidate.GetComponent<SpriteRenderer>() != null;
    }

    private void EnsureLegacyEyeMaxPanel()
    {
        eyeMacPanelInstance = null;

        if (eyeMaxPanel == null)
        {
            Transform existingPanel = transform.Find("EyeMaxProcessorPanel");
            eyeMaxPanel = existingPanel as RectTransform;
        }

        if (eyeMaxPanel == null)
            BuildEyeMaxPanel();
        else
            BindEyeMaxPanelReferences();
    }

    private void PositionEyeMacPrefabPanel()
    {
        if (eyeMacPanelInstance == null)
            return;

        Transform panelTransform = eyeMacPanelInstance.transform;
        panelTransform.SetParent(transform, false);
        panelTransform.localPosition = new Vector3(processorPanelOffset.x, processorPanelOffset.y - 18f, -8f);
        panelTransform.localRotation = Quaternion.identity;
        panelTransform.localScale = Vector3.one * 78f;
    }

    private void ConfigureEyeMacPrefabPanel()
    {
        if (eyeMacPanelInstance == null)
            return;

        LED panelLed = eyeMacPanelInstance.GetComponent<LED>();
        if (panelLed != null)
            panelLed.ForceRemoteOnlyMode();

        SpriteRenderer spriteRenderer = eyeMacPanelInstance.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            if (eyeMaxSprite != null)
                spriteRenderer.sprite = eyeMaxSprite;
            spriteRenderer.color = Color.white;
            spriteRenderer.sortingOrder = 8;
        }

        SuppressEyeMacPrefabButtonVisuals();

        List<StatefulInteractable> buttons = GetOrCreateEyeMacButtonInteractables();

        if (buttons.Count < 7)
            return;

        buttons.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
        StatefulInteractable power = buttons[0];

        List<StatefulInteractable> controlButtons = new List<StatefulInteractable>();
        for (int i = 1; i < buttons.Count; i++)
            controlButtons.Add(buttons[i]);

        controlButtons.Sort((a, b) =>
        {
            int row = b.transform.localPosition.y.CompareTo(a.transform.localPosition.y);
            return row != 0 ? row : a.transform.localPosition.x.CompareTo(b.transform.localPosition.x);
        });

        PreparePrefabProcessorButton(power, () => ledController?.PowerOnToggle());
        PreparePrefabProcessorButton(controlButtons[0], () => ledController?.PressWhiteBalance());
        PreparePrefabProcessorButton(controlButtons[1], () => ledController?.PressFrame());
        PreparePrefabProcessorButton(controlButtons[2], () => ledController?.PressInOut());
        PreparePrefabProcessorButton(controlButtons[3], () => ledController?.PressLED());
        PreparePrefabProcessorButton(controlButtons[4], () => ledController?.PressLEDMinus());
        PreparePrefabProcessorButton(controlButtons[5], () => ledController?.PressLEDPlus());

        MarkObjectDirty(eyeMacPanelInstance);
    }

    private void PreparePrefabProcessorButton(StatefulInteractable interactable, UnityAction fallbackAction)
    {
        if (interactable == null)
            return;

        Transform buttonRoot = interactable.transform;
        MakeProcessorButtonInvisible(buttonRoot);

        Collider[] colliders = buttonRoot.GetComponents<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = true;
        }

        interactable.enabled = true;
        EnsureInteractableColliders(interactable);

        Button button = buttonRoot.GetComponent<Button>();
        DisableUnityButtonRoute(button);

        HxtendDirectTapProxy tapProxy = buttonRoot.GetComponent<HxtendDirectTapProxy>();
        if (tapProxy == null)
            tapProxy = buttonRoot.gameObject.AddComponent<HxtendDirectTapProxy>();

        tapProxy.Configure(fallbackAction, ProcessorPanelTapCooldown, MinimumIntentionalPressSeconds);

        BindProcessorInteractable(interactable, tapProxy.InvokeFromUnityEvent, true);
    }

    private static void BindProcessorInteractable(StatefulInteractable interactable, UnityAction runtimeAction, bool preferHierarchyPersistentListeners)
    {
        if (interactable == null || runtimeAction == null)
            return;

        interactable.OnClicked.RemoveListener(runtimeAction);
        interactable.OnClicked.RemoveAllListeners();

        if (preferHierarchyPersistentListeners && HasValidPersistentClickListener(interactable))
            return;

        interactable.OnClicked.AddListener(runtimeAction);
    }

    private static bool HasValidPersistentClickListener(StatefulInteractable interactable)
    {
        if (interactable == null || interactable.OnClicked == null)
            return false;

        int count = interactable.OnClicked.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (interactable.OnClicked.GetPersistentTarget(i) != null &&
                !string.IsNullOrWhiteSpace(interactable.OnClicked.GetPersistentMethodName(i)))
            {
                return true;
            }
        }

        return false;
    }

    private List<StatefulInteractable> GetOrCreateEyeMacButtonInteractables()
    {
        List<StatefulInteractable> buttons = new List<StatefulInteractable>();
        if (eyeMacPanelInstance == null)
            return buttons;

        Transform[] children = eyeMacPanelInstance.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child == eyeMacPanelInstance.transform)
                continue;

            if (!child.name.StartsWith("PressableButtonHoloLens2Circular_48x48"))
                continue;

            StatefulInteractable interactable = child.GetComponent<StatefulInteractable>();
            if (interactable == null)
                interactable = child.gameObject.AddComponent<StatefulInteractable>();

            EnsureInteractableColliders(interactable);

            buttons.Add(interactable);
        }

        return buttons;
    }

    private static void EnsureInteractableColliders(StatefulInteractable interactable)
    {
        if (interactable == null)
            return;

        Collider[] colliders = interactable.GetComponents<Collider>();
        interactable.colliders.Clear();
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                interactable.colliders.Add(colliders[i]);
        }

        if (interactable.colliders.Count == 0)
        {
            BoxCollider fallbackCollider = interactable.gameObject.AddComponent<BoxCollider>();
            fallbackCollider.enabled = true;
            fallbackCollider.isTrigger = false;
            interactable.colliders.Add(fallbackCollider);
        }
    }

    private void SuppressEyeMacPrefabButtonVisuals()
    {
        if (eyeMacPanelInstance == null || visualsSuppressedForPanel == eyeMacPanelInstance)
            return;

        visualsSuppressedForPanel = eyeMacPanelInstance;

        SpriteRenderer panelSprite = eyeMacPanelInstance.GetComponent<SpriteRenderer>();
        Renderer[] renderers = eyeMacPanelInstance.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == panelSprite)
                continue;

            renderers[i].enabled = false;
        }

        if (panelSprite != null)
        {
            panelSprite.enabled = true;
            if (eyeMaxSprite != null)
                panelSprite.sprite = eyeMaxSprite;
            panelSprite.color = Color.white;
        }
    }

    private static void PrepareProcessorButton(StatefulInteractable interactable)
    {
        if (interactable == null)
            return;

        MakeProcessorButtonInvisible(interactable.transform);

        interactable.enabled = true;

        Button button = interactable.GetComponent<Button>();
        if (button != null)
            button.interactable = true;

        EnsureInteractableColliders(interactable);
    }

    private static void MakeProcessorButtonInvisible(Transform buttonRoot)
    {
        if (buttonRoot == null)
            return;

        Renderer[] renderers = buttonRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = false;

        Graphic[] graphics = buttonRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Color color = graphics[i].color;
            color.a = 0f;
            graphics[i].color = color;
            graphics[i].raycastTarget = false;
        }
    }

    private void BuildEyeMaxPanel()
    {
        eyeMaxPanel = CreateRect(transform, "EyeMaxProcessorPanel", processorPanelOffset, EyeMaxPanelSize);
        Image background = eyeMaxPanel.gameObject.AddComponent<Image>();
        background.color = new Color32(2, 9, 12, 22);
        background.raycastTarget = false;

        Image panelImage = CreateImage(eyeMaxPanel, "EyeMaxImage", Vector2.zero, EyeMaxImageSize);
        panelImage.sprite = eyeMaxSprite;
        panelImage.preserveAspect = true;
        panelImage.color = Color.white;

        CreateEyeButton("EyeMaxPowerButton", new Vector2(-177f, -8f), 58f, () => ledController?.PowerOnToggle());
        CreateEyeButton("EyeMaxWhiteBalanceButton", new Vector2(225f, 61f), 48f, () => ledController?.PressWhiteBalance());
        CreateEyeButton("EyeMaxFrameButton", new Vector2(318f, 61f), 48f, () => ledController?.PressFrame());
        CreateEyeButton("EyeMaxInOutButton", new Vector2(413f, 61f), 48f, () => ledController?.PressInOut());
        CreateEyeButton("EyeMaxLedButton", new Vector2(225f, -63f), 48f, () => ledController?.PressLED());
        CreateEyeButton("EyeMaxMinusButton", new Vector2(318f, -63f), 48f, () => ledController?.PressLEDMinus());
        CreateEyeButton("EyeMaxPlusButton", new Vector2(413f, -63f), 48f, () => ledController?.PressLEDPlus());

        MarkObjectDirty(eyeMaxPanel.gameObject);
    }

    private StatefulInteractable CreateProcessorToggle(Transform parent, string name, string label, Vector2 position, UnityAction action, bool enabledProcessor)
    {
        RectTransform root = CreateRect(parent, name, position, new Vector2(176f, 44f));
        Image background = root.gameObject.AddComponent<Image>();
        background.color = enabledProcessor ? new Color32(7, 25, 29, 238) : new Color32(7, 14, 17, 190);
        Outline outline = root.gameObject.AddComponent<Outline>();
        outline.effectColor = enabledProcessor ? new Color32(91, 235, 248, 58) : new Color32(80, 96, 104, 42);
        outline.effectDistance = new Vector2(1f, -1f);

        RectTransform accent = CreateRect(root, "LeftAccent", new Vector2(-81f, 0f), new Vector2(3f, 24f));
        Image accentImage = accent.gameObject.AddComponent<Image>();
        accentImage.color = enabledProcessor ? new Color32(82, 230, 242, 175) : new Color32(72, 82, 88, 120);
        accentImage.raycastTarget = false;

        CreateText(root, "Label", label, 12f, FontStyles.Bold, new Vector2(-22f, 0f), new Vector2(112f, 24f));
        TMP_Text stateText = CreateText(root, "ActionState", enabledProcessor ? "READY" : "OFF", 8.5f, FontStyles.Bold, new Vector2(58f, 0f), new Vector2(48f, 20f));
        stateText.color = enabledProcessor ? new Color32(142, 255, 218, 255) : new Color32(113, 130, 138, 255);

        HxtendDirectTapProxy tapProxy = root.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(action, ProcessorToggleTapCooldown, MinimumIntentionalPressSeconds);

        Button button = root.gameObject.AddComponent<Button>();
        DisableUnityButtonRoute(button);

        BoxCollider collider = root.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(186f, 52f, 44f);
        collider.center = new Vector3(0f, 0f, -6f);

        StatefulInteractable interactable = root.gameObject.AddComponent<StatefulInteractable>();
        interactable.enabled = enabledProcessor;
        interactable.colliders.Add(collider);
        BindProcessorInteractable(interactable, tapProxy.InvokeFromUnityEvent, false);
        ConfigureToggleSelectionGate(interactable);
        return interactable;
    }

    private void RebindToggle(StatefulInteractable interactable, UnityAction action, bool enabledProcessor)
    {
        if (interactable == null)
            return;

        interactable.enabled = enabledProcessor;
        HxtendDirectTapProxy tapProxy = interactable.GetComponent<HxtendDirectTapProxy>();
        if (tapProxy == null)
            tapProxy = interactable.gameObject.AddComponent<HxtendDirectTapProxy>();

        tapProxy.Configure(action, ProcessorToggleTapCooldown, MinimumIntentionalPressSeconds);
        BindProcessorInteractable(interactable, tapProxy.InvokeFromUnityEvent, false);
        ConfigureToggleSelectionGate(interactable);

        Button button = interactable.GetComponent<Button>();
        DisableUnityButtonRoute(button);
    }

    private void CreateEyeButton(string name, Vector2 position, float radius, UnityAction action)
    {
        Vector2 size = Vector2.one * (radius * 2f);
        RectTransform root = CreateRect(eyeMaxPanel, name, position, size);
        Image hitImage = root.gameObject.AddComponent<Image>();
        hitImage.color = new Color32(92, 236, 248, 1);

        HxtendDirectTapProxy tapProxy = root.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(action, ProcessorPanelTapCooldown, MinimumIntentionalPressSeconds);

        Button button = root.gameObject.AddComponent<Button>();
        DisableUnityButtonRoute(button);

        SphereCollider collider = root.gameObject.AddComponent<SphereCollider>();
        collider.radius = radius * EyeButtonColliderScale;
        collider.center = new Vector3(0f, 0f, -3f);

        StatefulInteractable interactable = root.gameObject.AddComponent<StatefulInteractable>();
        interactable.colliders.Add(collider);
        BindProcessorInteractable(interactable, tapProxy.InvokeFromUnityEvent, false);
    }

    private void RebindEyeButton(string name, Vector2 position, float radius, UnityAction action)
    {
        if (eyeMaxPanel == null)
            return;

        Transform buttonTransform = eyeMaxPanel.Find(name);
        if (buttonTransform == null)
        {
            CreateEyeButton(name, position, radius, action);
            return;
        }

        RectTransform rect = buttonTransform as RectTransform;
        if (rect != null)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = Vector2.one * (radius * 2f);
        }

        Image hitImage = buttonTransform.GetComponent<Image>();
        if (hitImage != null)
        {
            hitImage.color = new Color32(92, 236, 248, 1);
            hitImage.raycastTarget = true;
        }

        BoxCollider oldBoxCollider = buttonTransform.GetComponent<BoxCollider>();
        if (oldBoxCollider != null)
        {
            if (Application.isPlaying)
                Destroy(oldBoxCollider);
            else
                DestroyImmediate(oldBoxCollider);
        }

        SphereCollider collider = buttonTransform.GetComponent<SphereCollider>();
        if (collider == null)
            collider = buttonTransform.gameObject.AddComponent<SphereCollider>();

        collider.radius = radius * EyeButtonColliderScale;
        collider.center = new Vector3(0f, 0f, -3f);

        StatefulInteractable interactable = buttonTransform.GetComponent<StatefulInteractable>();
        if (interactable != null)
        {
            interactable.colliders.Clear();
            interactable.colliders.Add(collider);
        }

        Button button = buttonTransform.GetComponent<Button>();
        DisableUnityButtonRoute(button);

        if (interactable != null)
        {
            HxtendDirectTapProxy tapProxy = buttonTransform.GetComponent<HxtendDirectTapProxy>();
            if (tapProxy == null)
                tapProxy = buttonTransform.gameObject.AddComponent<HxtendDirectTapProxy>();
            tapProxy.Configure(action, ProcessorPanelTapCooldown, MinimumIntentionalPressSeconds);
            BindProcessorInteractable(interactable, tapProxy.InvokeFromUnityEvent, false);
        }
    }

    private static void DisableUnityButtonRoute(Button button)
    {
        if (button == null)
            return;

        button.onClick.RemoveAllListeners();
        button.interactable = false;
        button.enabled = false;
    }

    private void ShowPalmHandMenu()
    {
        if (!IsProfileFlowReadyForProcessorPanel())
            return;

        SetPalmHandMenuVisible(true);
    }

    public void ForceHideForStartupFlow()
    {
        SetPalmHandMenuVisible(false);
        SetEyeMaxPanelActive(false);
    }

    private void HidePalmHandMenu()
    {
        SetPalmHandMenuVisible(false);
    }

    private void HidePalmMenuWhenHandIsGone()
    {
        if (handMenuCanvasGroup == null || handMenuCanvasGroup.alpha <= 0.01f || handMenuSolver == null)
            return;

        Handedness activeHand = handMenuSolver.CurrentTrackedHandedness;
        if (activeHand != Handedness.Left && activeHand != Handedness.Right && activeHand != Handedness.Both)
            HidePalmHandMenu();
    }

    private void SetPalmHandMenuVisible(bool visible)
    {
        if (handMenuCanvasGroup == null && handMenuRoot != null)
            handMenuCanvasGroup = handMenuRoot.GetComponent<CanvasGroup>();

        if (handMenuCanvas == null && handMenuRoot != null)
            handMenuCanvas = handMenuRoot.GetComponent<Canvas>();

        if (handMenuCanvasGroup == null)
            return;

        if (handMenuCanvas != null)
            handMenuCanvas.enabled = visible;

        handMenuCanvasGroup.alpha = visible ? 1f : 0f;
        handMenuCanvasGroup.interactable = visible;
        handMenuCanvasGroup.blocksRaycasts = visible;

        if (visible)
            FacePalmMenuToCamera();
    }

    private void FacePalmMenuToCamera()
    {
        if (handMenuRoot == null || handMenuCanvasGroup == null || handMenuCanvasGroup.alpha <= 0.01f)
            return;

        Camera camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        if (camera == null)
            return;

        Vector3 direction = handMenuRoot.position - camera.transform.position;
        if (direction.sqrMagnitude < 0.0001f)
            direction = camera.transform.forward;

        handMenuRoot.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        handMenuRoot.localScale = Vector3.one * 0.00062f;
    }

    private void OnConnectionChanged(bool online)
    {
        Refresh();
    }

    private void OnEyeMaxToggle()
    {
        if (!IsOppositeHandSelection(eyeMaxToggle))
            return;

        if (Application.isPlaying && Time.unscaledTime - lastEyeMaxToggleTime < 0.2f)
            return;

        lastEyeMaxToggleTime = Application.isPlaying ? Time.unscaledTime : -10f;

        if (!IsProfileFlowReadyForProcessorPanel())
        {
            eyeMaxEnabled = false;
            Refresh();
            return;
        }

        bool online = ledController != null && (ledController.IsProcessorOnline || ledController.ForceOnlineForTesting || ledController.ShowPanelForTesting);
        if (!online)
            ledController?.CheckStatus();

        eyeMaxEnabled = !eyeMaxEnabled;
        Refresh();
    }

    private void OnPentaxToggle()
    {
        if (!IsOppositeHandSelection(pentaxToggle))
            return;

        ForceToggleOff(pentaxToggle);
    }

    private void OnEndoSoundToggle()
    {
        if (!IsOppositeHandSelection(endoSoundToggle))
            return;

        ForceToggleOff(endoSoundToggle);
    }

    private bool IsOppositeHandSelection(StatefulInteractable interactable)
    {
        if (interactable == null || handMenuSolver == null)
            return true;

        Handedness menuHand = handMenuSolver.CurrentTrackedHandedness;
        if (menuHand != Handedness.Left && menuHand != Handedness.Right)
            return true;

        if (interactable.interactorsSelecting == null || interactable.interactorsSelecting.Count == 0)
        {
            if (lastToggleSelectionHand.TryGetValue(interactable, out Handedness lastHand) &&
                lastToggleSelectionTime.TryGetValue(interactable, out float lastTime) &&
                Time.unscaledTime - lastTime < 0.75f)
            {
                return lastHand != menuHand;
            }

            return true;
        }

        for (int i = 0; i < interactable.interactorsSelecting.Count; i++)
        {
            if (interactable.interactorsSelecting[i] is IHandedInteractor handedInteractor)
            {
                Handedness selectingHand = handedInteractor.Handedness;
                if (selectingHand == Handedness.Left || selectingHand == Handedness.Right)
                    return selectingHand != menuHand;
            }
        }

        return true;
    }

    private void ConfigureToggleSelectionGate(StatefulInteractable interactable)
    {
        if (interactable == null)
            return;

        interactable.selectEntered.RemoveListener(OnToggleSelectEntered);
        interactable.selectEntered.AddListener(OnToggleSelectEntered);
    }

    private void OnToggleSelectEntered(SelectEnterEventArgs args)
    {
        StatefulInteractable interactable = args.interactableObject as StatefulInteractable;
        if (interactable == null || args.interactorObject == null)
            return;

        if (args.interactorObject is IHandedInteractor handedInteractor)
        {
            lastToggleSelectionHand[interactable] = handedInteractor.Handedness;
            lastToggleSelectionTime[interactable] = Time.unscaledTime;
        }
    }

    private void Refresh()
    {
        bool online = ledController != null && (ledController.IsProcessorOnline || ledController.ForceOnlineForTesting || ledController.ShowPanelForTesting);
        bool flowReady = IsProfileFlowReadyForProcessorPanel();
        if (!Application.isPlaying && ledController != null && ledController.ShowPanelForTesting)
            eyeMaxEnabled = true;

        if (!flowReady)
            eyeMaxEnabled = false;

        if (statusDot != null)
            statusDot.color = online ? new Color32(55, 255, 127, 255) : new Color32(255, 70, 70, 255);

        if (statusText != null)
        {
            statusText.text = online ? "SERVER\nCONNECTED" : "SERVER\nDISCONNECTED";
            statusText.fontSize = 7.8f;
            statusText.color = online ? new Color32(150, 255, 195, 255) : new Color32(255, 148, 148, 255);
        }

        SetProcessorButtonState(eyeMaxToggle, eyeMaxEnabled, flowReady);
        SetProcessorButtonState(pentaxToggle, false, false);
        SetProcessorButtonState(endoSoundToggle, false, false);

        SetEyeMaxPanelActive(flowReady && eyeMaxEnabled);
    }

    private bool IsProfileFlowReadyForProcessorPanel()
    {
        if (!Application.isPlaying)
            return true;

        if (HxtendHandTrackingTutorial.IsTutorialActive)
            return false;

        if (profileSelector == null)
            profileSelector = FindObjectOfType<UserProfileSelectorMRTK3>(true);

        if (profileSelector != null && !profileSelector.IsExperienceActive)
            return false;

        if (runtimeApi == null)
            runtimeApi = FindObjectOfType<jc_api>(true);

        return runtimeApi != null && runtimeApi.IsExperienceActive;
    }

    public void SetEyeMaxPanelVisibleFromDashboard(bool visible)
    {
        lastEyeMaxToggleTime = Application.isPlaying ? Time.unscaledTime : -10f;
        eyeMaxEnabled = visible;

        if (ledController == null)
            ledController = LED.EnsureRemoteController();

        if (visible && eyeMacPanelInstance == null && eyeMaxPanel == null)
            EnsureEyeMacPanel();

        Refresh();
        SetEyeMaxPanelActive(visible);
        // Dashboard visibility changes happen outside the hand-menu toggle.
        // Recalculate the shared pose immediately when the panel opens/closes.
        HxtendRuntimeFeatureRestorer.RefreshRuntimeAuxiliaryPose();
    }

    private void SetEyeMaxPanelActive(bool active)
    {
        bool wasActive = IsEyeMaxPanelActive;

        if (active && eyeMacPanelInstance == null && eyeMaxPanel == null)
            EnsureEyeMacPanel();

        if (eyeMacPanelInstance != null)
        {
            // The initial local offset is only a bootstrap position. Once the
            // panel is active, HxtendRuntimeFeatureRestorer owns its world
            // position beside the radar; resetting it on every Refresh would
            // make it jump back behind the menu bar.
            if (!wasActive)
                PositionEyeMacPrefabPanel();
            ConfigureEyeMacPrefabPanel();
            ledController?.SetControlledObject(null);
            eyeMacPanelInstance.SetActive(active);
        }

        if (eyeMaxPanel != null)
        {
            ledController?.SetControlledObject(null);
            eyeMaxPanel.gameObject.SetActive(active);
        }

        if (wasActive != IsEyeMaxPanelActive)
            HxtendRuntimeFeatureRestorer.RefreshRuntimeAuxiliaryPose();
    }

    private void ForceToggleOff(StatefulInteractable toggle)
    {
        SetProcessorButtonState(toggle, false, false);
    }

    private void ForceToggleState(StatefulInteractable toggle, bool state)
    {
        SetProcessorButtonState(toggle, state, state);
    }

    private static void SetProcessorButtonState(StatefulInteractable buttonInteractable, bool active, bool available)
    {
        if (buttonInteractable == null)
            return;

        buttonInteractable.enabled = available;

        Button button = buttonInteractable.GetComponent<Button>();
        DisableUnityButtonRoute(button);

        Image background = buttonInteractable.GetComponent<Image>();
        if (background != null)
            background.color = !available
                ? new Color32(7, 14, 17, 190)
                : active ? new Color32(6, 42, 47, 242) : new Color32(7, 25, 29, 238);

        Outline outline = buttonInteractable.GetComponent<Outline>();
        if (outline != null)
            outline.effectColor = !available
                ? new Color32(80, 96, 104, 42)
                : active ? new Color32(102, 255, 235, 120) : new Color32(91, 235, 248, 58);

        Transform accent = buttonInteractable.transform.Find("LeftAccent");
        Image accentImage = accent != null ? accent.GetComponent<Image>() : null;
        if (accentImage != null)
            accentImage.color = !available
                ? new Color32(72, 82, 88, 120)
                : active ? new Color32(111, 255, 231, 225) : new Color32(82, 230, 242, 175);

        Transform oldDot = buttonInteractable.transform.Find("ToggleDot");
        if (oldDot != null)
            oldDot.gameObject.SetActive(false);

        Transform stateTransform = buttonInteractable.transform.Find("ActionState");
        TMP_Text stateText = stateTransform != null ? stateTransform.GetComponent<TMP_Text>() : null;
        if (stateText != null)
        {
            stateText.text = !available ? "OFF" : active ? "OPEN" : "READY";
            stateText.color = !available
                ? new Color32(113, 130, 138, 255)
                : active ? new Color32(132, 255, 229, 255) : new Color32(142, 255, 218, 255);
        }
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text CreateText(Transform parent, string name, string text, float fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(225, 250, 255, 255);
        label.raycastTarget = false;
        return label;
    }

    private static Image CreateImage(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
    {
        if (parent == null)
            return null;

        Transform child = parent.Find(childName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private static void CreateLine(Transform parent, string name, Vector2 position, Vector2 size, Color32 color)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void EnsureEditorSprite()
    {
#if UNITY_EDITOR
        TextureImporter importer = AssetImporter.GetAtPath("Assets/Logos/EyeMac.png") as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        if (eyeMaxSprite == null)
            eyeMaxSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Logos/EyeMac.png");

        if (eyeMacPanelPrefab == null)
            eyeMacPanelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Hxtend/EyeMac.prefab");
#endif
    }

    private static void DestroyObject(GameObject target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private void MarkSelfDirty()
    {
        MarkObjectDirty(gameObject);
    }

    private static void MarkObjectDirty(GameObject target)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && target != null)
        {
            EditorUtility.SetDirty(target);
            if (target.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(target.scene);
        }
#endif
    }
}
