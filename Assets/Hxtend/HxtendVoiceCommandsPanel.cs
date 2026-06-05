using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public sealed class HxtendVoiceCommandsPanel : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField] private RectTransform panelRect;
    [SerializeField] private float panelScale = 0.00092f;
    [SerializeField] private float localVerticalOffset = -0.70f;
    [SerializeField] private float localForwardOffset = -0.028f;
    [SerializeField] private float repositionInterval = 0.12f;

    private float nextRepositionAt;

    private readonly string[] commands =
    {
        "Left",
        "Right",
        "Up",
        "Down",
        "Zoom in",
        "Zoom out",
        "Increase",
        "Decrease",
        "Follow me",
        "Follow me all monitors",
        "Stop follow me",
        "Stop all monitors",
        "Recenter objects",
        "Layout one",
        "Layout 2",
        "Show AITROL",
        "Close AITROL",
        "Show voice commands",
        "Close voice commands",
        "White balance",
        "Flash",
        "More flash",
        "Less flash",
        "Border type",
        "Power on",
        "Power off",
        "Zoom"
    };

    public static HxtendVoiceCommandsPanel CreateRuntimePanel()
    {
        HxtendVoiceCommandsPanel existing = FindObjectOfType<HxtendVoiceCommandsPanel>(true);
        if (existing != null)
            return existing;

        Camera camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        GameObject root = new GameObject("HxtendVoiceCommandsPanel");
        HxtendVoiceCommandsPanel panel = root.AddComponent<HxtendVoiceCommandsPanel>();
        panel.Build(camera);
        root.SetActive(false);
        return panel;
    }

    private void Awake()
    {
        ApplyXrealDefaults();

        if (canvas == null)
            canvas = GetComponent<Canvas>();

        if (panelRect == null)
            panelRect = GetComponent<RectTransform>();
    }

    public void Toggle()
    {
        if (!gameObject.activeSelf)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    public void Show()
    {
        ApplyXrealDefaults();
        PositionUnderBestMonitor();
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        PositionUnderBestMonitor();
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextRepositionAt)
            return;

        nextRepositionAt = Time.unscaledTime + Mathf.Max(0.03f, repositionInterval);
        PositionUnderBestMonitor();
    }

    private void Build(Camera camera)
    {
        ApplyXrealDefaults();

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 24000;
        gameObject.AddComponent<GraphicRaycaster>();
        gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

        panelRect = gameObject.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(620f, 252f);
        transform.localScale = Vector3.one * panelScale;

        Image background = gameObject.AddComponent<Image>();
        background.color = new Color32(2, 12, 16, 238);

        Outline outline = gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(88, 232, 244, 58);
        outline.effectDistance = new Vector2(1f, -1f);

        CreateLine(transform, "TopAccent", new Vector2(0f, 114f), new Vector2(430f, 2f), new Color32(90, 236, 248, 120));
        CreateLine(transform, "BottomAccent", new Vector2(0f, -114f), new Vector2(290f, 2f), new Color32(90, 236, 248, 72));
        CreateLine(transform, "LeftAccent", new Vector2(-292f, -2f), new Vector2(2f, 164f), new Color32(90, 236, 248, 34));
        CreateLine(transform, "RightAccent", new Vector2(292f, -2f), new Vector2(2f, 164f), new Color32(90, 236, 248, 34));

        TextMeshProUGUI title = CreateText(transform, "Title", "Voice Commands", 21f, FontStyles.Bold, new Vector2(0f, 92f), new Vector2(540f, 34f));
        title.color = new Color32(224, 252, 255, 255);

        RectTransform grid = CreateRect(transform, "CommandsGrid", new Vector2(0f, -22f), new Vector2(590f, 184f));
        GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(110f, 27f);
        layout.spacing = new Vector2(7f, 5f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 5;
        layout.childAlignment = TextAnchor.UpperCenter;

        for (int i = 0; i < commands.Length; i++)
            CreateCommandChip(grid, commands[i]);
    }

    private void ApplyXrealDefaults()
    {
        panelScale = 0.00092f;
        localVerticalOffset = -0.70f;
        localForwardOffset = -0.028f;
        repositionInterval = 0.12f;
    }

    private void PositionUnderBestMonitor()
    {
        Transform monitor = FindBestMonitor();
        Camera camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();

        if (monitor == null || camera == null)
            return;

        Vector3 localOffset = new Vector3(0f, localVerticalOffset, localForwardOffset);

        Vector3 position = monitor.TransformPoint(localOffset);
        transform.position = position;
        transform.rotation = monitor.rotation;
        transform.localScale = Vector3.one * panelScale;
    }

    private static bool IsVerticalLayout()
    {
        GameObject monitorOne = GameObject.Find("Monitor_One");
        GameObject monitorTwo = GameObject.Find("Monitor_Two");
        if (monitorOne == null || monitorTwo == null || !monitorOne.activeInHierarchy || !monitorTwo.activeInHierarchy)
            return false;

        Vector3 one = monitorOne.transform.position;
        Vector3 two = monitorTwo.transform.position;
        return Mathf.Abs(one.x - two.x) < 0.22f && two.y < one.y - 0.32f;
    }

    private Transform FindBestMonitor()
    {
        GameObject monitorOne = GameObject.Find("Monitor_One");

        if (monitorOne != null && monitorOne.activeInHierarchy)
            return monitorOne.transform;

        GameObject monitorTwo = GameObject.Find("Monitor_Two");
        if (monitorTwo != null && monitorTwo.activeInHierarchy)
            return monitorTwo.transform;

        Transform singleSlot = FindTransform("SingleMonitorSlot");
        if (singleSlot != null)
            return singleSlot;

        Transform monitorOneSlot = FindTransform("MonitorOneDualSlot");
        return monitorOneSlot;
    }

    private static Transform FindTransform(string objectName)
    {
        GameObject obj = GameObject.Find(objectName);
        return obj != null ? obj.transform : null;
    }

    private static void CreateCommandChip(Transform parent, string label)
    {
        RectTransform rect = CreateRect(parent, "Command_" + label.Replace(" ", ""), Vector2.zero, new Vector2(110f, 27f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(6, 26, 31, 222);
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(83, 230, 242, 38);
        outline.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI text = CreateText(rect, "Label", label, 9.6f, FontStyles.Bold, Vector2.zero, new Vector2(104f, 23f));
        text.enableWordWrapping = true;
        text.color = new Color32(214, 249, 252, 255);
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

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, FontStyles style, Vector2 position, Vector2 dimensions)
    {
        RectTransform rect = CreateRect(parent, name, position, dimensions);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static void CreateLine(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
