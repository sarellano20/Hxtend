using System.Reflection;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using MixedReality.Toolkit.UX;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Vuplex.WebView;

public static class HxtendRuntimeMonitorFactory
{
    private const float WebViewWidth = 1.54f;
    private const float WebViewHeight = 0.84f;
    private static readonly Vector3 WebViewAnchorPosition = new Vector3(0f, 0.405f, -0.205f);

    public static GameObject Create(string objectName, string title, string inches, Camera camera, jc_api owner)
    {
        GameObject root = new GameObject(objectName);
        root.transform.position = camera != null ? CameraRelativePosition(camera, objectName.Contains("Two") ? 0.56f : -0.56f, -0.02f, 2.7f) : Vector3.zero;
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

        HxtendMonitorControls controls = root.AddComponent<HxtendMonitorControls>();
        SetPrivate(controls, "monitorRoot", root);
        SetPrivate(controls, "monitorApi", owner);

        HxtendMonitorVoiceTarget voiceTarget = root.AddComponent<HxtendMonitorVoiceTarget>();
        SetPrivate(voiceTarget, "monitorIndex", objectName.Contains("Two") ? 2 : 1);
        SetPrivate(voiceTarget, "scaleController", scaleXR);

        CreateFrame(root.transform, title, inches, controls);
        CreateTitleDragTarget(root.transform, manipulator);
        CreateManipulationSurfaces(root.transform, manipulator);
        CreateWebView(root.transform, objectName);
        CreateVoiceSelectionBadge(root.transform, voiceTarget);
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(manipulator);

        root.SetActive(false);
        return root;
    }

    private static void CreateFrame(Transform parent, string title, string inches, HxtendMonitorControls controls)
    {
        Material frame = CreateMaterial("HxtendMonitorFrameMaterial_Runtime", new Color32(8, 24, 30, 255));
        Material header = CreateMaterial("HxtendMonitorHeaderMaterial_Runtime", new Color32(6, 31, 38, 255));
        Material glow = CreateMaterial("HxtendMonitorGlowMaterial_Runtime", new Color32(66, 224, 240, 255));

        CreateBar(parent, "TopHeader", new Vector3(0f, 0.545f, -0.11f), new Vector3(1.68f, 0.105f, 0.026f), header);
        CreateBar(parent, "TopAccent", new Vector3(0f, 0.492f, -0.135f), new Vector3(1.54f, 0.012f, 0.018f), glow);
        CreateBar(parent, "TopBezel", new Vector3(0f, 0.405f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frame);
        CreateBar(parent, "BottomBezel", new Vector3(0f, -0.445f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frame);
        CreateBar(parent, "LeftBezel", new Vector3(-0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frame);
        CreateBar(parent, "RightBezel", new Vector3(0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frame);

        CreateCorner(parent, "TopLeftCorner", -0.775f, 0.405f, 1f, -1f, glow);
        CreateCorner(parent, "TopRightCorner", 0.775f, 0.405f, -1f, -1f, glow);
        CreateCorner(parent, "BottomLeftCorner", -0.775f, -0.445f, 1f, 1f, glow);
        CreateCorner(parent, "BottomRightCorner", 0.775f, -0.445f, -1f, 1f, glow);
        CreateBar(parent, "HeaderStatusLight", new Vector3(-0.78f, 0.545f, -0.15f), new Vector3(0.025f, 0.025f, 0.01f), glow);

        CreateHeaderCanvas(parent, title, inches, controls);
        CreateClosePokeTarget(parent, controls);
    }

    private static void CreateHeaderCanvas(Transform parent, string titleValue, string inchesValue, HxtendMonitorControls controls)
    {
        GameObject canvasObject = new GameObject("MonitorHeaderCanvas");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.545f, -0.165f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * 0.0015f;

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(1100f, 120f);
        canvasObject.AddComponent<GraphicRaycaster>();
        canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        TextMeshProUGUI inches = CreateText(canvasObject.transform, "InchesLabel", inchesValue, 24, FontStyles.Bold, new Vector2(-445f, 0f), new Vector2(160f, 58f));
        inches.color = new Color32(180, 245, 255, 255);

        TextMeshProUGUI title = CreateText(canvasObject.transform, "MonitorTitle", titleValue, 28, FontStyles.Bold, Vector2.zero, new Vector2(390f, 62f));
        title.color = new Color32(225, 252, 255, 255);

        Button closeButton = CreateHeaderButton(canvasObject.transform, "CloseButton", "X", new Vector2(490f, 0f), new Vector2(56f, 46f));
        closeButton.onClick.AddListener(controls.Close);
    }

    private static Button CreateHeaderButton(Transform parent, string name, string label, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(61, 18, 25, 235);
        Button button = rect.gameObject.AddComponent<Button>();

        ColorBlock colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = new Color32(150, 44, 62, 255);
        colors.pressedColor = new Color32(230, 82, 98, 255);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        TextMeshProUGUI text = CreateText(rect, "Label", label, 24, FontStyles.Bold, Vector2.zero, size);
        text.color = Color.white;
        return button;
    }

    private static void CreateClosePokeTarget(Transform parent, HxtendMonitorControls controls)
    {
        GameObject target = new GameObject("CloseButtonHandTarget");
        target.transform.SetParent(parent, false);
        target.transform.localPosition = new Vector3(0.75f, 0.545f, -0.2f);
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = new Vector3(0.15f, 0.105f, 0.045f);
        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = Vector3.one;
        StatefulInteractable interactable = target.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        interactable.colliders.Add(collider);
        interactable.OnClicked.AddListener(controls.Close);
    }

    private static void CreateWebView(Transform parent, string monitorName)
    {
        GameObject anchor = new GameObject(monitorName + "_WebViewAnchor");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = WebViewAnchorPosition;
        anchor.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        anchor.transform.localScale = Vector3.one;

        bool isMonitorTwo = monitorName.Contains("Two") || monitorName.Contains("_Two");
        string fallbackUrl = isMonitorTwo ? "http://192.168.8.221:8002/feed" : "http://192.168.8.221:8001/feed";
        string url = HxtendQrPairingClient.GetStoredFeedUrl(isMonitorTwo ? 2 : 1, fallbackUrl);

        HxtendDeferredWebViewLoader loader = anchor.AddComponent<HxtendDeferredWebViewLoader>();
        loader.Configure(monitorName + "_WebViewPrefab", url, WebViewWidth, WebViewHeight, 3000f, false, true);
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
