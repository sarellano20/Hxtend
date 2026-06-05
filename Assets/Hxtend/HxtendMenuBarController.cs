using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
public class HxtendMenuBarController : MonoBehaviour
{
    private const string MenuIconResourceRoot = "HxtendMenuIcons/";

    [SerializeField] private jc_api monitorApi;
    [SerializeField] private ResetSceneMRTK3 resetScene;
    [SerializeField] private VoiceCalibrationMRTK3 voiceCalibration;
    [SerializeField] private HxtendElasticPanel layoutSubmenu;
    [SerializeField] private HxtendElasticPanel settingsSubmenu;
    [SerializeField] private HxtendElasticPanel captureSubmenu;
    [SerializeField] private HxtendVoiceCommandsPanel voiceCommandsPanel;
    [SerializeField] private string aitrolUrl = "https://aitrol.com";

    private const float MenuActionDebounceSeconds = 0.14f;
    private string lastMenuActionName;
    private float lastMenuActionTime = -10f;
    private bool executingMenuAction;

    public static HxtendMenuBarController CreateRuntimeMenuBar()
    {
        HxtendMenuBarController existing = FindObjectOfType<HxtendMenuBarController>(true);
        if (existing != null)
            return existing;

        GameObject root = new GameObject("HxtendMenuBar", typeof(RectTransform));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(1080f, 140f);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 24;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 12f;

        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

        Image background = root.AddComponent<Image>();
        background.color = new Color32(4, 32, 36, 210);
        background.raycastTarget = false;

        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = new Color32(86, 230, 240, 55);
        outline.effectDistance = new Vector2(1f, -1f);

        HxtendMenuBarController controller = root.AddComponent<HxtendMenuBarController>();
        controller.EnsureMenuBarManipulator();

        controller.CreateRuntimeMenuButton("LayoutButton", "Layout", new Vector2(-292f, 2f), controller.Layout);
        controller.CreateRuntimeMenuButton("ResetPositionButton", "Reset", new Vector2(-146f, 2f), controller.ResetPosition);
        controller.CreateRuntimeMenuButton("SettingsButton", "Settings", new Vector2(0f, 2f), controller.Settings);
        controller.CreateRuntimeMenuButton("AitrolButton", "Aitrol", new Vector2(146f, 2f), controller.OpenAitrol);
        controller.CreateRuntimeMenuButton("VoiceCommandsButton", "Voice\nCommands", new Vector2(292f, 2f), controller.ToggleVoiceCommands);

        controller.CreateRuntimeSubmenus();
        controller.CreateRuntimeHandle();

        HxtendMenuBarFovController fov = root.AddComponent<HxtendMenuBarFovController>();
        fov.SnapIntoFov(true);

        controller.ResolveMonitorApi();
        controller.ResolveSubmenuReferences();
        controller.ConfigureCoreButtonActions();
        controller.ConfigureVoiceCommandsButton();
        controller.NormalizeMenuLayout();
        controller.EnforceHandleOnlyManipulation();

        return controller;
    }

    private void Awake()
    {
        if (!Application.isPlaying)
        {
            EnsureVoiceCommandsButton();
            RemoveVoiceCalibrationButton();
            ResolveSubmenuReferences();
            NormalizeMenuLayout();
            return;
        }

        ResolveMonitorApi();

        if (resetScene == null)
            resetScene = FindObjectOfType<ResetSceneMRTK3>();

        if (voiceCalibration == null)
            voiceCalibration = FindObjectOfType<VoiceCalibrationMRTK3>();

        if (voiceCommandsPanel == null)
            voiceCommandsPanel = FindObjectOfType<HxtendVoiceCommandsPanel>(true);

        EnsureVoiceCommandsButton();
        RemoveVoiceCalibrationButton();
        EnsureProcessorHandMenu();
        ResolveSubmenuReferences();
        ConfigureCoreButtonActions();
        ConfigureVoiceCommandsButton();
        NormalizeMenuLayout();
        EnsureMenuBarManipulator();
        EnforceHandleOnlyManipulation();

        if (GetComponent<HxtendMenuBarFovController>() == null)
            gameObject.AddComponent<HxtendMenuBarFovController>();
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            ResolveMonitorApi();

            if (resetScene == null)
                resetScene = FindObjectOfType<ResetSceneMRTK3>();

            if (voiceCalibration == null)
                voiceCalibration = FindObjectOfType<VoiceCalibrationMRTK3>(true);

            EnsureVoiceCommandsButton();
            RemoveVoiceCalibrationButton();
            EnsureProcessorHandMenu();
            ResolveSubmenuReferences();
            ConfigureCoreButtonActions();
            ConfigureVoiceCommandsButton();
            NormalizeMenuLayout();
            EnsureMenuBarManipulator();
            EnforceHandleOnlyManipulation();
            return;
        }

        if (!Application.isPlaying)
        {
            EnsureVoiceCommandsButton();
            RemoveVoiceCalibrationButton();
            EnsureProcessorHandMenu();
            ResolveSubmenuReferences();
            ConfigureCoreButtonActions();
            NormalizeMenuLayout();
            EnsureMenuBarManipulator();
            EnforceHandleOnlyManipulation();
        }
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            EnsureVoiceCommandsButton();
            RemoveVoiceCalibrationButton();
            EnsureProcessorHandMenu();
            ResolveSubmenuReferences();
            ConfigureCoreButtonActions();
            NormalizeMenuLayout();
            EnsureMenuBarManipulator();
            EnforceHandleOnlyManipulation();
        }
    }

    public void Layout()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("LayoutButton"))
            return;

        ToggleLayoutSubmenu();
    }

    public void PerformMenuAction(string actionName)
    {
        if (!TryConsumeMenuAction(actionName))
            return;

        executingMenuAction = true;

        try
        {
            switch (actionName)
            {
                case "LayoutButton":
                    Layout();
                    break;
                case "ResetPositionButton":
                    ResetPosition();
                    break;
                case "SettingsButton":
                    Settings();
                    break;
                case "AitrolButton":
                    OpenAitrol();
                    break;
                case "VoiceCommandsButton":
                    ToggleVoiceCommands();
                    break;
                case "VoiceCalibrationButton":
                    StartVoiceCalibration();
                    break;
            }
        }
        finally
        {
            executingMenuAction = false;
        }
    }

    public void ToggleLayoutSubmenu()
    {
        ResolveSubmenuReferences();
        HidePanel(settingsSubmenu);
        HidePanel(captureSubmenu);
        TogglePanel(layoutSubmenu);
    }

    public void LayoutOne()
    {
        ResolveMonitorApi();

        if (monitorApi != null)
            monitorApi.SetLayoutOne();

        HidePanel(layoutSubmenu);
    }

    public void LayoutTwo()
    {
        ResolveMonitorApi();

        if (monitorApi != null)
            monitorApi.SetLayoutTwo();

        HidePanel(layoutSubmenu);
    }

    public void ResetPosition()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("ResetPositionButton"))
            return;

        ResolveMonitorApi();
        if (monitorApi != null)
        {
            monitorApi.ResetRuntimeSceneStartPosition();
            return;
        }

        if (resetScene != null)
            resetScene.ResetearSoloMonitores();
    }

    public void Settings()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("SettingsButton"))
            return;

        ResolveSubmenuReferences();
        HidePanel(layoutSubmenu);
        HidePanel(captureSubmenu);
        TogglePanel(settingsSubmenu);
    }

    public void Capture()
    {
        ResolveSubmenuReferences();
        TogglePanel(captureSubmenu);
    }

    public void Stream()
    {
        Debug.Log("[HxtendMenuBar] Stream selected.");
    }

    public void Record()
    {
        Debug.Log("[HxtendMenuBar] Record selected.");
    }

    public void Stop()
    {
        Debug.Log("[HxtendMenuBar] Stop selected.");
    }

    public void CloseApp()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OpenAitrol()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("AitrolButton"))
            return;

        ResolveMonitorApi();

        if (monitorApi != null)
            monitorApi.ToggleAitrol();
        else if (!string.IsNullOrWhiteSpace(aitrolUrl))
            Application.OpenURL(aitrolUrl);
    }

    public void ShowAitrol()
    {
        ResolveMonitorApi();

        if (monitorApi != null)
            monitorApi.ShowAitrol();
        else if (!string.IsNullOrWhiteSpace(aitrolUrl))
            Application.OpenURL(aitrolUrl);
    }

    public void CloseAitrol()
    {
        ResolveMonitorApi();

        if (monitorApi != null)
            monitorApi.CloseAitrol();
    }

    public void StartVoiceCalibration()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("VoiceCalibrationButton"))
            return;

        if (voiceCalibration == null || !voiceCalibration.IsConfigured)
            voiceCalibration = VoiceCalibrationMRTK3.CreateRuntimeCalibration(gameObject);

        if (voiceCalibration != null)
            voiceCalibration.StartCalibration();
    }

    public void ToggleVoiceCommands()
    {
        if (!executingMenuAction && !TryConsumeMenuAction("VoiceCommandsButton"))
            return;

        PrepareVoiceCommandsPanel();
        voiceCommandsPanel?.Toggle();
    }

    public void ShowVoiceCommands()
    {
        PrepareVoiceCommandsPanel();
        voiceCommandsPanel?.Show();
    }

    public void CloseVoiceCommands()
    {
        voiceCommandsPanel?.Hide();
    }

    private void PrepareVoiceCommandsPanel()
    {
        HidePanel(layoutSubmenu);
        HidePanel(settingsSubmenu);
        HidePanel(captureSubmenu);

        if (voiceCommandsPanel == null)
            voiceCommandsPanel = HxtendVoiceCommandsPanel.CreateRuntimePanel();
    }

    private void TogglePanel(HxtendElasticPanel panel)
    {
        ResolveSubmenuReferences();

        if (panel == null)
            return;

        panel.gameObject.SetActive(true);
        panel.Toggle();
    }

    private void HidePanel(HxtendElasticPanel panel)
    {
        if (panel != null)
            panel.Hide();
    }

    private void EnsureVoiceCommandsButton()
    {
        if (transform.Find("VoiceCommandsButton") != null)
            return;

        RectTransform rootRect = GetComponent<RectTransform>();
        if (rootRect != null)
            rootRect.sizeDelta = new Vector2(1080f, rootRect.sizeDelta.y);

        CreateRuntimeMenuButton("VoiceCommandsButton", "Voice\nCommands", new Vector2(292f, 2f), ToggleVoiceCommands);
    }

    private void RemoveVoiceCalibrationButton()
    {
        Transform calibrationButton = transform.Find("VoiceCalibrationButton");
        if (calibrationButton != null)
            calibrationButton.gameObject.SetActive(false);
    }

    private void EnsureProcessorHandMenu()
    {
        if (GetComponent<HxtendProcessorHandMenu>() == null)
            gameObject.AddComponent<HxtendProcessorHandMenu>();
    }

    private void ConfigureVoiceCommandsButton()
    {
        ConfigureButtonAction("VoiceCommandsButton", ToggleVoiceCommands);
    }

    private void ConfigureCoreButtonActions()
    {
        ResolveSubmenuReferences();
        ConfigureButtonAction("LayoutButton", Layout);
        ConfigureButtonAction("ResetPositionButton", ResetPosition);
        ConfigureButtonAction("SettingsButton", Settings);
        ConfigureButtonAction("AitrolButton", OpenAitrol);
        ConfigureButtonAction("VoiceCommandsButton", ToggleVoiceCommands);
        RemoveVoiceCalibrationButton();
    }

    private void ConfigureButtonAction(string buttonName, UnityEngine.Events.UnityAction action)
    {
        Transform buttonRoot = transform.Find(buttonName);
        if (buttonRoot == null || action == null)
            return;

        Button button = buttonRoot.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => PerformMenuAction(buttonName));
            button.interactable = true;
        }

        StatefulInteractable interactable = buttonRoot.GetComponent<StatefulInteractable>();
        if (interactable != null)
        {
            interactable.enabled = true;
            interactable.OnClicked.RemoveAllListeners();
            interactable.OnClicked.AddListener(() => PerformMenuAction(buttonName));
            interactable.selectEntered.RemoveAllListeners();
            interactable.selectEntered.AddListener(_ => PerformMenuAction(buttonName));
        }

        EnsureGenerousButtonCollider(buttonRoot);
        EnsureButtonProxy(buttonRoot, buttonName);
    }

    private void EnsureButtonProxy(Transform buttonRoot, string actionName)
    {
        if (buttonRoot == null)
            return;

        HxtendMenuButtonProxy rootProxy = buttonRoot.GetComponent<HxtendMenuButtonProxy>();
        if (rootProxy == null)
            rootProxy = buttonRoot.gameObject.AddComponent<HxtendMenuButtonProxy>();
        rootProxy.Configure(this, actionName);

        Graphic[] graphics = buttonRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] == null)
                continue;

            HxtendMenuButtonProxy proxy = graphics[i].GetComponent<HxtendMenuButtonProxy>();
            if (proxy == null)
                proxy = graphics[i].gameObject.AddComponent<HxtendMenuButtonProxy>();

            proxy.Configure(this, actionName);
            graphics[i].raycastTarget = true;
        }
    }

    private void ResolveMonitorApi()
    {
        if (monitorApi == null)
            monitorApi = FindObjectOfType<jc_api>(true);
    }

    private bool TryConsumeMenuAction(string actionName)
    {
        if (string.IsNullOrWhiteSpace(actionName))
            return false;

        float now = Time.unscaledTime;
        if (lastMenuActionName == actionName && now - lastMenuActionTime < MenuActionDebounceSeconds)
            return false;

        lastMenuActionName = actionName;
        lastMenuActionTime = now;
        return true;
    }

    private void NormalizeMenuLayout()
    {
        transform.localScale = Vector3.one * 0.00086f;
        CreateRuntimeHandle();

        RemoveVoiceCalibrationButton();
        SetButtonPosition("LayoutButton", -292f);
        SetButtonPosition("ResetPositionButton", -146f);
        SetButtonPosition("SettingsButton", 0f);
        SetButtonPosition("AitrolButton", 146f);
        SetButtonPosition("VoiceCommandsButton", 292f);
        AssignVoiceCommandsSpriteInEditor();

        Image[] images = GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null || image.gameObject.name != "Icon")
                continue;

            ApplyLogoIconMetrics(image);
        }

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child != null && (child.name == "IconGlyph" || child.name == "NormalizedIcon"))
                child.gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(gameObject);
            if (gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null || label.gameObject.name != "Label")
                continue;

            if (label.text.Contains("Voice") && label.text.Contains("Commands"))
            {
                label.text = "Voice\nCommands";
                label.fontSize = 12f;
            }

            RectTransform rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(0f, -27f);
            rect.sizeDelta = new Vector2(118f, 32f);
        }

        NormalizeButtonHitTargets();
        NormalizeNestedMenuHitTargets();
    }

    private void EnforceHandleOnlyManipulation()
    {
        MRTKBaseInteractable manipulator = GetComponent<MRTKBaseInteractable>();
        if (manipulator == null)
            return;

        Transform handle = transform.Find("MenuBarGrabHandle");
        Collider handleCollider = handle != null ? handle.GetComponent<Collider>() : null;
        if (handleCollider == null)
            return;

        manipulator.colliders.Clear();
        manipulator.colliders.Add(handleCollider);

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EditorUtility.SetDirty(manipulator);
            if (gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void EnsureMenuBarManipulator()
    {
        CreateRuntimeHandle();

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;

        if (GetComponent<ConstraintManager>() == null)
            gameObject.AddComponent<ConstraintManager>();

        if (GetComponent<ObjectManipulator>() == null)
            gameObject.AddComponent<ObjectManipulator>();
    }

    private void SetButtonPosition(string buttonName, float x)
    {
        Transform child = transform.Find(buttonName);
        if (child == null)
            return;

        if (child is RectTransform rect)
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
    }

    private static void ApplyLogoIconMetrics(Image image)
    {
        RectTransform rect = image.rectTransform;
        rect.sizeDelta = new Vector2(34f, 34f);
        rect.anchoredPosition = new Vector2(0f, 16f);

        image.enabled = true;
        image.preserveAspect = true;
        image.type = Image.Type.Simple;
        image.raycastTarget = true;
    }

    private void NormalizeButtonHitTargets()
    {
        string[] buttonNames =
        {
            "LayoutButton",
            "ResetPositionButton",
            "SettingsButton",
            "AitrolButton",
            "VoiceCommandsButton"
        };

        for (int i = 0; i < buttonNames.Length; i++)
        {
            Transform button = transform.Find(buttonNames[i]);
            if (button == null)
                continue;

            if (button is RectTransform rect)
                rect.sizeDelta = new Vector2(132f, 88f);

            Transform visual = button.Find("VisualRoot");
            if (visual is RectTransform visualRect)
                visualRect.sizeDelta = new Vector2(124f, 74f);

            Transform shadow = button.Find("DepthShadow");
            if (shadow is RectTransform shadowRect)
                shadowRect.sizeDelta = new Vector2(124f, 74f);

            BoxCollider collider = button.GetComponent<BoxCollider>();
            if (collider != null)
            {
                collider.size = new Vector3(198f, 136f, 120f);
                collider.center = Vector3.zero;
            }
        }
    }

    private static void EnsureGenerousButtonCollider(Transform buttonRoot)
    {
        if (buttonRoot == null)
            return;

        BoxCollider collider = buttonRoot.GetComponent<BoxCollider>();
        if (collider == null)
            collider = buttonRoot.gameObject.AddComponent<BoxCollider>();

        collider.size = new Vector3(198f, 136f, 120f);
        collider.center = Vector3.zero;

        StatefulInteractable interactable = buttonRoot.GetComponent<StatefulInteractable>();
        if (interactable != null)
        {
            interactable.SelectThreshold = 0.55f;
            interactable.TriggerOnRelease = false;

            if (!interactable.colliders.Contains(collider))
                interactable.colliders.Add(collider);
        }
    }

    private void ResolveSubmenuReferences()
    {
        HxtendElasticPanel[] panels = GetComponentsInChildren<HxtendElasticPanel>(true);
        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] == null)
                continue;

            string panelName = panels[i].name.ToLowerInvariant();
            if (layoutSubmenu == null && panelName.Contains("layout"))
                layoutSubmenu = panels[i];
            else if (settingsSubmenu == null && panelName.Contains("settings"))
                settingsSubmenu = panels[i];
            else if (captureSubmenu == null && panelName.Contains("capture"))
                captureSubmenu = panels[i];
        }
    }

    private void NormalizeNestedMenuHitTargets()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null || ShouldSkipHitTarget(buttons[i].transform))
                continue;

            RectTransform rect = buttons[i].GetComponent<RectTransform>();
            Vector2 size = rect != null ? rect.sizeDelta : new Vector2(120f, 70f);

            BoxCollider collider = buttons[i].GetComponent<BoxCollider>();
            if (collider == null)
                collider = buttons[i].gameObject.AddComponent<BoxCollider>();

            collider.size = new Vector3(Mathf.Max(176f, size.x + 56f), Mathf.Max(104f, size.y + 42f), 120f);
            collider.center = Vector3.zero;

            StatefulInteractable interactable = buttons[i].GetComponent<StatefulInteractable>();
            if (interactable != null)
            {
                interactable.SelectThreshold = 0.55f;
                interactable.TriggerOnRelease = false;

                if (!interactable.colliders.Contains(collider))
                    interactable.colliders.Add(collider);

                Button capturedButton = buttons[i];
                HxtendDirectTapProxy tapProxy = capturedButton.GetComponent<HxtendDirectTapProxy>();
                interactable.selectEntered.RemoveAllListeners();
                interactable.selectEntered.AddListener(_ =>
                {
                    if (tapProxy != null)
                        tapProxy.InvokeFromUnityEvent();
                    else
                        capturedButton.onClick.Invoke();
                });
            }
        }
    }

    private static bool ShouldSkipHitTarget(Transform target)
    {
        while (target != null)
        {
            if (target.name == "EyeMaxProcessorPanel" || target.name == "ProcessorHandMenu" || target.name == "MenuBarGrabHandle")
                return true;

            target = target.parent;
        }

        return false;
    }

    private void AssignVoiceCommandsSpriteInEditor()
    {
#if UNITY_EDITOR
        Transform iconTransform = transform.Find("VoiceCommandsButton/VisualRoot/Icon");
        Image icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
        if (icon == null)
            return;

        Sprite sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Logos/voice_command.png");
        if (sprite == null)
        {
            UnityEditor.AssetDatabase.ImportAsset("Assets/Logos/voice_command.png", UnityEditor.ImportAssetOptions.ForceUpdate);
            sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Logos/voice_command.png");
        }

        if (sprite != null && icon.sprite != sprite)
        {
            icon.sprite = sprite;
            UnityEditor.EditorUtility.SetDirty(icon);
        }
#endif
    }

    private void CreateRuntimeMenuButton(string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CreateRuntimeRect(transform, name, position, new Vector2(152f, 96f));
        rect.gameObject.AddComponent<CanvasGroup>();

        RectTransform shadow = CreateRuntimeRect(rect, "DepthShadow", new Vector2(0f, -4f), new Vector2(140f, 84f));
        Image shadowImage = shadow.gameObject.AddComponent<Image>();
        shadowImage.color = new Color32(0, 4, 7, 105);
        shadowImage.raycastTarget = false;

        RectTransform visualRoot = CreateRuntimeRect(rect, "VisualRoot", Vector2.zero, new Vector2(140f, 86f));
        Image background = visualRoot.gameObject.AddComponent<Image>();
        background.color = new Color32(8, 20, 24, 232);

        Outline outline = visualRoot.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(95, 232, 244, 46);
        outline.effectDistance = new Vector2(1f, -1f);

        HxtendDirectTapProxy tapProxy = rect.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(action, 0.14f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);

        Image icon = CreateRuntimeImage(visualRoot, "Icon", new Vector2(0f, 20f), new Vector2(48f, 48f));
        icon.sprite = ResolveRuntimeIconSprite(name);
        icon.color = new Color32(219, 252, 255, 255);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        TextMeshProUGUI text = CreateRuntimeText(visualRoot, "Label", label, 12.5f, FontStyles.Bold, new Vector2(0f, -29f), new Vector2(126f, 34f));
        text.color = new Color32(222, 248, 252, 255);

        BoxCollider collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(168f, 112f, 46f);
        collider.center = new Vector3(0f, 0f, -3f);

        StatefulInteractable interactable = rect.gameObject.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        interactable.colliders.Add(collider);
        interactable.OnClicked.AddListener(tapProxy.InvokeFromUnityEvent);
        interactable.selectEntered.AddListener(_ => tapProxy.InvokeFromUnityEvent());
    }

    private void CreateRuntimeSubmenus()
    {
        RectTransform layout = CreateRuntimePanel("LayoutSubmenu", new Vector2(-292f, 116f), new Vector2(330f, 104f));
        CreateRuntimeSubmenuButton(layout, "LayoutOneButton", "Layout 1", "1", new Vector2(-82f, 0f), LayoutOne);
        CreateRuntimeSubmenuButton(layout, "LayoutTwoButton", "Layout 2", "2", new Vector2(82f, 0f), LayoutTwo);

        RectTransform settings = CreateRuntimePanel("SettingsSubmenu", new Vector2(-10f, 116f), new Vector2(470f, 104f));
        CreateRuntimeSubmenuButton(settings, "CaptureButton", "Capture", "C", new Vector2(-156f, 0f), Capture);
        CreateRuntimeSubmenuButton(settings, "CloseAppButtonA", "Close App", "X", new Vector2(0f, 0f), CloseApp);
        CreateRuntimeSubmenuButton(settings, "CloseAppButtonB", "Close App", "X", new Vector2(156f, 0f), CloseApp);

        RectTransform capture = CreateRuntimePanel("CaptureSubmenu", new Vector2(-10f, 224f), new Vector2(470f, 104f));
        CreateRuntimeSubmenuButton(capture, "StreamButton", "Stream", "S", new Vector2(-156f, 0f), Stream);
        CreateRuntimeSubmenuButton(capture, "RecordButton", "Record", "R", new Vector2(0f, 0f), Record);
        CreateRuntimeSubmenuButton(capture, "StopButton", "Stop", "T", new Vector2(156f, 0f), Stop);
    }

    private RectTransform CreateRuntimePanel(string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRuntimeRect(transform, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(4, 22, 26, 232);
        image.raycastTarget = true;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(96, 235, 244, 68);
        outline.effectDistance = new Vector2(1f, -1f);

        CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        HxtendElasticPanel panel = rect.gameObject.AddComponent<HxtendElasticPanel>();
        rect.gameObject.SetActive(false);
        return rect;
    }

    private void CreateRuntimeSubmenuButton(Transform parent, string name, string label, string iconLabel, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, new Vector2(136f, 72f));

        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(8, 36, 41, 238);

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(96, 235, 244, 52);
        outline.effectDistance = new Vector2(1f, -1f);

        RectTransform iconBackplate = CreateRuntimeRect(rect, "IconBackplate", new Vector2(0f, 15f), new Vector2(34f, 26f));
        Image iconImage = iconBackplate.gameObject.AddComponent<Image>();
        iconImage.color = new Color32(18, 74, 82, 190);
        iconImage.raycastTarget = false;

        TextMeshProUGUI iconText = CreateRuntimeText(iconBackplate, "Icon", iconLabel, 16f, FontStyles.Bold, Vector2.zero, new Vector2(32f, 24f));
        iconText.color = new Color32(222, 252, 255, 255);

        TextMeshProUGUI text = CreateRuntimeText(rect, "Label", label, 13f, FontStyles.Bold, new Vector2(0f, -20f), new Vector2(122f, 28f));
        text.color = new Color32(226, 250, 253, 255);

        HxtendDirectTapProxy tapProxy = rect.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(action, 0.14f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);

        BoxCollider collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(168f, 98f, 70f);
        collider.center = Vector3.zero;

        StatefulInteractable interactable = rect.gameObject.AddComponent<StatefulInteractable>();
        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;
        interactable.colliders.Add(collider);
        interactable.OnClicked.AddListener(tapProxy.InvokeFromUnityEvent);
        interactable.selectEntered.AddListener(_ => tapProxy.InvokeFromUnityEvent());
    }

    private void CreateRuntimeHandle()
    {
        Transform existing = transform.Find("MenuBarGrabHandle");
        RectTransform handle = existing as RectTransform;
        if (handle == null)
            handle = CreateRuntimeRect(transform, "MenuBarGrabHandle", new Vector2(0f, -118f), new Vector2(310f, 18f));

        handle.anchoredPosition = new Vector2(0f, -118f);
        handle.sizeDelta = new Vector2(360f, 22f);

        Image image = handle.GetComponent<Image>();
        if (image == null)
            image = handle.gameObject.AddComponent<Image>();
        image.color = new Color32(64, 216, 226, 190);
        image.raycastTarget = true;

        BoxCollider collider = handle.GetComponent<BoxCollider>();
        if (collider == null)
            collider = handle.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(520f, 92f, 150f);
        collider.center = new Vector3(0f, 0f, -6f);

    }

    private static RectTransform CreateRuntimeRect(Transform parent, string name, Vector2 position, Vector2 size)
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

    private static TextMeshProUGUI CreateRuntimeText(Transform parent, string name, string text, float size, FontStyles style, Vector2 position, Vector2 dimensions)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, dimensions);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = true;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static Image CreateRuntimeImage(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRuntimeRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        return image;
    }

    private static Sprite ResolveRuntimeIconSprite(string buttonName)
    {
        string resourceName = ResolveRuntimeIconResourceName(buttonName);
        if (string.IsNullOrWhiteSpace(resourceName))
            return null;

        Texture2D texture = Resources.Load<Texture2D>(MenuIconResourceRoot + resourceName);
        if (texture == null)
            return null;

        return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static string ResolveRuntimeIconResourceName(string buttonName)
    {
        switch (buttonName)
        {
            case "LayoutButton":
                return "Layout";
            case "ResetPositionButton":
                return "ResetPosition";
            case "SettingsButton":
                return "Settings";
            case "AitrolButton":
                return "Aitrol";
            case "VoiceCommandsButton":
                return "VoiceCommands";
            case "VoiceCalibrationButton":
                return "VoiceCalibration";
            default:
                return "";
        }
    }

    private static void CreateIconGlyph(Transform parent, string name, Vector2 position)
    {
        RectTransform root = CreateRuntimeRect(parent, name, position, new Vector2(44f, 30f));
        Color color = new Color32(219, 252, 255, 255);

        for (int i = 0; i < 3; i++)
        {
            RectTransform line = CreateRuntimeRect(root, "Line_" + i, new Vector2(0f, 10f - i * 10f), new Vector2(38f, 3f));
            Image image = line.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }
    }
}

public sealed class HxtendMenuButtonProxy : MonoBehaviour, IPointerClickHandler, IPointerDownHandler
{
    [SerializeField] private HxtendMenuBarController controller;
    [SerializeField] private string actionName;

    private float lastInvokeTime = -10f;

    public void Configure(HxtendMenuBarController owner, string action)
    {
        controller = owner;
        actionName = action;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        InvokeAction();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        InvokeAction();
    }

    private void InvokeAction()
    {
        if (controller == null || string.IsNullOrWhiteSpace(actionName))
            return;

        if (Time.unscaledTime - lastInvokeTime < 0.12f)
            return;

        lastInvokeTime = Time.unscaledTime;
        controller.PerformMenuAction(actionName);
    }
}
