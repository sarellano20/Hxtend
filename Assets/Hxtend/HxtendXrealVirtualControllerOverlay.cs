using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class HxtendXrealVirtualControllerOverlay : MonoBehaviour
{
    private const string ControllerName = "XREALVirtualController";
    private const string OverlayName = "HxtendVirtualControllerOverlay";

    private Coroutine installRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<HxtendXrealVirtualControllerOverlay>() != null)
            return;

        GameObject host = new GameObject("HxtendXrealVirtualControllerOverlayBootstrap");
        DontDestroyOnLoad(host);
        host.hideFlags = HideFlags.DontSave;
        host.AddComponent<HxtendXrealVirtualControllerOverlay>();
    }

    private void OnEnable()
    {
        installRoutine = StartCoroutine(InstallLoop());
    }

    private void OnDisable()
    {
        if (installRoutine != null)
            StopCoroutine(installRoutine);

        installRoutine = null;
    }

    private IEnumerator InstallLoop()
    {
        WaitForSecondsRealtime delay = new WaitForSecondsRealtime(0.75f);
        while (enabled)
        {
            TryInstall();
            yield return delay;
        }
    }

    private static void TryInstall()
    {
        Transform controllerRoot = FindControllerRoot();
        if (controllerRoot == null)
            return;

        Canvas canvas = controllerRoot.GetComponentInChildren<Canvas>(true);
        if (canvas == null || canvas.transform.Find(OverlayName) != null)
            return;

        BuildOverlay(canvas.transform);
    }

    private static Transform FindControllerRoot()
    {
        foreach (Transform candidate in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (candidate == null || candidate.name != ControllerName)
                continue;

            if (!candidate.gameObject.scene.IsValid())
                continue;

            return candidate;
        }

        return null;
    }

    private static void BuildOverlay(Transform parent)
    {
        GameObject panel = new GameObject(OverlayName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        panel.transform.SetAsLastSibling();

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -72f);
        panelRect.sizeDelta = new Vector2(780f, 190f);

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color(0.02f, 0.045f, 0.055f, 0.78f);
        panelImage.raycastTarget = false;

        CreateText(panelRect, "HxtendLogo", "HXTEND", new Vector2(0f, -42f), new Vector2(340f, 54f), 42, FontStyle.Bold, new Color(0.93f, 1f, 1f, 1f));
        CreateButton(panelRect, "HxtendCloseButton", LocalizeLabel("Close", "CLOSE"), new Vector2(-285f, -118f), ExecuteClose);
        CreateButton(panelRect, "HxtendCaptureButton", LocalizeLabel("Capture", "CAPTURE"), new Vector2(-95f, -118f), ExecuteCapture);
        CreateButton(panelRect, "HxtendRecordButton", LocalizeLabel("Record", "RECORD"), new Vector2(95f, -118f), ExecuteRecord);
        CreateButton(panelRect, "HxtendViewButton", LocalizeLabel("View", "VIEW"), new Vector2(285f, -118f), ExecuteView);
    }

    private static string LocalizeLabel(string key, string fallback)
    {
        HxtendLanguageManager languageManager = HxtendLanguageManager.Instance != null
            ? HxtendLanguageManager.Instance
            : FindObjectOfType<HxtendLanguageManager>(true);
        string value = languageManager != null ? languageManager.Translate(key) : fallback;
        return string.IsNullOrWhiteSpace(value) ? fallback : value.ToUpperInvariant();
    }

    private static void CreateButton(RectTransform parent, string name, string label, Vector2 position, UnityAction action)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(168f, 56f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.03f, 0.18f, 0.22f, 0.94f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.03f, 0.18f, 0.22f, 0.94f);
        colors.highlightedColor = new Color(0.06f, 0.33f, 0.38f, 1f);
        colors.pressedColor = new Color(0.02f, 0.11f, 0.14f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.45f);
        button.colors = colors;

        CreateText(rect, name + "Label", label, Vector2.zero, new Vector2(160f, 48f), 24, FontStyle.Bold, Color.white);
    }

    private static Text CreateText(RectTransform parent, string name, string value, Vector2 position, Vector2 size, int fontSize, FontStyle style, Color color)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = fontSize;
        return text;
    }

    private static void ExecuteClose()
    {
        HxtendMenuBarController menuBar = FindObjectOfType<HxtendMenuBarController>(true);
        if (menuBar != null)
        {
            menuBar.CloseApp();
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void ExecuteCapture()
    {
        HxtendMenuBarController menuBar = FindObjectOfType<HxtendMenuBarController>(true);
        if (menuBar != null)
            menuBar.Capture();
    }

    private static void ExecuteRecord()
    {
        HxtendXrealPovStreamController povController = EnsurePovController();
        povController?.ToggleRecord();

        HxtendMenuBarController menuBar = FindObjectOfType<HxtendMenuBarController>(true);
        menuBar?.Record();
    }

    private static void ExecuteView()
    {
        HxtendXrealPovStreamController povController = EnsurePovController();
        povController?.ToggleStream();
    }

    private static HxtendXrealPovStreamController EnsurePovController()
    {
        HxtendXrealPovStreamController controller = FindObjectOfType<HxtendXrealPovStreamController>(true);
        if (controller != null)
            return controller;

        GameObject host = new GameObject("HxtendXrealPovStreamController");
        DontDestroyOnLoad(host);
        return host.AddComponent<HxtendXrealPovStreamController>();
    }
}
