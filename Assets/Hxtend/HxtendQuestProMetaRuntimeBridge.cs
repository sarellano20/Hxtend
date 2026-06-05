using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

[DefaultExecutionOrder(-9500)]
public sealed class HxtendQuestProMetaRuntimeBridge : MonoBehaviour
{
    [Header("Quest Pro Rendering")]
    [SerializeField] private float eyeTextureResolutionScale = 1.55f;
    [SerializeField] private int targetFrameRate = 90;
    [SerializeField] private int antiAliasing = 4;

    [Header("Meta XR Runtime")]
    [SerializeField] private bool ensureOvrManager = true;
    [SerializeField] private bool enableHandsAndControllers = true;
    [SerializeField] private bool useTransparentCameraClear = true;

    [Header("Quest Pro Centering")]
    [SerializeField] private bool useEyeLevelOrigin = false;
    [SerializeField] private bool centerXrOriginAtEye = true;
    [SerializeField] private bool recenterOnStartup = true;
    [SerializeField] private float xrOriginEyeOffsetY = 0f;

    private Component ovrManager;
    private Component passthroughLayer;
    private Coroutine applyRoutine;
    private bool recenterStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<HxtendQuestProMetaRuntimeBridge>() != null)
            return;

        GameObject bridge = new GameObject("HxtendQuestProMetaRuntimeBridge");
        DontDestroyOnLoad(bridge);
        bridge.AddComponent<HxtendQuestProMetaRuntimeBridge>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        RestartApplyRoutine();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (applyRoutine != null)
        {
            StopCoroutine(applyRoutine);
            applyRoutine = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RestartApplyRoutine();
    }

    private void RestartApplyRoutine()
    {
        if (applyRoutine != null)
            StopCoroutine(applyRoutine);

        applyRoutine = StartCoroutine(ApplyForStartupWindow());
    }

    private IEnumerator ApplyForStartupWindow()
    {
        float endTime = Time.realtimeSinceStartup + 8f;
        do
        {
            ApplyRuntimeSettings();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        while (Time.realtimeSinceStartup < endTime);

        ApplyRuntimeSettings();
        applyRoutine = null;
    }

    private void ApplyRuntimeSettings()
    {
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = Mathf.Max(QualitySettings.antiAliasing, antiAliasing);
        Application.targetFrameRate = targetFrameRate;
        XRSettings.eyeTextureResolutionScale = Mathf.Clamp(eyeTextureResolutionScale, 1f, 1.9f);
        ScalableBufferManager.ResizeBuffers(1f, 1f);

        ConfigureCamera();
        ConfigureXrOriginCentering();

        if (ensureOvrManager)
            ConfigureOvrManager();

        ConfigurePassthroughLayer();

        StartRecenterOnce();
    }

    private void ConfigureCamera()
    {
        Camera camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>(true);
        if (camera == null)
            return;

        camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.05f);
        camera.farClipPlane = Mathf.Max(camera.farClipPlane, 1000f);
        camera.allowHDR = false;
        camera.allowMSAA = true;

        if (useTransparentCameraClear)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        }
    }

    private void ConfigureOvrManager()
    {
        Type ovrManagerType = FindType("OVRManager");
        if (ovrManagerType == null)
            return;

        if (ovrManager == null)
        {
            ovrManager = FindObjectOfType(ovrManagerType, true) as Component;
            if (ovrManager == null)
            {
                GameObject managerObject = new GameObject("Hxtend Meta XR Manager");
                managerObject.SetActive(false);
                DontDestroyOnLoad(managerObject);
                ovrManager = managerObject.AddComponent(ovrManagerType);
                ConfigureOvrManagerMembers(ovrManagerType, ovrManager);
                managerObject.SetActive(true);
            }
        }

        ConfigureOvrManagerMembers(ovrManagerType, ovrManager);
    }

    private void ConfigureOvrManagerMembers(Type ovrManagerType, Component manager)
    {
        if (manager == null)
            return;

        SetMember(ovrManagerType, manager, "useRecommendedMSAALevel", true);
        SetMember(ovrManagerType, manager, "usePositionTracking", true);
        if (useEyeLevelOrigin)
            SetEnumMember(ovrManagerType, manager, "trackingOriginType", "EyeLevel", "Stage", "FloorLevel");
        else
            SetEnumMember(ovrManagerType, manager, "trackingOriginType", "FloorLevel", "Stage", "EyeLevel");
        SetMember(ovrManagerType, manager, "isInsightPassthroughEnabled", true);
        SetMember(ovrManagerType, null, "isInsightPassthroughEnabled", true);
        SetMember(ovrManagerType, manager, "requestPassthroughCameraAccessPermissionOnStartup", true);
        SetMember(ovrManagerType, manager, "useDynamicFixedFoveatedRendering", false);
        SetEnumMember(ovrManagerType, manager, "fixedFoveatedRenderingLevel", "Off", "Low");

        if (enableHandsAndControllers)
        {
            SetEnumMember(ovrManagerType, manager, "handTrackingSupport", "ControllersAndHands", "HandsOnly");
            SetEnumMember(ovrManagerType, manager, "handTrackingFrequency", "MAX", "High");
            SetEnumMember(ovrManagerType, manager, "handTrackingVersion", "V2", "Default");
        }

        Type ovrPluginType = FindType("OVRPlugin");
        if (ovrPluginType != null)
        {
            SetMember(ovrPluginType, null, "systemDisplayFrequency", (float)targetFrameRate);
            SetMember(ovrPluginType, null, "useDynamicFoveatedRendering", false);
            SetEnumMember(ovrPluginType, null, "foveatedRenderingLevel", "Off", "Low");
        }
    }

    private void ConfigurePassthroughLayer()
    {
        Type passthroughLayerType = FindType("OVRPassthroughLayer");
        if (passthroughLayerType == null)
            return;

        if (passthroughLayer == null)
        {
            passthroughLayer = FindObjectOfType(passthroughLayerType, true) as Component;
            if (passthroughLayer == null)
            {
                GameObject layerObject = new GameObject("Hxtend Quest Pro Passthrough");
                layerObject.SetActive(false);
                DontDestroyOnLoad(layerObject);
                passthroughLayer = layerObject.AddComponent(passthroughLayerType);
                ConfigurePassthroughLayerMembers(passthroughLayerType, passthroughLayer);
                layerObject.SetActive(true);
            }
        }

        passthroughLayer.gameObject.SetActive(true);
        if (passthroughLayer is Behaviour passthroughBehaviour)
            passthroughBehaviour.enabled = true;

        ConfigurePassthroughLayerMembers(passthroughLayerType, passthroughLayer);
    }

    private static void ConfigurePassthroughLayerMembers(Type passthroughLayerType, Component layer)
    {
        if (layer == null)
            return;

        SetEnumMember(passthroughLayerType, layer, "overlayType", "Underlay");
        SetEnumMember(passthroughLayerType, layer, "projectionSurfaceType", "Reconstructed", "UserDefined");
        SetMember(passthroughLayerType, layer, "textureOpacity", 1f);
        SetMember(passthroughLayerType, layer, "edgeRenderingEnabled", false);
        SetMember(passthroughLayerType, layer, "hidden", false);
    }

    private void ConfigureXrOriginCentering()
    {
        if (!centerXrOriginAtEye)
            return;

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform cameraOffset = FindChildByName(roots[r].transform, "Camera Offset");
                if (cameraOffset != null)
                    cameraOffset.localPosition = new Vector3(0f, xrOriginEyeOffsetY, 0f);

                Component[] components = roots[r].GetComponentsInChildren<Component>(true);
                for (int c = 0; c < components.Length; c++)
                    ConfigureXrOriginComponent(components[c]);
            }
        }
    }

    private void ConfigureXrOriginComponent(Component component)
    {
        if (component == null)
            return;

        Type type = component.GetType();
        if (type.Name != "XROrigin" && type.Name != "XRRig")
            return;

        SetMember(type, component, "CameraYOffset", xrOriginEyeOffsetY);
        SetMember(type, component, "cameraYOffset", xrOriginEyeOffsetY);

        if (useEyeLevelOrigin)
        {
            SetEnumMember(type, component, "RequestedTrackingOriginMode", "Device", "Unknown");
            SetEnumMember(type, component, "requestedTrackingOriginMode", "Device", "Unknown");
        }
        else
        {
            SetEnumMember(type, component, "RequestedTrackingOriginMode", "Floor", "Stage", "Unknown");
            SetEnumMember(type, component, "requestedTrackingOriginMode", "Floor", "Stage", "Unknown");
        }
    }

    private void StartRecenterOnce()
    {
        if (!recenterOnStartup || recenterStarted)
            return;

        recenterStarted = true;
        StartCoroutine(RecenterAfterTrackingStarts());
    }

    private IEnumerator RecenterAfterTrackingStarts()
    {
        yield return new WaitForSecondsRealtime(1.2f);

        TryRecenterUnitySubsystems();
        TryInvokeMetaRecenter();
    }

    private static void TryRecenterUnitySubsystems()
    {
        var inputSubsystems = new System.Collections.Generic.List<XRInputSubsystem>();
        SubsystemManager.GetInstances(inputSubsystems);

        for (int i = 0; i < inputSubsystems.Count; i++)
        {
            XRInputSubsystem subsystem = inputSubsystems[i];
            if (subsystem == null || !subsystem.running)
                continue;

            try
            {
                subsystem.TryRecenter();
            }
            catch
            {
            }
        }
    }

    private static void TryInvokeMetaRecenter()
    {
        Type ovrManagerType = FindType("OVRManager");
        if (ovrManagerType != null)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            PropertyInfo displayProperty = ovrManagerType.GetProperty("display", flags);
            object display = null;
            try
            {
                display = displayProperty != null ? displayProperty.GetValue(null, null) : null;
            }
            catch
            {
            }

            MethodInfo recenterPose = display?.GetType().GetMethod("RecenterPose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            try
            {
                recenterPose?.Invoke(display, null);
            }
            catch
            {
            }
        }

        Type ovrPluginType = FindType("OVRPlugin");
        MethodInfo recenterTrackingOrigin = ovrPluginType?.GetMethod("RecenterTrackingOrigin", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        try
        {
            recenterTrackingOrigin?.Invoke(null, null);
        }
        catch
        {
        }
    }

    private static Transform FindChildByName(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static Type FindType(string typeName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type type = assemblies[i].GetType(typeName, false);
            if (type != null)
                return type;

            Type[] types;
            try
            {
                types = assemblies[i].GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types;
            }

            if (types == null)
                continue;

            for (int t = 0; t < types.Length; t++)
            {
                if (types[t] != null && types[t].Name == typeName)
                    return types[t];
            }
        }

        return null;
    }

    private static void SetMember(Type type, object target, string memberName, object value)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        PropertyInfo property = type.GetProperty(memberName, flags);
        if (property != null && property.CanWrite)
        {
            try
            {
                property.SetValue(property.GetGetMethod(true)?.IsStatic == true ? null : target, ConvertValue(value, property.PropertyType), null);
            }
            catch
            {
                // Meta SDK property availability varies by version; best-effort reflection keeps MRTK intact.
            }

            return;
        }

        FieldInfo field = type.GetField(memberName, flags);
        if (field != null)
        {
            try
            {
                field.SetValue(field.IsStatic ? null : target, ConvertValue(value, field.FieldType));
            }
            catch
            {
                // See note above.
            }
        }
    }

    private static void SetEnumMember(Type type, object target, string memberName, params string[] valueNames)
    {
        Type memberType = GetMemberType(type, memberName);
        if (memberType == null || !memberType.IsEnum)
            return;

        for (int i = 0; i < valueNames.Length; i++)
        {
            try
            {
                object enumValue = Enum.Parse(memberType, valueNames[i], true);
                SetMember(type, target, memberName, enumValue);
                return;
            }
            catch
            {
                // Try the next known enum value name.
            }
        }
    }

    private static Type GetMemberType(Type type, string memberName)
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        PropertyInfo property = type.GetProperty(memberName, flags);
        if (property != null)
            return property.PropertyType;

        FieldInfo field = type.GetField(memberName, flags);
        return field != null ? field.FieldType : null;
    }

    private static object ConvertValue(object value, Type targetType)
    {
        if (value == null || targetType.IsInstanceOfType(value))
            return value;

        if (targetType.IsEnum && value is string enumName)
            return Enum.Parse(targetType, enumName, true);

        return Convert.ChangeType(value, targetType);
    }
}
