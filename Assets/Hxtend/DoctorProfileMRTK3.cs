using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;

public class DoctorProfileMRTK3 : MonoBehaviour
{
    [Header("UI")]
    public Image profileImage;
    public TextMeshProUGUI nameText;
    public Sprite defaultSprite;

    [Header("Interaction")]
    [Tooltip("Assign here the MRTK3 Pressable Button object. If empty, this object will be used.")]
    public GameObject mrtkButtonObject;

    [Tooltip("Optional fallback if you are using a normal Unity UI Button.")]
    public Button uiButton;

    [Header("Selection Events")]
    public UnityEvent OnSelected = new UnityEvent();

    private string doctorName = "Doctor";
    private Sprite currentSprite;
    private bool listenersReady = false;
    private static Sprite generatedDefaultSprite;

    public string DoctorName => doctorName;
    public Sprite CurrentSprite => currentSprite != null ? currentSprite : defaultSprite;

    private void Awake()
    {
        SetupInteraction();
    }

    private void OnEnable()
    {
        SetupInteraction();
    }

    private void SetupInteraction()
    {
        if (listenersReady)
            return;

        HookUnityUIButton();
        HookMRTK3Button();

        listenersReady = true;
    }

    private void HookUnityUIButton()
    {
        if (uiButton == null)
            uiButton = GetComponentInChildren<Button>(true);

        if (uiButton != null)
        {
            HxtendDirectTapProxy tapProxy = uiButton.GetComponent<HxtendDirectTapProxy>();
            if (tapProxy == null)
                tapProxy = uiButton.gameObject.AddComponent<HxtendDirectTapProxy>();

            tapProxy.Configure(Select, 0.14f);
            uiButton.onClick.RemoveListener(Select);
            uiButton.onClick.RemoveListener(tapProxy.InvokeFromUnityEvent);
            uiButton.onClick.AddListener(tapProxy.InvokeFromUnityEvent);
        }
    }

    private void HookMRTK3Button()
    {
        if (mrtkButtonObject == null)
            mrtkButtonObject = gameObject;

        Component[] components = mrtkButtonObject.GetComponentsInChildren<Component>(true);

        foreach (Component component in components)
        {
            if (component == null)
                continue;

            string typeName = component.GetType().Name;

            if (typeName != "StatefulInteractable")
                continue;

            PropertyInfo onClickedProperty = component.GetType().GetProperty(
                "OnClicked",
                BindingFlags.Public | BindingFlags.Instance
            );

            if (onClickedProperty == null)
                continue;

            object eventObject = onClickedProperty.GetValue(component);

            if (eventObject is UnityEvent unityEvent)
            {
                HxtendDirectTapProxy tapProxy = component.GetComponent<HxtendDirectTapProxy>();
                if (tapProxy == null)
                    tapProxy = component.gameObject.AddComponent<HxtendDirectTapProxy>();

                tapProxy.Configure(Select, 0.14f);
                unityEvent.RemoveListener(Select);
                unityEvent.RemoveListener(tapProxy.InvokeFromUnityEvent);
                unityEvent.AddListener(tapProxy.InvokeFromUnityEvent);
                return;
            }
        }
    }

    public void Setup(string newDoctorName, Texture2D image)
    {
        doctorName = string.IsNullOrWhiteSpace(newDoctorName) ? "Doctor" : newDoctorName.Trim();

        if (nameText != null)
        {
            HxtendLocalizedText[] localizedLabels = nameText.GetComponents<HxtendLocalizedText>();
            for (int i = 0; i < localizedLabels.Length; i++)
            {
                if (localizedLabels[i] != null)
                    localizedLabels[i].DisableLocalization();
            }

            HxtendLanguageManager.Instance?.ApplyLanguageFont(nameText);
            nameText.enableAutoSizing = true;
            nameText.fontSizeMax = Mathf.Max(nameText.fontSize, 27f);
            nameText.fontSizeMin = 16f;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.text = doctorName;
            nameText.gameObject.SetActive(true);
        }

        if (profileImage == null)
            return;

        if (image != null)
        {
            currentSprite = Sprite.Create(
                image,
                new Rect(0, 0, image.width, image.height),
                new Vector2(0.5f, 0.5f),
                100f
            );

            profileImage.sprite = currentSprite;
            profileImage.preserveAspect = true;
            profileImage.gameObject.SetActive(true);
        }
        else if (defaultSprite != null)
        {
            currentSprite = defaultSprite;
            profileImage.sprite = defaultSprite;
            profileImage.preserveAspect = true;
            profileImage.gameObject.SetActive(true);
        }
        else
        {
            currentSprite = CreateDefaultDoctorSprite();
            profileImage.sprite = currentSprite;
            profileImage.preserveAspect = true;
            profileImage.gameObject.SetActive(true);
        }

        Canvas.ForceUpdateCanvases();
    }

    public void Select()
    {
        OnSelected?.Invoke();
    }

    public static Sprite CreateDefaultDoctorSprite()
    {
        if (generatedDefaultSprite != null)
            return generatedDefaultSprite;

        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color body = new Color32(75, 218, 232, 255);
        Color face = new Color32(215, 250, 255, 255);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float head = Vector2.Distance(p, center + Vector2.up * 20f);
                float shoulders = Mathf.Abs((p.x - center.x) / 46f) + Mathf.Abs((p.y - 30f) / 34f);

                if (head < 29f)
                    texture.SetPixel(x, y, face);
                else if (shoulders < 1f && y < 58f)
                    texture.SetPixel(x, y, body);
                else
                    texture.SetPixel(x, y, clear);
            }
        }

        texture.Apply();
        generatedDefaultSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return generatedDefaultSprite;
    }

    public void SetInteractable(bool value)
    {
        if (uiButton != null)
            uiButton.interactable = value;

        if (mrtkButtonObject == null)
            return;

        Component[] components = mrtkButtonObject.GetComponentsInChildren<Component>(true);

        foreach (Component component in components)
        {
            if (component == null)
                continue;

            if (component.GetType().Name == "StatefulInteractable")
            {
                Behaviour behaviour = component as Behaviour;

                if (behaviour != null)
                    behaviour.enabled = value;
            }
        }
    }

    private void OnDestroy()
    {
        if (uiButton != null)
            uiButton.onClick.RemoveListener(Select);
    }
}
