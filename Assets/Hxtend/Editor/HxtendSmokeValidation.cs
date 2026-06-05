using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Recognissimo.Components;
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
        VoiceControl voiceControl = FindInScene<VoiceControl>(scene);
        Require(voiceControl != null, "Runtime scene is missing Recognissimo VoiceControl.");
        Require(!voiceControl.AutoStart, "VoiceControl AutoStart must stay disabled; Hxtend creates a clean runtime recognizer like calibration.");
        Require(!voiceControl.AsapMode, "VoiceControl ASAP mode must stay disabled.");
        Require(voiceControl.LanguageModelProvider != null, "VoiceControl has no language model provider.");
        Require(voiceControl.SpeechSource != null, "VoiceControl has no speech source.");
        Require(voiceControl.Commands != null && voiceControl.Commands.Count > 0, "VoiceControl has no commands.");
        int emptyHandlerCount = 0;
        for (int i = 0; i < voiceControl.Commands.Count; i++)
        {
            if (voiceControl.Commands[i].onSpoken != null &&
                voiceControl.Commands[i].onSpoken.GetPersistentEventCount() > 0)
            {
                continue;
            }

            emptyHandlerCount++;
        }

        Require(emptyHandlerCount == 0, "VoiceControl has commands without persistent OnSpoken handlers: " + emptyHandlerCount);

        StreamingAssetsLanguageModelProvider provider = voiceControl.LanguageModelProvider as StreamingAssetsLanguageModelProvider;
        Require(provider != null, "VoiceControl must use StreamingAssetsLanguageModelProvider.");
        Require(provider.languageModels != null && provider.languageModels.Count >= 7, "Language model provider is missing language model entries.");

        for (int i = 0; i < provider.languageModels.Count; i++)
        {
            string modelPath = provider.languageModels[i].path;
            Require(!string.IsNullOrWhiteSpace(modelPath), "Language model entry has an empty path.");
            Require(Directory.Exists(Path.Combine(Application.streamingAssetsPath, modelPath)),
                "Missing StreamingAssets language model folder: " + modelPath);
        }

        HashSet<string> phrases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < voiceControl.Commands.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(voiceControl.Commands[i].phrase))
                phrases.Add(voiceControl.Commands[i].phrase.Trim());
        }

        Require(ContainsPhraseAlternative(phrases, "monitor one"), "VoiceControl is missing 'monitor one'.");
        Require(ContainsPhraseAlternative(phrases, "monitor two"), "VoiceControl is missing 'monitor two'.");
        Require(ContainsPhraseAlternative(phrases, "follow me all monitors"), "VoiceControl is missing 'follow me all monitors'.");
        Require(ContainsPhraseAlternative(phrases, "show voice commands"), "VoiceControl is missing 'show voice commands'.");
        Require(ContainsPhraseAlternative(phrases, "stream"), "VoiceControl is missing 'stream'.");
        Require(ContainsPhraseAlternative(phrases, "record"), "VoiceControl is missing 'record'.");
        Require(ContainsPhraseAlternative(phrases, "stop stream"), "VoiceControl is missing 'stop stream'.");
        Require(ContainsPhraseAlternative(phrases, "55 inch"), "VoiceControl is missing '55 inch'.");
        Require(ContainsPhraseAlternative(phrases, "120 inch"), "VoiceControl is missing '120 inch'.");
        Require(ContainsPhraseAlternative(phrases, "white balance"), "VoiceControl is missing 'white balance'.");
        Require(ContainsPhraseAlternative(phrases, "power on"), "VoiceControl is missing 'power on'.");
        Require(ContainsPhraseAlternative(phrases, "power off"), "VoiceControl is missing 'power off'.");
    }

    private static bool ContainsPhraseAlternative(HashSet<string> phrases, string alternative)
    {
        foreach (string phrase in phrases)
        {
            if (string.Equals(phrase, alternative, StringComparison.OrdinalIgnoreCase))
                return true;

            string[] alternatives = phrase.Split('|');
            for (int i = 0; i < alternatives.Length; i++)
            {
                if (string.Equals(alternatives[i].Trim(), alternative, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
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
