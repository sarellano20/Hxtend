using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HxtendSceneVoiceCommandUpdater
{
    [MenuItem("Hxtend/Update Voice Commands In Scene")]
    public static void UpdateVoiceCommandsInScene()
    {
        UpdateScene("Assets/Hxtend/HxtendXR_Runtime.unity");
        UpdateScene("Assets/Hxtend/HxtendXR_Flow.unity");
    }

    private static void UpdateScene(string scenePath)
    {
        if (!System.IO.File.Exists(scenePath))
            return;

        EditorSceneManager.OpenScene(scenePath);

        HxtendVoiceCommandController controller = Object.FindObjectOfType<HxtendVoiceCommandController>(true);
        if (controller != null)
        {
            EditorUtility.SetDirty(controller);
        }

        UserProfileSelectorMRTK3 selector = Object.FindObjectOfType<UserProfileSelectorMRTK3>(true);
        if (selector != null)
        {
            EditorUtility.SetDirty(selector);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

}
