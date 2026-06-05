using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HxtendSceneDiagnostics
{
    private const string ExperienceScene = "Assets/Hxtend/HxtendXR_Experience.unity";

    public static void ListRoots()
    {
        var scene = EditorSceneManager.OpenScene(ExperienceScene, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Debug.Log("[HxtendSceneDiagnostics] ROOT " + root.name + " active=" + root.activeSelf + " children=" + root.transform.childCount);
        }

        EditorApplication.Exit(0);
    }

    public static void CreateWithoutRoots()
    {
        string output = GetArgument("-outputScene", "Assets/Hxtend/HxtendXR_Diagnostic.unity");
        string removeCsv = GetArgument("-removeRoots", string.Empty);
        HashSet<string> remove = new HashSet<string>(removeCsv.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));

        var scene = EditorSceneManager.OpenScene(ExperienceScene, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (remove.Contains(root.name))
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
        EditorSceneManager.SaveScene(scene, output);
        AssetDatabase.SaveAssets();
        Debug.Log("[HxtendSceneDiagnostics] Saved diagnostic scene " + output);
        EditorApplication.Exit(0);
    }

    public static void CreateRuntimePanelIsolationScenes()
    {
        string outputDir = GetArgument("-outputDir", "Assets/Hxtend/Diagnostics");
        string[] panelRoots =
        {
            "HxtendMenuBar",
            "ProcessorPalmHandMenu",
            "HxtendRecognissimoVoiceCommands",
            "HxtendLEDController",
            "HxtendXrealPovStreamController"
        };

        Directory.CreateDirectory(outputDir);

        for (int i = 0; i < panelRoots.Length; i++)
        {
            var scene = EditorSceneManager.OpenScene(ExperienceScene, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                bool isPanelRoot = Array.IndexOf(panelRoots, root.name) >= 0;
                if (isPanelRoot && root.name != panelRoots[i])
                    UnityEngine.Object.DestroyImmediate(root);
            }

            string safeName = panelRoots[i].Replace("Hxtend", string.Empty);
            string output = Path.Combine(outputDir, "HxtendXR_Isolate_" + safeName + ".unity");
            EditorSceneManager.SaveScene(scene, output);
            Debug.Log("[HxtendSceneDiagnostics] Saved isolation scene " + output);
        }

        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    private static string GetArgument(string name, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }

        return fallback;
    }
}
