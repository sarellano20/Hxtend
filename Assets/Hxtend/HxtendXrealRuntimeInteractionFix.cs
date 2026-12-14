using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Keeps the generated Hxtend runtime objects visible to XREAL/MRTK3 rays after
/// WebView and menu elements are created dynamically.
/// </summary>
[DefaultExecutionOrder(7000)]
public sealed class HxtendXrealRuntimeInteractionFix : MonoBehaviour
{
    private const float StartupRepairSeconds = 35f;
    private const float StartupRepairInterval = 2.5f;
    private const float SteadyRepairInterval = 8f;
    private const int RuntimeInteractionLayer = 0;
    private static HxtendXrealRuntimeInteractionFix instance;

    private float createdAt;
    private float nextRepairAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject root = new GameObject("HxtendXrealRuntimeInteractionFix");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<HxtendXrealRuntimeInteractionFix>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        createdAt = Time.realtimeSinceStartup;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        nextRepairAt = 0f;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        nextRepairAt = 0f;
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup < nextRepairAt)
            return;

        RepairAll();

        bool inStartupWindow = Time.realtimeSinceStartup - createdAt < StartupRepairSeconds;
        nextRepairAt = Time.realtimeSinceStartup + (inStartupWindow ? StartupRepairInterval : SteadyRepairInterval);
    }

    public static void RepairAll()
    {
        RepairInteractors();
        RepairManipulables();
        RepairStatefulButtons();
    }

    private static void RepairInteractors()
    {
        XRBaseInteractor[] interactors = FindObjectsOfType<XRBaseInteractor>(true);
        for (int i = 0; i < interactors.Length; i++)
        {
            XRBaseInteractor interactor = interactors[i];
            if (interactor == null)
                continue;

            interactor.interactionLayers = -1;

            XRRayInteractor ray = interactor as XRRayInteractor;
            if (ray == null)
                continue;

            ray.raycastMask = Physics.DefaultRaycastLayers;
            ray.raycastTriggerInteraction = QueryTriggerInteraction.Collide;
            ray.raycastSnapVolumeInteraction = XRRayInteractor.QuerySnapVolumeInteraction.Collide;
            ray.hitClosestOnly = false;
            ray.maxRaycastDistance = Mathf.Max(ray.maxRaycastDistance, 10f);
            ray.enableUIInteraction = true;
        }
    }

    private static void RepairManipulables()
    {
        ObjectManipulator[] manipulators = FindObjectsOfType<ObjectManipulator>(true);
        for (int i = 0; i < manipulators.Length; i++)
        {
            ObjectManipulator manipulator = manipulators[i];
            if (manipulator == null || !IsRuntimeManipulable(manipulator.transform))
                continue;

            HardenRuntimeManipulable(manipulator);
        }
    }

    public static void HardenRuntimeManipulable(GameObject target)
    {
        if (target == null)
            return;

        ObjectManipulator manipulator = target.GetComponent<ObjectManipulator>();
        if (manipulator == null)
            manipulator = target.AddComponent<ObjectManipulator>();

        HardenRuntimeManipulable(manipulator);
    }

    public static void HardenRuntimeManipulable(ObjectManipulator manipulator)
    {
        if (manipulator == null)
            return;

        ConfigureManipulationComponents(manipulator);
        EnsureManipulationSurfaces(manipulator);

        bool changed = false;
        Collider[] colliders = manipulator.GetComponentsInChildren<Collider>(true);
        for (int c = 0; c < colliders.Length; c++)
        {
            Collider collider = colliders[c];
            if (!ShouldAttachToManipulator(manipulator, collider))
                continue;

            collider.enabled = true;
            collider.isTrigger = false;
            collider.gameObject.layer = RuntimeInteractionLayer;

            if (!manipulator.colliders.Contains(collider))
            {
                manipulator.colliders.Add(collider);
                changed = true;
            }
        }

        if (changed && manipulator.isActiveAndEnabled)
            RefreshRegistration(manipulator);
    }

    private static void RepairStatefulButtons()
    {
        StatefulInteractable[] interactables = FindObjectsOfType<StatefulInteractable>(true);
        for (int i = 0; i < interactables.Length; i++)
        {
            StatefulInteractable interactable = interactables[i];
            if (interactable == null || interactable is ObjectManipulator)
                continue;

            if (!IsHxtendButtonOrControl(interactable.transform))
                continue;

            bool changed = false;
            interactable.interactionLayers = -1;
            interactable.SelectThreshold = 0.55f;
            interactable.DeselectThreshold = 0.08f;
            interactable.TriggerOnRelease = false;
            SetMemberIfExists(interactable, "SelectRequiresHover", false);

            Collider[] colliders = interactable.GetComponents<Collider>();
            for (int c = 0; c < colliders.Length; c++)
            {
                Collider collider = colliders[c];
                if (collider == null || collider.isTrigger)
                    continue;

                collider.enabled = true;
                if (!interactable.colliders.Contains(collider))
                {
                    interactable.colliders.Add(collider);
                    changed = true;
                }
            }

            if (changed && interactable.isActiveAndEnabled)
                RefreshRegistration(interactable);
        }
    }

    private static bool IsRuntimeManipulable(Transform transform)
    {
        if (transform == null)
            return false;

        string name = transform.name;
        return name == "Monitor_One" ||
               name == "Monitor_Two" ||
               name == "Monitor_Three" ||
               name == "Monitor_Four" ||
               name == "Monitor_Five" ||
               name == "Monitor_Six" ||
               name == "Monitor_Seven" ||
               name == "Monitor_Eight" ||
               name == "Monitor_Nine" ||
               name == "Monitor_Ten" ||
               name == "AITROL_System" ||
               name == "HxtendMenuBar";
    }

    private static bool IsHxtendButtonOrControl(Transform transform)
    {
        while (transform != null)
        {
            string name = transform.name;
            if (name == "HxtendMenuBar" ||
                name == "AITROL_System" ||
                name == "Monitor_One" ||
                name == "Monitor_Two" ||
                name == "Monitor_Three" ||
                name == "Monitor_Four" ||
                name == "Monitor_Five" ||
                name == "Monitor_Six" ||
                name == "Monitor_Seven" ||
                name == "Monitor_Eight" ||
                name == "Monitor_Nine" ||
                name == "Monitor_Ten" ||
                name == "EyeMac" ||
                name == "EyeMaxProcessorPanel" ||
                name == "ProcessorHandMenu")
            {
                return true;
            }

            transform = transform.parent;
        }

        return false;
    }

    private static bool ShouldAttachToManipulator(ObjectManipulator manipulator, Collider collider)
    {
        if (manipulator == null || collider == null || collider.isTrigger)
            return false;

        if (collider.transform == manipulator.transform)
            return true;

        string colliderName = collider.name;
        if (colliderName == "MonitorTitleDragTarget" ||
            colliderName == "MenuBarGrabHandle" ||
            colliderName.StartsWith("HxtendManipulation", StringComparison.Ordinal))
        {
            return true;
        }

        if (manipulator.name == "HxtendMenuBar")
            return false;

        StatefulInteractable childInteractable = collider.GetComponent<StatefulInteractable>();
        if (childInteractable != null && childInteractable != manipulator)
            return false;

        return false;
    }

    private static void ConfigureManipulationComponents(ObjectManipulator manipulator)
    {
        manipulator.gameObject.layer = RuntimeInteractionLayer;
        manipulator.interactionLayers = -1;
        manipulator.AllowedInteractionTypes = InteractionFlags.Near | InteractionFlags.Ray | InteractionFlags.Gaze | InteractionFlags.Generic;
        manipulator.SelectThreshold = 0.42f;
        manipulator.DeselectThreshold = 0.05f;
        manipulator.TriggerOnRelease = false;
        SetMemberIfExists(manipulator, "SelectRequiresHover", false);
        SetMemberIfExists(manipulator, "AllowedManipulations", 1);
        SetMemberIfExists(manipulator, "allowedManipulations", 1);
        SetMemberIfExists(manipulator, "allowedInteractionTypes", -1);
        SetMemberIfExists(manipulator, "hostTransform", manipulator.transform);
        SetMemberIfExists(manipulator, "moveLerpTime", 0.001f);
        SetMemberIfExists(manipulator, "rotateLerpTime", 0.001f);
        SetMemberIfExists(manipulator, "scaleLerpTime", 0.001f);
        ClearDisabledInteractorTypes(manipulator);

        Rigidbody body = manipulator.GetComponent<Rigidbody>();
        if (body == null)
            body = manipulator.gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.interpolation = RigidbodyInterpolation.None;

        if (manipulator.GetComponent<ConstraintManager>() == null)
            manipulator.gameObject.AddComponent<ConstraintManager>();

        BoundsControl bounds = manipulator.GetComponent<BoundsControl>();
        if (bounds == null)
            bounds = manipulator.gameObject.AddComponent<BoundsControl>();

        bounds.HandlesActive = true;
        bounds.DragToggleThreshold = 0.015f;
    }

    private static void EnsureManipulationSurfaces(ObjectManipulator manipulator)
    {
        if (manipulator == null || manipulator.name == "HxtendMenuBar")
            return;

        Transform root = manipulator.transform;
        EnsureBoxSurface(root, "HxtendManipulationTitleSurface", new Vector3(-0.08f, 0.545f, -0.335f), new Vector3(1.24f, 0.22f, 0.085f));
        EnsureBoxSurface(root, "HxtendManipulationLeftRailSurface", new Vector3(-0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f));
        EnsureBoxSurface(root, "HxtendManipulationRightRailSurface", new Vector3(0.815f, -0.02f, -0.335f), new Vector3(0.13f, 0.90f, 0.085f));
        EnsureBoxSurface(root, "HxtendManipulationBottomSurface", new Vector3(0f, -0.455f, -0.335f), new Vector3(1.58f, 0.14f, 0.085f));
    }

    private static BoxCollider EnsureBoxSurface(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        Transform existing = parent.Find(name);
        GameObject surface = existing != null ? existing.gameObject : new GameObject(name);
        surface.transform.SetParent(parent, false);
        surface.transform.localPosition = localPosition;
        surface.transform.localRotation = Quaternion.identity;
        surface.transform.localScale = Vector3.one;
        surface.layer = RuntimeInteractionLayer;

        BoxCollider collider = surface.GetComponent<BoxCollider>();
        if (collider == null)
            collider = surface.AddComponent<BoxCollider>();

        collider.size = size;
        collider.center = Vector3.zero;
        collider.isTrigger = false;
        collider.enabled = true;
        return collider;
    }

    private static void ClearDisabledInteractorTypes(object target)
    {
        FieldInfo field = FindField(target, "disabledInteractorTypes");
        if (field == null)
            return;

        object value = field.GetValue(target);
        if (value is IList list)
        {
            list.Clear();
            return;
        }

        Type fieldType = field.FieldType;
        if (fieldType.IsArray)
        {
            field.SetValue(target, Array.CreateInstance(fieldType.GetElementType(), 0));
            return;
        }

        if (typeof(IList).IsAssignableFrom(fieldType))
        {
            object emptyList = Activator.CreateInstance(fieldType);
            field.SetValue(target, emptyList);
        }
    }

    private static void SetMemberIfExists(object target, string name, object value)
    {
        if (target == null)
            return;

        PropertyInfo property = FindProperty(target, name);
        if (property != null && property.CanWrite)
        {
            property.SetValue(target, ConvertValue(value, property.PropertyType));
            return;
        }

        FieldInfo field = FindField(target, name);
        if (field != null)
            field.SetValue(target, ConvertValue(value, field.FieldType));
    }

    private static PropertyInfo FindProperty(object target, string name)
    {
        Type type = target.GetType();
        while (type != null)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
                return property;

            type = type.BaseType;
        }

        return null;
    }

    private static FieldInfo FindField(object target, string name)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
                return field;

            type = type.BaseType;
        }

        return null;
    }

    private static object ConvertValue(object value, Type targetType)
    {
        if (value == null)
            return null;

        if (targetType.IsInstanceOfType(value))
            return value;

        if (targetType.IsEnum)
            return Enum.ToObject(targetType, value);

        return Convert.ChangeType(value, targetType);
    }

    private static void RefreshRegistration(XRBaseInteractable interactable)
    {
        XRInteractionManager manager = interactable != null ? interactable.interactionManager : null;
        if (manager == null)
            return;

#pragma warning disable 618
        manager.UnregisterInteractable(interactable);
        manager.RegisterInteractable(interactable);
#pragma warning restore 618
    }
}
