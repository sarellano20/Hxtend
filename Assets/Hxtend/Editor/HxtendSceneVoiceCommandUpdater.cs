using System.Reflection;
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

        HxtendXrealPovStreamController pov = Object.FindObjectOfType<HxtendXrealPovStreamController>(true);
        if (pov == null)
        {
            GameObject go = new GameObject("HxtendXrealPovStreamController");
            pov = go.AddComponent<HxtendXrealPovStreamController>();
        }

        HxtendVoiceCommandController controller = Object.FindObjectOfType<HxtendVoiceCommandController>(true);
        if (controller != null)
        {
            SetPrivate(controller, "povStreamController", pov);

            MethodInfo configure = typeof(HxtendVoiceCommandController).GetMethod("ConfigureInspectorCommands", BindingFlags.Instance | BindingFlags.NonPublic);
            configure?.Invoke(controller, null);
            EditorUtility.SetDirty(controller);
        }

        UserProfileSelectorMRTK3 selector = Object.FindObjectOfType<UserProfileSelectorMRTK3>(true);
        if (selector != null)
        {
            MethodInfo ensurePortuguese = typeof(UserProfileSelectorMRTK3).GetMethod("EnsurePortugueseLanguageButton", BindingFlags.Instance | BindingFlags.NonPublic);
            ensurePortuguese?.Invoke(selector, null);
            EditorUtility.SetDirty(selector);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    private static void SetPrivate(Object target, string fieldName, object value)
    {
        if (target == null)
            return;

        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        field?.SetValue(target, value);
    }
}
