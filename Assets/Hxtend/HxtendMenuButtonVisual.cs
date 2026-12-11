using MixedReality.Toolkit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HxtendMenuButtonVisual : MonoBehaviour
{
    [SerializeField] private StatefulInteractable interactable;
    [SerializeField] private RectTransform buttonRoot;
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private Image background;
    [SerializeField] private Image accent;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text label;
    [SerializeField] private float responseSpeed = 34f;

    private readonly Color normalBackground = new Color32(4, 23, 34, 238);
    private readonly Color hoverBackground = new Color32(8, 47, 64, 252);
    private readonly Color pressedBackground = new Color32(2, 16, 24, 255);
    private readonly Color normalAccent = new Color32(72, 213, 255, 132);
    private readonly Color activeAccent = new Color32(178, 252, 255, 255);

    private Vector3 baseScale;
    private Vector2 baseContentPosition;

    private void Awake()
    {
        if (interactable == null)
            interactable = GetComponent<StatefulInteractable>();

        if (buttonRoot == null)
            buttonRoot = transform as RectTransform;

        if (contentRoot == null)
            contentRoot = buttonRoot;

        Transform visualRoot = buttonRoot != null ? buttonRoot.Find("VisualRoot") : null;
        if (visualRoot != null)
        {
            if (background == null)
                background = visualRoot.GetComponent<Image>();
            if (accent == null)
            {
                Transform accentTransform = visualRoot.Find("TopAccent");
                accent = accentTransform != null ? accentTransform.GetComponent<Image>() : null;
            }
            if (icon == null)
            {
                Transform iconTransform = visualRoot.Find("Icon");
                icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            }
            if (label == null)
            {
                Transform labelTransform = visualRoot.Find("Label");
                label = labelTransform != null ? labelTransform.GetComponent<TMP_Text>() : null;
            }
        }

        if (buttonRoot != null)
            baseScale = buttonRoot.localScale;

        if (contentRoot != null)
            baseContentPosition = contentRoot.anchoredPosition;
    }

    private void Update()
    {
        if (interactable == null || buttonRoot == null)
            return;

        float selection = Mathf.Clamp01(interactable.GetSelectionProgress());
        bool hovered = interactable.IsActiveHovered.Active || interactable.IsPokeHovered.Active || interactable.IsRayHovered.Active;
        float target = Mathf.Max(selection, hovered ? 0.45f : 0f);

        float speed = 1f - Mathf.Exp(-responseSpeed * Time.deltaTime);
        float hoverLift = hovered && selection < 0.05f ? 1.018f : 1f;
        buttonRoot.localScale = Vector3.Lerp(buttonRoot.localScale, baseScale * Mathf.Lerp(hoverLift, 0.948f, selection), speed);

        if (contentRoot != null)
            contentRoot.anchoredPosition = Vector2.Lerp(contentRoot.anchoredPosition, baseContentPosition + Vector2.down * Mathf.Lerp(0f, 2f, selection), speed);

        if (background != null)
        {
            Color targetColor = selection > 0.05f ? pressedBackground : (hovered ? hoverBackground : normalBackground);
            background.color = Color.Lerp(background.color, targetColor, speed);
        }

        if (accent != null)
        {
            Color targetAccent = Color.Lerp(normalAccent, activeAccent, target);
            targetAccent.a = Mathf.Lerp(0.35f, 1f, target);
            accent.color = Color.Lerp(accent.color, targetAccent, speed);
        }

        Color foreground = Color.Lerp(new Color32(222, 248, 252, 255), Color.white, target);
        if (icon != null)
            icon.color = Color.Lerp(icon.color, foreground, speed);

        if (label != null)
            label.color = Color.Lerp(label.color, foreground, speed);
    }
}
