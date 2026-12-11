using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-9000)]
public sealed class HxtendXrealUltra2FovAdapter : MonoBehaviour
{
    [Header("XREAL Air 2 Ultra FOV")]
    [SerializeField] private float diagonalFovDegrees = 52f;
    [SerializeField] private float uiDistance = 2.08f;
    [SerializeField] private float uiScale = 0.00088f;
    [SerializeField] private float menuDistance = 2.25f;
    [SerializeField] private float menuScale = 0.00094f;
    [SerializeField] private float singleMonitorDistance = 2.65f;
    [SerializeField] private float singleMonitorScale = 0.68f;
    [SerializeField] private float dualMonitorDistance = 2.85f;
    [SerializeField] private float dualMonitorScale = 0.46f;
    [SerializeField] private float dualMonitorSpacing = 0.47f;
    [SerializeField] private bool keepFlowUiCameraAnchored = false;

    private Camera xrCamera;
    private jc_api runtimeApi;
    private UserProfileSelectorMRTK3 flowProfile;
    private Coroutine applyRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<HxtendXrealUltra2FovAdapter>() != null)
            return;

        GameObject adapter = new GameObject("HxtendXrealUltra2FovAdapter");
        DontDestroyOnLoad(adapter);
        adapter.AddComponent<HxtendXrealUltra2FovAdapter>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private IEnumerator Start()
    {
        yield return ApplyForSeconds(0.35f);
    }

    private void LateUpdate()
    {
        if (!keepFlowUiCameraAnchored)
            return;

        RefreshExperienceReferences();
        if (runtimeApi != null && flowProfile == null)
            return;

        if (flowProfile == null)
            return;

        Apply();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        runtimeApi = null;
        flowProfile = null;
        xrCamera = null;
        if (applyRoutine != null)
            StopCoroutine(applyRoutine);

        applyRoutine = StartCoroutine(ApplyForSeconds(0.35f));
    }

    private IEnumerator ApplyForSeconds(float seconds)
    {
        float end = Time.unscaledTime + Mathf.Max(0.05f, seconds);
        do
        {
            Apply();
            yield return new WaitForSecondsRealtime(0.15f);
        }
        while (Time.unscaledTime < end);

        Apply();
        applyRoutine = null;
    }

    public void Apply()
    {
        xrCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        if (xrCamera == null)
            return;

        RefreshExperienceReferences();

        xrCamera.fieldOfView = diagonalFovDegrees;

        bool runtimeExperience = runtimeApi != null && flowProfile == null;
        bool hasFlowExperience = flowProfile != null;

        Transform experience = FindTransform("HxtendExperience");
        if (experience != null && hasFlowExperience && !runtimeExperience)
        {
            PlaceFacingCamera(experience, 0f, 0f, uiDistance);
            experience.localScale = Vector3.one * uiScale;
        }

        Transform menu = runtimeExperience ? FindTransform("HxtendMenuBar") : null;
        if (menu != null)
        {
            PlaceFacingCamera(menu, 0f, -0.52f, menuDistance);
            menu.localScale = Vector3.one * menuScale;

            if (menu.GetComponent<HxtendMenuBarFovController>() == null)
                menu.gameObject.AddComponent<HxtendMenuBarFovController>();

            HxtendMenuBarFovController fov = menu.GetComponent<HxtendMenuBarFovController>();
            if (fov != null)
                fov.SnapIntoFov(true);
        }

        Transform single = runtimeExperience ? null : FindTransform("SingleMonitorSlot");
        Transform one = runtimeExperience ? null : FindTransform("MonitorOneDualSlot");
        Transform two = runtimeExperience ? null : FindTransform("MonitorTwoDualSlot");

        if (single != null)
        {
            PlaceFacingCamera(single, 0f, -0.03f, singleMonitorDistance);
            single.localScale = Vector3.one * singleMonitorScale;
        }

        if (one != null)
        {
            PlaceFacingCamera(one, -dualMonitorSpacing, -0.04f, dualMonitorDistance);
            one.localScale = Vector3.one * dualMonitorScale;
            one.rotation *= Quaternion.Euler(0f, 7f, 0f);
        }

        if (two != null)
        {
            PlaceFacingCamera(two, dualMonitorSpacing, -0.04f, dualMonitorDistance + 0.08f);
            two.localScale = Vector3.one * dualMonitorScale;
            two.rotation *= Quaternion.Euler(0f, -7f, 0f);
        }

        // Runtime monitor placement is owned by jc_api. The FOV adapter only anchors flow UI and the menu
        // so it cannot accidentally relayout or shrink monitors while the user is wearing the glasses.
    }

    private void RefreshExperienceReferences()
    {
        if (runtimeApi == null)
            runtimeApi = FindObjectOfType<jc_api>(true);

        if (flowProfile == null)
            flowProfile = FindObjectOfType<UserProfileSelectorMRTK3>(true);
    }

    private void PlaceFacingCamera(Transform target, float x, float y, float z)
    {
        if (target == null || xrCamera == null)
            return;

        Vector3 right = xrCamera.transform.right;
        Vector3 up = Vector3.up;
        Vector3 forward = xrCamera.transform.forward;
        Vector3 position = xrCamera.transform.position + right * x + up * y + forward * z;
        target.position = position;

        Vector3 lookDirection = position - xrCamera.transform.position;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude > 0.0001f)
            target.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private static Transform FindTransform(string objectName)
    {
        GameObject obj = FindObjectByNameInLoadedScenes(objectName);
        return obj != null ? obj.transform : null;
    }

    private static GameObject FindObjectByNameInLoadedScenes(string objectName)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject found = FindChildByName(roots[r].transform, objectName);
                if (found != null)
                    return found;
            }
        }

        return null;
    }

    private static GameObject FindChildByName(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root.gameObject;

        for (int i = 0; i < root.childCount; i++)
        {
            GameObject found = FindChildByName(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}
