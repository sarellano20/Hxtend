using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Vuplex.WebView;

[ExecuteAlways]
public class HxtendAitrolSystemPanel : MonoBehaviour
{
    private const float WebViewWidth = 1.54f;
    private const float WebViewHeight = 0.84f;
    private static readonly Vector3 WebViewAnchorPosition = new Vector3(0f, 0.405f, -0.205f);

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private WebViewPrefab webViewPrefab;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private string title = "AITROL";
    [SerializeField] private jc_api ownerApi;

    public GameObject Root => panelRoot != null ? panelRoot : gameObject;

    private void Awake()
    {
        EnsureReferences();
        NormalizeWebViewTransform();
    }

    private void OnEnable()
    {
        EnsureReferences();
        NormalizeWebViewTransform();
    }

    private void OnValidate()
    {
        EnsureReferences();
        NormalizeWebViewTransform();
    }

    private void EnsureReferences()
    {
        if (panelRoot == null)
            panelRoot = gameObject;

        if (webViewPrefab == null)
            webViewPrefab = GetComponentInChildren<WebViewPrefab>(true);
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
        collider.size = new Vector3(1.65f, 0.98f, 0.08f);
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
        Material dark = CreateMaterial("AITROL_Frame_Dark", new Color(0.015f, 0.055f, 0.065f, 0.96f));
        Material accent = CreateMaterial("AITROL_Frame_Accent", new Color(0.03f, 0.78f, 0.86f, 0.92f));

        CreateFrameBar(parent, "TopHeader", new Vector3(0f, 0.545f, -0.11f), new Vector3(1.68f, 0.105f, 0.026f), dark);
        CreateFrameBar(parent, "TopAccent", new Vector3(0f, 0.492f, -0.135f), new Vector3(1.54f, 0.012f, 0.018f), accent);

        CreateFrameBar(parent, "TopBezel", new Vector3(0f, 0.405f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), dark);
        CreateFrameBar(parent, "BottomBezel", new Vector3(0f, -0.445f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), dark);
        CreateFrameBar(parent, "LeftBezel", new Vector3(-0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), dark);
        CreateFrameBar(parent, "RightBezel", new Vector3(0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), dark);

        CreateCornerBracket(parent, "TopLeftCorner", -0.775f, 0.405f, 1f, -1f, accent);
        CreateCornerBracket(parent, "TopRightCorner", 0.775f, 0.405f, -1f, -1f, accent);
        CreateCornerBracket(parent, "BottomLeftCorner", -0.775f, -0.445f, 1f, 1f, accent);
        CreateCornerBracket(parent, "BottomRightCorner", 0.775f, -0.445f, -1f, 1f, accent);
        CreateFrameBar(parent, "HeaderStatusLight", new Vector3(-0.78f, 0.545f, -0.15f), new Vector3(0.025f, 0.025f, 0.01f), accent);

        GameObject canvasObject = new GameObject("HeaderCanvas");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.545f, -0.165f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * 0.0015f;

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = targetCamera;
        canvasObject.AddComponent<GraphicRaycaster>();
        canvasObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1100f, 120f);

        Image background = canvasObject.AddComponent<Image>();
        background.color = new Color32(4, 18, 21, 238);

        TextMeshProUGUI header = CreateText(canvasObject.transform, "Title", title, 28f, FontStyles.Bold, Vector2.zero, new Vector2(430f, 62f));
        header.color = new Color32(225, 252, 255, 255);

        Button close = CreateHeaderButton(canvasObject.transform, "CloseButton", "X", new Vector2(490f, 0f), new Vector2(56f, 46f));
        close.onClick.AddListener(Close);

        BoxCollider closeCollider = close.gameObject.AddComponent<BoxCollider>();
        closeCollider.size = new Vector3(56f, 46f, 32f);
        StatefulInteractable interactable = close.gameObject.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        interactable.colliders.Add(closeCollider);
        interactable.OnClicked.AddListener(Close);

        CreateClosePokeTarget(parent);
    }

    private void CreateWebView(Transform parent)
    {
        GameObject anchor = new GameObject("AITROL_WebViewAnchor");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = WebViewAnchorPosition;
        anchor.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        anchor.transform.localScale = Vector3.one;

        HxtendDeferredWebViewLoader loader = anchor.AddComponent<HxtendDeferredWebViewLoader>();
        loader.Configure("AITROL_WebViewPrefab", "http://190.57.138.94/sis_medico/public/login", WebViewWidth, WebViewHeight, 1300f, true);
    }

    private void NormalizeWebViewTransform()
    {
        if (webViewPrefab == null)
            return;

        bool isDeferredChild = webViewPrefab.transform.parent != null &&
                               webViewPrefab.transform.parent.GetComponent<HxtendDeferredWebViewLoader>() != null;

        if (isDeferredChild)
        {
            Transform anchor = webViewPrefab.transform.parent;
            anchor.localPosition = WebViewAnchorPosition;
            anchor.localRotation = Quaternion.Euler(0f, 180f, 0f);
            anchor.localScale = Vector3.one;
            webViewPrefab.transform.localPosition = Vector3.zero;
            webViewPrefab.transform.localRotation = Quaternion.identity;
        }
        else
        {
            webViewPrefab.transform.localPosition = WebViewAnchorPosition;
            webViewPrefab.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        webViewPrefab.transform.localScale = Vector3.one;
        webViewPrefab.Resolution = Mathf.Clamp(webViewPrefab.Resolution, 1f, 1300f);

        try
        {
            webViewPrefab.Resize(WebViewWidth, WebViewHeight);
        }
        catch
        {
            // Vuplex can reject resize before initialization; the transform still keeps it framed.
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

    private void CreateClosePokeTarget(Transform parent)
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
        interactable.OnClicked.AddListener(Close);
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
        {
            if (Application.isPlaying)
                Destroy(collider);
            else
                DestroyImmediate(collider);
        }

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
