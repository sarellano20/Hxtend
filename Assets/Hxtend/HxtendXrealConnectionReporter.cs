using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class HxtendXrealConnectionReporter : MonoBehaviour
{
    private const string ReporterName = "HxtendXrealConnectionReporter";

    [Header("HxTend Box")]
    [Tooltip("IP del puente local de HXTEND.")]
    [SerializeField] private string boxIp = "192.168.8.237";
    [SerializeField] private int boxPort = 8765;
    [SerializeField] private int realtimeServerPort = 18000;
    [SerializeField] private int dashboardWebPort = 3000;
    [SerializeField] private string[] dashboardHosts = { "192.168.8.237" };
    [SerializeField] private bool alsoReportDashboardStateToBoxIp = false;
    [Tooltip("Solo activar si jc_api no publica la presencia del Beam. jc_api es el publicador único por defecto.")]
    [SerializeField] private bool reportDashboardState = false;

    [Header("Device")]
    [SerializeField] private string glassesName = "HXTEND Glasses";

    [Header("Timing")]
    [SerializeField] private float firstSendDelay = 0.75f;
    [SerializeField] private float retryEverySeconds = 3f;
    [SerializeField] private bool keepAlive = true;

    private Coroutine reportRoutine;
    private Coroutine disconnectRoutine;
    private bool appIsQuitting;
    private bool isReportingConnected;
    private bool reportingAllowed;
    private bool hasReportedConnected;

    private string clientId;
    private string deviceId;
    private float connectedSince;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        // Keep the reporter dormant at app bootstrap. The HxTend box must only
        // mark the XREAL as connected after QR pairing succeeds.
    }

    public static HxtendXrealConnectionReporter EnsureReporter()
    {
        HxtendXrealConnectionReporter existing = FindObjectOfType<HxtendXrealConnectionReporter>(true);
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            existing.enabled = true;
            return existing;
        }

        GameObject reporterObject = new GameObject(ReporterName);
        DontDestroyOnLoad(reporterObject);
        return reporterObject.AddComponent<HxtendXrealConnectionReporter>();
    }

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(clientId))
            // Keep the reporter on the same socket identity as jc_api. Both
            // components may report one Beam Pro, while different Beam Pros
            // still remain distinct through their device unique identifier.
            clientId = HxtendXrealDeviceProfile.ResolveSocketId(SystemInfo.deviceUniqueIdentifier);

        if (string.IsNullOrWhiteSpace(deviceId))
            deviceId = HxtendXrealDeviceProfile.ResolveDeviceId(SystemInfo.deviceUniqueIdentifier);

        glassesName = HxtendXrealDeviceProfile.ResolveDeviceName(glassesName);

        if (connectedSince <= 0f)
            connectedSince = Time.realtimeSinceStartup;
    }

    private void OnEnable()
    {
    }

    private void Start()
    {
    }

    private void OnDisable()
    {
        if (Application.isPlaying && !appIsQuitting && hasReportedConnected)
            ReportDisconnectedNow();
    }

    public void BeginReporting()
    {
        reportingAllowed = true;
        connectedSince = Time.realtimeSinceStartup;
        StartReporting();
    }

    public void StopAndReportDisconnected()
    {
        reportingAllowed = false;
        if (hasReportedConnected)
            ReportDisconnectedNow();
        else
            StopReporting();
    }

    private void StartReporting()
    {
        if (!Application.isPlaying || !reportingAllowed || reportRoutine != null)
            return;

        isReportingConnected = true;
        hasReportedConnected = true;
        reportRoutine = StartCoroutine(ReportConnectedLoop());
    }

    private void StopReporting()
    {
        if (reportRoutine == null)
            return;

        StopCoroutine(reportRoutine);
        reportRoutine = null;
    }

    private IEnumerator ReportConnectedLoop()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, firstSendDelay));

        while (true)
        {
            yield return SendGateState(true);
            if (reportDashboardState)
            {
                yield return SendDashboardStateEverywhere("/xreal/connect");
                yield return SendDashboardStateEverywhere("/xreal/status-update");
            }

            if (!keepAlive)
                yield break;

            yield return new WaitForSeconds(Mathf.Max(1f, retryEverySeconds));
        }
    }

    private IEnumerator SendGateState(bool connected)
    {
        string endpoint = connected ? "xreal-connected" : "xreal-disconnected";
        glassesName = HxtendXrealDeviceProfile.ResolveDeviceName(glassesName);
        string encodedName = UnityWebRequest.EscapeURL(glassesName);
        string url = $"http://{boxIp}:{boxPort}/{endpoint}?name={encodedName}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            Debug.Log("HxTend device report OK: " + endpoint + " | " + glassesName);
            else
            Debug.LogWarning("HxTend device report failed: " + request.error + " | " + url);
        }
    }

    private IEnumerator SendDashboardStateEverywhere(string path)
    {
        HashSet<string> hosts = new HashSet<string>();
        if (dashboardHosts != null)
        {
            for (int i = 0; i < dashboardHosts.Length; i++)
                AddHost(hosts, dashboardHosts[i]);
        }

        if (alsoReportDashboardStateToBoxIp)
            AddHost(hosts, boxIp);

        foreach (string host in hosts)
        {
            // The realtime server is the single source of truth for device
            // presence. Posting the same device to the dashboard API as well
            // creates duplicate cards and unnecessary traffic.
            yield return SendDashboardState($"http://{host}:{realtimeServerPort}{path}", path);
        }
    }

    private static void AddHost(HashSet<string> hosts, string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return;

        hosts.Add(host.Trim());
    }

    private IEnumerator SendDashboardState(string url, string label)
    {
        int connectedSeconds = Mathf.Max(0, Mathf.RoundToInt(Time.realtimeSinceStartup - connectedSince));
        string deviceName = PlayerPrefs.GetString(
            HxtendQrPairingClient.DeviceNameKey,
            string.IsNullOrWhiteSpace(SystemInfo.deviceName) ? glassesName : SystemInfo.deviceName);
        deviceName = HxtendXrealDeviceProfile.ResolveDeviceName(
            string.IsNullOrWhiteSpace(deviceName) ? glassesName : deviceName);
        string json = "{\"socketId\":\"" + EscapeJson(clientId) + "\",\"deviceId\":\"" + EscapeJson(deviceId) + "\",\"deviceName\":\"" + EscapeJson(deviceName) + "\",\"connectedSeconds\":" + connectedSeconds + ",\"battery\":0}";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 2;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success && request.responseCode >= 200 && request.responseCode < 300)
            Debug.Log("HxTend dashboard report OK: " + label + " | " + url);
            else
            Debug.LogWarning("HxTend dashboard report failed: " + request.responseCode + " " + request.error + " | " + url);
        }
    }

    private void ReportDisconnectedNow()
    {
        StopReporting();
        isReportingConnected = false;

        if (!Application.isPlaying)
            return;

        if (disconnectRoutine != null)
            StopCoroutine(disconnectRoutine);

        disconnectRoutine = StartCoroutine(ReportDisconnectedRoutine());
    }

    private IEnumerator ReportDisconnectedRoutine()
    {
        yield return SendGateState(false);
        if (reportDashboardState)
            yield return SendDashboardStateEverywhere("/xreal/disconnect");
        disconnectRoutine = null;
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            if (hasReportedConnected)
                ReportDisconnectedNow();
        }
        else if (reportingAllowed && !isReportingConnected)
        {
            connectedSince = Time.realtimeSinceStartup;
            StartReporting();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            if (hasReportedConnected)
                ReportDisconnectedNow();
        }
        else
        {
            if (reportingAllowed && !isReportingConnected)
            {
                connectedSince = Time.realtimeSinceStartup;
                StartReporting();
            }
        }
    }

    private static string EscapeJson(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private void OnApplicationQuit()
    {
        appIsQuitting = true;
        if (hasReportedConnected)
            ReportDisconnectedNow();
    }
}
