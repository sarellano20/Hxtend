using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class HxtendVoiceBypassHierarchyButton
{
    [MenuItem("GameObject/Hxtend/Voice Bypass Test Button", false, 10)]
    private static void CreateVoiceBypassButton(MenuCommand command)
    {
        Canvas canvas = FindOrCreateCanvas();
        GameObject buttonObject = new GameObject("Hxtend Voice Bypass Test Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(HxtendVoiceBypassTestButton));
        Undo.RegisterCreatedObjectUndo(buttonObject, "Create Hxtend Voice Bypass Test Button");
        GameObjectUtility.SetParentAndAlign(buttonObject, canvas.gameObject);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(28f, -28f);
        rect.sizeDelta = new Vector2(260f, 58f);

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color32(26, 116, 181, 235);

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = new Color32(43, 145, 210, 255);
        colors.pressedColor = new Color32(12, 83, 136, 255);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        HxtendVoiceBypassTestButton bypass = buttonObject.GetComponent<HxtendVoiceBypassTestButton>();
        UnityEventTools.AddPersistentListener(button.onClick, bypass.BypassVoiceForTesting);

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(labelObject, "Create Hxtend Voice Bypass Label");
        GameObjectUtility.SetParentAndAlign(labelObject, buttonObject);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "Bypass Voice";
        label.fontSize = 23f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;

        EnsureEventSystem();
        Selection.activeGameObject = buttonObject;
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
    }

    private static Canvas FindOrCreateCanvas()
    {
        Canvas selectedCanvas = Selection.activeTransform != null ? Selection.activeTransform.GetComponentInParent<Canvas>() : null;
        if (selectedCanvas != null)
            return selectedCanvas;

        Canvas existing = Object.FindObjectOfType<Canvas>();
        if (existing != null)
            return existing;

        GameObject canvasObject = new GameObject("Hxtend Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create Hxtend Test Canvas");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null)
            return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
    }
}
