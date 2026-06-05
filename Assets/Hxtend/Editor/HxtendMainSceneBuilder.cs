using System.Collections.Generic;
using System.IO;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using MixedReality.Toolkit.UX;
using Recognissimo.Components;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Vuplex.WebView;

public static class HxtendMainSceneBuilder
{
    private const string SourceScenePath = "Assets/Scenes/HandInteractionExamples.unity";
    private const string ScenePath = "Assets/Hxtend/HxtendXR_Experience.unity";
    private const string LogoPath = "Assets/Hxtend/logo hxtend white.png";
    private const string StartupVoicePath = "Assets/Hxtend/Audio/welcome_to_hxtend.aiff";
    private const string SelectProfileVoicePath = "Assets/Hxtend/Audio/select_your_profile.aiff";
    private const string WelcomeDoctorVoicePath = "Assets/Hxtend/Audio/welcome_doctor.aiff";
    private const string ConnectProcessorVoicePath = "Assets/Hxtend/Audio/connect_processor.aiff";
    private const string CjkFontPath = "Assets/Hxtend/Fonts/NotoSansSC[wght].ttf";
    private const string CjkFontAssetPath = "Assets/Hxtend/Fonts/NotoSansSC Dynamic SDF.asset";
    private const string LayoutIconPath = "Assets/Logos/Layout.png";
    private const string ResetIconPath = "Assets/Logos/ResetPosition.png";
    private const string SettingsIconPath = "Assets/Logos/Settings.png";
    private const string AitrolIconPath = "Assets/Logos/Aitrol.png";
    private const string VoiceIconPath = "Assets/Logos/VoiceCalibration.png";
    private const string EyeMaxPanelPath = "Assets/Logos/EyeMac.png";
    private const string EyeMacPrefabPath = "Assets/Hxtend/EyeMac.prefab";
    private const string HandTutorialGifPath = "Assets/Resources/HxtendTutorial/Hand.png";
    private const string AirTapTutorialGifPath = "Assets/Resources/HxtendTutorial/airtap.png";
    private const string MrtkIconRoot = "Assets/Data Binding Example/Icons/MRDL/";
    private const string MrtkLayoutIconPath = MrtkIconRoot + "Icon_Apps_F.png";
    private const string MrtkResetIconPath = MrtkIconRoot + "Icon_ResetPosition.png";
    private const string MrtkSettingsIconPath = MrtkIconRoot + "Icon_Settings_F.png";
    private const string MrtkAitrolIconPath = MrtkIconRoot + "Icon_Objects.png";
    private const string MrtkVoiceIconPath = MrtkIconRoot + "Icon_Mic_F.png";
    private const string MrtkCaptureIconPath = MrtkIconRoot + "Icon_Camera_F.png";
    private const string MrtkStreamIconPath = MrtkIconRoot + "Icon_Play.png";
    private const string MrtkRecordIconPath = MrtkIconRoot + "Icon_Circle_F.png";
    private const string MrtkStopIconPath = MrtkIconRoot + "Icon_Square_F.png";
    private const string MrtkCloseIconPath = MrtkIconRoot + "Icon_Close_F.png";
    private const bool PreferMrtkMenuIcons = false;

    [MenuItem("Hxtend/Create Main MRTK3 Scene")]
    public static void CreateMainScene()
    {
        EnsureHxtendSprites();

        if (Application.isBatchMode || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Scene sourceScene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
            GameObject sourceXrRig = GameObject.Find("MRTK XR Rig");
            GameObject sourceEventSystem = GameObject.Find("EventSystem");
            GameObject sourceInputSimulator = GameObject.Find("MRTKInputSimulator");

            if (sourceXrRig == null)
                throw new FileNotFoundException("Could not find 'MRTK XR Rig' in " + SourceScenePath);

            if (sourceEventSystem == null)
                throw new FileNotFoundException("Could not find 'EventSystem' in " + SourceScenePath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            scene.name = "HxtendXR_Experience";
            EditorSceneManager.SetActiveScene(scene);

            InstantiateIntoScene(sourceXrRig, "MRTK XR Rig", scene);
            InstantiateIntoScene(sourceEventSystem, "EventSystem", scene);

            if (sourceInputSimulator != null)
                InstantiateIntoScene(sourceInputSimulator, "MRTKInputSimulator", scene);
            else
                Debug.LogWarning("Could not find 'MRTKInputSimulator' in " + SourceScenePath);

            EditorSceneManager.CloseScene(sourceScene, true);

            Camera camera = Camera.main != null ? Camera.main : Object.FindObjectOfType<Camera>();
            if (camera == null)
                camera = CreateFallbackCamera();

            EnsureEventSystem();
            EnsureTagExists("Growable");
            Canvas canvas = CreateWorldCanvas(camera);
            canvas.gameObject.AddComponent<HxtendXrealUltra2FovAdapter>();
            HxtendLanguageManager languageManager = canvas.gameObject.AddComponent<HxtendLanguageManager>();
            AssignPrivate(languageManager, "cjkFontAsset", EnsureCjkFontAsset());
            Sprite logo = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);

            GameObject loadingPanel = CreatePanel(canvas.transform, "InitialLoadingPanel", new Color32(0, 12, 22, 95), false);
            CreateImage(loadingPanel.transform, "Logo", logo, new Vector2(0f, 160f), new Vector2(680f, 220f));
            TextMeshProUGUI loadingText = CreateText(loadingPanel.transform, "LoadingStatusText", "Loading scripts...", 34, FontStyles.Normal, new Vector2(0f, -90f), new Vector2(820f, 70f));
            loadingText.color = new Color32(185, 244, 255, 255);
            CreateSegmentedLoader(loadingPanel.transform, "StartupLoader", new Vector2(0f, -200f), 132f, 18, -145f);
            AddCircuitLines(loadingPanel.transform, new Color32(27, 217, 255, 55));
            CreateLine(loadingPanel.transform, "LogoScanLine", new Vector2(0f, 20f), new Vector2(620f, 3f), new Color32(118, 240, 255, 145));

            GameObject languagePanel = CreatePanel(canvas.transform, "LanguageSelectionPanel", new Color32(0, 8, 12, 88), false);
            RectTransform languageCard = CreateRect(languagePanel.transform, "LanguageCard", Vector2.zero, new Vector2(760f, 760f));
            Image languageCardImage = languageCard.gameObject.AddComponent<Image>();
            languageCardImage.color = new Color32(4, 17, 22, 226);
            Outline languageCardOutline = languageCard.gameObject.AddComponent<Outline>();
            languageCardOutline.effectColor = new Color32(82, 226, 240, 54);
            languageCardOutline.effectDistance = new Vector2(1f, -1f);

            CreateLine(languageCard, "LanguageTopAccent", new Vector2(0f, 331f), new Vector2(560f, 2f), new Color32(86, 236, 248, 72));
            CreateLine(languageCard, "LanguageBottomAccent", new Vector2(0f, -331f), new Vector2(360f, 2f), new Color32(86, 236, 248, 46));

            TextMeshProUGUI languageTitle = CreateText(languageCard, "LanguageTitle", "Select Language", 42, FontStyles.Bold, new Vector2(0f, 270f), new Vector2(640f, 72f));
            languageTitle.color = new Color32(214, 250, 255, 255);
            CreateLine(languageCard, "LanguageTitleRule", new Vector2(0f, 226f), new Vector2(250f, 2f), new Color32(86, 236, 248, 112));

            CreateLanguageButton(languageCard, "EnglishLanguageButton", "English", HxtendLanguageCode.English, new Vector2(0f, 168f));
            CreateLanguageButton(languageCard, "SpanishLanguageButton", "Spanish", HxtendLanguageCode.Spanish, new Vector2(0f, 96f));
            CreateLanguageButton(languageCard, "GermanLanguageButton", "German", HxtendLanguageCode.German, new Vector2(0f, 24f));
            CreateLanguageButton(languageCard, "ItalianLanguageButton", "Italian", HxtendLanguageCode.Italian, new Vector2(0f, -48f));
            CreateLanguageButton(languageCard, "FrenchLanguageButton", "French", HxtendLanguageCode.French, new Vector2(0f, -120f));
            CreateLanguageButton(languageCard, "RussianLanguageButton", "Russian", HxtendLanguageCode.Russian, new Vector2(0f, -192f));
            CreateLanguageButton(languageCard, "PortugueseLanguageButton", "Portuguese", HxtendLanguageCode.Portuguese, new Vector2(0f, -264f));

            GameObject languageLoadingPanel = CreatePanel(canvas.transform, "LanguageLoadingPanel", new Color32(0, 12, 18, 105), false);
            TextMeshProUGUI languageLoadingText = CreateText(languageLoadingPanel.transform, "LanguageLoadingText", "Setting language", 38, FontStyles.Bold, new Vector2(0f, 64f), new Vector2(920f, 90f));
            languageLoadingText.color = new Color32(185, 244, 255, 255);
            RectTransform languageBar = CreateRect(languageLoadingPanel.transform, "LanguageProgressBar", new Vector2(0f, -62f), new Vector2(520f, 24f));
            Image languageBarBackground = languageBar.gameObject.AddComponent<Image>();
            languageBarBackground.color = new Color32(4, 24, 31, 235);
            Outline languageBarOutline = languageBar.gameObject.AddComponent<Outline>();
            languageBarOutline.effectColor = new Color32(90, 236, 248, 92);
            languageBarOutline.effectDistance = new Vector2(1f, -1f);
            RectTransform languageBarFill = CreateRect(languageBar, "Fill", new Vector2(0f, 0f), new Vector2(500f, 12f));
            languageBarFill.anchorMin = new Vector2(0f, 0.5f);
            languageBarFill.anchorMax = new Vector2(0f, 0.5f);
            languageBarFill.pivot = new Vector2(0f, 0.5f);
            languageBarFill.anchoredPosition = new Vector2(10f, 0f);
            Image languageBarFillImage = languageBarFill.gameObject.AddComponent<Image>();
            languageBarFillImage.color = new Color32(87, 235, 248, 255);
            HxtendLanguageLoadingBar loadingBar = languageLoadingPanel.AddComponent<HxtendLanguageLoadingBar>();
            AssignPrivate(loadingBar, "fill", languageBarFill);
            CreateLine(languageLoadingPanel.transform, "LanguageLoadTopLine", new Vector2(0f, 132f), new Vector2(520f, 2f), new Color32(86, 236, 248, 112));
            CreateLine(languageLoadingPanel.transform, "LanguageLoadBottomLine", new Vector2(0f, -238f), new Vector2(420f, 2f), new Color32(86, 236, 248, 92));
            AddCircuitLines(languageLoadingPanel.transform, new Color32(27, 217, 255, 52));

            GameObject profilePanel = CreatePanel(canvas.transform, "ProfileSelectionPanel", new Color32(0, 16, 27, 115), false);
            TextMeshProUGUI titleText = CreateText(profilePanel.transform, "TitleText", "Select Profile", 46, FontStyles.Bold, new Vector2(0f, 398f), new Vector2(920f, 82f));
            titleText.color = new Color32(214, 250, 255, 255);
            TextMeshProUGUI statusText = CreateText(profilePanel.transform, "StatusText", "Loading profiles...", 28, FontStyles.Normal, new Vector2(0f, -360f), new Vector2(920f, 60f));
            statusText.color = new Color32(113, 224, 255, 255);
            RectTransform container = CreateRect(profilePanel.transform, "ProfilesContainer", new Vector2(0f, 0f), new Vector2(1040f, 610f));
            DoctorProfileMRTK3 profileTemplate = CreateProfileTemplate(container);
            AddCircuitLines(profilePanel.transform, new Color32(27, 217, 255, 70));

            GameObject welcomePanel = CreatePanel(canvas.transform, "WelcomePanel", new Color32(0, 14, 25, 115), false);
            Image welcomeImage = CreateImage(welcomePanel.transform, "WelcomeImage", null, new Vector2(0f, 135f), new Vector2(380f, 380f));
            welcomeImage.color = new Color32(220, 252, 255, 255);
            TextMeshProUGUI welcomeText = CreateText(welcomePanel.transform, "WelcomeText", "Welcome,\nDoctor", 48, FontStyles.Bold, new Vector2(0f, -130f), new Vector2(920f, 170f));
            welcomeText.color = new Color32(216, 250, 255, 255);
            welcomeText.GetComponent<HxtendLocalizedText>()?.DisableLocalization();
            AddCircuitLines(welcomePanel.transform, new Color32(27, 217, 255, 85));

            GameObject appRoot = CreateTransparentRoot(canvas.transform, "ApplicationRoot");
            TextMeshProUGUI connectionStatus = CreateText(appRoot.transform, "ConnectionStatusText", "WAITING CONNECTION\nPlease connect a processor", 38, FontStyles.Bold, new Vector2(0f, 40f), new Vector2(980f, 140f));
            connectionStatus.color = new Color32(113, 224, 255, 255);
            GameObject monitorLoader = CreateTransparentRoot(appRoot.transform, "MonitorConnectionLoader");
            CreateSegmentedLoader(monitorLoader.transform, "ProcessorLoader", new Vector2(0f, -105f), 150f, 20, -165f);

            GameObject slotsRoot = new GameObject("HxtendMonitorLayoutSlots");
            Transform singleMonitorSlot = CreateMonitorSlot(slotsRoot.transform, "SingleMonitorSlot", camera, 0f, -0.03f, 2.7f, 0.56f);
            Transform monitorOneDualSlot = CreateMonitorSlot(slotsRoot.transform, "MonitorOneDualSlot", camera, -0.46f, -0.04f, 2.92f, 0.42f);
            Transform monitorTwoDualSlot = CreateMonitorSlot(slotsRoot.transform, "MonitorTwoDualSlot", camera, 0.46f, -0.04f, 2.98f, 0.42f);
            GameObject monitorOne = CreateHolographicMonitor("Monitor_One", "Monitor 1", "27 in", camera, monitorOneDualSlot);
            GameObject monitorTwo = CreateHolographicMonitor("Monitor_Two", "Monitor 2", "27 in", camera, monitorTwoDualSlot);

            HxtendVoicePromptPlayer voicePlayer = CreateVoicePrompts(canvas.transform);

            GameObject flowObject = new GameObject("HxtendFlow");
            flowObject.transform.SetParent(canvas.transform, false);
            UserProfileSelectorMRTK3 selector = flowObject.AddComponent<UserProfileSelectorMRTK3>();
            HxtendHandTrackingTutorial handTutorial = flowObject.AddComponent<HxtendHandTrackingTutorial>();
            AssignPrivate(handTutorial, "handGifTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(HandTutorialGifPath));
            AssignPrivate(handTutorial, "airTapGifTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(AirTapTutorialGifPath));
            selector.initialLoadingPanel = loadingPanel;
            selector.loadingStatusText = loadingText;
            selector.handTrackingTutorial = handTutorial;
            selector.languageSelectionPanel = languagePanel;
            selector.languageLoadingPanel = languageLoadingPanel;
            selector.languageLoadingText = languageLoadingText;
            selector.profileSelectionPanel = profilePanel;
            selector.welcomePanel = welcomePanel;
            selector.restOfScene = appRoot;
            selector.welcomeText = welcomeText;
            selector.welcomeImage = welcomeImage;
            selector.voicePrompts = voicePlayer;
            selector.languageManager = languageManager;

            DoctorProfileManagerMRTK3 doctorManager = profilePanel.AddComponent<DoctorProfileManagerMRTK3>();
            doctorManager.profilesPanel = profilePanel;
            doctorManager.titleText = titleText;
            doctorManager.statusText = statusText;
            doctorManager.container = container;
            doctorManager.profileTemplate = profileTemplate;
            doctorManager.profileSelector = selector;
            doctorManager.cellSize = new Vector2(260f, 330f);
            doctorManager.spacing = new Vector2(34f, 34f);
            doctorManager.profilesPerRow = 3;
            selector.doctorManager = doctorManager;

            jc_api monitorApi = flowObject.AddComponent<jc_api>();
            AssignPrivate(monitorApi, "monitorOne", monitorOne);
            AssignPrivate(monitorApi, "monitorTwo", monitorTwo);
            AssignPrivate(monitorApi, "loadingIndicator", monitorLoader);
            AssignPrivate(monitorApi, "connectionStatusText", connectionStatus);
            AssignPrivate(monitorApi, "xrCamera", camera.transform);
            AssignPrivate(monitorApi, "voicePrompts", voicePlayer);
            AssignPrivate(monitorApi, "singleMonitorSlot", singleMonitorSlot);
            AssignPrivate(monitorApi, "monitorOneDualSlot", monitorOneDualSlot);
            AssignPrivate(monitorApi, "monitorTwoDualSlot", monitorTwoDualSlot);
            selector.monitorApi = monitorApi;
            AssignMonitorControlsApi(monitorOne, monitorApi);
            AssignMonitorControlsApi(monitorTwo, monitorApi);

            ResetSceneMRTK3 resetScene = flowObject.AddComponent<ResetSceneMRTK3>();
            AssignPrivateArray(resetScene, "monitores", monitorOne, monitorTwo);

            HxtendMenuBarController menuBar = CreateMenuBar(camera);
            LED ledController = Object.FindObjectOfType<LED>(true);
            if (ledController == null)
            {
                GameObject ledObject = new GameObject("HxtendLEDController");
                SceneManager.MoveGameObjectToScene(ledObject, scene);
                ledController = ledObject.AddComponent<LED>();
            }

            HxtendProcessorHandMenu processorMenu = menuBar.GetComponent<HxtendProcessorHandMenu>();
            if (processorMenu != null)
                processorMenu.SetLedController(ledController);

            AssignPrivate(menuBar, "monitorApi", monitorApi);
            AssignPrivate(menuBar, "resetScene", resetScene);
            HxtendVoiceCommandController voiceCommands = CreateVoiceCommands(languageManager, resetScene, menuBar, monitorOne, monitorTwo);
            HxtendXrealPovStreamController povStreamController = CreatePovStreamController();
            AssignPrivate(voiceCommands, "povStreamController", povStreamController);
            VoiceCalibrationMRTK3 voiceCalibration = CreateVoiceCalibration(canvas.transform, camera, profilePanel, appRoot, menuBar.gameObject, voiceCommands, languageManager);
            AssignPrivate(menuBar, "voiceCalibration", voiceCalibration);
            AssignPrivateArray(selector, "additionalRestOfSceneObjects", menuBar.gameObject);

            loadingPanel.SetActive(true);
            languagePanel.SetActive(false);
            languageLoadingPanel.SetActive(false);
            profilePanel.SetActive(false);
            welcomePanel.SetActive(false);
            appRoot.SetActive(false);
            menuBar.gameObject.SetActive(false);
            voiceCalibration.gameObject.SetActive(true);
            profileTemplate.gameObject.SetActive(false);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log("Created clean Hxtend XR scene with MRTK XR Rig and EventSystem at " + ScenePath);
        }
    }

    private static GameObject InstantiateIntoScene(GameObject template, string name, Scene destinationScene)
    {
        GameObject instance = Object.Instantiate(template);
        instance.name = name;
        SceneManager.MoveGameObjectToScene(instance, destinationScene);
        return instance;
    }

    private static Camera CreateFallbackCamera()
    {
        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.transform.position = new Vector3(0f, 1.6f, -2.2f);
        Camera camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(3, 6, 10, 255);
        camera.nearClipPlane = 0.01f;
        go.AddComponent<AudioListener>();
        return camera;
    }

    private static void EnsureEventSystem()
    {
        EventSystem eventSystem = Object.FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject go = new GameObject("EventSystem");
            eventSystem = go.AddComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<XRUIInputModule>() == null)
            eventSystem.gameObject.AddComponent<XRUIInputModule>();
    }

    private static Canvas CreateWorldCanvas(Camera camera)
    {
        GameObject go = new GameObject("HxtendExperience");
        go.transform.position = camera.transform.position + camera.transform.forward * 2.35f;
        go.transform.rotation = Quaternion.LookRotation(go.transform.position - camera.transform.position, Vector3.up);
        go.transform.localScale = Vector3.one * 0.00105f;

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1200f, 900f);

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 14f;
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<TrackedDeviceGraphicRaycaster>();
        return canvas;
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color, bool withOutline)
    {
        RectTransform rect = CreateRect(parent, name, Vector2.zero, new Vector2(1200f, 900f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;

        if (withOutline)
        {
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(41, 220, 255, 135);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        return rect.gameObject;
    }

    private static GameObject CreateTransparentRoot(Transform parent, string name)
    {
        return CreateRect(parent, name, Vector2.zero, new Vector2(1200f, 900f)).gameObject;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return rect;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, FontStyles style, Vector2 position, Vector2 dimensions)
    {
        RectTransform rect = CreateRect(parent, name, position, dimensions);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        TMP_FontAsset cjkFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CjkFontAssetPath);
        if (cjkFont != null)
            label.font = cjkFont;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.enableWordWrapping = true;
        HxtendLocalizedText localized = rect.gameObject.AddComponent<HxtendLocalizedText>();
        localized.SetKey(text);
        return label;
    }

    private static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = true;
        return image;
    }

    private static GameObject CreateSpinner(Transform parent, string name, Vector2 position, float size)
    {
        RectTransform rect = CreateRect(parent, name, position, new Vector2(size, size));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(41, 220, 255, 255);
        image.fillMethod = Image.FillMethod.Radial360;
        image.type = Image.Type.Filled;
        image.fillAmount = 0.72f;
        rect.gameObject.AddComponent<HxtendSpinner>();
        return rect.gameObject;
    }

    private static GameObject CreateSegmentedLoader(Transform parent, string name, Vector2 position, float size, int segments, float speed)
    {
        RectTransform root = CreateRect(parent, name, position, new Vector2(size, size));
        HxtendSpinner spinner = root.gameObject.AddComponent<HxtendSpinner>();
        AssignPrivateFloat(spinner, "degreesPerSecond", speed);

        float radius = size * 0.38f;
        Vector2 segmentSize = new Vector2(size * 0.035f, size * 0.18f);

        for (int i = 0; i < segments; i++)
        {
            float normalized = (float)i / Mathf.Max(1, segments - 1);
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 segmentPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
            RectTransform segment = CreateRect(root, "Segment_" + i.ToString("00"), segmentPosition, segmentSize);
            segment.localRotation = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg);

            Image image = segment.gameObject.AddComponent<Image>();
            byte alpha = (byte)Mathf.Lerp(55f, 255f, normalized);
            image.color = new Color32(88, 235, 255, alpha);
            image.raycastTarget = false;
        }

        return root.gameObject;
    }

    private static GameObject CreateVoiceListeningIndicator(Transform parent, string name, Vector2 position)
    {
        RectTransform root = CreateRect(parent, name, position, new Vector2(260f, 94f));
        RectTransform[] bars = new RectTransform[5];

        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = CreateRect(root, "VoiceBar_" + i, new Vector2((i - 2) * 18f, 24f), new Vector2(9f, 30f + (i % 2) * 8f));
            Image image = bar.gameObject.AddComponent<Image>();
            image.color = new Color32(91, 235, 248, 210);
            image.raycastTarget = false;
            bars[i] = bar;
        }

        TextMeshProUGUI status = CreateText(root, "VoiceStatus", "Waiting for voice", 18f, FontStyles.Bold, new Vector2(0f, -18f), new Vector2(260f, 32f));
        status.color = new Color32(184, 244, 255, 255);
        HxtendLocalizedText localized = status.GetComponent<HxtendLocalizedText>();
        if (localized != null)
            Object.DestroyImmediate(localized);

        HxtendVoiceListeningIndicator indicator = root.gameObject.AddComponent<HxtendVoiceListeningIndicator>();
        indicator.Configure(bars, status);
        return root.gameObject;
    }

    private static DoctorProfileMRTK3 CreateProfileTemplate(Transform parent)
    {
        RectTransform rect = CreateRect(parent, "DoctorProfileTemplate", Vector2.zero, new Vector2(260f, 330f));
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(2, 29, 43, 150);
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(41, 220, 255, 160);
        outline.effectDistance = new Vector2(2f, -2f);

        Button button = rect.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(2, 29, 43, 150);
        colors.highlightedColor = new Color32(18, 74, 92, 210);
        colors.pressedColor = new Color32(25, 108, 132, 235);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        Image profileImage = CreateImage(rect, "ProfileImage", null, new Vector2(0f, 58f), new Vector2(218f, 218f));
        TextMeshProUGUI nameText = CreateText(rect, "NameText", "Doctor", 27, FontStyles.Bold, new Vector2(0f, -118f), new Vector2(235f, 76f));
        nameText.color = new Color32(225, 252, 255, 255);
        nameText.GetComponent<HxtendLocalizedText>()?.DisableLocalization();

        DoctorProfileMRTK3 profile = rect.gameObject.AddComponent<DoctorProfileMRTK3>();
        profile.profileImage = profileImage;
        profile.nameText = nameText;
        profile.uiButton = button;
        return profile;
    }

    private static GameObject CreateMonitorPlaceholder(Transform parent, string name, Vector2 position)
    {
        RectTransform rect = CreateRect(parent, name, position, new Vector2(400f, 240f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(5, 18, 27, 235);
        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(41, 220, 255, 170);
        outline.effectDistance = new Vector2(2f, -2f);
        TextMeshProUGUI label = CreateText(rect, name + "_Label", name.Replace('_', ' '), 26, FontStyles.Bold, Vector2.zero, new Vector2(360f, 80f));
        label.color = new Color32(190, 244, 255, 255);
        return rect.gameObject;
    }

    private static Transform CreateMonitorSlot(Transform parent, string name, Camera camera, float x, float y, float z, float scale)
    {
        GameObject slot = new GameObject(name);
        slot.transform.SetParent(parent, true);
        slot.transform.position = CameraRelativePosition(camera, x, y, z);
        slot.transform.rotation = RotationFacingCamera(camera, slot.transform.position);
        slot.transform.localScale = Vector3.one * scale;
        return slot.transform;
    }

    private static Sprite LoadMenuIcon(string customPath, string mrtkPath)
    {
        string firstPath = PreferMrtkMenuIcons ? mrtkPath : customPath;
        string fallbackPath = PreferMrtkMenuIcons ? customPath : mrtkPath;

        Sprite icon = LoadSpriteAtPath(firstPath);
        if (icon != null)
            return icon;

        return LoadSpriteAtPath(fallbackPath);
    }

    private static Sprite LoadSpriteAtPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return null;

        EnsureTextureIsSprite(assetPath);
        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static HxtendMenuBarController CreateMenuBar(Camera camera)
    {
        GameObject root = new GameObject("HxtendMenuBar");
        root.transform.position = CameraRelativePosition(camera, 0f, -0.68f, 2.45f);
        root.transform.rotation = RotationFacingCamera(camera, root.transform.position);
        root.transform.localScale = Vector3.one * 0.00088f;

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        root.AddComponent<ConstraintManager>();
        root.AddComponent<HxtendMenuBarFovController>();
        ObjectManipulator manipulator = root.AddComponent<ObjectManipulator>();
        BoundsControl boundsControl = root.AddComponent<BoundsControl>();
        boundsControl.HandlesActive = false;

        HxtendMenuBarController controller = root.AddComponent<HxtendMenuBarController>();
        HxtendProcessorHandMenu processorMenu = root.AddComponent<HxtendProcessorHandMenu>();
        AssignPrivate(processorMenu, "eyeMaxSprite", AssetDatabase.LoadAssetAtPath<Sprite>(EyeMaxPanelPath));
        AssignPrivate(processorMenu, "eyeMacPanelPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(EyeMacPrefabPath));

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(1080f, 128f);

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 12f;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<TrackedDeviceGraphicRaycaster>();

        Image background = root.AddComponent<Image>();
        background.color = new Color32(4, 13, 16, 205);

        Outline outline = root.AddComponent<Outline>();
        outline.effectColor = new Color32(94, 235, 248, 52);
        outline.effectDistance = new Vector2(1f, -1f);

        CreateLine(root.transform, "MenuTopAccent", new Vector2(0f, 58f), new Vector2(760f, 2f), new Color32(90, 236, 248, 72));
        CreateLine(root.transform, "MenuBottomShade", new Vector2(0f, -57f), new Vector2(820f, 2f), new Color32(0, 5, 7, 150));

        float startX = -446f;
        float gap = 178.5f;
        CreateMenuButton(root.transform, "LayoutButton", "Layout", LoadMenuIcon(LayoutIconPath, MrtkLayoutIconPath), new Vector2(startX + gap * 0f, 2f), controller, nameof(HxtendMenuBarController.Layout));
        CreateMenuButton(root.transform, "ResetPositionButton", "Reset", LoadMenuIcon(ResetIconPath, MrtkResetIconPath), new Vector2(startX + gap * 1f, 2f), controller, nameof(HxtendMenuBarController.ResetPosition));
        CreateMenuButton(root.transform, "SettingsButton", "Settings", LoadMenuIcon(SettingsIconPath, MrtkSettingsIconPath), new Vector2(startX + gap * 2f, 2f), controller, nameof(HxtendMenuBarController.Settings));
        CreateMenuButton(root.transform, "AitrolButton", "Aitrol", LoadMenuIcon(AitrolIconPath, MrtkAitrolIconPath), new Vector2(startX + gap * 3f, 2f), controller, nameof(HxtendMenuBarController.OpenAitrol));
        CreateMenuButton(root.transform, "VoiceCommandsButton", "Voice\nCommands", LoadMenuIcon("Assets/Logos/voice_command.png", MrtkVoiceIconPath), new Vector2(startX + gap * 4f, 2f), controller, nameof(HxtendMenuBarController.ToggleVoiceCommands));
        CreateMenuButton(root.transform, "VoiceCalibrationButton", "Voice", LoadMenuIcon(VoiceIconPath, MrtkVoiceIconPath), new Vector2(startX + gap * 5f, 2f), controller, nameof(HxtendMenuBarController.StartVoiceCalibration));

        HxtendElasticPanel layoutSubmenu = CreateSubmenuPanel(root.transform, "LayoutSubmenu", new Vector2(startX, 116f), new Vector2(318f, 112f));
        CreateSubmenuButton(layoutSubmenu.transform, "LayoutOneButton", "Layout 1", LoadMenuIcon(null, MrtkLayoutIconPath), new Vector2(-76f, 0f), controller, nameof(HxtendMenuBarController.LayoutOne));
        CreateSubmenuButton(layoutSubmenu.transform, "LayoutTwoButton", "Layout 2", LoadMenuIcon(null, MrtkIconRoot + "Icon_AppsRecent_F.png"), new Vector2(76f, 0f), controller, nameof(HxtendMenuBarController.LayoutTwo));

        HxtendElasticPanel settingsSubmenu = CreateSubmenuPanel(root.transform, "SettingsSubmenu", new Vector2(startX + gap * 2f, 116f), new Vector2(318f, 112f));
        CreateSubmenuButton(settingsSubmenu.transform, "CaptureButton", "Capture", LoadMenuIcon(null, MrtkCaptureIconPath), new Vector2(-76f, 0f), controller, nameof(HxtendMenuBarController.Capture));
        CreateSubmenuButton(settingsSubmenu.transform, "CloseAppButton", "Close App", LoadMenuIcon(null, MrtkCloseIconPath), new Vector2(76f, 0f), controller, nameof(HxtendMenuBarController.CloseApp));

        HxtendElasticPanel captureSubmenu = CreateSubmenuPanel(root.transform, "CaptureSubmenu", new Vector2(startX + gap * 2f, 226f), new Vector2(462f, 112f));
        CreateSubmenuButton(captureSubmenu.transform, "StreamButton", "Stream", LoadMenuIcon(null, MrtkStreamIconPath), new Vector2(-150f, 0f), controller, nameof(HxtendMenuBarController.Stream));
        CreateSubmenuButton(captureSubmenu.transform, "RecordButton", "Record", LoadMenuIcon(null, MrtkRecordIconPath), new Vector2(0f, 0f), controller, nameof(HxtendMenuBarController.Record));
        CreateSubmenuButton(captureSubmenu.transform, "StopButton", "Stop", LoadMenuIcon(null, MrtkStopIconPath), new Vector2(150f, 0f), controller, nameof(HxtendMenuBarController.Stop));

        AssignPrivate(controller, "layoutSubmenu", layoutSubmenu);
        AssignPrivate(controller, "settingsSubmenu", settingsSubmenu);
        AssignPrivate(controller, "captureSubmenu", captureSubmenu);

        layoutSubmenu.gameObject.SetActive(false);
        settingsSubmenu.gameObject.SetActive(false);
        captureSubmenu.gameObject.SetActive(false);

        RectTransform handle = CreateRect(root.transform, "MenuBarGrabHandle", new Vector2(0f, -76f), new Vector2(255f, 14f));
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color32(83, 230, 242, 178);
        handleImage.raycastTarget = false;

        BoxCollider handleCollider = handle.gameObject.AddComponent<BoxCollider>();
        handleCollider.size = new Vector3(290f, 28f, 55f);
        handleCollider.center = Vector3.zero;
        AssignInteractableCollider(manipulator, handleCollider);

        return controller;
    }

    private static void CreateLanguageButton(Transform parent, string name, string label, HxtendLanguageCode language, Vector2 position)
    {
        RectTransform rect = CreateRect(parent, name, position, new Vector2(560f, 56f));
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(6, 22, 27, 214);

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(90, 236, 248, 34);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = rect.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = background.color;
        colors.highlightedColor = new Color32(11, 48, 56, 246);
        colors.pressedColor = new Color32(4, 15, 18, 255);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        TextMeshProUGUI text = CreateText(rect, "Label", label, 24, FontStyles.Bold, Vector2.zero, new Vector2(420f, 44f));
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(220, 250, 255, 255);
        text.raycastTarget = false;

        TextMeshProUGUI arrow = CreateText(rect, "Arrow", ">", 22, FontStyles.Bold, new Vector2(240f, 0f), new Vector2(32f, 34f));
        arrow.color = new Color32(130, 246, 255, 210);
        arrow.raycastTarget = false;

        BoxCollider collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(560f, 56f, 30f);
        collider.center = Vector3.zero;

        StatefulInteractable interactable = rect.gameObject.AddComponent<StatefulInteractable>();
        AssignInteractableCollider(interactable, collider);

        HxtendLanguageOptionButton option = rect.gameObject.AddComponent<HxtendLanguageOptionButton>();
        AssignPrivateEnum(option, "language", (int)language);
        UnityEventTools.AddPersistentListener(button.onClick, option.SelectLanguage);
        UnityEventTools.AddPersistentListener(interactable.OnClicked, option.SelectLanguage);

        RectTransform accent = CreateRect(rect, "Accent", new Vector2(-273f, 0f), new Vector2(3f, 32f));
        Image accentImage = accent.gameObject.AddComponent<Image>();
        accentImage.color = new Color32(84, 226, 242, 160);
        accentImage.raycastTarget = false;

        CreateLine(rect, "ButtonRelief", new Vector2(0f, -27f), new Vector2(500f, 1.5f), new Color32(0, 6, 8, 110));
    }

    private static HxtendElasticPanel CreateSubmenuPanel(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color32(5, 15, 18, 226);

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(94, 235, 248, 58);
        outline.effectDistance = new Vector2(1f, -1f);

        CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        CreateLine(rect, "SubmenuTopAccent", new Vector2(0f, size.y * 0.5f - 7f), new Vector2(size.x - 58f, 2f), new Color32(90, 236, 248, 82));

        HxtendElasticPanel panel = rect.gameObject.AddComponent<HxtendElasticPanel>();
        AssignPrivate(panel, "canvasGroup", group);
        AssignPrivate(panel, "rectTransform", rect);
        return panel;
    }

    private static void CreateSubmenuButton(Transform parent, string name, string label, Sprite icon, Vector2 position, HxtendMenuBarController controller, string methodName)
    {
        CreateMenuButton(parent, name, label, icon, position, controller, methodName);
    }

    private static void CreateMenuButton(Transform parent, string name, string label, Sprite icon, Vector2 position, HxtendMenuBarController controller, string methodName)
    {
        RectTransform rect = CreateRect(parent, name, position, new Vector2(152f, 96f));
        rect.gameObject.AddComponent<CanvasGroup>();

        RectTransform shadow = CreateRect(rect, "DepthShadow", new Vector2(0f, -4f), new Vector2(140f, 84f));
        Image shadowImage = shadow.gameObject.AddComponent<Image>();
        shadowImage.color = new Color32(0, 4, 7, 105);
        shadowImage.raycastTarget = false;

        RectTransform visualRoot = CreateRect(rect, "VisualRoot", Vector2.zero, new Vector2(140f, 86f));
        Image background = visualRoot.gameObject.AddComponent<Image>();
        background.color = new Color32(8, 20, 24, 232);

        Outline outline = visualRoot.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(95, 232, 244, 46);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = rect.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = background.color;
        colors.highlightedColor = new Color32(13, 42, 48, 255);
        colors.pressedColor = new Color32(4, 15, 18, 255);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        AddPersistentMenuListener(button, controller, methodName);

        RectTransform accent = CreateRect(visualRoot, "SelectionAccent", new Vector2(0f, 37f), new Vector2(86f, 2f));
        Image accentImage = accent.gameObject.AddComponent<Image>();
        accentImage.color = new Color32(77, 218, 232, 105);
        accentImage.raycastTarget = false;

        CreateLine(visualRoot, "ButtonBottomRelief", new Vector2(0f, -38f), new Vector2(90f, 2f), new Color32(0, 7, 10, 135));

        Image iconImage = CreateImage(visualRoot, "Icon", icon, new Vector2(0f, 20f), new Vector2(48f, 48f));
        iconImage.color = new Color32(219, 252, 255, 255);
        iconImage.preserveAspect = true;
        iconImage.type = Image.Type.Simple;
        iconImage.raycastTarget = false;

        float labelSize = label.Contains("\n") ? 11.5f : 14f;
        TextMeshProUGUI text = CreateText(visualRoot, "Label", label, labelSize, FontStyles.Bold, new Vector2(0f, -30f), new Vector2(128f, 34f));
        text.color = new Color32(222, 248, 252, 255);
        text.raycastTarget = false;

        BoxCollider collider = rect.gameObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(168f, 112f, 46f);
        collider.center = new Vector3(0f, 0f, -3f);

        StatefulInteractable interactable = rect.gameObject.AddComponent<StatefulInteractable>();
        AssignInteractableCollider(interactable, collider);
        AddPersistentMenuListener(interactable, controller, methodName);

        HxtendMenuButtonVisual visual = rect.gameObject.AddComponent<HxtendMenuButtonVisual>();
        AssignPrivate(visual, "interactable", interactable);
        AssignPrivate(visual, "buttonRoot", rect);
        AssignPrivate(visual, "contentRoot", visualRoot);
        AssignPrivate(visual, "background", background);
        AssignPrivate(visual, "accent", accentImage);
        AssignPrivate(visual, "icon", iconImage);
        AssignPrivate(visual, "label", text);
    }

    private static GameObject CreateHolographicMonitor(string name, string displayName, string inchesLabel, Camera camera, Transform initialSlot)
    {
        GameObject root = new GameObject(name);
        root.tag = "Growable";
        root.transform.position = initialSlot.position;
        root.transform.rotation = initialSlot.rotation;
        root.transform.localScale = initialSlot.localScale;

        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.size = new Vector3(1.65f, 0.98f, 0.08f);
        collider.center = Vector3.zero;

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        root.AddComponent<ConstraintManager>();
        root.AddComponent<ObjectManipulator>();
        BoundsControl boundsControl = root.AddComponent<BoundsControl>();
        boundsControl.HandlesActive = true;
        boundsControl.DragToggleThreshold = 0.02f;
        root.AddComponent<UGUIInputAdapterDraggable>();

        ScaleXR scaleXR = root.AddComponent<ScaleXR>();
        AssignPrivate(scaleXR, "targetCamera", camera);
        AssignPrivateFloat(scaleXR, "fovPadding", 0.78f);
        AssignPrivateFloat(scaleXR, "minDistance", 1.15f);
        AssignPrivateFloat(scaleXR, "maxDistance", 4.5f);
        AssignPrivateFloat(scaleXR, "distanceMultiplier", 1.06f);
        AssignPrivateBool(scaleXR, "fitToFovAfterScale", true);
        AssignPrivateBool(scaleXR, "fitToFovAfterMove", true);
        AssignPrivateBool(scaleXR, "faceCameraWhenFitting", true);

        HxtendMonitorControls controls = root.AddComponent<HxtendMonitorControls>();
        AssignPrivate(controls, "monitorRoot", root);
        HxtendMonitorVoiceTarget voiceTarget = root.AddComponent<HxtendMonitorVoiceTarget>();
        AssignPrivateInt(voiceTarget, "monitorIndex", name.Contains("Two") ? 2 : 1);
        AssignPrivate(voiceTarget, "scaleController", scaleXR);

        CreateMonitorFrame(root.transform, displayName, inchesLabel, controls);
        CreateMonitorWebView(root.transform, name);
        CreateMonitorVoiceSelectionBadge(root.transform, voiceTarget);

        root.SetActive(false);
        return root;
    }

    private static void CreateMonitorVoiceSelectionBadge(Transform parent, HxtendMonitorVoiceTarget voiceTarget)
    {
        GameObject canvasObject = new GameObject("VoiceSelectionCanvas");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.58f, -0.2f);
        canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        canvasObject.transform.localScale = Vector3.one * 0.0014f;

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(430f, 64f);

        Image background = canvasObject.AddComponent<Image>();
        background.color = new Color32(4, 26, 31, 214);
        Outline outline = canvasObject.AddComponent<Outline>();
        outline.effectColor = new Color32(104, 248, 255, 140);
        outline.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI text = CreateText(canvasObject.transform, "VoiceSelectedText", "VOICE SELECTED", 24, FontStyles.Bold, Vector2.zero, new Vector2(390f, 48f));
        text.color = new Color32(170, 250, 255, 255);

        AssignPrivate(voiceTarget, "selectedIndicator", canvasObject);
        AssignPrivate(voiceTarget, "selectedText", text);
        canvasObject.SetActive(false);
    }

    private static HxtendVoiceCommandController CreateVoiceCommands(HxtendLanguageManager languageManager, ResetSceneMRTK3 resetScene, HxtendMenuBarController menuBar, GameObject monitorOne, GameObject monitorTwo)
    {
        GameObject go = new GameObject("HxtendRecognissimoVoiceCommands");
        StreamingAssetsLanguageModelProvider provider = go.AddComponent<StreamingAssetsLanguageModelProvider>();
        provider.language = SystemLanguage.English;
        provider.languageModels = CreateRecognissimoLanguageModels();

        MicrophoneSpeechSource microphone = go.AddComponent<MicrophoneSpeechSource>();
        VoiceControl voiceControl = go.AddComponent<VoiceControl>();
        voiceControl.LanguageModelProvider = provider;
        voiceControl.SpeechSource = microphone;
        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;
        HxtendVoiceCommandController controller = go.AddComponent<HxtendVoiceCommandController>();
        AssignPrivate(controller, "languageModelProvider", provider);
        AssignPrivate(controller, "microphoneSpeechSource", microphone);
        AssignPrivate(controller, "voiceControl", voiceControl);
        AssignPrivate(controller, "languageManager", languageManager);
        AssignPrivate(controller, "resetScene", resetScene);
        AssignPrivate(controller, "menuBar", menuBar);

        HxtendMonitorVoiceTarget targetOne = monitorOne != null ? monitorOne.GetComponent<HxtendMonitorVoiceTarget>() : null;
        HxtendMonitorVoiceTarget targetTwo = monitorTwo != null ? monitorTwo.GetComponent<HxtendMonitorVoiceTarget>() : null;
        AssignPrivateArray(controller, "monitorTargets", targetOne, targetTwo);
        ConfigureAppVoiceControlCommands(voiceControl, controller);
        return controller;
    }

    private static HxtendXrealPovStreamController CreatePovStreamController()
    {
        HxtendXrealPovStreamController existing = Object.FindObjectOfType<HxtendXrealPovStreamController>(true);
        if (existing != null)
            return existing;

        GameObject go = new GameObject("HxtendXrealPovStreamController");
        return go.AddComponent<HxtendXrealPovStreamController>();
    }

    private static void ConfigureAppVoiceControlCommands(VoiceControl voiceControl, HxtendVoiceCommandController controller)
    {
        if (voiceControl == null || controller == null)
            return;

        voiceControl.Commands = new List<VoiceControlCommand>
        {
            CreateVoiceCommand("monitor one|monitor 1", controller.SelectMonitorOne),
            CreateVoiceCommand("monitor two|monitor 2", controller.SelectMonitorTwo),
            CreateVoiceCommand("up", controller.MoveUp),
            CreateVoiceCommand("down", controller.MoveDown),
            CreateVoiceCommand("left", controller.MoveLeft),
            CreateVoiceCommand("right", controller.MoveRight),
            CreateVoiceCommand("zoom in", controller.ZoomIn),
            CreateVoiceCommand("zoom out", controller.ZoomOut),
            CreateVoiceCommand("follow me", controller.FollowMe),
            CreateVoiceCommand("stop follow me", controller.StopFollowMe),
            CreateVoiceCommand("increase", controller.ZoomIn),
            CreateVoiceCommand("decrease", controller.ZoomOut),
            CreateVoiceCommand("reset position", controller.ResetPosition),
            CreateVoiceCommand("recenter objects|center objects", controller.ResetPosition),
            CreateVoiceCommand("layout one|layout 1", controller.LayoutOne),
            CreateVoiceCommand("layout two|layout 2", controller.LayoutTwo),
            CreateVoiceCommand("show a troll|show aitrol|show atrol", controller.ShowAitrol),
            CreateVoiceCommand("close a troll|close aitrol|close atrol", controller.CloseAitrol),
            CreateVoiceCommand("show voice commands|show voice command", controller.ShowVoiceCommands),
            CreateVoiceCommand("close voice commands|close voice command", controller.CloseVoiceCommands),
            CreateVoiceCommand("55 inch|fifty five inch|fifty-five inch", controller.SetSelectedMonitor55Inches),
            CreateVoiceCommand("65 inch|sixty five inch|sixty-five inch", controller.SetSelectedMonitor65Inches),
            CreateVoiceCommand("75 inch|seventy five inch|seventy-five inch", controller.SetSelectedMonitor75Inches),
            CreateVoiceCommand("95 inch|ninety five inch|ninety-five inch", controller.SetSelectedMonitor95Inches),
            CreateVoiceCommand("120 inch|one hundred twenty inch|one twenty inch|one hundred and twenty inch", controller.SetSelectedMonitor120Inches),
            CreateVoiceCommand("settings", controller.Settings),
            CreateVoiceCommand("capture", controller.Capture),
            CreateVoiceCommand("stream", controller.Stream),
            CreateVoiceCommand("record", controller.Record),
            CreateVoiceCommand("stop stream", controller.StopStream),
            CreateVoiceCommand("stop", controller.Stop),
            CreateVoiceCommand("white balance|wb", controller.ProcessorWhiteBalance),
            CreateVoiceCommand("flash", controller.ProcessorFlash),
            CreateVoiceCommand("more flash|increase flash", controller.ProcessorMoreFlash),
            CreateVoiceCommand("less flash|decrease flash", controller.ProcessorLessFlash),
            CreateVoiceCommand("border type|frame", controller.ProcessorBorderType),
            CreateVoiceCommand("power on", controller.ProcessorPowerOn),
            CreateVoiceCommand("power off", controller.ProcessorPowerOff),
            CreateVoiceCommand("zoom", controller.ProcessorZoom)
        };

        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;
        EditorUtility.SetDirty(voiceControl);
    }

    private static VoiceControlCommand CreateVoiceCommand(string phrase, UnityAction action)
    {
        UnityEvent onSpoken = new UnityEvent();
        UnityEventTools.AddPersistentListener(onSpoken, action);
        return new VoiceControlCommand(phrase, onSpoken);
    }

    private static VoiceCalibrationMRTK3 CreateVoiceCalibration(Transform canvasRoot, Camera camera, GameObject profilePanel, GameObject appRoot, GameObject menuBar, HxtendVoiceCommandController appVoiceCommands, HxtendLanguageManager languageManager)
    {
        GameObject calibrationRoot = CreatePanel(canvasRoot, "VoiceCalibrationPanel", new Color32(0, 10, 14, 232), false);
        RectTransform calibrationRect = calibrationRoot.GetComponent<RectTransform>();
        calibrationRect.sizeDelta = new Vector2(820f, 520f);
        calibrationRoot.transform.localScale = Vector3.one * 0.00095f;

        CanvasGroup group = calibrationRoot.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        Image background = calibrationRoot.GetComponent<Image>();
        background.color = new Color32(2, 12, 16, 238);

        Outline outline = calibrationRoot.AddComponent<Outline>();
        outline.effectColor = new Color32(92, 236, 248, 58);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        CreateLine(calibrationRoot.transform, "CalibrationTopAccent", new Vector2(0f, 234f), new Vector2(520f, 2f), new Color32(90, 236, 248, 118));
        CreateLine(calibrationRoot.transform, "CalibrationBottomAccent", new Vector2(0f, -232f), new Vector2(330f, 2f), new Color32(90, 236, 248, 70));
        CreateLine(calibrationRoot.transform, "CalibrationLeftGuide", new Vector2(-372f, 0f), new Vector2(2f, 330f), new Color32(90, 236, 248, 38));
        CreateLine(calibrationRoot.transform, "CalibrationRightGuide", new Vector2(372f, 0f), new Vector2(2f, 330f), new Color32(90, 236, 248, 38));

        TextMeshProUGUI calibrationText = CreateText(calibrationRoot.transform, "VoiceCalibrationText", string.Empty, 24, FontStyles.Normal, new Vector2(0f, 12f), new Vector2(720f, 398f));
        calibrationText.richText = true;
        calibrationText.alignment = TextAlignmentOptions.Center;
        calibrationText.color = new Color32(235, 250, 255, 255);
        HxtendLocalizedText localized = calibrationText.GetComponent<HxtendLocalizedText>();
        if (localized != null)
            Object.DestroyImmediate(localized);

        GameObject loader = CreateVoiceListeningIndicator(calibrationRoot.transform, "VoiceCalibrationListeningLoader", new Vector2(0f, -194f));
        loader.SetActive(false);

        calibrationRoot.SetActive(false);

        GameObject recognizer = new GameObject("HxtendVoiceCalibrationRecognizer");
        StreamingAssetsLanguageModelProvider provider = recognizer.AddComponent<StreamingAssetsLanguageModelProvider>();
        provider.language = SystemLanguage.English;
        provider.languageModels = CreateRecognissimoLanguageModels();
        MicrophoneSpeechSource microphone = recognizer.AddComponent<MicrophoneSpeechSource>();
        VoiceControl voiceControl = recognizer.AddComponent<VoiceControl>();
        voiceControl.LanguageModelProvider = provider;
        voiceControl.SpeechSource = microphone;
        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;

        VoiceCalibrationMRTK3 calibration = recognizer.AddComponent<VoiceCalibrationMRTK3>();
        AssignPrivate(calibration, "profileRoot", profilePanel);
        AssignPrivate(calibration, "contentRoot", appRoot);
        AssignPrivate(calibration, "calibrationRoot", calibrationRoot);
        AssignPrivateArray(calibration, "extraRootsToHide", menuBar);
        AssignPrivate(calibration, "uiText", calibrationText);
        AssignPrivate(calibration, "loader", loader);
        AssignPrivate(calibration, "calibrationCanvas", canvasRoot.GetComponentInParent<Canvas>());
        AssignPrivate(calibration, "cameraTransform", camera.transform);
        AssignPrivateFloat(calibration, "distanceFromCamera", 1.7f);
        AssignPrivateFloat(calibration, "verticalOffset", -0.06f);
        AssignPrivate(calibration, "appVoiceCommands", appVoiceCommands);
        AssignPrivate(calibration, "languageModelProvider", provider);
        AssignPrivate(calibration, "microphoneSpeechSource", microphone);
        AssignPrivate(calibration, "calibrationVoiceControl", voiceControl);
        AssignPrivate(calibration, "languageManager", languageManager);
        AssignPrivateBool(calibration, "useRecognissimo", true);
        AssignPrivateBool(calibration, "pauseAppVoiceCommands", true);
        AssignPrivateBool(calibration, "forceRecalibrationOnPress", false);
        AssignPrivateFloat(calibration, "readyPauseSeconds", 0.48f);
        AssignPrivateFloat(calibration, "alreadyDoneSeconds", 1.35f);
        AssignPrivateFloat(calibration, "postCompleteSeconds", 1.55f);
        ConfigureCalibrationVoiceControlCommands(voiceControl, calibration);
        return calibration;
    }

    private static void ConfigureCalibrationVoiceControlCommands(VoiceControl voiceControl, VoiceCalibrationMRTK3 calibration)
    {
        if (voiceControl == null || calibration == null)
            return;

        voiceControl.Commands = new List<VoiceControlCommand>
        {
            CreateVoiceCommand("monitor|moniteur|монитор", calibration.OnWord1Spoken),
            CreateVoiceCommand("test", calibration.OnWord2Spoken),
            CreateVoiceCommand("control|kontrolle|controllo|controle|контроль", calibration.OnWord3Spoken),
            CreateVoiceCommand("music", calibration.OnWord4Spoken),
            CreateVoiceCommand("ready|listo|bereit|pronto|pret|готово", calibration.OnWord5Spoken)
        };

        voiceControl.AsapMode = false;
        voiceControl.AutoStart = false;
        EditorUtility.SetDirty(voiceControl);
    }

    private static List<StreamingAssetsLanguageModel> CreateRecognissimoLanguageModels()
    {
        return new List<StreamingAssetsLanguageModel>
        {
            new StreamingAssetsLanguageModel { language = SystemLanguage.English, path = "Language/en-US" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Spanish, path = "Language/es-ES" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.German, path = "Language/de-DE" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Italian, path = "Language/it-IT" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.French, path = "Language/fr-FR" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Russian, path = "Language/ru-RU" },
            new StreamingAssetsLanguageModel { language = SystemLanguage.Portuguese, path = "Language/pt-PT" }
        };
    }

    private static void CreateMonitorFrame(Transform parent, string displayName, string inchesLabel, HxtendMonitorControls controls)
    {
        Material frameMaterial = CreateMaterial("HxtendMonitorFrameMaterial", new Color32(8, 24, 30, 255));
        Material headerMaterial = CreateMaterial("HxtendMonitorHeaderMaterial", new Color32(6, 31, 38, 255));
        Material glowMaterial = CreateMaterial("HxtendMonitorGlowMaterial", new Color32(66, 224, 240, 255));

        CreateFrameBar(parent, "TopHeader", new Vector3(0f, 0.545f, -0.11f), new Vector3(1.68f, 0.105f, 0.026f), headerMaterial);
        CreateFrameBar(parent, "TopAccent", new Vector3(0f, 0.492f, -0.135f), new Vector3(1.54f, 0.012f, 0.018f), glowMaterial);

        CreateFrameBar(parent, "TopBezel", new Vector3(0f, 0.405f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frameMaterial);
        CreateFrameBar(parent, "BottomBezel", new Vector3(0f, -0.445f, -0.13f), new Vector3(1.54f, 0.018f, 0.022f), frameMaterial);
        CreateFrameBar(parent, "LeftBezel", new Vector3(-0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frameMaterial);
        CreateFrameBar(parent, "RightBezel", new Vector3(0.775f, -0.02f, -0.13f), new Vector3(0.018f, 0.85f, 0.022f), frameMaterial);

        CreateCornerBracket(parent, "TopLeftCorner", -0.775f, 0.405f, 1f, -1f, glowMaterial);
        CreateCornerBracket(parent, "TopRightCorner", 0.775f, 0.405f, -1f, -1f, glowMaterial);
        CreateCornerBracket(parent, "BottomLeftCorner", -0.775f, -0.445f, 1f, 1f, glowMaterial);
        CreateCornerBracket(parent, "BottomRightCorner", 0.775f, -0.445f, -1f, 1f, glowMaterial);

        CreateFrameBar(parent, "HeaderStatusLight", new Vector3(-0.78f, 0.545f, -0.15f), new Vector3(0.025f, 0.025f, 0.01f), glowMaterial);
        CreateMonitorHeaderCanvas(parent, displayName, inchesLabel, controls);
        CreateClosePokeTarget(parent, controls);
    }

    private static void CreateMonitorHeaderCanvas(Transform parent, string displayName, string inchesLabel, HxtendMonitorControls controls)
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

        TextMeshProUGUI inches = CreateText(canvasObject.transform, "InchesLabel", inchesLabel, 24, FontStyles.Bold, new Vector2(-445f, 0f), new Vector2(160f, 58f));
        inches.color = new Color32(180, 245, 255, 255);

        TextMeshProUGUI title = CreateText(canvasObject.transform, "MonitorTitle", displayName, 28, FontStyles.Bold, new Vector2(0f, 0f), new Vector2(390f, 62f));
        title.color = new Color32(225, 252, 255, 255);

        Button closeButton = CreateHeaderButton(canvasObject.transform, "CloseButton", "X", new Vector2(490f, 0f), new Vector2(56f, 46f));
        UnityEventTools.AddPersistentListener(closeButton.onClick, controls.Close);
        EditorUtility.SetDirty(closeButton);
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

    private static void CreateCornerBracket(Transform parent, string name, float x, float y, float horizontalDirection, float verticalDirection, Material material)
    {
        CreateFrameBar(parent, name + "_Horizontal", new Vector3(x + 0.045f * horizontalDirection, y, -0.155f), new Vector3(0.10f, 0.01f, 0.014f), material);
        CreateFrameBar(parent, name + "_Vertical", new Vector3(x, y + 0.045f * verticalDirection, -0.155f), new Vector3(0.01f, 0.10f, 0.014f), material);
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
        UnityEventTools.AddPersistentListener(interactable.OnClicked, controls.Close);
        EditorUtility.SetDirty(interactable);
    }

    private static void CreateFrameBar(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localRotation = Quaternion.identity;
        bar.transform.localScale = localScale;

        Collider collider = bar.GetComponent<Collider>();
        if (collider != null)
            Object.DestroyImmediate(collider);

        Renderer renderer = bar.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    private static void CreateMonitorWebView(Transform parent, string monitorName)
    {
        WebViewPrefab webView = WebViewPrefab.Instantiate(1.46f, 0.76f);
        GameObject webViewObject = webView.gameObject;

        webViewObject.name = monitorName + "_WebViewPrefab";
        webView.transform.SetParent(parent, false);
        webView.transform.localPosition = new Vector3(0.73f, 0.36f, -0.18f);
        webView.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        webView.transform.localScale = new Vector3(1.46f, 0.76f, 1f);
        webView.Resolution = 3000f;
        webView.InitialUrl = monitorName.Contains("Two") || monitorName.Contains("_Two")
            ? "http://192.168.66.93:8002/feed"
            : "http://192.168.66.93:8001/feed";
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
        return camera.transform.position
            + camera.transform.right * x
            + camera.transform.up * y
            + camera.transform.forward * z;
    }

    private static Quaternion RotationFacingCamera(Camera camera, Vector3 position)
    {
        Vector3 direction = position - camera.transform.position;

        if (direction.sqrMagnitude < 0.0001f)
            direction = camera.transform.forward;

        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private static void AddCircuitLines(Transform parent, Color color)
    {
        CreateLine(parent, "Line_Top", new Vector2(0f, 345f), new Vector2(850f, 2f), color);
        CreateLine(parent, "Line_Bottom", new Vector2(0f, -345f), new Vector2(850f, 2f), color);
        CreateLine(parent, "Line_Left", new Vector2(-475f, 0f), new Vector2(2f, 600f), color);
        CreateLine(parent, "Line_Right", new Vector2(475f, 0f), new Vector2(2f, 600f), color);
    }

    private static void CreateLine(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static HxtendVoicePromptPlayer CreateVoicePrompts(Transform parent)
    {
        GameObject go = new GameObject("HxtendVoicePrompts");
        go.transform.SetParent(parent, false);
        AudioSource source = go.AddComponent<AudioSource>();
        HxtendVoicePromptPlayer player = go.AddComponent<HxtendVoicePromptPlayer>();
        AssignPrivate(player, "audioSource", source);
        AssignPrivate(player, "welcomeToHxtendClip", AssetDatabase.LoadAssetAtPath<AudioClip>(StartupVoicePath));
        AssignPrivate(player, "selectProfileClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SelectProfileVoicePath));
        AssignPrivate(player, "welcomeDoctorClip", AssetDatabase.LoadAssetAtPath<AudioClip>(WelcomeDoctorVoicePath));
        AssignPrivate(player, "connectProcessorClip", AssetDatabase.LoadAssetAtPath<AudioClip>(ConnectProcessorVoicePath));
        return player;
    }

    private static void RemoveExistingHxtendExperience()
    {
        GameObject existing = GameObject.Find("HxtendExperience");
        if (existing != null)
            Object.DestroyImmediate(existing);
    }

    private static void EnsureHxtendSprites()
    {
        EnsureTextureIsSprite(LogoPath);
        EnsureTextureIsSprite(LayoutIconPath);
        EnsureTextureIsSprite(ResetIconPath);
        EnsureTextureIsSprite(SettingsIconPath);
        EnsureTextureIsSprite(AitrolIconPath);
        EnsureTextureIsSprite(VoiceIconPath);
        EnsureTextureIsSprite(EyeMaxPanelPath);
        EnsureTextureIsSprite("Assets/Logos/voice_command.png");
        EnsureTextureIsSprite(MrtkLayoutIconPath);
        EnsureTextureIsSprite(MrtkResetIconPath);
        EnsureTextureIsSprite(MrtkSettingsIconPath);
        EnsureTextureIsSprite(MrtkAitrolIconPath);
        EnsureTextureIsSprite(MrtkVoiceIconPath);
        EnsureTextureIsSprite(MrtkCaptureIconPath);
        EnsureTextureIsSprite(MrtkStreamIconPath);
        EnsureTextureIsSprite(MrtkRecordIconPath);
        EnsureTextureIsSprite(MrtkStopIconPath);
        EnsureTextureIsSprite(MrtkCloseIconPath);
        EnsureTextureIsSprite(MrtkIconRoot + "Icon_AppsRecent_F.png");
        EnsureCjkFontAsset();
    }

    private static TMP_FontAsset EnsureCjkFontAsset()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CjkFontAssetPath);
        if (existing != null)
            return existing;

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(CjkFontPath);
        if (sourceFont == null)
        {
            Debug.LogWarning("Could not find CJK font at " + CjkFontPath);
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(CjkFontAssetPath));
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont);
        fontAsset.name = "NotoSansSC Dynamic SDF";
        fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        fontAsset.isMultiAtlasTexturesEnabled = true;
        AssetDatabase.CreateAsset(fontAsset, CjkFontAssetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(CjkFontAssetPath);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CjkFontAssetPath);
    }

    private static void EnsureTextureIsSprite(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return;

        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        if (importer.textureType == TextureImporterType.Sprite)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
    }

    private static void AddPersistentMenuListener(Button button, HxtendMenuBarController controller, string methodName)
    {
        if (button == null || controller == null)
            return;

        switch (methodName)
        {
            case nameof(HxtendMenuBarController.Layout):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Layout);
                break;
            case nameof(HxtendMenuBarController.LayoutOne):
                UnityEventTools.AddPersistentListener(button.onClick, controller.LayoutOne);
                break;
            case nameof(HxtendMenuBarController.LayoutTwo):
                UnityEventTools.AddPersistentListener(button.onClick, controller.LayoutTwo);
                break;
            case nameof(HxtendMenuBarController.ResetPosition):
                UnityEventTools.AddPersistentListener(button.onClick, controller.ResetPosition);
                break;
            case nameof(HxtendMenuBarController.Settings):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Settings);
                break;
            case nameof(HxtendMenuBarController.Capture):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Capture);
                break;
            case nameof(HxtendMenuBarController.Stream):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Stream);
                break;
            case nameof(HxtendMenuBarController.Record):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Record);
                break;
            case nameof(HxtendMenuBarController.Stop):
                UnityEventTools.AddPersistentListener(button.onClick, controller.Stop);
                break;
            case nameof(HxtendMenuBarController.CloseApp):
                UnityEventTools.AddPersistentListener(button.onClick, controller.CloseApp);
                break;
            case nameof(HxtendMenuBarController.OpenAitrol):
                UnityEventTools.AddPersistentListener(button.onClick, controller.OpenAitrol);
                break;
            case nameof(HxtendMenuBarController.StartVoiceCalibration):
                UnityEventTools.AddPersistentListener(button.onClick, controller.StartVoiceCalibration);
                break;
            case nameof(HxtendMenuBarController.ToggleVoiceCommands):
                UnityEventTools.AddPersistentListener(button.onClick, controller.ToggleVoiceCommands);
                break;
        }

        EditorUtility.SetDirty(button);
    }

    private static void AddPersistentMenuListener(StatefulInteractable interactable, HxtendMenuBarController controller, string methodName)
    {
        if (interactable == null || controller == null)
            return;

        switch (methodName)
        {
            case nameof(HxtendMenuBarController.Layout):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Layout);
                break;
            case nameof(HxtendMenuBarController.LayoutOne):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.LayoutOne);
                break;
            case nameof(HxtendMenuBarController.LayoutTwo):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.LayoutTwo);
                break;
            case nameof(HxtendMenuBarController.ResetPosition):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.ResetPosition);
                break;
            case nameof(HxtendMenuBarController.Settings):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Settings);
                break;
            case nameof(HxtendMenuBarController.Capture):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Capture);
                break;
            case nameof(HxtendMenuBarController.Stream):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Stream);
                break;
            case nameof(HxtendMenuBarController.Record):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Record);
                break;
            case nameof(HxtendMenuBarController.Stop):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.Stop);
                break;
            case nameof(HxtendMenuBarController.CloseApp):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.CloseApp);
                break;
            case nameof(HxtendMenuBarController.OpenAitrol):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.OpenAitrol);
                break;
            case nameof(HxtendMenuBarController.StartVoiceCalibration):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.StartVoiceCalibration);
                break;
            case nameof(HxtendMenuBarController.ToggleVoiceCommands):
                UnityEventTools.AddPersistentListener(interactable.OnClicked, controller.ToggleVoiceCommands);
                break;
        }

        EditorUtility.SetDirty(interactable);
    }

    private static void AssignPrivate(Object target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
        {
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AssignPrivateFloat(Object target, string propertyName, float value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
        {
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AssignPrivateBool(Object target, string propertyName, bool value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
        {
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AssignPrivateInt(Object target, string propertyName, int value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
        {
            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AssignPrivateEnum(Object target, string propertyName, int value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
        {
            property.enumValueIndex = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AssignPrivateArray(Object target, string propertyName, params Object[] values)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || !property.isArray)
            return;

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AssignInteractableCollider(MRTKBaseInteractable interactable, Collider collider)
    {
        if (interactable == null || collider == null)
            return;

        interactable.colliders.Clear();
        interactable.colliders.Add(collider);
        EditorUtility.SetDirty(interactable);
    }

    private static void AssignMonitorControlsApi(GameObject monitor, jc_api monitorApi)
    {
        if (monitor == null || monitorApi == null)
            return;

        HxtendMonitorControls controls = monitor.GetComponent<HxtendMonitorControls>();
        if (controls != null)
            AssignPrivate(controls, "monitorApi", monitorApi);
    }

    private static void EnsureTagExists(string tagName)
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");

        for (int i = 0; i < tags.arraySize; i++)
        {
            if (tags.GetArrayElementAtIndex(i).stringValue == tagName)
                return;
        }

        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tagName;
        tagManager.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddSceneToBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        foreach (EditorBuildSettingsScene scene in scenes)
        {
            if (scene.path == scenePath)
                return;
        }

        ArrayUtility.Add(ref scenes, new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes;
    }
}
