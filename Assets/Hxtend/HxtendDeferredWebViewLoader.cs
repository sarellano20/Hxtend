using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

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
    }

    private void OnEnable()
    {
        if (loadedContent != null)
            return;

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

        loadedContent = CreateLightweightPlaceholder();
    }

    private GameObject CreateLightweightPlaceholder()
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = string.IsNullOrWhiteSpace(contentName) ? "Deferred_ContentPlaceholder" : contentName + "_Placeholder";
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = new Vector3(width, height, 0.006f);

        Collider collider = root.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        Renderer renderer = root.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = CreatePlaceholderMaterial();

        if (addAitrolAutoLogin)
            CreatePlaceholderLabel(root.transform);

        return root;
    }

    private static Material CreatePlaceholderMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Color") ??
                        Shader.Find("Standard");
        Material material = new Material(shader)
        {
            name = "HxtendWebContentDisabledMaterial",
            color = new Color32(1, 12, 16, 255)
        };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", material.color);

        return material;
    }

    private static void CreatePlaceholderLabel(Transform parent)
    {
        GameObject label = new GameObject("AITROL_WebDisabled_Label");
        label.transform.SetParent(parent, false);
        label.transform.localPosition = new Vector3(0f, 0f, -0.54f);
        label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        label.transform.localScale = new Vector3(0.0013f, 0.0013f, 0.0013f);

        RectTransform rect = label.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900f, 180f);

        TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
        text.text = "AITROL sin WebView";
        text.fontSize = 44f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(175, 244, 250, 220);
    }
}
