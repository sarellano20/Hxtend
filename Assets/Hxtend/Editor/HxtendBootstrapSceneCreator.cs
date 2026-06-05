using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HxtendBootstrapSceneCreator
{
    private const string ScenePath = "Assets/Hxtend/HxtendBootstrap.unity";

    [MenuItem("Hxtend/Create Bootstrap Scene")]
    public static void CreateBootstrapScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject cameraObject = new GameObject("Main Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);

        GameObject loader = new GameObject("Hxtend Bootstrap Loader");
        loader.AddComponent<HxtendBootstrapLoader>();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HxtendBootstrapSceneCreator] Bootstrap scene saved to " + ScenePath);
    }
}
