using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class HxtendSmokeValidation
{
    private const string BootstrapScene = "Assets/Hxtend/HxtendBootstrap.unity";
    private const string FlowScene = "Assets/Hxtend/HxtendXR_Flow.unity";
    private const string RuntimeScene = "Assets/Hxtend/HxtendXR_Runtime.unity";

    [MenuItem("Hxtend/Validation/Run Smoke Validation")]
    public static void RunAll()
    {
        bool passed = true;

        try
        {
            ValidateBuildScenes();
            ValidateFlowScene();
            ValidateRuntimeScene();
            ValidateSingleStepTutorial();
            Debug.Log("[HxtendSmokeValidation] PASS: Hxtend scenes, voice commands, and single-step tutorial validated.");
        }
        catch (Exception exception)
        {
            passed = false;
            Debug.LogError("[HxtendSmokeValidation] FAIL: " + exception);
        }
        finally
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(passed ? 0 : 1);
        }
    }

    private static void ValidateBuildScenes()
    {
        HashSet<string> enabledScenes = new HashSet<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled)
                enabledScenes.Add(scene.path);
        }

        Require(enabledScenes.Contains(BootstrapScene), "Bootstrap scene is not enabled in Build Settings.");
        Require(enabledScenes.Contains(FlowScene), "Flow scene is not enabled in Build Settings.");
        Require(enabledScenes.Contains(RuntimeScene), "Runtime scene is not enabled in Build Settings.");
    }

    private static void ValidateFlowScene()
    {
        Scene scene = EditorSceneManager.OpenScene(FlowScene, OpenSceneMode.Single);
        UserProfileSelectorMRTK3 profileSelector = FindInScene<UserProfileSelectorMRTK3>(scene);
        Require(FindInScene<HxtendLanguageManager>(scene) != null, "Flow scene is missing HxtendLanguageManager.");
        Require(profileSelector != null, "Flow scene is missing UserProfileSelectorMRTK3.");
        Require(FindInScene<HxtendHandTrackingTutorial>(scene) != null ||
                typeof(UserProfileSelectorMRTK3).GetMethod("EnsureHandTrackingTutorial", BindingFlags.Instance | BindingFlags.NonPublic) != null,
            "Flow tutorial setup is invalid. The profile selector must be able to create HxtendHandTrackingTutorial dynamically.");
        Require(FindInScene<Camera>(scene) != null, "Flow scene is missing a camera.");
        Require(FindInScene<EventSystem>(scene) != null, "Flow scene is missing an EventSystem.");
    }

    private static void ValidateRuntimeScene()
    {
        Scene scene = EditorSceneManager.OpenScene(RuntimeScene, OpenSceneMode.Single);
        Require(FindInScene<jc_api>(scene) != null, "Runtime scene is missing jc_api.");
        Require(FindInScene<HxtendVoiceCommandController>(scene) != null, "Runtime scene is missing HxtendVoiceCommandController.");
        Require(FindInScene<HxtendXrealUltra2FovAdapter>(scene) != null ||
                typeof(HxtendXrealUltra2FovAdapter).GetMethod("Bootstrap", BindingFlags.Static | BindingFlags.NonPublic) != null,
            "Runtime scene has no HxtendXrealUltra2FovAdapter and no runtime bootstrap path.");
        ValidateRuntimeVoiceCommands(scene);
        Require(FindInScene<Camera>(scene) != null, "Runtime scene is missing a camera.");
        Require(FindInScene<EventSystem>(scene) != null, "Runtime scene is missing an EventSystem.");
    }

    private static void ValidateRuntimeVoiceCommands(Scene scene)
    {
        HxtendVoiceCommandController controller = FindInScene<HxtendVoiceCommandController>(scene);
        Require(controller != null, "Runtime scene is missing HxtendVoiceCommandController.");

        string[] requiredMethods =
        {
            "SelectMonitorOne", "SelectMonitorTwo", "MoveUp", "MoveDown", "MoveLeft", "MoveRight",
            "MoveForward", "MoveBackward", "ZoomIn", "ZoomOut", "FollowMe", "FollowMeAllMonitors",
            "StopFollowMe", "StopFollowMeAllMonitors", "ShowVoiceCommands", "CloseVoiceCommands",
            "Stream", "Record", "StopStream", "SetSelectedMonitor43Inches", "SetSelectedMonitor50Inches",
            "SetSelectedMonitor80Inches", "SetSelectedMonitor150Inches", "ProcessorWhiteBalance",
            "ProcessorPowerOn", "ProcessorPowerOff"
        };

        for (int i = 0; i < requiredMethods.Length; i++)
            Require(typeof(HxtendVoiceCommandController).GetMethod(requiredMethods[i], BindingFlags.Instance | BindingFlags.Public) != null,
                "Command facade is missing method: " + requiredMethods[i]);
    }

    private static void ValidateSingleStepTutorial()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = Vector3.zero;
        cameraObject.transform.rotation = Quaternion.identity;
        cameraObject.AddComponent<Camera>();

        GameObject tutorialObject = new GameObject("HxtendTutorialUnderTest");
        HxtendHandTrackingTutorial tutorial = tutorialObject.AddComponent<HxtendHandTrackingTutorial>();
        Require(tutorial != null, "Tutorial component could not be created.");
        Require(typeof(HxtendHandTrackingTutorial).GetMethod("RunTutorial", BindingFlags.Instance | BindingFlags.Public) != null,
            "Tutorial has no public RunTutorial coroutine.");
        Require(typeof(HxtendHandTrackingTutorial).GetMethod("CreateTapTarget", BindingFlags.Instance | BindingFlags.NonPublic) == null,
            "Old air-tap cube tutorial code is still present.");
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }

        return null;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
