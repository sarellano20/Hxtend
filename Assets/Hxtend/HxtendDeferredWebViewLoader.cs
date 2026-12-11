using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

[ExecuteAlways]
public sealed class HxtendDeferredWebViewLoader : MonoBehaviour
{
    [FormerlySerializedAs("webViewName")]
    [SerializeField] private string contentName = "Deferred_StreamContent";
    [SerializeField] private string initialUrl;
    [SerializeField] private float width = 1.46f;
    [SerializeField] private float height = 0.76f;
    [SerializeField] private float resolution = 3000f;
    [SerializeField] private float delaySeconds = 0.55f;
    [SerializeField] private bool addAitrolAutoLogin;
    [SerializeField] private bool stretchFeedToViewport;

    private GameObject loadedContent;
    private Coroutine loadRoutine;
    private HxtendNativeAndroidWebView nativeWebView;
#if UNITY_EDITOR
    private GameObject editorPreviewRoot;
    private Material editorPreviewMaterial;
#endif

    public GameObject LoadedContent => loadedContent;
    public string InitialUrl => initialUrl;
    public float Width => width;
    public float Height => height;
    public float Resolution => resolution;
    public bool StretchFeedToViewport => stretchFeedToViewport;

    public void Configure(string name, string url, float webViewWidth, float webViewHeight, float webViewResolution, bool aitrolAutoLogin)
    {
        Configure(name, url, webViewWidth, webViewHeight, webViewResolution, aitrolAutoLogin, false);
    }

    public void Configure(string name, string url, float webViewWidth, float webViewHeight, float webViewResolution, bool aitrolAutoLogin, bool stretchFeed)
    {
        contentName = name;
        initialUrl = url;
        width = webViewWidth;
        height = webViewHeight;
        resolution = webViewResolution;
        addAitrolAutoLogin = aitrolAutoLogin;
        stretchFeedToViewport = stretchFeed;

#if UNITY_EDITOR
        if (!Application.isPlaying && isActiveAndEnabled && addAitrolAutoLogin && !stretchFeedToViewport)
            EnsureEditorPreviewOnly();
#endif
    }

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            if (addAitrolAutoLogin && !stretchFeedToViewport)
                EnsureEditorPreviewOnly();
            return;
        }
#endif

        if (loadedContent != null)
        {
            if (nativeWebView != null)
                nativeWebView.Show();
#if UNITY_EDITOR
            if (editorPreviewRoot != null)
                editorPreviewRoot.SetActive(true);
#endif
            return;
        }

        if (loadRoutine == null)
            loadRoutine = StartCoroutine(LoadWhenStable());
    }

    private void OnDisable()
    {
        if (loadRoutine != null)
        {
            StopCoroutine(loadRoutine);
            loadRoutine = null;
        }

        if (nativeWebView != null)
            nativeWebView.Hide();
#if UNITY_EDITOR
        if (editorPreviewRoot != null)
            editorPreviewRoot.SetActive(false);
#endif
    }

    private IEnumerator LoadWhenStable()
    {
        yield return null;
        yield return null;

        if (delaySeconds > 0f)
            yield return new WaitForSeconds(delaySeconds);

        loadRoutine = null;

        if (loadedContent != null || !isActiveAndEnabled)
            yield break;

        if (stretchFeedToViewport)
        {
            loadedContent = HxtendStreamSurfaceUtility.CreateOrConfigureStreamSurface(transform, contentName, initialUrl, width, height);
            yield break;
        }

        loadedContent = addAitrolAutoLogin ? CreateNativeWebView() : CreateEmptyContentRoot();
    }

    private GameObject CreateNativeWebView()
    {
        GameObject root = CreateEmptyContentRoot();
        root.name = string.IsNullOrWhiteSpace(contentName) ? "Aitrol_NativeWebView" : contentName;
        root.SetActive(false);

        nativeWebView = root.AddComponent<HxtendNativeAndroidWebView>();
        nativeWebView.Configure(
            initialUrl,
            width,
            height,
            resolution,
            HxtendAitrolAutoLogin.LoginScript,
            Camera.main);

#if UNITY_EDITOR
        CreateEditorPreview(root.transform);
#endif

        root.SetActive(true);
        return root;
    }

#if UNITY_EDITOR
    private void EnsureEditorPreviewOnly()
    {
        CreateEditorPreview(transform);
    }

    private void CreateEditorPreview(Transform parent)
    {
        if (parent == null)
            return;

        Transform existing = parent.Find("AITROL_EditorWebViewPreview");
        if (existing != null)
            editorPreviewRoot = existing.gameObject;
        else if (editorPreviewRoot == null)
            editorPreviewRoot = new GameObject("AITROL_EditorWebViewPreview");

        editorPreviewRoot.transform.SetParent(parent, false);
        editorPreviewRoot.SetActive(true);
        editorPreviewRoot.transform.localPosition = Vector3.zero;
        editorPreviewRoot.transform.localRotation = Quaternion.identity;
        editorPreviewRoot.transform.localScale = Vector3.one;
        editorPreviewRoot.hideFlags = HideFlags.DontSave;

        MeshRenderer displayRenderer = editorPreviewRoot.GetComponent<MeshRenderer>();
        MeshFilter displayFilter = editorPreviewRoot.GetComponent<MeshFilter>();
        if (displayFilter == null)
            displayFilter = editorPreviewRoot.AddComponent<MeshFilter>();
        if (displayRenderer == null)
            displayRenderer = editorPreviewRoot.AddComponent<MeshRenderer>();

        displayFilter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        if (editorPreviewMaterial == null)
            editorPreviewMaterial = CreateEditorPreviewMaterial();
        displayRenderer.sharedMaterial = editorPreviewMaterial;
        displayRenderer.sortingOrder = 45;
        editorPreviewRoot.transform.localScale = new Vector3(width, height, 1f);

        Transform labelTransform = editorPreviewRoot.transform.Find("Status");
        GameObject labelObject = labelTransform != null ? labelTransform.gameObject : new GameObject("Status");
        labelObject.transform.SetParent(editorPreviewRoot.transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        labelObject.transform.localRotation = Quaternion.identity;
        labelObject.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, width), 1f / Mathf.Max(0.01f, height), 1f);

        TextMeshPro label = labelObject.GetComponent<TextMeshPro>();
        if (label == null)
            label = labelObject.AddComponent<TextMeshPro>();
        label.text = "AITROL\nNATIVE WEBVIEW\nREADY IN EDITOR";
        label.fontSize = 0.085f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(133, 231, 241, 255);
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        label.rectTransform.sizeDelta = new Vector2(width, height);
    }

    private void OnValidate()
    {
        if (Application.isPlaying || !isActiveAndEnabled)
            return;

        if (addAitrolAutoLogin && !stretchFeedToViewport)
            EnsureEditorPreviewOnly();
        else if (editorPreviewRoot != null)
            editorPreviewRoot.SetActive(false);
    }

    private static Material CreateEditorPreviewMaterial()
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Standard");

        Material material = new Material(shader)
        {
            name = "AITROL_EditorWebViewPreviewMaterial",
            hideFlags = HideFlags.DontSave,
            color = new Color32(8, 24, 32, 245)
        };
        return material;
    }
#endif

    private GameObject CreateEmptyContentRoot()
    {
        GameObject root = new GameObject(string.IsNullOrWhiteSpace(contentName) ? "Deferred_Content" : contentName);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        return root;
    }
}
