using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HxtendRuntimeSceneStabilityFixer
{
    private const string RuntimeScenePath = "Assets/Hxtend/HxtendXR_Runtime.unity";

    [MenuItem("Hxtend/Runtime/Open Runtime Scene Only")]
    public static void OpenRuntimeSceneOnly()
    {
        EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log("[HxtendRuntimeSceneStabilityFixer] Runtime scene opened and selected: " + RuntimeScenePath);
    }

    [MenuItem("Hxtend/Runtime/Fix Runtime Scene Stability")]
    public static void FixRuntimeSceneStability()
    {
        Scene scene = EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);

        int removedStaticMenus = RemoveSceneObjectsNamed(scene, "HxtendMenuBar");
        int removedStaticVoiceCommandPanels = RemoveSceneObjectsNamed(scene, "HxtendVoiceCommandsPanel");
        int removedPalmHandMenus = RemoveSceneObjectsNamed(scene, "ProcessorPalmHandMenu");
        int removedEyeMacPanels = RemoveSceneObjectsNamed(scene, "EyeMaxProcessorPanel");
        int removedRuntimeWaitingOverlays = RemoveSceneObjectsNamed(scene, "HxtendWaitingConnectionOverlay");
        int disabledEmbeddedWebViews = DisableEmbeddedWebViews(scene);
        int ensuredRuntimeApis = EnsureRuntimeApiDefaults(scene);
        HxtendRuntimeHierarchyMaterializer.MaterializeInOpenRuntimeScene(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log(
            "[HxtendRuntimeSceneStabilityFixer] Runtime scene fixed. " +
            "Removed static menus: " + removedStaticMenus +
            ", removed voice command panels: " + removedStaticVoiceCommandPanels +
            ", removed palm hand menus: " + removedPalmHandMenus +
            "Removed EyeMac panels: " + removedEyeMacPanels +
            ", removed waiting overlays: " + removedRuntimeWaitingOverlays +
            ", disabled embedded WebViews: " + disabledEmbeddedWebViews +
            ", ensured runtime APIs: " + ensuredRuntimeApis + ".");
    }

    [MenuItem("Hxtend/Runtime/Report Runtime Scene Weight")]
    public static void ReportRuntimeSceneWeight()
    {
        Scene scene = EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);
        int roots = scene.GetRootGameObjects().Length;
        int gameObjects = 0;
        int behaviours = 0;
        int canvases = 0;
        int colliders = 0;
        int renderers = 0;
        int eyeMacPanels = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            gameObjects += transforms.Length;
            foreach (Transform transform in transforms)
            {
                if (transform.name == "EyeMaxProcessorPanel")
                    eyeMacPanels++;
            }

            behaviours += root.GetComponentsInChildren<MonoBehaviour>(true).Length;
            canvases += root.GetComponentsInChildren<Canvas>(true).Length;
            colliders += root.GetComponentsInChildren<Collider>(true).Length;
            renderers += root.GetComponentsInChildren<Renderer>(true).Length;
        }

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log(
            "[HxtendRuntimeSceneStabilityFixer] Runtime scene report. " +
            "Roots: " + roots +
            ", GameObjects: " + gameObjects +
            ", MonoBehaviours: " + behaviours +
            ", Canvases: " + canvases +
            ", Colliders: " + colliders +
            ", Renderers: " + renderers +
            ", EyeMac panels: " + eyeMacPanels + ".");
    }

    private static int RemoveSceneObjectsNamed(Scene scene, string objectName)
    {
        List<GameObject> matches = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            CollectObjectsNamed(root.transform, objectName, matches);

        for (int i = 0; i < matches.Count; i++)
        {
            if (matches[i] != null)
                Object.DestroyImmediate(matches[i]);
        }

        return matches.Count;
    }

    private static int DisableEmbeddedWebViews(Scene scene)
    {
        int disabled = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                string typeName = behaviour.GetType().FullName;
                if (typeName == "Vuplex.WebView.WebViewPrefab" || typeName == "Vuplex.WebView.CanvasWebViewPrefab")
                {
                    behaviour.enabled = false;
                    disabled++;
                    EditorUtility.SetDirty(behaviour);
                }
            }
        }

        return disabled;
    }

    private static int EnsureRuntimeApiDefaults(Scene scene)
    {
        int changed = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            jc_api[] apis = root.GetComponentsInChildren<jc_api>(true);
            for (int i = 0; i < apis.Length; i++)
            {
                jc_api api = apis[i];
                if (api == null)
                    continue;

                SerializedObject serialized = new SerializedObject(api);
                changed += SetBool(serialized, "autoActivateExperienceOnStart", true);
                changed += SetFloat(serialized, "runtimeActivationDelaySeconds", 0.18f);
                changed += SetInt(serialized, "runtimeActivationWarmupFrames", 2);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(api);
            }
        }

        return changed;
    }

    private static int SetBool(SerializedObject serialized, string propertyName, bool value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.boolValue == value)
            return 0;

        property.boolValue = value;
        return 1;
    }

    private static int SetFloat(SerializedObject serialized, string propertyName, float value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || Mathf.Approximately(property.floatValue, value))
            return 0;

        property.floatValue = value;
        return 1;
    }

    private static int SetInt(SerializedObject serialized, string propertyName, int value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.intValue == value)
            return 0;

        property.intValue = value;
        return 1;
    }

    private static void CollectObjectsNamed(Transform root, string objectName, List<GameObject> results)
    {
        if (root == null)
            return;

        if (root.name == objectName)
            results.Add(root.gameObject);

        for (int i = 0; i < root.childCount; i++)
            CollectObjectsNamed(root.GetChild(i), objectName, results);
    }
}
