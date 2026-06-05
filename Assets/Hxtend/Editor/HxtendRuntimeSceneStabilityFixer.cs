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
        int removedStaticMonitorOne = RemoveSceneObjectsNamed(scene, "Monitor_One");
        int removedStaticMonitorTwo = RemoveSceneObjectsNamed(scene, "Monitor_Two");
        int removedEyeMacPanels = RemoveSceneObjectsNamed(scene, "EyeMaxProcessorPanel");
        int removedRuntimeWaitingOverlays = RemoveSceneObjectsNamed(scene, "HxtendWaitingConnectionOverlay");
        int disabledEmbeddedWebViews = DisableEmbeddedWebViews(scene);
        int ensuredRuntimeApis = EnsureRuntimeApiDefaults(scene);
        int ensuredAitrol = EnsureAitrolInRuntimeHierarchy(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log(
            "[HxtendRuntimeSceneStabilityFixer] Runtime scene fixed. " +
            "Removed static menus: " + removedStaticMenus +
            ", removed voice command panels: " + removedStaticVoiceCommandPanels +
            ", removed palm hand menus: " + removedPalmHandMenus +
            ", removed static Monitor_One: " + removedStaticMonitorOne +
            ", removed static Monitor_Two: " + removedStaticMonitorTwo +
            "Removed EyeMac panels: " + removedEyeMacPanels +
            ", removed waiting overlays: " + removedRuntimeWaitingOverlays +
            ", disabled embedded WebViews: " + disabledEmbeddedWebViews +
            ", ensured runtime APIs: " + ensuredRuntimeApis +
            ", ensured AITROL hierarchy: " + ensuredAitrol + ".");
    }

    [MenuItem("Hxtend/Runtime/Install AITROL In Runtime Scene")]
    public static void InstallAitrolInRuntimeScene()
    {
        Scene scene = EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);
        int changed = EnsureAitrolInRuntimeHierarchy(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log("[HxtendRuntimeSceneStabilityFixer] AITROL hierarchy installed in runtime scene. Changed: " + changed);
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
                changed += ClearObject(serialized, "monitorOne");
                changed += ClearObject(serialized, "monitorTwo");
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(api);
            }
        }

        return changed;
    }

    private static int EnsureAitrolInRuntimeHierarchy(Scene scene)
    {
        int changed = RemoveSceneObjectsNamed(scene, "AITROL_System");
        Camera camera = FindFirstComponentInScene<Camera>(scene);
        jc_api api = FindFirstComponentInScene<jc_api>(scene);
        Transform worldRoot = EnsureSceneRoot(scene, "HxtendRuntimeWorldRoot");

        HxtendAitrolSystemPanel panel = HxtendAitrolSystemPanel.Create(camera);
        panel.SetOwner(api);
        SceneManager.MoveGameObjectToScene(panel.Root, scene);
        panel.Root.transform.SetParent(worldRoot, true);
        panel.Root.transform.position = CameraRelativePosition(camera, 0.72f, 0.04f, 2.68f);
        panel.Root.transform.rotation = RotationFacingCamera(camera, panel.Root.transform.position);
        panel.Root.transform.localScale = Vector3.one * 0.45f;
        panel.Root.SetActive(false);

        SerializedObject serializedPanel = new SerializedObject(panel);
        SetObject(serializedPanel, "panelRoot", panel.Root);
        SetObject(serializedPanel, "targetCamera", camera);
        serializedPanel.ApplyModifiedPropertiesWithoutUndo();

        if (api != null)
        {
            SerializedObject serializedApi = new SerializedObject(api);
            SetObject(serializedApi, "aitrolSystem", panel.Root);
            SetBool(serializedApi, "allowRuntimeAitrolFallback", false);
            serializedApi.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(api);
        }

        EditorUtility.SetDirty(panel.Root);
        EditorUtility.SetDirty(panel);
        return changed + 1;
    }

    private static Transform EnsureSceneRoot(Scene scene, string objectName)
    {
        GameObject existing = FindObjectNamedInScene(scene, objectName);
        if (existing == null)
        {
            existing = new GameObject(objectName);
            SceneManager.MoveGameObjectToScene(existing, scene);
        }

        existing.transform.SetParent(null, true);
        existing.transform.localPosition = Vector3.zero;
        existing.transform.localRotation = Quaternion.identity;
        existing.transform.localScale = Vector3.one;
        EditorUtility.SetDirty(existing);
        return existing.transform;
    }

    private static Vector3 CameraRelativePosition(Camera camera, float x, float y, float z)
    {
        if (camera == null)
            return new Vector3(x, y, z);

        Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        return camera.transform.position + right * x + Vector3.up * y + forward * z;
    }

    private static Quaternion RotationFacingCamera(Camera camera, Vector3 targetPosition)
    {
        if (camera == null)
            return Quaternion.identity;

        Vector3 direction = targetPosition - camera.transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction.normalized, Vector3.up) : Quaternion.identity;
    }

    private static T FindFirstComponentInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }

        return null;
    }

    private static GameObject FindObjectNamedInScene(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GameObject found = FindChildByName(root.transform, objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static GameObject FindChildByName(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root.gameObject;

        for (int i = 0; i < root.childCount; i++)
        {
            GameObject found = FindChildByName(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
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

    private static int ClearObject(SerializedObject serialized, string propertyName)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.objectReferenceValue == null)
            return 0;

        property.objectReferenceValue = null;
        return 1;
    }

    private static int SetObject(SerializedObject serialized, string propertyName, Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.objectReferenceValue == value)
            return 0;

        property.objectReferenceValue = value;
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
