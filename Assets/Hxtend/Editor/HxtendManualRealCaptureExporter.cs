using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class HxtendManualRealCaptureExporter
{
    private const int Width = 1920;
    private const int Height = 1080;
    private static readonly Color Background = new Color(0.008f, 0.015f, 0.018f, 1f);

    public static void Export()
    {
        string outputDir = Path.Combine(Application.dataPath, "../Manual_Output/unity_real_captures");
        Directory.CreateDirectory(outputDir);

        CapturePanel("Assets/Hxtend/HxtendXR_Flow.unity", "InitialLoadingPanel", outputDir, "01_logo_inicio");
        CapturePanel("Assets/Hxtend/HxtendXR_Flow.unity", "LanguageSelectionPanel", outputDir, "02_seleccion_idioma");
        CapturePanel("Assets/Hxtend/HxtendXR_Flow.unity", "LanguageLoadingPanel", outputDir, "03_carga_idioma");
        CaptureTutorial(outputDir);
        CapturePanel("Assets/Hxtend/HxtendXR_Flow.unity", "ProfileSelectionPanel", outputDir, "06_seleccion_perfiles");
        CapturePanel("Assets/Hxtend/HxtendXR_Flow.unity", "WelcomePanel", outputDir, "07_perfil_seleccionado");
        CapturePanel("Assets/Hxtend/HxtendXR_Runtime.unity", "ConnectionStatusText", outputDir, "09_runtime_waiting");
        CaptureRuntimeMonitors(outputDir);
        CapturePanel("Assets/Hxtend/Diagnostics/HxtendXR_Isolate_MenuBar.unity", "HxtendMenuBar", outputDir, "11_control_eyemac_menu_bar");
        CaptureVoiceCalibration(outputDir);
        CapturePanel("Assets/Hxtend/Diagnostics/HxtendXR_Isolate_ProcessorPalmHandMenu.unity", "ProcessorPalmHandMenu", outputDir, "13_handmenu");

        Debug.Log("[HxtendManualRealCaptureExporter] Exported manual captures to " + outputDir);
    }

    private static void CapturePanel(string scenePath, string objectName, string outputDir, string fileName)
    {
        EditorSceneManager.OpenScene(scenePath);
        PrepareScene();

        GameObject target = FindSceneObject(objectName);
        if (target == null)
        {
            Debug.LogWarning("Could not find " + objectName + " in " + scenePath);
            return;
        }

        ActivateHierarchy(target);
        HideSiblingFlowPanels(target);
        EnsureCanvasCameras();
        EnsureReadableText(target);
        CaptureTarget(target, Path.Combine(outputDir, fileName + ".png"));
    }

    private static void CaptureTutorial(string outputDir)
    {
        EditorSceneManager.OpenScene("Assets/Hxtend/HxtendXR_Runtime.unity");
        PrepareScene();
        VoiceCalibrationMRTK3.CreateRuntimeCalibration();

        GameObject panel = new GameObject("ManualTutorialPanel", typeof(RectTransform));
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(920f, 560f);
        panel.transform.position = new Vector3(0f, 0f, 1.8f);
        panel.transform.localScale = Vector3.one * 0.0011f;

        Canvas canvas = panel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30000;
        panel.AddComponent<GraphicRaycaster>();

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color32(2, 13, 17, 246);
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color32(0, 220, 235, 120);
        outline.effectDistance = new Vector2(2f, -2f);

        AddText(panel.transform, "Tutorial de interacción", new Vector2(0, 218), new Vector2(820, 52), 36, FontStyles.Bold);
        AddText(panel.transform, "Apunte con la mano al panel y mantenga el puntero durante 4 segundos.", new Vector2(0, 158), new Vector2(760, 70), 26, FontStyles.Normal);
        AddText(panel.transform, "STEP 1 OF 1", new Vector2(-270, -10), new Vector2(240, 40), 22, FontStyles.Bold);
        AddText(panel.transform, "Hand Tracking", new Vector2(120, 30), new Vector2(430, 52), 34, FontStyles.Bold);
        AddText(panel.transform, "Aim the hand pointer at this panel for 4 seconds.", new Vector2(120, -40), new Vector2(520, 70), 26, FontStyles.Normal);

        Texture2D hand = Resources.Load<Texture2D>("HxtendTutorial/HandTransparent");
        if (hand != null)
        {
            GameObject raw = new GameObject("HandTutorialImage", typeof(RectTransform), typeof(RawImage));
            raw.transform.SetParent(panel.transform, false);
            RectTransform rr = raw.GetComponent<RectTransform>();
            rr.anchoredPosition = new Vector2(-265, -35);
            rr.sizeDelta = new Vector2(230, 230);
            raw.GetComponent<RawImage>().texture = hand;
        }

        CaptureTarget(panel, Path.Combine(outputDir, "04_tutorial.png"));

        AddText(panel.transform, "Tutorial completed.", new Vector2(0, -190), new Vector2(780, 52), 34, FontStyles.Bold);
        CaptureTarget(panel, Path.Combine(outputDir, "05_tutorial_completado.png"));
    }

    private static void CaptureVoiceCalibration(string outputDir)
    {
        EditorSceneManager.OpenScene("Assets/Hxtend/HxtendXR_Runtime.unity");
        PrepareScene();
        VoiceCalibrationMRTK3 calibration = VoiceCalibrationMRTK3.CreateRuntimeCalibration();
        GameObject target = FindSceneObject("VoiceCalibrationPanel");
        if (target != null)
        {
            ActivateHierarchy(target);
            TMP_Text text = target.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
            {
                text.text = "<color=#EAF0FF><b>Voice Calibration</b></color>\n\nSay the word clearly:\n<size=140%><color=#7CFFB2><b>MONITOR</b></color></size>\n\nWaiting for microphone input...";
            }
            CaptureTarget(target, Path.Combine(outputDir, "12_calibracion.png"));
        }
    }

    private static void CaptureRuntimeMonitors(string outputDir)
    {
        EditorSceneManager.OpenScene("Assets/Hxtend/HxtendXR_Runtime.unity");
        PrepareScene();
        GameObject root = new GameObject("ManualRuntimeMonitorPreview");
        root.transform.position = new Vector3(0f, 0f, 2f);
        CreateMonitor(root.transform, "Monitor One", new Vector3(-0.55f, 0f, 0f), new Color32(3, 70, 86, 255));
        CreateMonitor(root.transform, "Monitor Two", new Vector3(0.55f, 0f, 0f), new Color32(76, 49, 12, 255));
        CaptureTarget(root, Path.Combine(outputDir, "10_runtime_monitores.png"));
    }

    private static void CreateMonitor(Transform parent, string label, Vector3 localPosition, Color color)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = label;
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPosition;
        quad.transform.localScale = new Vector3(0.85f, 0.48f, 1f);
        Material material = new Material(Shader.Find("Unlit/Color"));
        material.color = color;
        quad.GetComponent<Renderer>().sharedMaterial = material;

        AddWorldText(parent, label, localPosition + new Vector3(0f, 0.32f, -0.01f));
    }

    private static void AddWorldText(Transform parent, string text, Vector3 localPosition)
    {
        GameObject go = new GameObject(text + " Label", typeof(TextMeshPro));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = Vector3.one * 0.08f;
        TextMeshPro tmp = go.GetComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 4;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
    }

    private static TMP_Text AddText(Transform parent, string value, Vector2 pos, Vector2 size, float fontSize, FontStyles style)
    {
        GameObject go = new GameObject("ManualText", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        TMP_Text text = go.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        return text;
    }

    private static void PrepareScene()
    {
        foreach (Camera camera in UnityEngine.Object.FindObjectsOfType<Camera>(true))
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
        }

        if (UnityEngine.Object.FindObjectOfType<Light>(true) == null)
        {
            GameObject light = new GameObject("Manual Capture Light");
            Light l = light.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
        }
    }

    private static GameObject FindSceneObject(string name)
    {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(go => go.name == name && go.scene.IsValid());
    }

    private static void ActivateHierarchy(GameObject target)
    {
        Transform current = target.transform;
        while (current != null)
        {
            current.gameObject.SetActive(true);
            current = current.parent;
        }

        target.SetActive(true);
        foreach (Transform child in target.GetComponentsInChildren<Transform>(true))
            child.gameObject.SetActive(true);
    }

    private static void HideSiblingFlowPanels(GameObject target)
    {
        string[] panels =
        {
            "InitialLoadingPanel", "LanguageSelectionPanel", "LanguageLoadingPanel",
            "ProfileSelectionPanel", "WelcomePanel"
        };

        foreach (string panel in panels)
        {
            GameObject go = FindSceneObject(panel);
            if (go != null && go != target && !IsAncestor(go.transform, target.transform))
                go.SetActive(false);
        }
    }

    private static bool IsAncestor(Transform possibleAncestor, Transform child)
    {
        Transform current = child.parent;
        while (current != null)
        {
            if (current == possibleAncestor)
                return true;
            current = current.parent;
        }
        return false;
    }

    private static void EnsureCanvasCameras()
    {
        Camera camera = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>(true);
        foreach (Canvas canvas in UnityEngine.Object.FindObjectsOfType<Canvas>(true))
        {
            if (canvas.renderMode == RenderMode.WorldSpace)
                canvas.worldCamera = camera;
        }
    }

    private static void EnsureReadableText(GameObject target)
    {
        foreach (TMP_Text text in target.GetComponentsInChildren<TMP_Text>(true))
        {
            text.ForceMeshUpdate(true, true);
            text.color = text.color.a <= 0.05f ? Color.white : text.color;
        }
    }

    private static void CaptureTarget(GameObject target, string path)
    {
        Bounds bounds = CalculateBounds(target);
        if (bounds.size == Vector3.zero)
            bounds = new Bounds(target.transform.position, Vector3.one);

        Camera camera = new GameObject("Manual Real Capture Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Background;
        camera.orthographic = true;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 200f;
        camera.cullingMask = ~0;
        camera.allowHDR = false;
        camera.allowMSAA = true;

        Vector3 center = bounds.center;
        float radius = Mathf.Max(bounds.extents.magnitude, 0.25f);
        Vector3[] directions =
        {
            Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down,
            (Vector3.forward + Vector3.down * 0.12f).normalized,
            (Vector3.back + Vector3.down * 0.12f).normalized
        };

        Texture2D best = null;
        long bestScore = long.MinValue;
        foreach (Vector3 direction in directions)
        {
            camera.transform.position = center - direction * Mathf.Max(radius * 4f, 2f);
            camera.transform.rotation = Quaternion.LookRotation(direction, Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up);
            camera.orthographicSize = Mathf.Max(0.22f, radius * 1.25f);
            Texture2D image = Render(camera);
            long score = Score(image);
            if (score > bestScore)
            {
                if (best != null)
                    UnityEngine.Object.DestroyImmediate(best);
                best = image;
                bestScore = score;
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        if (best != null)
        {
            File.WriteAllBytes(path, best.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(best);
        }
        UnityEngine.Object.DestroyImmediate(camera.gameObject);
    }

    private static Bounds CalculateBounds(GameObject target)
    {
        bool hasBounds = false;
        Bounds bounds = new Bounds(target.transform.position, Vector3.zero);

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        foreach (RectTransform rect in target.GetComponentsInChildren<RectTransform>(true))
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                if (!hasBounds)
                {
                    bounds = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(corner);
                }
            }
        }

        return hasBounds ? bounds : new Bounds(target.transform.position, Vector3.one);
    }

    private static Texture2D Render(Camera camera)
    {
        RenderTexture rt = new RenderTexture(Width, Height, 24);
        RenderTexture previous = RenderTexture.active;
        camera.targetTexture = rt;
        RenderTexture.active = rt;
        camera.Render();
        Texture2D image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        image.Apply();
        camera.targetTexture = null;
        RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(rt);
        return image;
    }

    private static long Score(Texture2D image)
    {
        Color32[] pixels = image.GetPixels32();
        long score = 0;
        for (int i = 0; i < pixels.Length; i += 32)
        {
            Color32 p = pixels[i];
            int brightness = p.r + p.g + p.b;
            if (brightness > 45)
                score += brightness;
            if (p.g > 120 || p.b > 120)
                score += 300;
        }
        return score;
    }
}
