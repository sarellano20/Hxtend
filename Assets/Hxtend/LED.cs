using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using MixedReality.Toolkit;

public class LED : MonoBehaviour
{
    [Header("Pico W / Raspberry Pico Server")]
    [SerializeField] private string picoIP = "192.168.8.250";
    [SerializeField] private int picoPort = 80;

    [Header("Connection Config")]
    [SerializeField] private float timeoutSeconds = 2f;
    [SerializeField] private bool debugLogs = true;
    [SerializeField] private bool checkConnectionOnStart = true;
    [SerializeField] private float autoCheckInterval = 1f;
    [SerializeField] private string[] statusProbePaths = { "/status", "/", "/health", "/ping" };

    [Header("Main Connection TMP")]
    [SerializeField] private TMP_Text connectionStatusText;
    [SerializeField] private string deviceTitle = "Eyemax";
    [SerializeField] private string waitingConnectionText = "Waiting Connection";
    [SerializeField] private string connectedText = "Connected";
    [SerializeField] private bool useSemiTransparentStatus = true;
    [SerializeField] private string waitingHexColor = "#FF0000";
    [SerializeField] private string connectedHexColor = "#00FF00";
    [SerializeField] private string statusAlphaHex = "#88";

    [Header("Processor Texts")]
    [SerializeField] private TMP_Text processorStatusText1;
    [SerializeField] private TMP_Text processorStatusText2;
    [SerializeField] private string processorsText = "Conectar los procesadores";

    [Header("MRTK3 Toggle")]
    [Tooltip("Arrastra aquí el prefab raíz del Toggle Switch with State Visualizer.")]
    [SerializeField] private GameObject toggleRootObject;

    [Tooltip("Se busca automáticamente en el root o en sus hijos.")]
    [SerializeField] private StatefulInteractable resolvedToggleInteractable;

    [Tooltip("Objeto/panel que aparece cuando la procesadora está conectada y el toggle está encendido.")]
    [SerializeField] private GameObject controlledObject;

    [SerializeField] private bool hideObjectOnStart = true;

    [Header("Inspector Test Only")]
    [Tooltip("Solo para pruebas en Editor/Inspector: fuerza el estado online sin depender del servidor.")]
    [SerializeField] private bool forceOnlineForTesting;

    [Tooltip("Solo para pruebas en Editor/Inspector: muestra el panel asignado en Controlled Object.")]
    [SerializeField] private bool showPanelForTesting;

    [SerializeField] private float processorActionDebounceSeconds = 0.22f;

    private Coroutine autoCheckRoutine;
    private bool toggleEventsRegistered;
    private bool processorOnline;
    private bool processorAvailabilityInitialized;
    private bool isCheckingStatus;
    private string lastProcessorActionKey;
    private float lastProcessorActionTime = -10f;

    public bool IsProcessorOnline => processorOnline;
    public bool ForceOnlineForTesting => forceOnlineForTesting;
    public bool ShowPanelForTesting => showPanelForTesting;
    public bool HasProcessorStatus => processorAvailabilityInitialized;
    public bool IsCheckingStatus => isCheckingStatus;
    public string ServerUrl => BaseUrl;

    public event Action<bool> ProcessorConnectionChanged;

    public void SetControlledObject(GameObject target)
    {
        controlledObject = target;
    }

    private string BaseUrl
    {
        get
        {
            if (picoPort == 80)
                return $"http://{picoIP}";

            return $"http://{picoIP}:{picoPort}";
        }
    }

    private void Awake()
    {
        ResolveToggleInteractable();
        InitializeTexts();
        InitializeControlledObject();
        ApplyProcessorAvailability(false);
    }

    private void OnEnable()
    {
        ResolveToggleInteractable();
        RegisterToggleEvents();
        StartAutoCheck();
    }

    private void Start()
    {
        StartAutoCheck();
    }

    private void OnDisable()
    {
        UnregisterToggleEvents();

        if (autoCheckRoutine != null)
        {
            StopCoroutine(autoCheckRoutine);
            autoCheckRoutine = null;
        }
    }

    private void OnValidate()
    {
        timeoutSeconds = Mathf.Max(0.25f, timeoutSeconds);
        autoCheckInterval = Mathf.Max(0.25f, autoCheckInterval);
        processorActionDebounceSeconds = Mathf.Clamp(processorActionDebounceSeconds, 0.05f, 0.75f);
        picoPort = Mathf.Max(1, picoPort);

        if (forceOnlineForTesting)
            ApplyProcessorAvailability(true);

        if (controlledObject != null)
            controlledObject.SetActive(showPanelForTesting && (forceOnlineForTesting || processorOnline));

        if (toggleRootObject != null && resolvedToggleInteractable == null)
            ResolveToggleInteractableEditorSafe();
    }

    private void StartAutoCheck()
    {
        if (!Application.isPlaying || autoCheckRoutine != null)
            return;

        if (checkConnectionOnStart || autoCheckInterval > 0f)
            autoCheckRoutine = StartCoroutine(AutoCheckConnectionCoroutine());
    }

    private void ResolveToggleInteractable()
    {
        if (resolvedToggleInteractable != null)
            return;

        if (toggleRootObject == null)
            return;

        resolvedToggleInteractable = toggleRootObject.GetComponent<StatefulInteractable>();

        if (resolvedToggleInteractable == null)
            resolvedToggleInteractable = toggleRootObject.GetComponentInChildren<StatefulInteractable>(true);

        if (resolvedToggleInteractable == null && debugLogs)
            Debug.LogWarning("[LED] No se encontró StatefulInteractable en el Toggle Root Object asignado.");
    }

    private void ResolveToggleInteractableEditorSafe()
    {
        resolvedToggleInteractable = toggleRootObject.GetComponent<StatefulInteractable>();

        if (resolvedToggleInteractable == null)
            resolvedToggleInteractable = toggleRootObject.GetComponentInChildren<StatefulInteractable>(true);
    }

    private void InitializeTexts()
    {
        if (processorStatusText1 != null)
            processorStatusText1.text = processorsText;

        if (processorStatusText2 != null)
            processorStatusText2.text = processorsText;

        SetWaitingUI();
    }

    private void InitializeControlledObject()
    {
        if (controlledObject != null)
            controlledObject.SetActive(!hideObjectOnStart);
    }

    private void RegisterToggleEvents()
    {
        if (resolvedToggleInteractable == null || toggleEventsRegistered)
            return;

        resolvedToggleInteractable.IsToggled.OnEntered.AddListener(OnToggleOn);
        resolvedToggleInteractable.IsToggled.OnExited.AddListener(OnToggleOff);
        toggleEventsRegistered = true;

        ApplyProcessorAvailability(processorOnline);
    }

    private void UnregisterToggleEvents()
    {
        if (resolvedToggleInteractable == null || !toggleEventsRegistered)
            return;

        resolvedToggleInteractable.IsToggled.OnEntered.RemoveListener(OnToggleOn);
        resolvedToggleInteractable.IsToggled.OnExited.RemoveListener(OnToggleOff);
        toggleEventsRegistered = false;
    }

    private IEnumerator AutoCheckConnectionCoroutine()
    {
        while (true)
        {
            yield return StartCoroutine(CheckStatusCoroutine());
            yield return new WaitForSeconds(Mathf.Max(0.25f, autoCheckInterval));
        }
    }

    private string BuildStatusRichText(string statusText, string hexColor)
    {
        string alphaTag = useSemiTransparentStatus ? $"<alpha={statusAlphaHex}>" : "";

        return
            $"<size=8>{deviceTitle}</size>\n" +
            $"<size=6>{alphaTag}<color={hexColor}>{statusText}</color></size>";
    }

    private void SetWaitingUI()
    {
        if (connectionStatusText != null)
            connectionStatusText.text = BuildStatusRichText(waitingConnectionText, waitingHexColor);
    }

    private void SetConnectedUI()
    {
        if (connectionStatusText != null)
            connectionStatusText.text = BuildStatusRichText(connectedText, connectedHexColor);
    }

    private void OnToggleOn(float value)
    {
        if (!processorOnline)
        {
            ApplyProcessorAvailability(false);
            return;
        }

        if (controlledObject != null)
            controlledObject.SetActive(true);
    }

    private void OnToggleOff(float value)
    {
        if (controlledObject != null)
            controlledObject.SetActive(false);
    }

    public void UpdateControlledObjectFromToggle()
    {
        if (resolvedToggleInteractable == null || controlledObject == null)
            return;

        if (!processorOnline)
        {
            controlledObject.SetActive(false);
            return;
        }

        bool isOn = resolvedToggleInteractable.IsToggled.Active;
        controlledObject.SetActive(isOn);
    }

    private void ApplyProcessorAvailability(bool isOnline)
    {
        if (forceOnlineForTesting)
            isOnline = true;

        bool changed = !processorAvailabilityInitialized || processorOnline != isOnline;
        processorAvailabilityInitialized = true;
        processorOnline = isOnline;

        if (changed)
            ProcessorConnectionChanged?.Invoke(processorOnline);

        if (!isOnline)
        {
            if (resolvedToggleInteractable != null)
            {
                resolvedToggleInteractable.ForceSetToggled(false);
                resolvedToggleInteractable.enabled = false;
            }

            if (controlledObject != null)
                controlledObject.SetActive(false);

            return;
        }

        if (resolvedToggleInteractable != null)
            resolvedToggleInteractable.enabled = true;

        UpdateControlledObjectFromToggle();

        if (showPanelForTesting && controlledObject != null)
            controlledObject.SetActive(true);
    }

    // =========================================================================
    // FUNCIONES PARA ASIGNAR FÁCILMENTE EN UNITY ONCLICK()
    // Estas son las que debes buscar en el OnClick del botón.
    // =========================================================================

    // ONCLICK: Botón LED principal. Envía /press/led al Pico W.
    public void OnClick_LED_Principal()
    {
        PressLED();
    }

    // ONCLICK: Botón LED +. Envía /press/led_plus al Pico W.
    public void OnClick_LED_Mas()
    {
        PressLEDPlus();
    }

    // ONCLICK: Botón IN / OUT. Envía /press/in_out al Pico W.
    public void OnClick_InOut()
    {
        PressInOut();
    }

    // ONCLICK: Botón FRAME. Envía /press/frame al Pico W.
    public void OnClick_Frame()
    {
        PressFrame();
    }

    // ONCLICK: Botón LED -. Envía /press/led_minus al Pico W.
    public void OnClick_LED_Menos()
    {
        PressLEDMinus();
    }

    // ONCLICK: Botón WHITE BALANCE. Envía /press/white_balance al Pico W.
    public void OnClick_WhiteBalance()
    {
        PressWhiteBalance();
    }

    // ONCLICK: Mantiene presionado POWER ON. Envía /power/on/press al Pico W.
    public void OnClick_PowerOn_Presionar()
    {
        PowerOnPress();
    }

    // ONCLICK: Libera POWER ON. Envía /power/on/release al Pico W.
    public void OnClick_PowerOn_Soltar()
    {
        PowerOnRelease();
    }

    // ONCLICK: Alterna POWER ON entre presionado/liberado. Envía /power/on/toggle al Pico W.
    public void OnClick_PowerOn_Toggle()
    {
        PowerOnToggle();
    }

    // ONCLICK: Mantiene presionado POWER OFF. Envía /power/off/press al Pico W.
    public void OnClick_PowerOff_Presionar()
    {
        PowerOffPress();
    }

    // ONCLICK: Libera POWER OFF. Envía /power/off/release al Pico W.
    public void OnClick_PowerOff_Soltar()
    {
        PowerOffRelease();
    }

    // ONCLICK: Alterna POWER OFF entre presionado/liberado. Envía /power/off/toggle al Pico W.
    public void OnClick_PowerOff_Toggle()
    {
        PowerOffToggle();
    }

    // ONCLICK: Revisa si el Pico W / procesadora está conectado. Consulta /status.
    public void OnClick_CheckStatus_RevisarConexion()
    {
        CheckStatus();
    }

    // ONCLICK: Muestra manualmente el panel/imagen de la procesadora, solo si está conectada.
    public void OnClick_MostrarPanelProcesadora()
    {
        if (!processorOnline && !forceOnlineForTesting)
        {
            if (debugLogs)
                Debug.LogWarning("[LED] No se puede mostrar el panel porque la procesadora no está conectada.");

            if (controlledObject != null)
                controlledObject.SetActive(false);

            return;
        }

        ShowControlledObject();
    }

    // ONCLICK: Oculta manualmente el panel/imagen de la procesadora.
    public void OnClick_OcultarPanelProcesadora()
    {
        HideControlledObject();
    }

    // ONCLICK: Sincroniza el objeto/panel con el estado actual del Toggle MRTK3.
    public void OnClick_ActualizarPanelDesdeToggle()
    {
        UpdateControlledObjectFromToggle();
    }

    // =========================================================================
    // FUNCIONES ORIGINALES / COMPATIBILIDAD
    // Se mantienen para no romper botones antiguos ya asignados.
    // =========================================================================

    public void ShowControlledObject()
    {
        if (controlledObject != null)
            controlledObject.SetActive(true);
    }

    public void HideControlledObject()
    {
        if (controlledObject != null)
            controlledObject.SetActive(false);
    }

    // Botones normales del servidor Pico W.
    public void PressLED()
    {
        if (TryConsumeProcessorAction("led"))
            StartCoroutine(SendActionCoroutine("led", "LED"));
    }

    public void PressLEDPlus()
    {
        if (TryConsumeProcessorAction("led_plus"))
            StartCoroutine(SendActionCoroutine("led_plus", "LED PLUS"));
    }

    public void PressInOut()
    {
        if (TryConsumeProcessorAction("in_out"))
            StartCoroutine(SendActionCoroutine("in_out", "IN OUT"));
    }

    public void PressFrame()
    {
        if (TryConsumeProcessorAction("frame"))
            StartCoroutine(SendActionCoroutine("frame", "FRAME"));
    }

    public void PressLEDMinus()
    {
        if (TryConsumeProcessorAction("led_minus"))
            StartCoroutine(SendActionCoroutine("led_minus", "LED MINUS"));
    }

    public void PressWhiteBalance()
    {
        if (TryConsumeProcessorAction("white_balance"))
            StartCoroutine(SendActionCoroutine("white_balance", "WHITE BALANCE"));
    }

    // Encendido.
    public void PowerOnPress()
    {
        if (TryConsumeProcessorAction("power_on_press"))
            StartCoroutine(SendPowerOnPressCoroutine());
    }

    public void PowerOnRelease()
    {
        if (TryConsumeProcessorAction("power_on_release"))
            StartCoroutine(SendPowerOnReleaseCoroutine());
    }

    public void PowerOnToggle()
    {
        if (TryConsumeProcessorAction("power_on_toggle"))
            StartCoroutine(SendPowerOnToggleCoroutine());
    }

    // Apagado.
    public void PowerOffPress()
    {
        if (TryConsumeProcessorAction("power_off_press"))
            StartCoroutine(SendPowerOffPressCoroutine());
    }

    public void PowerOffRelease()
    {
        if (TryConsumeProcessorAction("power_off_release"))
            StartCoroutine(SendPowerOffReleaseCoroutine());
    }

    public void PowerOffToggle()
    {
        if (TryConsumeProcessorAction("power_off_toggle"))
            StartCoroutine(SendPowerOffToggleCoroutine());
    }

    public void CheckStatus()
    {
        if (!isActiveAndEnabled)
            return;

        StartCoroutine(CheckStatusCoroutine());
    }

    // Compatibilidad con tu mapeo anterior.
    public void SendButton1() => PressLED();
    public void SendButton2() => PressLEDPlus();
    public void SendButton3() => PressInOut();
    public void SendButton4() => PressFrame();
    public void SendButton5() => PressLEDMinus();
    public void SendButton6() => PressWhiteBalance();

    public void SendButton(string button)
    {
        if (string.IsNullOrWhiteSpace(button))
        {
            Debug.LogError("[LED] Button vacío.");
            return;
        }

        switch (button.Trim().ToLower())
        {
            case "1":
            case "led":
                PressLED();
                break;

            case "2":
            case "led_plus":
                PressLEDPlus();
                break;

            case "3":
            case "in_out":
                PressInOut();
                break;

            case "4":
            case "frame":
                PressFrame();
                break;

            case "5":
            case "led_minus":
                PressLEDMinus();
                break;

            case "6":
            case "white_balance":
                PressWhiteBalance();
                break;

            case "power_on_press":
                PowerOnPress();
                break;

            case "power_on_release":
                PowerOnRelease();
                break;

            case "power_on_toggle":
                PowerOnToggle();
                break;

            case "power_off_press":
                PowerOffPress();
                break;

            case "power_off_release":
                PowerOffRelease();
                break;

            case "power_off_toggle":
                PowerOffToggle();
                break;

            default:
                Debug.LogError($"[LED] Acción no válida: {button}");
                break;
        }
    }

    private bool TryConsumeProcessorAction(string actionKey)
    {
        if (!Application.isPlaying)
            return true;

        float now = Time.unscaledTime;
        if (lastProcessorActionKey == actionKey &&
            now - lastProcessorActionTime < Mathf.Max(0.05f, processorActionDebounceSeconds))
        {
            return false;
        }

        lastProcessorActionKey = actionKey;
        lastProcessorActionTime = now;
        return true;
    }

    private IEnumerator SendActionCoroutine(string action, string label)
    {
        string url = BuildUrl($"/press/{UnityWebRequest.EscapeURL(action)}");
        yield return StartCoroutine(SendGetRequest(url, label, false));
    }

    private IEnumerator SendPowerOnPressCoroutine()
    {
        string url = BuildUrl("/power/on/press");
        yield return StartCoroutine(SendGetRequest(url, "POWER ON PRESS", false));
    }

    private IEnumerator SendPowerOnReleaseCoroutine()
    {
        string url = BuildUrl("/power/on/release");
        yield return StartCoroutine(SendGetRequest(url, "POWER ON RELEASE", false));
    }

    private IEnumerator SendPowerOnToggleCoroutine()
    {
        string url = BuildUrl("/power/on/toggle");
        yield return StartCoroutine(SendGetRequest(url, "POWER ON TOGGLE", false));
    }

    private IEnumerator SendPowerOffPressCoroutine()
    {
        string url = BuildUrl("/power/off/press");
        yield return StartCoroutine(SendGetRequest(url, "POWER OFF PRESS", false));
    }

    private IEnumerator SendPowerOffReleaseCoroutine()
    {
        string url = BuildUrl("/power/off/release");
        yield return StartCoroutine(SendGetRequest(url, "POWER OFF RELEASE", false));
    }

    private IEnumerator SendPowerOffToggleCoroutine()
    {
        string url = BuildUrl("/power/off/toggle");
        yield return StartCoroutine(SendGetRequest(url, "POWER OFF TOGGLE", false));
    }

    private IEnumerator CheckStatusCoroutine()
    {
        if (isCheckingStatus)
            yield break;

        isCheckingStatus = true;
        yield return StartCoroutine(ProbeServerCoroutine());
        isCheckingStatus = false;
    }

    private IEnumerator ProbeServerCoroutine()
    {
        bool reachedServer = false;
        List<string> paths = GetStatusProbePaths();

        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            string url = BuildUrl(path);
            bool finished = false;
            bool reachable = false;
            long code = 0;
            string error = "";

            yield return StartCoroutine(SendGetRequest(url, $"STATUS {path}", true, (resultReachable, resultCode, resultError) =>
            {
                reachable = resultReachable;
                code = resultCode;
                error = resultError;
                finished = true;
            }));

            if (!finished)
                continue;

            if (reachable)
            {
                reachedServer = true;

                if (debugLogs)
                    Debug.Log($"[LED] Server online via {path}. HTTP {code}");

                break;
            }

            if (debugLogs)
                Debug.LogWarning($"[LED] Probe failed: {path}. Code: {code}. Error: {error}");
        }

        if (reachedServer)
        {
            SetConnectedUI();
            ApplyProcessorAvailability(true);
        }
        else
        {
            SetWaitingUI();
            ApplyProcessorAvailability(false);
        }
    }

    private List<string> GetStatusProbePaths()
    {
        List<string> paths = new List<string>();

        if (statusProbePaths != null)
        {
            for (int i = 0; i < statusProbePaths.Length; i++)
            {
                string path = NormalizePath(statusProbePaths[i]);

                if (!string.IsNullOrEmpty(path) && !paths.Contains(path))
                    paths.Add(path);
            }
        }

        AddDefaultProbePath(paths, "/status");
        AddDefaultProbePath(paths, "/");
        AddDefaultProbePath(paths, "/health");
        AddDefaultProbePath(paths, "/ping");

        return paths;
    }

    private static void AddDefaultProbePath(List<string> paths, string path)
    {
        if (!paths.Contains(path))
            paths.Add(path);
    }

    private string BuildUrl(string path)
    {
        string normalizedPath = NormalizePath(path);
        string separator = normalizedPath.Contains("?") ? "&" : "?";
        return $"{BaseUrl}{normalizedPath}{separator}t={Time.realtimeSinceStartup}";
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "/";

        path = path.Trim();

        if (!path.StartsWith("/"))
            path = "/" + path;

        return path;
    }

    private IEnumerator SendGetRequest(string url, string label, bool updateConnectionUI)
    {
        yield return StartCoroutine(SendGetRequest(url, label, updateConnectionUI, null));
    }

    private IEnumerator SendGetRequest(string url, string label, bool updateConnectionUI, Action<bool, long, string> completed)
    {
        if (debugLogs)
            Debug.Log($"[LED] Enviando {label}: {url}");

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = Mathf.CeilToInt(timeoutSeconds);
            request.SetRequestHeader("Cache-Control", "no-cache");
            request.SetRequestHeader("Pragma", "no-cache");

            yield return request.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
            bool connectionFailed =
                request.result == UnityWebRequest.Result.ConnectionError ||
                request.result == UnityWebRequest.Result.DataProcessingError;

            bool protocolError = request.result == UnityWebRequest.Result.ProtocolError;
#else
            bool connectionFailed = request.isNetworkError;
            bool protocolError = request.isHttpError;
#endif

            long code = request.responseCode;
            string text = request.downloadHandler != null ? request.downloadHandler.text : "";
            bool reachedServer = !connectionFailed && code > 0;
            bool hasError = connectionFailed || protocolError;

            if (hasError)
            {
                if (debugLogs)
                {
                    Debug.LogError($"[LED] ERROR {label}");
                    Debug.LogError($"[LED] URL: {url}");
                    Debug.LogError($"[LED] Code: {code}");
                    Debug.LogError($"[LED] Error: {request.error}");
                    Debug.LogError($"[LED] Body: {text}");
                }

                if (updateConnectionUI)
                    SetWaitingUI();

                ApplyProcessorAvailability(reachedServer);
                completed?.Invoke(reachedServer, code, request.error);
            }
            else
            {
                if (debugLogs)
                {
                    Debug.Log($"[LED] OK {label}");
                    Debug.Log($"[LED] Code: {code}");
                    Debug.Log($"[LED] Body: {text}");
                }

                if (updateConnectionUI)
                    SetConnectedUI();

                ApplyProcessorAvailability(true);
                completed?.Invoke(true, code, "");
            }
        }
    }
}
