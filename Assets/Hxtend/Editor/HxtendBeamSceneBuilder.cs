using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class HxtendBeamSceneBuilder
{
    private const string ScenePath = "Assets/Hxtend/HxtendXR_Beam.unity";

    [MenuItem("Hxtend/Beam/Create Beam Stream Scene")]
    public static void CreateBeamScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Camera camera = CreateCamera();
        CreateEventSystem();

        GameObject controller = new GameObject("Hxtend Beam Stream Controller");
        HxtendBeamStreamScene beamScene = controller.AddComponent<HxtendBeamStreamScene>();
        SerializedObject serialized = new SerializedObject(beamScene);
        serialized.FindProperty("targetCamera").objectReferenceValue = camera;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HxtendBeamSceneBuilder] Beam scene saved to " + ScenePath);
    }

    private static Camera CreateCamera()
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 1.45f, -2.3f);
        cameraObject.transform.rotation = Quaternion.identity;

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(0, 0, 0, 255);
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 60f;
        camera.fieldOfView = 52f;
        cameraObject.AddComponent<AudioListener>();
        return camera;
    }

    private static void CreateEventSystem()
    {
        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        XRUIInputModule module = eventSystemObject.AddComponent<XRUIInputModule>();
        module.enableXRInput = true;
        module.enableMouseInput = true;
        module.enableTouchInput = true;
        module.trackedDeviceDragThresholdMultiplier = 1f;
    }
}
