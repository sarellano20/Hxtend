using MixedReality.Toolkit;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public static class EyeMacMrtk3PrefabUpgrader
{
    private static readonly string[] PrefabPaths =
    {
        "Assets/Hxtend/EyeMac.prefab",
        "Assets/Resources/EyeMac.prefab"
    };

    [MenuItem("Hxtend/Upgrade EyeMac MRTK3 Buttons")]
    public static void UpgradePrefab()
    {
        bool anyChanged = false;
        for (int i = 0; i < PrefabPaths.Length; i++)
            anyChanged |= UpgradePrefabAtPath(PrefabPaths[i]);

        if (anyChanged)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }

    private static bool UpgradePrefabAtPath(string prefabPath)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
        if (prefabRoot == null)
            return false;

        bool changed = false;
        try
        {
            LED led = prefabRoot.GetComponent<LED>();
            if (led == null)
            {
                led = prefabRoot.AddComponent<LED>();
                changed = true;
            }

            List<StatefulInteractable> buttons = new List<StatefulInteractable>();
            Transform[] children = prefabRoot.GetComponentsInChildren<Transform>(true);
            for (int childIndex = 0; childIndex < children.Length; childIndex++)
            {
                Transform child = children[childIndex];
                if (child == null || !child.name.StartsWith("PressableButtonHoloLens2Circular_48x48"))
                    continue;

                StatefulInteractable interactable;
                changed |= UpgradeButtonRoot(child.gameObject, out interactable);
                if (interactable != null)
                    buttons.Add(interactable);
            }

            changed |= BindEyeMacButtonActions(buttons, led);

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        return changed;
    }

    private static bool UpgradeButtonRoot(GameObject buttonRoot, out StatefulInteractable interactable)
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

        interactable = buttonRoot.GetComponent<StatefulInteractable>();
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

    private static bool BindEyeMacButtonActions(List<StatefulInteractable> buttons, LED led)
    {
        if (buttons == null || buttons.Count < 7 || led == null)
            return false;

        buttons.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
        StatefulInteractable power = buttons[0];

        List<StatefulInteractable> controls = new List<StatefulInteractable>();
        for (int i = 1; i < buttons.Count; i++)
            controls.Add(buttons[i]);

        controls.Sort((a, b) =>
        {
            int row = b.transform.localPosition.y.CompareTo(a.transform.localPosition.y);
            return row != 0 ? row : a.transform.localPosition.x.CompareTo(b.transform.localPosition.x);
        });

        bool changed = false;
        changed |= BindAction(power, led.OnClick_PowerOn_Toggle);
        changed |= BindAction(controls[0], led.OnClick_WhiteBalance);
        changed |= BindAction(controls[1], led.OnClick_Frame);
        changed |= BindAction(controls[2], led.OnClick_InOut);
        changed |= BindAction(controls[3], led.OnClick_LED_Principal);
        changed |= BindAction(controls[4], led.OnClick_LED_Menos);
        changed |= BindAction(controls[5], led.OnClick_LED_Mas);
        return changed;
    }

    private static bool BindAction(StatefulInteractable interactable, UnityAction action)
    {
        if (interactable == null || action == null)
            return false;

        bool changed = ResetPersistentListeners(interactable.OnClicked);
        UnityEventTools.AddPersistentListener(interactable.OnClicked, action);
        changed = true;

        Button button = interactable.GetComponent<Button>();
        if (button != null)
        {
            ResetPersistentListeners(button.onClick);
            UnityEventTools.AddPersistentListener(button.onClick, action);
            changed = true;
        }

        EditorUtility.SetDirty(interactable);
        return changed;
    }

    private static bool ResetPersistentListeners(UnityEvent unityEvent)
    {
        if (unityEvent == null)
            return false;

        bool hadListeners = unityEvent.GetPersistentEventCount() > 0;
        for (int i = unityEvent.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(unityEvent, i);

        return hadListeners;
    }
}
