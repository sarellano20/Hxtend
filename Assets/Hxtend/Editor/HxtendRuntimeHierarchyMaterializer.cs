using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HxtendRuntimeHierarchyMaterializer
{
    private const string RuntimeScenePath = "Assets/Hxtend/HxtendXR_Runtime.unity";
    private const string EyeMacPrefabPath = "Assets/Hxtend/EyeMac.prefab";

    [MenuItem("Hxtend/Runtime/Materialize Monitor Hierarchy")]
    public static void MaterializeRuntimeHierarchy()
    {
        Scene scene = EditorSceneManager.OpenScene(RuntimeScenePath, OpenSceneMode.Single);
        MaterializeInOpenRuntimeScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(RuntimeScenePath);
        Debug.Log("[HxtendRuntimeHierarchyMaterializer] Monitor_One, Monitor_Two, and AITROL_System are now materialized in the runtime hierarchy.");
    }

    public static void MaterializeInOpenRuntimeScene(Scene scene)
    {
        if (!scene.IsValid())
            return;

        GameObject apiObject = FindObjectInScene(scene, "HxtendFlow");
        jc_api api = apiObject != null ? apiObject.GetComponent<jc_api>() : Object.FindObjectOfType<jc_api>(true);
        Camera camera = FindRuntimeCamera(scene);
        Transform worldRoot = EnsureWorldRoot(scene);
        MaterializeEyeMaxPanel(scene);

        GameObject monitorOne = FindObjectInScene(scene, "Monitor_One");
        GameObject monitorTwo = FindObjectInScene(scene, "Monitor_Two");
        GameObject aitrol = FindObjectInScene(scene, "AITROL_System");

        bool createdMonitorOne = false;
        bool createdMonitorTwo = false;
        bool createdAitrol = false;

        if (monitorOne == null)
        {
            monitorOne = HxtendRuntimeMonitorFactory.Create("Monitor_One", "Monitor 1", "43 in", camera, api);
            createdMonitorOne = true;
        }

        if (monitorTwo == null)
        {
            monitorTwo = HxtendRuntimeMonitorFactory.Create("Monitor_Two", "Monitor 2", "43 in", camera, api);
            createdMonitorTwo = true;
        }

        if (aitrol == null)
        {
            HxtendAitrolSystemPanel aitrolPanel = HxtendAitrolSystemPanel.Create(camera);
            aitrolPanel.SetOwner(api);
            aitrol = aitrolPanel.Root;
            createdAitrol = true;
        }
        else
        {
            HxtendAitrolSystemPanel aitrolPanel = aitrol.GetComponent<HxtendAitrolSystemPanel>();
            if (aitrolPanel != null)
                aitrolPanel.SetOwner(api);
        }

        RemoveExtraDuplicates(scene, "Monitor_One", monitorOne);
        RemoveExtraDuplicates(scene, "Monitor_Two", monitorTwo);
        RemoveExtraDuplicates(scene, "AITROL_System", aitrol);

        ParentAndPlace(monitorOne, worldRoot, FindObjectInScene(scene, "MonitorOneDualSlot"), camera, -0.52f, -0.02f, 2.85f, 0.48f, createdMonitorOne);
        ParentAndPlace(monitorTwo, worldRoot, FindObjectInScene(scene, "MonitorTwoDualSlot"), camera, 0.52f, -0.02f, 2.85f, 0.48f, createdMonitorTwo);
        ParentAndPlace(aitrol, worldRoot, null, camera, 1.08f, -0.02f, 2.92f, 0.36f, createdAitrol);

        monitorOne.SetActive(false);
        monitorTwo.SetActive(false);
        aitrol.SetActive(false);

        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(monitorOne);
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(monitorTwo);
        HxtendXrealRuntimeInteractionFix.HardenRuntimeManipulable(aitrol);

        LinkApi(api, monitorOne, monitorTwo, aitrol);
        EditorUtility.SetDirty(monitorOne);
        EditorUtility.SetDirty(monitorTwo);
        EditorUtility.SetDirty(aitrol);
        if (api != null)
            EditorUtility.SetDirty(api);
    }

    private static void MaterializeEyeMaxPanel(Scene scene)
    {
        GameObject menuBar = FindObjectInScene(scene, "HxtendMenuBar");
        if (menuBar == null)
            return;

        HxtendProcessorHandMenu processorMenu = menuBar.GetComponent<HxtendProcessorHandMenu>();
        if (processorMenu == null)
            processorMenu = menuBar.AddComponent<HxtendProcessorHandMenu>();

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EyeMacPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[HxtendRuntimeHierarchyMaterializer] EyeMac prefab not found at " + EyeMacPrefabPath);
            return;
        }

        GameObject panel = FindChildRecursive(menuBar.transform, "EyeMaxProcessorPanel");
        if (panel == null)
        {
            panel = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (panel == null)
                return;

            panel.name = "EyeMaxProcessorPanel";
            panel.transform.SetParent(menuBar.transform, false);
        }

        panel.transform.localPosition = new Vector3(0f, -318f, -8f);
        panel.transform.localRotation = Quaternion.identity;
        panel.transform.localScale = Vector3.one * 78f;
        panel.SetActive(false);

        LED panelLed = panel.GetComponent<LED>();
        if (panelLed != null)
        {
            SerializedObject ledSerialized = new SerializedObject(panelLed);
            SetBool(ledSerialized, "useRemoteControlApi", true);
            SetBool(ledSerialized, "forceRemoteControlOnly", true);
            SetFloat(ledSerialized, "processorActionDebounceSeconds", 0.75f);
            ledSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panelLed);
        }

        SerializedObject menuSerialized = new SerializedObject(processorMenu);
        SetObject(menuSerialized, "eyeMacPanelPrefab", prefab);
        SetBool(menuSerialized, "allowRuntimeProcessorPanelFallback", false);
        menuSerialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(processorMenu);
        EditorUtility.SetDirty(panel);
    }

    private static void ParentAndPlace(GameObject target, Transform parent, GameObject slot, Camera camera, float x, float y, float z, float scale, bool setInitialPose)
    {
        if (target == null)
            return;

        target.transform.SetParent(parent, true);

        if (!setInitialPose)
            return;

        if (slot != null)
        {
            target.transform.position = slot.transform.position;
            target.transform.rotation = slot.transform.rotation;
            target.transform.localScale = Vector3.one * scale;
            return;
        }

        if (camera != null)
        {
            target.transform.position = CameraRelativePosition(camera.transform, x, y, z);
            target.transform.rotation = RotationFacingCamera(camera.transform, target.transform.position);
        }

        target.transform.localScale = Vector3.one * scale;
    }

    private static void LinkApi(jc_api api, GameObject monitorOne, GameObject monitorTwo, GameObject aitrol)
    {
        if (api == null)
            return;

        SerializedObject serialized = new SerializedObject(api);
        SetObject(serialized, "monitorOne", monitorOne);
        SetObject(serialized, "monitorTwo", monitorTwo);
        SetObject(serialized, "aitrolSystem", aitrol);
        SetBool(serialized, "autoActivateExperienceOnStart", true);
        SetFloat(serialized, "runtimeActivationDelaySeconds", 0.18f);
        SetInt(serialized, "runtimeActivationWarmupFrames", 2);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Camera FindRuntimeCamera(Scene scene)
    {
        Camera[] cameras = Resources.FindObjectsOfTypeAll<Camera>();
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i];
            if (camera != null && camera.gameObject.scene == scene && camera.CompareTag("MainCamera"))
                return camera;
        }

        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i];
            if (camera != null && camera.gameObject.scene == scene)
                return camera;
        }

        return null;
    }

    private static Transform EnsureWorldRoot(Scene scene)
    {
        GameObject existing = FindObjectInScene(scene, "HxtendRuntimeWorldRoot");
        if (existing != null)
            return existing.transform;

        GameObject root = new GameObject("HxtendRuntimeWorldRoot");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        return root.transform;
    }

    private static void RemoveExtraDuplicates(Scene scene, string objectName, GameObject keep)
    {
        List<GameObject> matches = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            CollectObjectsNamed(root.transform, objectName, matches);

        for (int i = 0; i < matches.Count; i++)
        {
            if (matches[i] != null && matches[i] != keep)
                Object.DestroyImmediate(matches[i]);
        }
    }

    private static GameObject FindObjectInScene(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            GameObject found = FindChildRecursive(root.transform, objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static GameObject FindChildRecursive(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root.gameObject;

        for (int i = 0; i < root.childCount; i++)
        {
            GameObject found = FindChildRecursive(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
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

    private static Vector3 CameraRelativePosition(Transform camera, float x, float y, float z)
    {
        Vector3 forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        return camera.position + right * x + Vector3.up * y + forward * z;
    }

    private static Quaternion RotationFacingCamera(Transform camera, Vector3 position)
    {
        Vector3 direction = position - camera.position;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction.normalized, Vector3.up) : camera.rotation;
    }

    private static void SetObject(SerializedObject serialized, string propertyName, Object value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.objectReferenceValue = value;
    }

    private static void SetBool(SerializedObject serialized, string propertyName, bool value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.boolValue = value;
    }

    private static void SetFloat(SerializedObject serialized, string propertyName, float value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.floatValue = value;
    }

    private static void SetInt(SerializedObject serialized, string propertyName, int value)
    {
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property != null)
            property.intValue = value;
    }
}
