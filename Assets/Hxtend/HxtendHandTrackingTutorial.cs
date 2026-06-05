using System.Collections;
using System.Collections.Generic;
using MixedReality.Toolkit;
using MixedReality.Toolkit.Input;
using MixedReality.Toolkit.Subsystems;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;
#if UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class HxtendHandTrackingTutorial : MonoBehaviour
{
    private const string TutorialDoneKey = "HXTEND_HAND_TRACKING_TUTORIAL_DONE_V2";

    [Header("Tutorial Assets")]
    [SerializeField] private Texture2D handGifTexture;
    [SerializeField] private Texture2D[] handFrames;
    [SerializeField] private GameObject openHandCoachPrefab;

    [Header("Runtime UI")]
    [SerializeField] private GameObject tutorialRoot;
    [SerializeField] private RawImage gestureImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text stepText;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Image progressFill;
    [SerializeField] private Image gestureGlow;
    [SerializeField] private GameObject progressBarObject;
    [SerializeField] private Canvas tutorialCanvas;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private HxtendLanguageManager languageManager;

    [Header("Timing")]
    [SerializeField] private float minimumStepSeconds = 1.2f;
    [SerializeField] private float handStableSeconds = 4f;
    [SerializeField] private float handInstructionSeconds = 4f;
    [SerializeField] private float completeMessageSeconds = 1.35f;
    [SerializeField] private float distanceFromCamera = 1.75f;
    [SerializeField] private float verticalOffset = 0f;
    [SerializeField] private int placementSettleFrames = 10;
    [SerializeField] private float frameRate = 12f;
    [SerializeField] private float handGuideMaxDepthMeters = 2.25f;

    [Header("Development")]
    [SerializeField] private bool resetTutorialInInspector;
    [SerializeField] private bool forceRunInEditor = true;
    [SerializeField] private bool allowTimedEditorPreview = true;
    [SerializeField] private bool forceQuestHandTrackingProbe = true;

    private AudioSource audioSource;
    private bool tutorialRunning;
    private bool handDetectedThisStep;
    private Texture2D[] activeFrames;
    private RectTransform tutorialRect;
    private RectTransform gestureRect;
    private RectTransform progressFillRect;
    private RectTransform pointerValidationTarget;
    private Vector2 gestureBasePosition;
    private Vector2 gestureBaseSize;
    private GameObject coachRoot;
    private GameObject detectionFrameObject;
    private GameObject openHandCoach;
    private Coroutine placementSettleRoutine;
    private Transform leftCoachHand;
    private Transform rightCoachHand;
    private readonly List<Renderer> coachRenderers = new List<Renderer>();
    private TutorialStep currentStep;
    private float frameTimer;
    private int frameIndex;
    private float lastQuestHandProbeAttempt = -10f;
    private float lastHandPointerSeenTime = -10f;
    private bool handPointerHoveringPanel;
    private static AudioClip successClip;
    public static bool IsTutorialActive { get; private set; }
    private const float CoachCanvasScale = 820f;

#if XR_HANDS
    private static readonly List<UnityEngine.XR.Hands.XRHandSubsystem> XrHandSubsystems = new List<UnityEngine.XR.Hands.XRHandSubsystem>();
#endif

    private enum TutorialStep
    {
        None,
        Hands,
        Complete
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject androidTextToSpeech;
    private AndroidJavaObject androidActivity;
    private AndroidJavaObject androidLocale;
    private TutorialTtsInitListener androidTtsListener;
    private bool androidTtsReady;
    private string queuedSpeech;
#endif

    public bool HasCompletedTutorial => PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1;

    private void Awake()
    {
        LoadFallbackTextures();

        EnsureCameraTransform();

        EnsureAudioSource();
        ResolveLanguageManager();
        EnsureTutorialUi();
        WarmLocalizedVoice();
        SetTutorialVisible(false);
    }

    private void OnEnable()
    {
        ResolveLanguageManager();
        if (languageManager != null)
            languageManager.LanguageChanged += OnLanguageChanged;
    }

    private void OnDisable()
    {
        if (languageManager != null)
            languageManager.LanguageChanged -= OnLanguageChanged;

        if (tutorialRunning)
            SetTutorialRuntimeActive(false);
    }

    private void OnValidate()
    {
        LoadFallbackTextures();

        if (resetTutorialInInspector)
        {
            resetTutorialInInspector = false;
            ResetTutorialProgress();
        }
    }

    private void Update()
    {
        AnimateGestureFrames();
        AnimateCoach();
    }

    private void LoadFallbackTextures()
    {
        if (handGifTexture == null)
            handGifTexture = Resources.Load<Texture2D>("HxtendTutorial/HandTransparent");

        if (handGifTexture == null)
            handGifTexture = CreatePlaceholderTexture(new Color32(70, 235, 255, 255), new Color32(5, 24, 32, 255), "HAND");

        if (handFrames == null || handFrames.Length == 0)
            handFrames = Resources.LoadAll<Texture2D>("HxtendTutorial/HandFrames");

        SortFramesByName(handFrames);
    }

    public bool ShouldRunTutorial()
    {
#if UNITY_EDITOR
        if (forceRunInEditor)
            return true;
#endif
        return !HasCompletedTutorial;
    }

    private static void SortFramesByName(Texture2D[] frames)
    {
        if (frames == null || frames.Length < 2)
            return;

        System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a != null ? a.name : string.Empty, b != null ? b.name : string.Empty));
    }

    public IEnumerator RunIfNeeded()
    {
        if (!ShouldRunTutorial())
            yield break;

        yield return RunTutorial();
    }

    public IEnumerator RunTutorial()
    {
        if (tutorialRunning)
            yield break;

        tutorialRunning = true;
        SetTutorialRuntimeActive(true);
        EnsureAudioSource();
        EnsureCameraTransform();
        EnsureQuestHandTrackingProbe(true);
        ResolveLanguageManager();
        EnsureTutorialUi();
        PlaceInFrontOfCamera();
        SetTutorialVisible(true);
        StartPlacementSettle();
        SpeakLocalized("Hand tracking tutorial started.");
        Debug.Log("[HxtendHandTrackingTutorial] Tutorial visible. Camera: " + (cameraTransform != null ? cameraTransform.name : "NULL"));

        yield return RunHandsStep();

        MarkTutorialCompleted();
        ShowCompleted();
        PlaySuccessSound();
        SpeakLocalized("Tutorial completed.");
        yield return new WaitForSeconds(Mathf.Max(0.2f, completeMessageSeconds));

        SetTutorialVisible(false);
        tutorialRunning = false;
        SetTutorialRuntimeActive(false);
    }

    public void ResetTutorialProgress()
    {
        PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.Save();
    }

    public void MarkTutorialCompleted()
    {
        PlayerPrefs.SetInt(TutorialDoneKey, 1);
        PlayerPrefs.Save();
    }

    private IEnumerator RunHandsStep()
    {
        handDetectedThisStep = false;
        handPointerHoveringPanel = false;
        lastHandPointerSeenTime = -10f;
        SetStep(
            TutorialStep.Hands,
            T("STEP 1 OF 1"),
            T("Hand Tracking"),
            T("Aim the hand pointer at this panel for 4 seconds."),
            handGifTexture,
            0f);
        SpeakLocalized("Aim the hand pointer at this panel for four seconds.");

        float elapsed = 0f;
        float stable = 0f;
        bool playedDetected = false;
        while ((stable < handStableSeconds || elapsed < minimumStepSeconds) && !ShouldContinueEditorPreview(elapsed, handInstructionSeconds))
        {
            elapsed += Time.deltaTime;
            EnsureQuestHandTrackingProbe(false);

            if (AreHandsDetected())
            {
                stable += Time.deltaTime;
                handDetectedThisStep = true;

                if (!playedDetected)
                {
                    playedDetected = true;
                    PlaySuccessSound();
                    SetInstruction(T("Pointer detected. Keep aiming at the panel for 4 seconds."));
                    SetStatus(T("Pointer detected"));
                    SpeakLocalized("Pointer detected. Keep aiming at the panel for 4 seconds.");
                }
            }
            else
            {
                stable = 0f;
                if (!handDetectedThisStep)
                {
                    SetInstruction(T("Aim the hand pointer at this panel for 4 seconds."));
                    SetStatus(T("Waiting for hand pointer"));
                }
            }

            SetProgress(Mathf.Clamp01(stable / Mathf.Max(0.1f, handStableSeconds)));
            yield return null;
        }

        if (handDetectedThisStep)
        {
            SetInstruction(T("Hand pointer detected. Ready."));
            SetStatus(T("Ready"));
        }
#if UNITY_EDITOR
        else if (allowTimedEditorPreview)
        {
            SetInstruction(T("Editor preview complete. On Quest Pro, this advances after hands are detected for 4 seconds."));
            SetStatus(T("Ready"));
        }
#endif

        PlaySuccessSound();
        SetProgress(1f);
        yield return new WaitForSeconds(0.55f);
    }

    private void ShowCompleted()
    {
        SetStep(TutorialStep.Complete, string.Empty, T("Tutorial Completed"), string.Empty, null, 1f);

        if (titleText != null)
        {
            titleText.text = T("Tutorial Completed");
            titleText.fontSize = 46f;
            titleText.color = new Color32(138, 255, 198, 255);
            titleText.rectTransform.anchoredPosition = Vector2.zero;
            titleText.rectTransform.sizeDelta = new Vector2(760f, 110f);
        }

        if (stepText != null)
            stepText.text = string.Empty;

        if (instructionText != null)
            instructionText.text = string.Empty;

        if (statusText != null)
            statusText.text = string.Empty;

        if (gestureImage != null)
            gestureImage.gameObject.SetActive(false);

        if (gestureGlow != null)
            gestureGlow.gameObject.SetActive(false);

        if (progressBarObject != null)
            progressBarObject.SetActive(false);

        if (coachRoot != null)
            coachRoot.SetActive(false);
    }

    private bool AreHandsDetected()
    {
        if (IsTutorialPanelPointerActive())
            return true;

        if (TryGetMetaAimHand())
            return true;

        if (TryGetUnityXrHand())
            return true;

        return IsHandTrackedInFront(InputDeviceCharacteristics.Left) ||
               IsHandTrackedInFront(InputDeviceCharacteristics.Right);
    }

    private bool IsTutorialPanelPointerActive()
    {
        return handPointerHoveringPanel || Time.unscaledTime - lastHandPointerSeenTime <= 0.25f;
    }

    private void NotifyTutorialPanelPointer(bool inside)
    {
        handPointerHoveringPanel = inside;
        if (inside)
            lastHandPointerSeenTime = Time.unscaledTime;
    }

    private void EnsureQuestHandTrackingProbe(bool immediate)
    {
        if (!forceQuestHandTrackingProbe)
            return;

        if (!immediate && Time.unscaledTime - lastQuestHandProbeAttempt < 1f)
            return;

        lastQuestHandProbeAttempt = Time.unscaledTime;
        TryGetUnityXrHand();
    }

    private bool TryGetUnityXrHand()
    {
#if XR_HANDS
        XrHandSubsystems.Clear();
        SubsystemManager.GetSubsystems(XrHandSubsystems);

        for (int i = 0; i < XrHandSubsystems.Count; i++)
        {
            UnityEngine.XR.Hands.XRHandSubsystem subsystem = XrHandSubsystems[i];
            if (subsystem == null)
                continue;

            if (!subsystem.running)
            {
                try
                {
                    subsystem.Start();
                }
                catch
                {
                    // The XR loader owns subsystem lifetime on device. If Start is rejected, keep probing below.
                }
            }

            if (subsystem.running)
            {
                subsystem.TryUpdateHands(UnityEngine.XR.Hands.XRHandSubsystem.UpdateType.Dynamic);

                if (subsystem.leftHand.isTracked || subsystem.rightHand.isTracked)
                {
                    Debug.Log("[HxtendHandTrackingTutorial] Hand detected through Unity XR Hands subsystem.");
                    return true;
                }

                UnityEngine.XR.Hands.XRHandSubsystem.UpdateSuccessFlags flags = subsystem.updateSuccessFlags;
                if ((flags & (UnityEngine.XR.Hands.XRHandSubsystem.UpdateSuccessFlags.LeftHandRootPose |
                              UnityEngine.XR.Hands.XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints |
                              UnityEngine.XR.Hands.XRHandSubsystem.UpdateSuccessFlags.RightHandRootPose |
                              UnityEngine.XR.Hands.XRHandSubsystem.UpdateSuccessFlags.RightHandJoints)) != 0)
                {
                    Debug.Log("[HxtendHandTrackingTutorial] Hand update received through Unity XR Hands subsystem.");
                    return true;
                }
            }
        }
#endif
        return false;
    }

    private bool TryGetMetaAimHand()
    {
#if UNITY_INPUT_SYSTEM
        IReadOnlyList<UnityEngine.InputSystem.InputDevice> devices = InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            UnityEngine.InputSystem.InputDevice hand = devices[i];
            if (hand == null || !hand.added || !hand.enabled)
                continue;

            string layout = hand.layout ?? string.Empty;
            string name = hand.name ?? string.Empty;
            string displayName = hand.displayName ?? string.Empty;
            bool isMetaAimHand =
                layout.IndexOf("MetaAimHand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("MetaAimHand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                displayName.IndexOf("Meta Aim Hand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                displayName.IndexOf("Hand Tracking", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (!isMetaAimHand)
                continue;

            if (TryReadButton(hand, "isTracked"))
            {
                Debug.Log("[HxtendHandTrackingTutorial] Hand detected through Meta Aim Hand isTracked.");
                return true;
            }

            Vector3 pointerPosition = TryReadVector3(hand, "devicePosition", out Vector3 devicePosition) ? devicePosition : Vector3.zero;
            Quaternion pointerRotation = TryReadQuaternion(hand, "deviceRotation", out Quaternion deviceRotation) ? deviceRotation : Quaternion.identity;
            bool hasPose = pointerPosition.sqrMagnitude > 0.0001f || Quaternion.Angle(pointerRotation, Quaternion.identity) > 0.5f;
            bool hasPinchSignal = TryReadFloat(hand, "pinchStrengthIndex", out float pinchStrength) && pinchStrength > 0.001f;

            if (hasPose || hasPinchSignal)
            {
                Debug.Log("[HxtendHandTrackingTutorial] Hand detected through Meta Aim Hand device.");
                return true;
            }
        }
#endif
        return false;
    }

#if UNITY_INPUT_SYSTEM
    private static bool TryReadButton(UnityEngine.InputSystem.InputDevice device, string controlName)
    {
        UnityEngine.InputSystem.Controls.ButtonControl control = device.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>(controlName);
        return control != null && control.isPressed;
    }

    private static bool TryReadFloat(UnityEngine.InputSystem.InputDevice device, string controlName, out float value)
    {
        UnityEngine.InputSystem.Controls.AxisControl control = device.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>(controlName);
        if (control != null)
        {
            value = control.ReadValue();
            return true;
        }

        value = 0f;
        return false;
    }

    private static bool TryReadVector3(UnityEngine.InputSystem.InputDevice device, string controlName, out Vector3 value)
    {
        UnityEngine.InputSystem.Controls.Vector3Control control = device.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>(controlName);
        if (control != null)
        {
            value = control.ReadValue();
            return true;
        }

        value = Vector3.zero;
        return false;
    }

    private static bool TryReadQuaternion(UnityEngine.InputSystem.InputDevice device, string controlName, out Quaternion value)
    {
        UnityEngine.InputSystem.Controls.QuaternionControl control = device.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>(controlName);
        if (control != null)
        {
            value = control.ReadValue();
            return true;
        }

        value = Quaternion.identity;
        return false;
    }
#endif

    private bool IsHandTrackedInFront(InputDeviceCharacteristics handedness)
    {
        if (TryGetMrtkHandPosition(handedness, out Vector3 jointPosition))
            return IsPointInFrontOfCamera(jointPosition);

        List<InputDevice> devices = new List<InputDevice>();
        CollectHandDevices(handedness, devices);

        for (int i = 0; i < devices.Count; i++)
        {
            if (!devices[i].isValid)
                continue;

            bool tracked = !devices[i].TryGetFeatureValue(CommonUsages.isTracked, out bool isTracked) || isTracked;
            if (!tracked)
                continue;

            if (devices[i].TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position))
                return IsPointInFrontOfCamera(position);

            return true;
        }

        return false;
    }

    private static void CollectHandDevices(InputDeviceCharacteristics handedness, List<InputDevice> devices)
    {
        devices.Clear();
        AddDevices(InputDeviceCharacteristics.HandTracking | handedness, devices);
        AddDevices(InputDeviceCharacteristics.Controller | handedness, devices);
        AddDevices(InputDeviceCharacteristics.TrackedDevice | handedness, devices);
        AddDevices(handedness, devices);

        List<InputDevice> allDevices = new List<InputDevice>();
        InputDevices.GetDevices(allDevices);
        for (int i = 0; i < allDevices.Count; i++)
        {
            InputDevice device = allDevices[i];
            if (!device.isValid || (device.characteristics & handedness) == 0)
                continue;

            bool couldBeHand =
                (device.characteristics & InputDeviceCharacteristics.HandTracking) != 0 ||
                (device.characteristics & InputDeviceCharacteristics.Controller) != 0 ||
                (device.characteristics & InputDeviceCharacteristics.TrackedDevice) != 0;

            if (couldBeHand && !devices.Contains(device))
                devices.Add(device);
        }
    }

    private static void AddDevices(InputDeviceCharacteristics characteristics, List<InputDevice> devices)
    {
        List<InputDevice> matches = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(characteristics, matches);
        for (int i = 0; i < matches.Count; i++)
        {
            if (matches[i].isValid && !devices.Contains(matches[i]))
                devices.Add(matches[i]);
        }
    }

    private bool TryGetMrtkHandPosition(InputDeviceCharacteristics handedness, out Vector3 position)
    {
        position = Vector3.zero;

        HandsSubsystem handsSubsystem = XRSubsystemHelpers.GetFirstRunningSubsystem<HandsSubsystem>();
        if (handsSubsystem == null)
            return false;

        XRNode hand = (handedness & InputDeviceCharacteristics.Left) != 0 ? XRNode.LeftHand : XRNode.RightHand;

        if (handsSubsystem.TryGetJoint(TrackedHandJoint.Palm, hand, out var palmPose))
        {
            position = palmPose.Pose.position;
            return true;
        }

        if (handsSubsystem.TryGetJoint(TrackedHandJoint.IndexTip, hand, out var indexPose))
        {
            position = indexPose.Pose.position;
            return true;
        }

        return false;
    }

    private bool IsPointInFrontOfCamera(Vector3 worldPosition)
    {
        EnsureCameraTransform();
        if (cameraTransform == null)
            return true;

        Vector3 local = cameraTransform.InverseTransformPoint(worldPosition);
        return local.z >= 0.15f &&
               local.z <= Mathf.Max(2.8f, handGuideMaxDepthMeters) &&
               Mathf.Abs(local.x) <= 1.25f &&
               Mathf.Abs(local.y) <= 1.05f;
    }

    private void ResolveLanguageManager()
    {
        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>();
    }

    private string T(string key)
    {
        ResolveLanguageManager();
        return languageManager != null ? languageManager.Translate(key) : key;
    }

    private void OnLanguageChanged(HxtendLanguageCode language)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ConfigureAndroidLocale();
#endif
    }

    private bool ShouldContinueEditorPreview(float elapsed, float previewSeconds)
    {
#if UNITY_EDITOR
        return allowTimedEditorPreview && elapsed >= Mathf.Max(1f, previewSeconds);
#else
        return false;
#endif
    }

    private void EnsureTutorialUi()
    {
        if (tutorialRoot != null)
            return;

        GameObject root = new GameObject("HandTrackingTutorialPanel", typeof(RectTransform));
        tutorialRoot = root;

        tutorialRect = root.GetComponent<RectTransform>();
        tutorialRect.sizeDelta = new Vector2(820f, 500f);
        root.transform.localScale = Vector3.one * 0.00082f;

        tutorialCanvas = root.AddComponent<Canvas>();
        tutorialCanvas.renderMode = RenderMode.WorldSpace;
        tutorialCanvas.worldCamera = ResolveCamera();
        tutorialCanvas.overrideSorting = true;
        tutorialCanvas.sortingOrder = 25000;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<TrackedDeviceGraphicRaycaster>();

        Image background = root.AddComponent<Image>();
        background.color = new Color32(2, 14, 20, 218);
        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = new Color32(92, 236, 248, 96);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        CreateLine(root.transform, "TopLine", new Vector2(0f, 214f), new Vector2(540f, 2f), new Color32(92, 236, 248, 132));
        CreateLine(root.transform, "BottomLine", new Vector2(0f, -214f), new Vector2(340f, 2f), new Color32(92, 236, 248, 76));
        CreateLine(root.transform, "LeftGuide", new Vector2(-364f, 0f), new Vector2(2f, 286f), new Color32(92, 236, 248, 36));
        CreateLine(root.transform, "RightGuide", new Vector2(364f, 0f), new Vector2(2f, 286f), new Color32(92, 236, 248, 36));

        gestureGlow = CreateRect(root.transform, "GestureGlow", new Vector2(0f, 22f), new Vector2(460f, 286f)).gameObject.AddComponent<Image>();
        gestureGlow.color = new Color32(24, 212, 230, 18);
        gestureGlow.raycastTarget = false;

        stepText = CreateText(root.transform, "TutorialStep", new Vector2(0f, 180f), new Vector2(420f, 34f), 16f, FontStyles.Bold);
        stepText.color = new Color32(98, 239, 250, 255);
        titleText = CreateText(root.transform, "TutorialTitle", new Vector2(0f, 140f), new Vector2(760f, 58f), 32f, FontStyles.Bold);
        gestureImage = CreateRawImage(root.transform, "GestureGif", new Vector2(0f, 14f), new Vector2(410f, 232f));
        gestureRect = gestureImage.rectTransform;
        gestureBasePosition = gestureRect.anchoredPosition;
        gestureBaseSize = gestureRect.sizeDelta;
        gestureImage.gameObject.SetActive(true);
        instructionText = CreateText(root.transform, "TutorialInstruction", new Vector2(0f, -132f), new Vector2(700f, 70f), 20f, FontStyles.Normal);
        statusText = CreateText(root.transform, "TutorialStatus", new Vector2(0f, -178f), new Vector2(650f, 34f), 17f, FontStyles.Bold);
        statusText.color = new Color32(120, 255, 188, 255);
        titleText.text = T("Hand Tracking");
        stepText.text = T("STEP 1 OF 1");
        instructionText.text = T("Aim the hand pointer at this panel for 4 seconds.");
        statusText.text = T("Waiting for hand pointer");
        gestureImage.texture = handGifTexture;
        gestureImage.color = Color.white;

        RectTransform progressBar = CreateRect(root.transform, "TutorialProgress", new Vector2(0f, -212f), new Vector2(500f, 14f));
        progressBarObject = progressBar.gameObject;
        Image progressBg = progressBar.gameObject.AddComponent<Image>();
        progressBg.color = new Color32(4, 35, 44, 238);
        progressFill = CreateRect(progressBar, "Fill", new Vector2(7f, 0f), new Vector2(486f, 7f)).gameObject.AddComponent<Image>();
        progressFillRect = progressFill.rectTransform;
        progressFillRect.anchorMin = new Vector2(0f, 0.5f);
        progressFillRect.anchorMax = new Vector2(0f, 0.5f);
        progressFillRect.pivot = new Vector2(0f, 0.5f);
        progressFill.color = new Color32(86, 236, 248, 255);

        EnsurePointerValidationTarget(root.transform);

        EnsureCoachModels();
    }

    private void EnsurePointerValidationTarget(Transform parent)
    {
        if (pointerValidationTarget != null)
            return;

        pointerValidationTarget = CreateRect(parent, "HandPointerValidationTarget", Vector2.zero, new Vector2(820f, 500f));
        pointerValidationTarget.SetAsLastSibling();

        Image targetImage = pointerValidationTarget.gameObject.AddComponent<Image>();
        targetImage.color = new Color32(255, 255, 255, 1);
        targetImage.raycastTarget = true;

        TutorialPanelPointerReceiver receiver = pointerValidationTarget.gameObject.AddComponent<TutorialPanelPointerReceiver>();
        receiver.Initialize(this);
    }

    private void ConfigureTutorialRaycasts(TutorialStep step)
    {
        if (tutorialRoot == null)
            return;

        Graphic[] graphics = tutorialRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].raycastTarget = false;
        }

        if (pointerValidationTarget != null)
        {
            Image pointerImage = pointerValidationTarget.GetComponent<Image>();
            if (pointerImage != null)
                pointerImage.raycastTarget = step == TutorialStep.Hands;
        }
    }

    private void PlaceInFrontOfCamera()
    {
        if (tutorialRoot == null)
            return;

        EnsureCameraTransform();

        if (cameraTransform == null)
        {
            tutorialRoot.transform.position = new Vector3(0f, 0f, 1.8f);
            tutorialRoot.transform.rotation = Quaternion.identity;
            return;
        }

        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(cameraTransform.rotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        tutorialRoot.transform.position = cameraTransform.position + forward * Mathf.Max(0.5f, distanceFromCamera) + Vector3.up * verticalOffset;
        Vector3 lookDirection = tutorialRoot.transform.position - cameraTransform.position;
        if (lookDirection.sqrMagnitude < 0.0001f)
            lookDirection = forward;
        tutorialRoot.transform.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private void StartPlacementSettle()
    {
        if (!isActiveAndEnabled)
            return;

        if (placementSettleRoutine != null)
            StopCoroutine(placementSettleRoutine);

        placementSettleRoutine = StartCoroutine(PlacementSettleRoutine());
    }

    private IEnumerator PlacementSettleRoutine()
    {
        int frames = Mathf.Max(1, placementSettleFrames);
        for (int i = 0; i < frames; i++)
        {
            PlaceInFrontOfCamera();
            yield return null;
        }

        placementSettleRoutine = null;
    }

    private void EnsureCameraTransform()
    {
        if (cameraTransform != null && cameraTransform.gameObject.activeInHierarchy)
            return;

        Camera camera = ResolveCamera();
        if (camera != null)
            cameraTransform = camera.transform;
    }

    private static Camera ResolveCamera()
    {
        if (Camera.main != null)
            return Camera.main;

        Camera[] cameras = FindObjectsOfType<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].enabled)
                return cameras[i];
        }

        return cameras.Length > 0 ? cameras[0] : null;
    }

    private void SetTutorialVisible(bool visible)
    {
        if (!visible && placementSettleRoutine != null)
        {
            StopCoroutine(placementSettleRoutine);
            placementSettleRoutine = null;
        }

        if (tutorialRoot != null)
            tutorialRoot.SetActive(visible);

        if (coachRoot != null)
            coachRoot.SetActive(visible);

        SuppressProcessorHandMenus(visible);
    }

    private void SetTutorialRuntimeActive(bool active)
    {
        IsTutorialActive = active;
        SuppressProcessorHandMenus(active);
    }

    private static void SuppressProcessorHandMenus(bool suppress)
    {
        if (!suppress)
            return;

        HxtendProcessorHandMenu[] menus = FindObjectsOfType<HxtendProcessorHandMenu>(true);
        for (int i = 0; i < menus.Length; i++)
        {
            if (menus[i] != null)
                menus[i].ForceHideForStartupFlow();
        }

        GameObject palmMenu = GameObject.Find("ProcessorPalmHandMenu");
        if (palmMenu != null)
        {
            Canvas canvas = palmMenu.GetComponent<Canvas>();
            if (canvas != null)
                canvas.enabled = false;

            CanvasGroup canvasGroup = palmMenu.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            palmMenu.SetActive(false);
        }
    }

    private void SetStep(TutorialStep step, string stepLabel, string title, string instruction, Texture texture, float progress)
    {
        currentStep = step;

        if (stepText != null)
            stepText.text = stepLabel;

        if (titleText != null)
        {
            titleText.text = title;
            titleText.fontSize = step == TutorialStep.Complete ? 46f : 32f;
            titleText.color = step == TutorialStep.Complete
                ? new Color32(138, 255, 198, 255)
                : new Color32(216, 250, 255, 255);
            titleText.rectTransform.anchoredPosition = step == TutorialStep.Complete ? Vector2.zero : new Vector2(0f, 140f);
            titleText.rectTransform.sizeDelta = step == TutorialStep.Complete ? new Vector2(760f, 110f) : new Vector2(760f, 58f);
        }

        if (instructionText != null)
            instructionText.text = instruction;

        if (statusText != null)
            statusText.text = step == TutorialStep.Hands ? T("Waiting for hand pointer") : T("Ready");

        if (gestureImage != null)
        {
            gestureImage.gameObject.SetActive(step != TutorialStep.Complete);
            gestureImage.texture = texture;
            gestureImage.color = texture != null ? Color.white : Color.clear;
        }

        if (gestureGlow != null)
            gestureGlow.gameObject.SetActive(step != TutorialStep.Complete);

        if (progressBarObject != null)
            progressBarObject.SetActive(step != TutorialStep.Complete);

        if (coachRoot != null)
            coachRoot.SetActive(step != TutorialStep.Complete);

        if (detectionFrameObject != null)
            detectionFrameObject.SetActive(false);

        if (pointerValidationTarget != null)
            pointerValidationTarget.gameObject.SetActive(step == TutorialStep.Hands);

        ConfigureTutorialRaycasts(step);

        if (step != TutorialStep.Complete)
            SetCoachStep(step);

        activeFrames = step == TutorialStep.Complete ? null : handFrames;
        if (activeFrames == null || activeFrames.Length == 0)
            activeFrames = null;
        frameIndex = 0;
        frameTimer = 0f;

        if (gestureRect != null)
        {
            gestureRect.anchoredPosition = gestureBasePosition;
            gestureRect.sizeDelta = gestureBaseSize;
            gestureRect.localRotation = Quaternion.identity;
            gestureRect.localScale = Vector3.one;
        }

        SetProgress(progress);
    }

    private void SetInstruction(string instruction)
    {
        if (instructionText != null)
            instructionText.text = instruction;
    }

    private void SetStatus(string status)
    {
        if (statusText != null)
            statusText.text = status;
    }

    private void EnsureCoachModels()
    {
        if (coachRoot != null || tutorialRoot == null)
            return;

        coachRoot = new GameObject("GestureCoach3D");
        coachRoot.transform.SetParent(tutorialRoot.transform, false);
        coachRoot.transform.localPosition = new Vector3(0f, 18f, -90f);
        coachRoot.transform.localRotation = Quaternion.identity;
        coachRoot.transform.localScale = Vector3.one * CoachCanvasScale;

        openHandCoach = openHandCoachPrefab != null
            ? Instantiate(openHandCoachPrefab, coachRoot.transform)
            : CreateOpenHandsCoach(coachRoot.transform);
        openHandCoach.name = "OpenHandsCoach";

        SetCoachStep(TutorialStep.Hands);
        EnsureDetectionFrame();
    }

    private void EnsureDetectionFrame()
    {
        if (detectionFrameObject != null || tutorialRoot == null)
            return;

        detectionFrameObject = new GameObject("HandDetectionSquare");
        detectionFrameObject.transform.SetParent(tutorialRoot.transform, false);
        detectionFrameObject.transform.SetSiblingIndex(6);
        CreateLine(detectionFrameObject.transform, "Top", new Vector2(0f, 82f), new Vector2(430f, 4f), new Color32(118, 255, 248, 180));
        CreateLine(detectionFrameObject.transform, "Bottom", new Vector2(0f, -82f), new Vector2(430f, 4f), new Color32(118, 255, 248, 180));
        CreateLine(detectionFrameObject.transform, "Left", new Vector2(-215f, 0f), new Vector2(4f, 164f), new Color32(118, 255, 248, 180));
        CreateLine(detectionFrameObject.transform, "Right", new Vector2(215f, 0f), new Vector2(4f, 164f), new Color32(118, 255, 248, 180));
    }

    private void SetCoachStep(TutorialStep step)
    {
        EnsureCoachModels();

        if (openHandCoach != null)
            openHandCoach.SetActive(step == TutorialStep.Hands);
    }

    private GameObject CreateOpenHandsCoach(Transform parent)
    {
        GameObject root = new GameObject("OpenHandsCoachGenerated");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.zero;

        leftCoachHand = CreateStylizedHand(root.transform, "LeftOpenHand", new Vector3(-0.15f, 0f, 0f), true);
        rightCoachHand = CreateStylizedHand(root.transform, "RightOpenHand", new Vector3(0.15f, 0f, 0f), false);

        CreateCoachRing(root.transform, "DetectionField", new Vector3(0f, -0.005f, 0.035f), new Vector3(0.42f, 0.004f, 0.18f), new Color32(86, 236, 248, 70));
        return root;
    }

    private Transform CreateStylizedHand(Transform parent, string name, Vector3 localPosition, bool left)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.Euler(0f, left ? 18f : -18f, left ? -8f : 8f);

        CreateCoachSphere(root.transform, "Palm", Vector3.zero, new Vector3(0.095f, 0.125f, 0.024f), new Color32(28, 182, 198, 155));

        float side = left ? -1f : 1f;
        for (int i = 0; i < 4; i++)
        {
            float x = (-0.036f + i * 0.024f) * side;
            GameObject finger = CreateCoachCapsule(root.transform, "Finger" + (i + 1), new Vector3(x, 0.105f + i * 0.004f, 0f), new Vector3(0.015f, 0.12f - i * 0.008f, 0.015f), new Color32(118, 245, 255, 205));
            finger.transform.localRotation = Quaternion.Euler(0f, 0f, -3f * side);
        }

        GameObject thumb = CreateCoachCapsule(root.transform, "Thumb", new Vector3(0.062f * side, 0.005f, 0f), new Vector3(0.018f, 0.095f, 0.018f), new Color32(118, 245, 255, 205));
        thumb.transform.localRotation = Quaternion.Euler(0f, 0f, -52f * side);
        return root.transform;
    }

    private GameObject CreateCoachSphere(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Color32 color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        ApplyCoachMaterial(go, color);
        return go;
    }

    private GameObject CreateCoachCapsule(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Color32 color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        ApplyCoachMaterial(go, color);
        return go;
    }

    private GameObject CreateCoachRing(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Color32 color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = localScale;
        ApplyCoachMaterial(go, color);
        return go;
    }

    private void ApplyCoachMaterial(GameObject go, Color32 color)
    {
        Collider collider = go.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer == null)
            return;

        Material material = new Material(Shader.Find("Standard"));
        material.color = color;
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
        renderer.sharedMaterial = material;
        coachRenderers.Add(renderer);
    }

    private void AnimateGestureFrames()
    {
        if (gestureImage == null || activeFrames == null || activeFrames.Length == 0)
            return;

        frameTimer += Time.deltaTime;
        float interval = 1f / Mathf.Max(1f, frameRate);
        if (frameTimer < interval)
            return;

        frameTimer = 0f;
        frameIndex = (frameIndex + 1) % activeFrames.Length;
        if (activeFrames[frameIndex] != null)
            gestureImage.texture = activeFrames[frameIndex];
    }

    private void AnimateCoach()
    {
        if (!tutorialRunning || coachRoot == null)
            return;

        float t = Time.time;

        if (currentStep == TutorialStep.Hands)
        {
            if (leftCoachHand != null)
            {
                leftCoachHand.localPosition = new Vector3(-0.15f + Mathf.Sin(t * 2.2f) * 0.018f, 0f, 0f);
                leftCoachHand.localRotation = Quaternion.Euler(0f, 18f + Mathf.Sin(t * 1.8f) * 4f, -8f);
            }

            if (rightCoachHand != null)
            {
                rightCoachHand.localPosition = new Vector3(0.15f - Mathf.Sin(t * 2.2f) * 0.018f, 0f, 0f);
                rightCoachHand.localRotation = Quaternion.Euler(0f, -18f - Mathf.Sin(t * 1.8f) * 4f, 8f);
            }
        }
        else if (currentStep == TutorialStep.Complete)
        {
            coachRoot.transform.localScale = Vector3.one * CoachCanvasScale * (1f + Mathf.Sin(t * 4f) * 0.015f);
            return;
        }

        coachRoot.transform.localScale = Vector3.one * CoachCanvasScale;
    }

    private void SetProgress(float progress)
    {
        if (progressFillRect == null)
            return;

        Vector2 size = progressFillRect.sizeDelta;
        size.x = Mathf.Lerp(0f, 524f, Mathf.Clamp01(progress));
        progressFillRect.sizeDelta = size;
    }

    private void EnsureAudioSource()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.priority = 12;
    }

    private void PlaySuccessSound()
    {
        EnsureAudioSource();
        if (successClip == null)
            successClip = CreateSuccessClip();

        audioSource.PlayOneShot(successClip);
    }

    private static AudioClip CreateSuccessClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.22f;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
            float frequency = t < duration * 0.48f ? 740f : 980f;
            data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope * 0.28f;
        }

        AudioClip clip = AudioClip.Create("HxtendTutorialSuccess", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void SpeakLocalized(string key)
    {
        string message = T(key);
        if (string.IsNullOrWhiteSpace(message))
            return;

        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            WarmLocalizedVoice();
            if (androidTextToSpeech != null && androidTtsReady)
            {
                SpeakAndroidNow(message);
                return;
            }

            queuedSpeech = message;
#elif UNITY_IOS || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            System.Diagnostics.Process.Start("say", message);
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendHandTrackingTutorial] Tutorial voice failed: " + e.Message);
        }
    }

    private void WarmLocalizedVoice()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech != null)
            return;

        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                androidActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                ConfigureAndroidLocale();
                androidTtsListener = new TutorialTtsInitListener(OnAndroidTtsReady, OnAndroidTtsFailed);
                androidTextToSpeech = new AndroidJavaObject("android.speech.tts.TextToSpeech", androidActivity, androidTtsListener);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HxtendHandTrackingTutorial] Android TTS warmup failed: " + e.Message);
        }
#endif
    }

    private void ConfigureAndroidLocale()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            ResolveLanguageManager();
            using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
            {
                string languageCode = languageManager != null ? languageManager.AndroidLanguageCode() : "en";
                string countryCode = languageManager != null ? languageManager.AndroidCountryCode() : "US";
                AndroidJavaObject nextLocale = new AndroidJavaObject("java.util.Locale", languageCode, countryCode);
                androidLocale?.Dispose();
                androidLocale = nextLocale;
            }
        }
        catch
        {
            using (AndroidJavaClass localeClass = new AndroidJavaClass("java.util.Locale"))
            {
                androidLocale?.Dispose();
                androidLocale = localeClass.GetStatic<AndroidJavaObject>("US");
            }
        }
#endif
    }

    private void OnAndroidTtsReady()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTtsReady = true;
        ConfigureAndroidTts();
        if (!string.IsNullOrWhiteSpace(queuedSpeech))
        {
            string message = queuedSpeech;
            queuedSpeech = null;
            SpeakAndroidNow(message);
        }
#endif
    }

    private void OnAndroidTtsFailed()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTtsReady = false;
        queuedSpeech = null;
#endif
    }

    private void ConfigureAndroidTts()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidTextToSpeech == null)
            return;

        if (androidLocale != null)
        {
            int result = androidTextToSpeech.Call<int>("setLanguage", androidLocale);
            if (result < 0)
            {
                AndroidJavaObject languageOnlyLocale = CreateAndroidLanguageOnlyLocale();
                if (languageOnlyLocale != null)
                    result = androidTextToSpeech.Call<int>("setLanguage", languageOnlyLocale);

                if (result < 0)
                    Debug.LogWarning("[HxtendHandTrackingTutorial] Android TTS locale not fully supported by installed voice engine. Install the matching Google Speech Services voice for native pronunciation.");
            }
        }

        androidTextToSpeech.Call<int>("setSpeechRate", 0.92f);
        androidTextToSpeech.Call<int>("setPitch", 1.0f);
#endif
    }

    private AndroidJavaObject CreateAndroidLanguageOnlyLocale()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            string languageCode = languageManager != null ? languageManager.AndroidLanguageCode() : "en";
            return new AndroidJavaObject("java.util.Locale", languageCode);
        }
        catch
        {
            return null;
        }
#else
        return null;
#endif
    }

    private void SpeakAndroidNow(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ConfigureAndroidTts();
        androidTextToSpeech.Call("stop");
        androidTextToSpeech.Call<int>("speak", message, 0, null, "hxtend-hand-tutorial");
#endif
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

    private static TMP_Text CreateText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, FontStyles style)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(226, 250, 255, 255);
        text.raycastTarget = false;
        return text;
    }

    private static RawImage CreateRawImage(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        RawImage image = rect.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        return image;
    }

    private static void CreateLine(Transform parent, string name, Vector2 position, Vector2 size, Color32 color)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static Texture2D CreatePlaceholderTexture(Color32 accent, Color32 background, string label)
    {
        const int width = 512;
        const int height = 320;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool border = x < 8 || x > width - 9 || y < 8 || y > height - 9;
                bool guide = Mathf.Abs(x - width / 2) < 3 || Mathf.Abs(y - height / 2) < 3;
                pixels[y * width + x] = border || guide ? accent : background;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        texture.name = "HxtendTutorial" + label + "Placeholder";
        return texture;
    }

    private sealed class TutorialPanelPointerReceiver : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler, IDragHandler
    {
        private HxtendHandTrackingTutorial tutorial;

        public void Initialize(HxtendHandTrackingTutorial owner)
        {
            tutorial = owner;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            tutorial?.NotifyTutorialPanelPointer(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            tutorial?.NotifyTutorialPanelPointer(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            tutorial?.NotifyTutorialPanelPointer(true);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            tutorial?.NotifyTutorialPanelPointer(true);
        }

        public void OnDrag(PointerEventData eventData)
        {
            tutorial?.NotifyTutorialPanelPointer(true);
        }
    }

    private void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        androidTextToSpeech?.Call("stop");
        androidTextToSpeech?.Call("shutdown");
        androidTextToSpeech?.Dispose();
        androidActivity?.Dispose();
        androidLocale?.Dispose();
        androidTextToSpeech = null;
        androidActivity = null;
        androidLocale = null;
        androidTtsListener = null;
        androidTtsReady = false;
        queuedSpeech = null;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private sealed class TutorialTtsInitListener : AndroidJavaProxy
    {
        private readonly System.Action onReady;
        private readonly System.Action onFailed;

        public TutorialTtsInitListener(System.Action onReadyCallback, System.Action onFailedCallback)
            : base("android.speech.tts.TextToSpeech$OnInitListener")
        {
            onReady = onReadyCallback;
            onFailed = onFailedCallback;
        }

        public void onInit(int status)
        {
            if (status == 0)
                onReady?.Invoke();
            else
                onFailed?.Invoke();
        }
    }
#endif
}
