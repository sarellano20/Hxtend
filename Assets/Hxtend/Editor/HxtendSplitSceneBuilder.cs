using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HxtendSplitSceneBuilder
{
    private const string BootstrapScenePath = "Assets/Hxtend/HxtendBootstrap.unity";
    private const string OriginalExperienceScenePath = "Assets/Hxtend/HxtendXR_Experience.unity";
    private const string RuntimeSourceScenePath = "Assets/Hxtend/HxtendXR_Diagnostic_NoMonitors.unity";
    private const string FlowScenePath = "Assets/Hxtend/HxtendXR_Flow.unity";
    private const string RuntimeScenePath = "Assets/Hxtend/HxtendXR_Runtime.unity";
    private const string FlowSceneName = "HxtendXR_Flow";
    private const string RuntimeSceneName = "HxtendXR_Runtime";

    [MenuItem("Hxtend/Create Split Runtime Scenes")]
    public static void CreateSplitScenes()
    {
        Directory.CreateDirectory("Assets/Hxtend");
        CreateFlowScene();
        CreateRuntimeScene();
        ConfigureBootstrapScene();
        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HxtendSplitSceneBuilder] Split scene flow created.");
    }

    private static void CreateFlowScene()
    {
        CopySceneAsset(OriginalExperienceScenePath, FlowScenePath);
        Scene scene = EditorSceneManager.OpenScene(FlowScenePath, OpenSceneMode.Single);

        RemoveObjectsByName(
            "HxtendMenuBar",
            "HxtendLEDController",
            "HxtendProcessorHandMenu",
            "ProcessorPalmHandMenu",
            "EyeMaxProcessorPanel",
            "Monitor_One",
            "Monitor_Two",
            "AITROL",
            "AitrolSystem",
            "HxtendMonitorLayoutSlots",
            "ApplicationRoot",
            "MonitorConnectionLoader",
            "ConnectionStatusText",
            "SingleMonitorSlot",
            "MonitorOneDualSlot",
            "MonitorTwoDualSlot");
        RemoveComponents<jc_api>();
        RemoveComponents<HxtendMenuBarController>();
        RemoveComponents<HxtendProcessorHandMenu>();
        RemoveComponents<HxtendVoiceCommandController>();
        RemoveComponents<VoiceCalibrationMRTK3>();
        RemoveComponents<LED>();

        UserProfileSelectorMRTK3 selector = Object.FindObjectOfType<UserProfileSelectorMRTK3>(true);
        if (selector != null)
        {
            SerializedObject serialized = new SerializedObject(selector);
            SetBool(serialized, "loadRuntimeSceneAfterWelcome", true);
            SetString(serialized, "runtimeSceneName", RuntimeSceneName);
            SetBool(serialized, "preferRuntimeMonitorApi", true);
            SetBool(serialized, "loadRuntimeSceneSingle", true);
            serialized.FindProperty("monitorApi").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(selector);
        }

        SetSceneRootActive("HxtendExperience", true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void CreateRuntimeScene()
    {
        string source = File.Exists(RuntimeSourceScenePath) ? RuntimeSourceScenePath : OriginalExperienceScenePath;
        CopySceneAsset(source, RuntimeScenePath);
        Scene scene = EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);

        RemoveObjectsByName(
            "InitialLoadingPanel",
            "LanguageSelectionPanel",
            "LanguageLoadingPanel",
            "ProfileSelectionPanel",
            "WelcomePanel",
            "TutorialReplayPromptPanel",
            "Logo");

        RemoveComponents<UserProfileSelectorMRTK3>();
        RemoveComponents<DoctorProfileManagerMRTK3>();
        RemoveComponents<HxtendHandTrackingTutorial>();
        RemoveComponents<HxtendLanguageManager>();

        jc_api api = Object.FindObjectOfType<jc_api>(true);
        if (api != null)
        {
            SerializedObject serialized = new SerializedObject(api);
            SetBool(serialized, "autoPolling", true);
            SetBool(serialized, "autoActivateExperienceOnStart", true);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(api);
        }

        ConfigureRuntimeCamera();

        HxtendMenuBarController menuBar = Object.FindObjectOfType<HxtendMenuBarController>(true);
        if (menuBar != null)
            menuBar.gameObject.SetActive(true);

        SetSceneRootActive("HxtendExperience", true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureRuntimeCamera()
    {
        Camera camera = Object.FindObjectOfType<Camera>(true);
        if (camera == null)
            return;

        camera.tag = "MainCamera";
        camera.fieldOfView = 52f;
        EditorUtility.SetDirty(camera);
    }

    private static void ConfigureBootstrapScene()
    {
        if (!File.Exists(BootstrapScenePath))
            HxtendBootstrapSceneCreator.CreateBootstrapScene();

        Scene scene = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
        HxtendBootstrapLoader loader = Object.FindObjectOfType<HxtendBootstrapLoader>(true);
        if (loader == null)
        {
            GameObject loaderObject = new GameObject("Hxtend Bootstrap Loader");
            loader = loaderObject.AddComponent<HxtendBootstrapLoader>();
        }

        SerializedObject serialized = new SerializedObject(loader);
        SetString(serialized, "experienceSceneName", FlowSceneName);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(loader);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(BootstrapScenePath, true),
            new EditorBuildSettingsScene(FlowScenePath, true),
            new EditorBuildSettingsScene(RuntimeScenePath, true)
        };
    }

    private static void CopySceneAsset(string source, string destination)
    {
        if (!File.Exists(source))
            throw new FileNotFoundException("Missing scene source: " + source);

        if (File.Exists(destination))
            AssetDatabase.DeleteAsset(destination);

        if (!AssetDatabase.CopyAsset(source, destination))
            throw new IOException("Could not copy scene from " + source + " to " + destination);

        AssetDatabase.ImportAsset(destination);
    }

    private static void RemoveObjectsByName(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(names[i]))
                continue;

            GameObject obj = FindGameObjectInOpenScene(names[i]);
            if (obj != null)
                Object.DestroyImmediate(obj);
        }
    }

    private static GameObject FindGameObjectInOpenScene(string name)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject found = FindChildRecursive(roots[i].transform, name);
            if (found != null)
                return found;
        }

        return null;
    }

    private static GameObject FindChildRecursive(Transform root, string name)
    {
        if (root == null)
            return null;

        if (root.name == name)
            return root.gameObject;

        for (int i = 0; i < root.childCount; i++)
        {
            GameObject found = FindChildRecursive(root.GetChild(i), name);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void RemoveComponents<T>() where T : Component
    {
        T[] components = Object.FindObjectsOfType<T>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != null)
                Object.DestroyImmediate(components[i]);
        }
    }

    private static void SetSceneRootActive(string name, bool active)
    {
        GameObject obj = FindGameObjectInOpenScene(name);
        if (obj != null)
            obj.SetActive(active);
    }

    private static void SetString(SerializedObject serialized, string propertyName, string value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.stringValue = value;
    }

    private static void SetBool(SerializedObject serialized, string propertyName, bool value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.boolValue = value;
    }
}
