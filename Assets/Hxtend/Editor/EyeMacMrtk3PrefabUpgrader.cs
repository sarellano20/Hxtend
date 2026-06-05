using MixedReality.Toolkit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class EyeMacMrtk3PrefabUpgrader
{
    private const string PrefabPath = "Assets/Hxtend/EyeMac.prefab";

    [MenuItem("Hxtend/Upgrade EyeMac MRTK3 Buttons")]
    public static void UpgradePrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (prefabRoot == null)
            return;

        try
        {
            bool changed = false;
            Transform[] children = prefabRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child == null || !child.name.StartsWith("PressableButtonHoloLens2Circular_48x48"))
                    continue;

                changed |= UpgradeButtonRoot(child.gameObject);
            }

            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static bool UpgradeButtonRoot(GameObject buttonRoot)
    {
        bool changed = false;

        int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(buttonRoot);
        changed |= removed > 0;

        MonoBehaviour[] behaviours = buttonRoot.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] == null)
                continue;

            if (behaviours[i] is StatefulInteractable || behaviours[i] is Button)
                continue;

            if (behaviours[i].enabled)
            {
                behaviours[i].enabled = false;
                changed = true;
            }
        }

        StatefulInteractable interactable = buttonRoot.GetComponent<StatefulInteractable>();
        if (interactable == null)
        {
            interactable = buttonRoot.AddComponent<StatefulInteractable>();
            changed = true;
        }

        if (!interactable.enabled)
        {
            interactable.enabled = true;
            changed = true;
        }

        BoxCollider collider = buttonRoot.GetComponent<BoxCollider>();
        if (collider == null)
        {
            collider = buttonRoot.AddComponent<BoxCollider>();
            changed = true;
        }

        if (!collider.enabled || collider.isTrigger)
        {
            collider.enabled = true;
            collider.isTrigger = false;
            changed = true;
        }

        interactable.colliders.Clear();
        interactable.colliders.Add(collider);

        Renderer[] renderers = buttonRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].enabled)
            {
                renderers[i].enabled = false;
                changed = true;
            }
        }

        Graphic[] graphics = buttonRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i].raycastTarget || graphics[i].color.a > 0f)
            {
                Color color = graphics[i].color;
                color.a = 0f;
                graphics[i].color = color;
                graphics[i].raycastTarget = false;
                changed = true;
            }
        }

        if (changed)
            EditorUtility.SetDirty(buttonRoot);

        return changed;
    }
}
