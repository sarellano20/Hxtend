using System.Reflection;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using MixedReality.Toolkit.UX;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class HxtendRuntimeMonitorFactory
{
    private const float WebViewWidth = 2.06f;
    private const float WebViewHeight = 1.16f;

    public static GameObject Create(string objectName, string title, string inches, Camera camera, jc_api owner)
    {
        int monitorIndex = MonitorIndexFromName(objectName);
        // Use a compact seed pose. The runtime restorer immediately recomputes
        // the final active-monitor arc, so a new monitor must never flash at a
        // wide, stale slot while it is being created.
        float centeredSlot = 0f;
        float depth = 2.64f;
        GameObject root = new GameObject(objectName);
        root.transform.position = camera != null ? CameraRelativePosition(camera, centeredSlot, 0.18f, depth) : Vector3.zero;
        root.transform.rotation = camera != null ? RotationFacingCamera(camera, root.transform.position) : Quaternion.identity;
        root.transform.localScale = Vector3.one * 0.42f;

        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.size = new Vector3(1.72f, 1.08f, 0.08f);
        collider.center = new Vector3(0f, 0.02f, -0.17f);

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        root.AddComponent<ConstraintManager>();
        ObjectManipulator manipulator = root.AddComponent<ObjectManipulator>();
        manipulator.colliders.Add(collider);
        manipulator.interactionLayers = -1;
        manipulator.AllowedInteractionTypes = InteractionFlags.Near | InteractionFlags.Ray | InteractionFlags.Gaze | InteractionFlags.Generic;
        manipulator.SelectThreshold = 0.42f;
        manipulator.DeselectThreshold = 0.05f;
        manipulator.TriggerOnRelease = false;
        BoundsControl boundsControl = root.AddComponent<BoundsControl>();
        boundsControl.HandlesActive = true;
        boundsControl.DragToggleThreshold = 0.015f;
        root.AddComponent<UGUIInputAdapterDraggable>();

        ScaleXR scaleXR = root.AddComponent<ScaleXR>();
        SetPrivate(scaleXR, "targetCamera", camera);
        SetPrivate(scaleXR, "fovPadding", 0.78f);
        SetPrivate(scaleXR, "minDistance", 1.15f);
        SetPrivate(scaleXR, "maxDistance", 4.60f);
        SetPrivate(scaleXR, "distanceMultiplier", 1.0f);
        SetPrivate(scaleXR, "fitToFovAfterScale", false);
        SetPrivate(scaleXR, "fitToFovAfterMove", false);
        SetPrivate(scaleXR, "faceCameraWhenFitting", true);
        SetPrivate(scaleXR, "separateOnCollision", false);
        SetPrivate(scaleXR, "refitAfterManipulationEnds", false);
        SetPrivate(scaleXR, "followMeEnabled", false);
        SetPrivate(scaleXR, "movementControlsFollowOffset", false);
        SetPrivate(scaleXR, "lockManipulationToScreenPlane", false);
        SetPrivate(scaleXR, "centerWhenScaling", false);
        SetPrivate(scaleXR, "snapOnFollowEnable", false);
        scaleXR.DisableFollowMe();
        scaleXR.ResetFollowOffset();
        scaleXR.ResetFollowDistanceFit();
        scaleXR.ClearPendingFit();

        HxtendMonitorControls controls = root.AddComponent<HxtendMonitorControls>();
        SetPrivate(controls, "monitorRoot", root);
        SetPrivate(controls, "monitorApi", owner);

        HxtendMonitorVoiceTarget voiceTarget = root.AddComponent<HxtendMonitorVoiceTarget>();
        SetPrivate(voiceTarget, "monitorIndex", monitorIndex);
        SetPrivate(voiceTarget, "scaleController", scaleXR);

        CreateFrame(root.transform, title, inches, controls);
        CreateTitleDragTarget(root.transform, manipulator);
        CreateManipulationSurfaces(root.transform, manipulator);
        CreateStreamView(root.transform, objectName, owner);
        CreateVoiceSelectionBadge(root.transform, voiceTarget);
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(manipulator);

        root.SetActive(false);
        return root;
    }

    private static void CreateFrame(Transform parent, string title, string inches, HxtendMonitorControls controls)
    {
        Material frame = CreateMaterial("HxtendMonitorFrameMaterial_Runtime", new Color32(8, 24, 30, 255));
        Material glow = CreateMaterial("HxtendMonitorGlowMaterial_Runtime", new Color32(66, 224, 240, 255));

        CreateBar(parent, "TopAccent", new Vector3(0f, 0.492f, -0.135f), new Vector3(1.54f, 0.012f, 0.018f), glow);
        CreateBar(parent, "TopBezel", new Vector3(0f, 0.405f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frame);
        CreateBar(parent, "BottomBezel", new Vector3(0f, -0.445f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frame);
        CreateBar(parent, "LeftBezel", new Vector3(-0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frame);
        CreateBar(parent, "RightBezel", new Vector3(0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frame);

        CreateCorner(parent, "TopLeftCorner", -0.775f, 0.405f, 1f, -1f, glow);
        CreateCorner(parent, "TopRightCorner", 0.775f, 0.405f, -1f, -1f, glow);
        CreateCorner(parent, "BottomLeftCorner", -0.775f, -0.445f, 1f, 1f, glow);
        CreateCorner(parent, "BottomRightCorner", 0.775f, -0.445f, -1f, 1f, glow);

        // The runtime restorer owns the single canonical Steris header. Creating
        // another canvas here caused the title, inches and close button to
        // flicker or render twice while a monitor was being synchronized.
        CreateClosePokeTarget(parent, controls);
    }

    private static void CreateHeaderCanvas(Transform parent, string titleValue, string inchesValue, HxtendMonitorControls controls)
    {
        // Keep a readable first frame even before the dashboard payload arrives.
        titleValue = string.IsNullOrWhiteSpace(titleValue) ? "Monitor" : titleValue.Trim();
        inchesValue = string.IsNullOrWhiteSpace(inchesValue) ? "43 in" : inchesValue.Trim();

        GameObject canvasObject = new GameObject("SterisDynamicHeaderCanvas");
        canvasObject.transform.SetParent(parent, false);
        // The Steris frame and stream are in front of the monitor root. Keep the
        // dynamic labels just in front of the frame so the title is never hidden
        // or duplicated by a baked header.
        canvasObject.transform.localPosition = new Vector3(
            0f,
            HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootY,
            HxtendRuntimeFeatureRestorer.SterisCanvasHeaderRootDepth);
        // The imported Steris bezel faces the camera on local -Z; flip the
        // world-space UI so its +Z front is rendered on that same visible side.
        canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        canvasObject.transform.localScale = new Vector3(-0.00116f, 0.00116f, 0.00116f);
        canvasObject.transform.SetAsLastSibling();

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.enabled = true;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 32767;
        if (Camera.main != null)
            canvas.worldCamera = Camera.main;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(1600f, 132f);
        canvasObject.AddComponent<GraphicRaycaster>();
        canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        CreateHeaderRule(canvasObject.transform, "HeaderCyanLine", new Vector2(0f, -57f), new Vector2(1480f, 2f));

        TextMeshProUGUI inches = CreateText(canvasObject.transform, "InchesLabel", inchesValue, 184, FontStyles.Bold, new Vector2(-650f, 0f), new Vector2(260f, 114f));
        inches.color = new Color32(0, 0, 0, 255);
        inches.enableAutoSizing = true;
        inches.fontSizeMax = 198f;
        inches.fontSizeMin = 112f;
        inches.alignment = TextAlignmentOptions.Center;
        inches.margin = new Vector4(4f, 0f, 4f, 0f);
        ApplyHeaderTextDepth(inches, false);

        TextMeshProUGUI title = CreateText(canvasObject.transform, "MonitorTitle", titleValue, 192, FontStyles.Bold, new Vector2(0f, 0f), new Vector2(900f, 114f));
        title.color = new Color32(0, 0, 0, 255);
        title.enableAutoSizing = true;
        title.fontSizeMax = 208f;
        title.fontSizeMin = 112f;
        title.overflowMode = TextOverflowModes.Ellipsis;
        title.margin = new Vector4(18f, 0f, 18f, 0f);
        ApplyHeaderTextDepth(title, true);

        Button closeButton = CreateHeaderButton(canvasObject.transform, "SterisCloseButton", "X", new Vector2(715f, 0f), new Vector2(110f, 114f));
        closeButton.onClick.AddListener(controls.Close);
    }

    private static void CreateHeaderRule(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(20, 160, 216, 0);
        image.raycastTarget = false;
    }

    private static Button CreateHeaderButton(Transform parent, string name, string label, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(255, 255, 255, 0);
        image.raycastTarget = true;
        Button button = rect.gameObject.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = new Color32(196, 224, 235, 110);
        colors.pressedColor = new Color32(142, 191, 210, 160);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(255, 255, 255, 18);
        button.colors = colors;

        TextMeshProUGUI text = CreateText(rect, "CloseLabel", label, 184, FontStyles.Bold, Vector2.zero, size);
        text.color = new Color32(0, 0, 0, 255);
        text.enableAutoSizing = true;
        text.fontSizeMax = 198f;
        text.fontSizeMin = 110f;
        ApplyHeaderTextDepth(text, false);
        text.raycastTarget = false;
        return button;
    }

    private static void ApplyHeaderTextDepth(TMP_Text text, bool subtle)
    {
        if (text == null)
            return;

        Outline outline = text.GetComponent<Outline>();
        if (outline != null)
            outline.enabled = false;
    }

    private static void CreateClosePokeTarget(Transform parent, HxtendMonitorControls controls)
    {
        GameObject target = new GameObject("CloseButtonHandTarget");
        target.transform.SetParent(parent, false);
        target.transform.localPosition = new Vector3(0.86f, 0.59f, -0.2f);
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = new Vector3(0.19f, 0.13f, 0.045f);
        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = Vector3.one;
        StatefulInteractable interactable = target.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        interactable.colliders.Add(collider);
        interactable.OnClicked.AddListener(controls.Close);
    }

    private static void CreateStreamView(Transform parent, string monitorName, jc_api owner)
    {
        int monitorIndex = MonitorIndexFromName(monitorName);
        if (monitorIndex >= 3)
        {
            string storedUrl = HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
            if (owner != null)
                storedUrl = owner.ResolvePlatformDashboardStreamUrl(monitorIndex, storedUrl);
            HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(parent, monitorName, storedUrl, WebViewWidth, WebViewHeight);
            return;
        }

        // Resolve Android's first two feeds to the server-side H.264 RTSP
        // publisher so the headset only uses its native hardware decoder.
        string url = HxtendQrPairingClient.GetStoredFeedUrl(monitorIndex, "");
        if (owner != null)
            url = owner.ResolvePlatformDashboardStreamUrl(monitorIndex, url);
        HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(parent, monitorName, url, WebViewWidth, WebViewHeight);
    }

    private static int MonitorIndexFromName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return 1;

        string normalized = objectName.ToLowerInvariant();
        if (normalized.Contains("eight") || normalized.Contains("_8") || normalized.Contains(" 8")) return 8;
        if (normalized.Contains("seven") || normalized.Contains("_7") || normalized.Contains(" 7")) return 7;
        if (normalized.Contains("six") || normalized.Contains("_6") || normalized.Contains(" 6")) return 6;
        if (normalized.Contains("five") || normalized.Contains("_5") || normalized.Contains(" 5")) return 5;
        if (normalized.Contains("four") || normalized.Contains("_4") || normalized.Contains(" 4")) return 4;
        if (normalized.Contains("three") || normalized.Contains("_3") || normalized.Contains(" 3")) return 3;
        if (normalized.Contains("two") || normalized.Contains("_2") || normalized.Contains(" 2")) return 2;
        return 1;
    }

    private static float MonitorArcSlot(int monitorIndex)
    {
        switch (Mathf.Clamp(monitorIndex, 1, 8))
        {
            case 1:
                return -0.5f;
            case 2:
                return 0.5f;
            case 3:
                return -1.5f;
            case 4:
                return 1.5f;
            case 5:
                return -2.5f;
            case 6:
                return 2.5f;
            case 7:
                return -3.5f;
            default:
                return 3.5f;
        }
    }

    private static void CreateTitleDragTarget(Transform parent, ObjectManipulator manipulator)
    {
        GameObject target = new GameObject("MonitorTitleDragTarget");
        target.transform.SetParent(parent, false);
        target.transform.localPosition = new Vector3(-0.08f, 0.545f, -0.235f);
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = Vector3.one;

        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = new Vector3(1.20f, 0.18f, 0.14f);
        collider.center = Vector3.zero;

        if (manipulator != null && !manipulator.colliders.Contains(collider))
            manipulator.colliders.Add(collider);
    }

    private static void CreateManipulationSurfaces(Transform parent, ObjectManipulator manipulator)
    {
        AddManipulatorCollider(manipulator, CreateGrabSurface(parent, "HxtendManipulationTitleSurface", new Vector3(-0.08f, 0.545f, -0.335f), new Vector3(1.24f, 0.22f, 0.085f)));
        AddManipulatorCollider(manipulator, CreateGrabSurface(parent, "HxtendManipulationLeftRailSurface", new Vector3(-0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f)));
        AddManipulatorCollider(manipulator, CreateGrabSurface(parent, "HxtendManipulationRightRailSurface", new Vector3(0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f)));
        AddManipulatorCollider(manipulator, CreateGrabSurface(parent, "HxtendManipulationBottomSurface", new Vector3(0f, -0.455f, -0.335f), new Vector3(1.58f, 0.14f, 0.085f)));
    }

    private static BoxCollider CreateGrabSurface(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        GameObject target = new GameObject(name);
        target.transform.SetParent(parent, false);
        target.transform.localPosition = localPosition;
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = Vector3.one;
        target.layer = 0;

        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = size;
        collider.center = Vector3.zero;
        collider.isTrigger = false;
        return collider;
    }

    private static void AddManipulatorCollider(ObjectManipulator manipulator, Collider collider)
    {
        if (manipulator != null && collider != null && !manipulator.colliders.Contains(collider))
            manipulator.colliders.Add(collider);
    }

    private static void CreateVoiceSelectionBadge(Transform parent, HxtendMonitorVoiceTarget voiceTarget)
    {
        GameObject canvasObject = new GameObject("VoiceSelectionCanvas");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.665f, -0.205f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * 0.00112f;

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(300f, 48f);

        Image background = canvasObject.AddComponent<Image>();
        background.color = new Color32(2, 28, 34, 190);
        Outline outline = canvasObject.AddComponent<Outline>();
        outline.effectColor = new Color32(104, 248, 255, 170);
        outline.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI text = CreateText(canvasObject.transform, "VoiceSelectedText", "SELECTED", 20, FontStyles.Bold, Vector2.zero, new Vector2(270f, 36f));
        text.color = new Color32(170, 250, 255, 255);

        SetPrivate(voiceTarget, "selectedIndicator", canvasObject);
        SetPrivate(voiceTarget, "selectedText", text);
        SetPrivate(voiceTarget, "showSelectedIndicator", true);
        canvasObject.SetActive(false);
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string value, int size, FontStyles style, Vector2 position, Vector2 dimensions)
    {
        RectTransform rect = CreateRect(parent, name, position, dimensions);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null)
            text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        return text;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 dimensions)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        rect.localScale = Vector3.one;
        return rect;
    }

    private static void CreateCorner(Transform parent, string name, float x, float y, float horizontalDirection, float verticalDirection, Material material)
    {
        CreateBar(parent, name + "_Horizontal", new Vector3(x + 0.045f * horizontalDirection, y, -0.155f), new Vector3(0.10f, 0.01f, 0.014f), material);
        CreateBar(parent, name + "_Vertical", new Vector3(x, y + 0.045f * verticalDirection, -0.155f), new Vector3(0.01f, 0.10f, 0.014f), material);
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

    private static Material CreateMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");

        Material material = new Material(shader);
        material.name = name;
        material.color = color;
        return material;
    }

    private static Vector3 CameraRelativePosition(Camera camera, float x, float y, float z)
    {
        Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        return camera.transform.position + right * x + Vector3.up * y + forward * z;
    }

    private static Quaternion RotationFacingCamera(Camera camera, Vector3 position)
    {
        Vector3 direction = position - camera.transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction.normalized, Vector3.up) : camera.transform.rotation;
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        if (target == null)
            return;

        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field != null)
            field.SetValue(target, value);
    }
}
