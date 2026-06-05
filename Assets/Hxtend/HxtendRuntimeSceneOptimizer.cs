using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HxtendRuntimeSceneOptimizer : MonoBehaviour
{
    private const string RunnerName = "HxtendRuntimeSceneOptimizer";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureRunner();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsRuntimeScene(scene))
            EnsureRunner().StartCoroutine(OptimizeAfterSceneLoad());
    }

    private static HxtendRuntimeSceneOptimizer EnsureRunner()
    {
        HxtendRuntimeSceneOptimizer existing = FindObjectOfType<HxtendRuntimeSceneOptimizer>();
        if (existing != null)
            return existing;

        GameObject runner = new GameObject(RunnerName);
        DontDestroyOnLoad(runner);
        return runner.AddComponent<HxtendRuntimeSceneOptimizer>();
    }

    private static bool IsRuntimeScene(Scene scene)
    {
        return scene.IsValid() && scene.isLoaded && scene.name.IndexOf("Runtime", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static IEnumerator OptimizeAfterSceneLoad()
    {
        yield return null;

        CollapseDuplicateProcessorPanels();
        DisableInactiveCanvasesNamed("EyeMaxProcessorPanel");

        yield return null;
        yield return Resources.UnloadUnusedAssets();
    }

    private static void CollapseDuplicateProcessorPanels()
    {
        GameObject[] panels = FindObjectsByName("EyeMaxProcessorPanel");
        for (int i = 0; i < panels.Length; i++)
        {
            GameObject panel = panels[i];
            if (panel == null)
                continue;

            if (!panel.activeInHierarchy)
            {
                Destroy(panel);
                continue;
            }

            panel.SetActive(false);
        }
    }

    private static void DisableInactiveCanvasesNamed(string objectName)
    {
        GameObject[] objects = FindObjectsByName(objectName);
        for (int i = 0; i < objects.Length; i++)
        {
            GameObject target = objects[i];
            if (target == null || target.activeInHierarchy)
                continue;

            Canvas[] canvases = target.GetComponentsInChildren<Canvas>(true);
            for (int c = 0; c < canvases.Length; c++)
            {
                if (canvases[c] != null)
                    canvases[c].enabled = false;
            }
        }
    }

    private static GameObject[] FindObjectsByName(string objectName)
    {
        System.Collections.Generic.List<GameObject> results = new System.Collections.Generic.List<GameObject>();

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
                CollectByName(roots[r].transform, objectName, results);
        }

        return results.ToArray();
    }

    private static void CollectByName(Transform root, string objectName, System.Collections.Generic.List<GameObject> results)
    {
        if (root == null)
            return;

        if (root.name == objectName)
            results.Add(root.gameObject);

        for (int i = 0; i < root.childCount; i++)
            CollectByName(root.GetChild(i), objectName, results);
    }
}
