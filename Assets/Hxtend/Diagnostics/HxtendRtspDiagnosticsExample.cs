using System;
using System.Collections;
using System.Globalization;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

/// <summary>
/// Standalone RTSP diagnostics example for the Unity Editor and Windows.
/// It creates its own preview surface at runtime and reports observable
/// playback metrics without changing the dashboard or the production scenes.
/// </summary>
public sealed class HxtendRtspDiagnosticsExample : MonoBehaviour
{
    [SerializeField] private string rtspUrl = "rtsp://127.0.0.1:8554/monitor-3";
    [SerializeField] private Camera displayCamera;
    [SerializeField] private float displayDistance = 2.25f;
    [SerializeField] private float displayWidth = 1.60f;
    [SerializeField] private float displayHeight = 0.90f;
    [SerializeField] private bool connectOnPlay = false;

    private const float TcpProbeTimeoutSeconds = 2.5f;

    private GameObject displayObject;
    private GameObject generatedCameraObject;
    private MeshRenderer displayRenderer;
    private HxtendVlcStreamView streamView;
    private Coroutine tcpProbeRoutine;

    private bool streamRunning;
    private double streamStartedAt = -1d;
    private double firstFrameMilliseconds = -1d;
    private double tcpConnectMilliseconds = -1d;
    private string tcpProbeStatus = "sin probar";
    private string lastError = "";

    private GUIStyle titleStyle;
    private GUIStyle sectionStyle;
    private GUIStyle bodyStyle;
    private GUIStyle valueStyle;
    private GUIStyle smallStyle;
    private GUIStyle textFieldStyle;
    private GUIStyle buttonStyle;

    public string RtspUrl => rtspUrl;

    private void Awake()
    {
        EnsureDisplay();
    }

    private void Start()
    {
        if (connectOnPlay)
            StartStream();
    }

    private void Update()
    {
        if (!streamRunning || streamView == null || firstFrameMilliseconds >= 0d)
            return;

        if (streamView.CurrentTexture != null)
            firstFrameMilliseconds = (Time.realtimeSinceStartupAsDouble - streamStartedAt) * 1000d;
    }

    public void StartStream()
    {
#if !UNITY_EDITOR_WIN && !UNITY_STANDALONE_WIN
        lastError = "Este ejemplo requiere Unity Editor Windows o Windows x64.";
        return;
#else
        if (string.IsNullOrWhiteSpace(rtspUrl))
        {
            lastError = "Escribe una URL RTSP válida.";
            return;
        }

        StopStream();
        EnsureDisplay();

        lastError = "";
        streamRunning = true;
        streamStartedAt = Time.realtimeSinceStartupAsDouble;
        firstFrameMilliseconds = -1d;
        tcpConnectMilliseconds = -1d;
        tcpProbeStatus = "probando...";
        streamView.enabled = true;
        streamView.Configure(rtspUrl.Trim(), displayRenderer);

        if (tcpProbeRoutine != null)
            StopCoroutine(tcpProbeRoutine);
        tcpProbeRoutine = StartCoroutine(ProbeTcpEndpoint(rtspUrl.Trim()));
#endif
    }

    public void StopStream()
    {
        streamRunning = false;

        if (tcpProbeRoutine != null)
        {
            StopCoroutine(tcpProbeRoutine);
            tcpProbeRoutine = null;
        }

        if (streamView != null)
            streamView.enabled = false;

        if (displayRenderer != null)
            displayRenderer.enabled = false;
    }

    private void EnsureDisplay()
    {
        if (displayObject != null)
            return;

        if (displayCamera == null)
            displayCamera = Camera.main;

        if (displayCamera == null)
        {
            generatedCameraObject = new GameObject("Hxtend_RTSP_Diagnostics_Camera");
            generatedCameraObject.transform.SetParent(transform, false);
            generatedCameraObject.transform.localPosition = Vector3.zero;
            generatedCameraObject.transform.localRotation = Quaternion.identity;
            displayCamera = generatedCameraObject.AddComponent<Camera>();
            displayCamera.clearFlags = CameraClearFlags.SolidColor;
            displayCamera.backgroundColor = new Color(0.015f, 0.025f, 0.035f, 1f);
            displayCamera.fieldOfView = 60f;
            try
            {
                generatedCameraObject.tag = "MainCamera";
            }
            catch
            {
                // The project may not define MainCamera in a stripped build.
            }
        }

        Transform parent = displayCamera.transform;
        displayObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        displayObject.name = "Hxtend_RTSP_Diagnostics_Preview";
        displayObject.transform.SetParent(parent, false);
        displayObject.transform.localPosition = new Vector3(0f, 0f, displayDistance);
        displayObject.transform.localRotation = Quaternion.identity;
        displayObject.transform.localScale = new Vector3(displayWidth, displayHeight, 1f);

        Collider collider = displayObject.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        displayRenderer = displayObject.GetComponent<MeshRenderer>();
        displayRenderer.enabled = false;
        streamView = displayObject.AddComponent<HxtendVlcStreamView>();
        streamView.enabled = false;
    }

    private IEnumerator ProbeTcpEndpoint(string url)
    {
        Uri uri;
        try
        {
            uri = new Uri(url);
        }
        catch (Exception exception)
        {
            tcpProbeStatus = "URL inválida";
            lastError = exception.Message;
            tcpProbeRoutine = null;
            yield break;
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            tcpProbeStatus = "host vacío";
            tcpProbeRoutine = null;
            yield break;
        }

        int port = uri.IsDefaultPort ? 554 : uri.Port;
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Task connectTask = null;
        TcpClient client = new TcpClient();

        try
        {
            connectTask = client.ConnectAsync(uri.Host, port);
        }
        catch (Exception exception)
        {
            client.Dispose();
            tcpProbeStatus = "error";
            lastError = exception.Message;
            tcpProbeRoutine = null;
            yield break;
        }

        float deadline = Time.realtimeSinceStartup + TcpProbeTimeoutSeconds;
        while (!connectTask.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;

        stopwatch.Stop();
        client.Dispose();

        if (connectTask.IsCompleted && !connectTask.IsCanceled && !connectTask.IsFaulted)
        {
            tcpConnectMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
            tcpProbeStatus = "ok";
        }
        else
        {
            tcpProbeStatus = Time.realtimeSinceStartup >= deadline ? "timeout" : "rechazado";
        }

        tcpProbeRoutine = null;
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
            return;

        EnsureGuiStyles();

        float panelWidth = Mathf.Clamp(Screen.width * 0.31f, 390f, 470f);
        float panelHeight = 394f;
        Rect panel = new Rect(16f, 16f, panelWidth, panelHeight);

        GUI.Box(panel, GUIContent.none, GUI.skin.window);
        GUILayout.BeginArea(new Rect(panel.x + 16f, panel.y + 13f, panel.width - 32f, panel.height - 24f));
        GUILayout.Label("HXTEND  /  RTSP DIAGNÓSTICO", titleStyle);
        GUILayout.Label("Vista compatible · Windows / Unity Editor", smallStyle);
        GUILayout.Space(10f);

        GUILayout.Label("URL RTSP", sectionStyle);
        rtspUrl = GUILayout.TextField(rtspUrl, textFieldStyle, GUILayout.Height(28f));
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Conectar", buttonStyle, GUILayout.Height(30f)))
            StartStream();
        if (GUILayout.Button("Detener", buttonStyle, GUILayout.Height(30f)))
            StopStream();
        GUILayout.EndHorizontal();
        GUILayout.Space(10f);

        string state = streamRunning && streamView != null && streamView.IsPlaying
            ? "IMAGEN RECIBIDA"
            : streamRunning ? "CONECTANDO" : "DETENIDO";
        GUILayout.Label("ESTADO  " + state, sectionStyle);
        GUILayout.Space(4f);

        DrawMetric("Primer frame", FormatMilliseconds(firstFrameMilliseconds));
        DrawMetric("Conexión TCP", tcpConnectMilliseconds >= 0d
            ? FormatMilliseconds(tcpConnectMilliseconds) + " (" + tcpProbeStatus + ")"
            : tcpProbeStatus);
        DrawMetric("Resolución", GetResolutionText());
        DrawMetric("Frame Unity", FormatMilliseconds(Time.unscaledDeltaTime * 1000f));

        GUILayout.Space(8f);
        GUILayout.Label(
            "La latencia exacta cámara→pantalla requiere un timestamp dentro de la fuente. Aquí se muestra la conexión TCP y el primer fotograma recibido.",
            smallStyle);

        if (!string.IsNullOrWhiteSpace(lastError))
        {
            GUILayout.Space(5f);
            GUILayout.Label(lastError, smallStyle);
        }

        GUILayout.EndArea();
    }

    private void DrawMetric(string name, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name, bodyStyle, GUILayout.Width(174f));
        GUILayout.Label(value, valueStyle);
        GUILayout.EndHorizontal();
    }

    private string GetResolutionText()
    {
        if (streamView == null || streamView.CurrentTexture == null)
            return "—";

        return streamView.CurrentTexture.width + " × " + streamView.CurrentTexture.height;
    }

    private static string FormatMilliseconds(double value)
    {
        return value < 0d ? "—" : value.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
    }

    private void EnsureGuiStyles()
    {
        if (titleStyle != null)
            return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.35f, 0.92f, 1f, 1f) }
        };
        sectionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.55f, 0.88f, 0.95f, 1f) }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            normal = { textColor = Color.white }
        };
        valueStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold,
            stretchWidth = true,
            normal = { textColor = new Color(0.72f, 1f, 0.82f, 1f) }
        };
        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            wordWrap = true,
            normal = { textColor = new Color(0.70f, 0.78f, 0.82f, 1f) }
        };
        textFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
    }

    private void OnDestroy()
    {
        StopStream();

        if (displayObject != null)
            Destroy(displayObject);

        if (generatedCameraObject != null)
            Destroy(generatedCameraObject);
    }

#if UNITY_EDITOR
    [MenuItem("Hxtend/Streaming/Create RTSP Diagnostics Example")]
    private static void CreateExampleInActiveScene()
    {
        GameObject root = new GameObject("Hxtend_RTSP_Diagnostics");
        Undo.RegisterCreatedObjectUndo(root, "Create Hxtend RTSP Diagnostics Example");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
#endif
}
