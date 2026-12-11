using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

[ExecuteAlways]
public class HxtendAitrolSystemPanel : MonoBehaviour
{
    private const float ContentWidth = 1.82f;
    private const float ContentHeight = 1.02f;
    // The Steris opening is centered around local Y = 0. Keeping the web
    // content at that datum prevents a floating panel above the frame.
    private static readonly Vector3 ContentAnchorPosition = new Vector3(0f, -0.012f, -0.205f);

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private string title = "AITROL";
    [SerializeField] private jc_api ownerApi;

    private bool closePokeTargetBound;

    public GameObject Root => panelRoot != null ? panelRoot : gameObject;

    private void Awake()
    {
        EnsureReferences();
        NormalizeWebContentTransform();
    }

    private void OnEnable()
    {
        EnsureReferences();
        NormalizeWebContentTransform();
    }

    private void OnValidate()
    {
        EnsureReferences();
        NormalizeWebContentTransform();
    }

    private void EnsureReferences()
    {
        if (panelRoot == null)
            panelRoot = gameObject;
    }

    public static HxtendAitrolSystemPanel Create(Camera camera)
    {
        GameObject root = new GameObject("AITROL_System");
        root.tag = "Growable";

        HxtendAitrolSystemPanel panel = root.AddComponent<HxtendAitrolSystemPanel>();
        panel.panelRoot = root;
        panel.targetCamera = camera;
        panel.Build();
        root.SetActive(false);
        return panel;
    }

    public void Show()
    {
        Root.SetActive(true);
    }

    public void Hide()
    {
        Root.SetActive(false);
    }

    public void SetOwner(jc_api api)
    {
        ownerApi = api;
    }

    public void EnsureRuntimeFrame()
    {
        EnsureReferences();
        CreateFrame(Root.transform);
        NormalizeWebContentTransform();
    }

    public void Close()
    {
        if (ownerApi != null)
            ownerApi.CloseAitrol();
        else
            Hide();
    }

    public void Toggle()
    {
        Root.SetActive(!Root.activeSelf);
    }

    private void Build()
    {
        GameObject root = Root;

        BoxCollider collider = root.AddComponent<BoxCollider>();
        // Match the complete Steris bezel so the panel can be grabbed and
        // moved from any side without changing the monitor's pose.
        collider.size = new Vector3(2.18f, 1.46f, 0.08f);
        collider.center = Vector3.zero;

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

        ScaleXR scaleXR = root.AddComponent<ScaleXR>();
        SetPrivate(scaleXR, "targetCamera", targetCamera);
        SetPrivateFloat(scaleXR, "fovPadding", 0.78f);
        SetPrivateFloat(scaleXR, "minDistance", 1.15f);
        SetPrivateFloat(scaleXR, "maxDistance", 2.45f);
        SetPrivateFloat(scaleXR, "distanceMultiplier", 1.0f);
        SetPrivateBool(scaleXR, "fitToFovAfterScale", false);
        SetPrivateBool(scaleXR, "fitToFovAfterMove", false);
        SetPrivateBool(scaleXR, "faceCameraWhenFitting", true);
        SetPrivateBool(scaleXR, "separateOnCollision", false);

        CreateFrame(root.transform);
        CreateTitleDragTarget(root.transform, manipulator);
        CreateManipulationSurfaces(root.transform, manipulator);
        CreateWebView(root.transform);
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(manipulator);
    }

    private void CreateFrame(Transform parent)
    {
        HxtendRuntimeFeatureRestorer.EnsureSterisFrameForAitrol(
            parent.gameObject,
            string.IsNullOrWhiteSpace(title) ? "AITROL" : title.Trim(),
            "43 in");

        Transform closeButtonTransform = parent.Find("SterisSurgicalFrame/SterisDynamicHeaderCanvas/SterisCloseButton");
        Button closeButton = closeButtonTransform != null ? closeButtonTransform.GetComponent<Button>() : null;
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        CreateClosePokeTarget(parent);
    }

    private void CreateWebView(Transform parent)
    {
        GameObject anchor = new GameObject("AITROL_ContentAnchor");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = ContentAnchorPosition;
        anchor.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        anchor.transform.localScale = Vector3.one;

        HxtendDeferredWebViewLoader loader = anchor.AddComponent<HxtendDeferredWebViewLoader>();
        loader.Configure("AITROL_Content", "https://ieced.siaam.ec/sis_medico/public/inicio", ContentWidth, ContentHeight, 1300f, true);
    }

    private void NormalizeWebContentTransform()
    {
        Transform anchor = transform.Find("AITROL_ContentAnchor");
        if (anchor == null)
            return;

        anchor.localPosition = ContentAnchorPosition;
        anchor.localRotation = Quaternion.Euler(0f, 180f, 0f);
        anchor.localScale = Vector3.one;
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

    private void CreateClosePokeTarget(Transform parent)
    {
        Transform existing = parent.Find("CloseButtonHandTarget");
        GameObject target = existing != null ? existing.gameObject : new GameObject("CloseButtonHandTarget");
        target.transform.SetParent(parent, false);
        target.transform.localPosition = new Vector3(0.75f, 0.545f, -0.2f);
        target.transform.localRotation = Quaternion.identity;
        target.transform.localScale = new Vector3(0.15f, 0.105f, 0.045f);

        BoxCollider collider = target.GetComponent<BoxCollider>();
        if (collider == null)
            collider = target.AddComponent<BoxCollider>();
        collider.size = Vector3.one;
        StatefulInteractable interactable = target.GetComponent<StatefulInteractable>();
        if (interactable == null)
            interactable = target.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        if (!interactable.colliders.Contains(collider))
            interactable.colliders.Add(collider);
        if (!closePokeTargetBound)
        {
            interactable.OnClicked.AddListener(Close);
            closePokeTargetBound = true;
        }
    }

    private static void CreateCornerBracket(Transform parent, string name, float x, float y, float horizontalDirection, float verticalDirection, Material material)
    {
        CreateFrameBar(parent, name + "_Horizontal", new Vector3(x + 0.045f * horizontalDirection, y, -0.155f), new Vector3(0.10f, 0.01f, 0.014f), material);
        CreateFrameBar(parent, name + "_Vertical", new Vector3(x, y + 0.045f * verticalDirection, -0.155f), new Vector3(0.01f, 0.10f, 0.014f), material);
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
        TextMeshProUGUI text = CreateText(rect, "Label", label, 24f, FontStyles.Bold, Vector2.zero, size);
        text.color = Color.white;
        return button;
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

    private static TextMeshProUGUI CreateText(Transform parent, string name, string value, float size, FontStyles style, Vector2 position, Vector2 dimensions)
    {
        RectTransform rect = CreateRect(parent, name, position, dimensions);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void CreateFrameBar(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localScale = localScale;
        Collider collider = bar.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);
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

    private static void SetPrivate(object target, string fieldName, object value)
    {
        System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        field?.SetValue(target, value);
    }

    private static void SetPrivateFloat(object target, string fieldName, float value) => SetPrivate(target, fieldName, value);
    private static void SetPrivateBool(object target, string fieldName, bool value) => SetPrivate(target, fieldName, value);
}
