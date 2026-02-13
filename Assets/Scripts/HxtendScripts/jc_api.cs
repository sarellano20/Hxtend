using SocketIOClient;
using UnityEngine;
using System;
using System.Collections;
using UnityEngine.Networking;

public class jc_api : MonoBehaviour
{
    private SocketIOUnity socket;

    public GameObject webViewContainer;   // Monitor 1 (slot 1)
    public GameObject webViewContainer2;  // Monitor 2 (slot 2)
    public GameObject loadingIndicator;   // IndeterminateLoader de MRTK

    private string apiUrl = "http://192.168.60.103:8000/mappings";
    private Coroutine mappingCoroutine;

    [Header("Audio Cue IDs (AudioCueManager)")]
    [SerializeField] private string cueBothMonitorsConnected = "monitor_connected";
    [SerializeField] private string cueFirstMonitorEver = "first_monitor_ever";

    // Para detectar cambios de estado (audio)
    private bool lastConnected1 = false;
    private bool lastConnected2 = false;

    // Para evitar doble "PlayOnce" si ambos aparecen en el mismo update
    private bool firstEverTriggeredThisRun = false;

    // ====== Slots originales ======
    private Vector3 slot1Pos;
    private Quaternion slot1Rot;
    private Vector3 slot1Scale;

    private Vector3 slot2Pos;
    private Quaternion slot2Rot;
    private Vector3 slot2Scale;

    private bool slotsSaved = false;

    [Header("Animation")]
    [Tooltip("Tiempo de animación cuando el monitor cambia de slot.")]
    [SerializeField] private float moveDuration = 0.35f;

    [Tooltip("Curva de suavizado (ease in/out). Si la dejas vacía, usa SmoothStep.")]
    [SerializeField] private AnimationCurve easeCurve;

    private Coroutine anim1;
    private Coroutine anim2;

    private enum LayoutMode
    {
        None,
        BothNormal,
        Only1Normal,
        Only2As1
    }

    private LayoutMode currentMode = LayoutMode.None;

    void Start()
    {
        socket = new SocketIOUnity("http://192.168.60.103:9000", new SocketIOOptions());

        socket.OnConnected += (sender, e) => OnConnected();
        socket.On("device-assigned", OnDeviceAssigned);
        socket.On("device-disconnected", OnDeviceDisconnected);

        socket.Connect();

        if (webViewContainer != null) webViewContainer.SetActive(false);
        if (webViewContainer2 != null) webViewContainer2.SetActive(false);
        if (loadingIndicator != null) loadingIndicator.SetActive(true);

        SaveOriginalSlots();

        lastConnected1 = false;
        lastConnected2 = false;

        mappingCoroutine = StartCoroutine(AutoCheckDeviceMappings());
    }

    private void SaveOriginalSlots()
    {
        if (slotsSaved) return;

        if (webViewContainer != null)
        {
            slot1Pos = webViewContainer.transform.position;
            slot1Rot = webViewContainer.transform.rotation;
            slot1Scale = webViewContainer.transform.localScale;
        }

        if (webViewContainer2 != null)
        {
            slot2Pos = webViewContainer2.transform.position;
            slot2Rot = webViewContainer2.transform.rotation;
            slot2Scale = webViewContainer2.transform.localScale;
        }

        slotsSaved = true;
    }

    private void OnConnected()
    {
        Debug.Log("Conectado al servidor");
    }

    private void OnDeviceAssigned(SocketIOResponse e)
    {
        Debug.Log("Dispositivo asignado, verificando estado...");
        StartCoroutine(CheckDeviceMappings());
    }

    private void OnDeviceDisconnected(SocketIOResponse e)
    {
        Debug.Log("Dispositivo desconectado, verificando estado...");
        StartCoroutine(CheckDeviceMappings());
    }

    private IEnumerator AutoCheckDeviceMappings()
    {
        while (true)
        {
            yield return CheckDeviceMappings();
            yield return new WaitForSeconds(2f);
        }
    }

    private IEnumerator CheckDeviceMappings()
    {
        using (UnityWebRequest request = UnityWebRequest.Get(apiUrl))
        {
            Debug.Log("Obteniendo mappings...");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Error al obtener mappings: " + request.error);
            }
            else
            {
                string jsonResponse = request.downloadHandler.text;
                Debug.Log("Respuesta de API: " + jsonResponse);
                ProcessMappings(jsonResponse);
            }
        }
    }

    private void ProcessMappings(string jsonResponse)
    {
        try
        {
            Debug.Log("Procesando JSON...");
            Mapping[] mappings = JsonUtility.FromJson<MappingArray>("{\"items\":" + jsonResponse + "}").items;

            bool connected1 = false;
            bool connected2 = false;

            if (mappings != null)
            {
                if (mappings.Length > 0 && mappings[0].device != -1 && mappings[0].waiting_reconnection == 0)
                    connected1 = true;

                if (mappings.Length > 1 && mappings[1].device != -1 && mappings[1].waiting_reconnection == 0)
                    connected2 = true;
            }

            HandleAudio(connected1, connected2);
            ApplyMonitorLayoutAnimated(connected1, connected2);

            if (loadingIndicator != null)
                loadingIndicator.SetActive(!(connected1 || connected2));
        }
        catch (Exception ex)
        {
            Debug.LogError("Error al procesar JSON: " + ex.Message);
        }
    }

    private void ApplyMonitorLayoutAnimated(bool connected1, bool connected2)
    {
        int count = (connected1 ? 1 : 0) + (connected2 ? 1 : 0);

        LayoutMode newMode;
        if (count == 0) newMode = LayoutMode.None;
        else if (count == 2) newMode = LayoutMode.BothNormal;
        else if (connected1) newMode = LayoutMode.Only1Normal;
        else newMode = LayoutMode.Only2As1;

        // Si el modo no cambió, no animamos ni tocamos transforms (evita jitter cada 2s)
        if (newMode == currentMode)
        {
            // Solo ajusta visibilidad por si algo externo lo cambió
            ApplyVisibilityForMode(newMode);
            return;
        }

        currentMode = newMode;

        // Visibilidad primero (para que se vea la animación)
        ApplyVisibilityForMode(newMode);

        // Animaciones / posiciones por modo
        if (!slotsSaved) SaveOriginalSlots();

        switch (newMode)
        {
            case LayoutMode.None:
                // Opcional: podrías parar anims y resetear a slots, pero no es necesario
                StopAnim(ref anim1);
                StopAnim(ref anim2);
                break;

            case LayoutMode.BothNormal:
                // Ambos vuelven a sus slots
                AnimateToSlot(webViewContainer, slot1Pos, slot1Rot, slot1Scale, ref anim1);
                AnimateToSlot(webViewContainer2, slot2Pos, slot2Rot, slot2Scale, ref anim2);
                break;

            case LayoutMode.Only1Normal:
                // Monitor1 al slot1, monitor2 se oculta
                AnimateToSlot(webViewContainer, slot1Pos, slot1Rot, slot1Scale, ref anim1);

                // Si quieres, puedes regresarlo al slot2 aunque esté oculto (queda limpio)
                AnimateToSlot(webViewContainer2, slot2Pos, slot2Rot, slot2Scale, ref anim2);
                break;

            case LayoutMode.Only2As1:
                // Monitor2 se mueve al slot1, monitor1 se oculta
                AnimateToSlot(webViewContainer2, slot1Pos, slot1Rot, slot1Scale, ref anim2);

                // Limpieza: monitor1 vuelve a slot1 aunque esté oculto
                AnimateToSlot(webViewContainer, slot1Pos, slot1Rot, slot1Scale, ref anim1);
                break;
        }
    }

    private void ApplyVisibilityForMode(LayoutMode mode)
    {
        switch (mode)
        {
            case LayoutMode.None:
                SetWebViewVisibility(webViewContainer, false);
                SetWebViewVisibility(webViewContainer2, false);
                break;

            case LayoutMode.BothNormal:
                SetWebViewVisibility(webViewContainer, true);
                SetWebViewVisibility(webViewContainer2, true);
                break;

            case LayoutMode.Only1Normal:
                SetWebViewVisibility(webViewContainer, true);
                SetWebViewVisibility(webViewContainer2, false);
                break;

            case LayoutMode.Only2As1:
                SetWebViewVisibility(webViewContainer, false);
                SetWebViewVisibility(webViewContainer2, true);
                break;
        }
    }

    private void AnimateToSlot(GameObject go, Vector3 pos, Quaternion rot, Vector3 scale, ref Coroutine routine)
    {
        if (go == null) return;

        StopAnim(ref routine);
        routine = StartCoroutine(AnimateTransform(go.transform, pos, rot, scale, moveDuration));
    }

    private void StopAnim(ref Coroutine c)
    {
        if (c != null)
        {
            StopCoroutine(c);
            c = null;
        }
    }

    private IEnumerator AnimateTransform(Transform t, Vector3 targetPos, Quaternion targetRot, Vector3 targetScale, float duration)
    {
        if (t == null) yield break;

        // Si duration es muy bajo, aplica directo
        if (duration <= 0.001f)
        {
            t.position = targetPos;
            t.rotation = targetRot;
            t.localScale = targetScale;
            yield break;
        }

        Vector3 startPos = t.position;
        Quaternion startRot = t.rotation;
        Vector3 startScale = t.localScale;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);

            // easing
            float e = (easeCurve != null && easeCurve.length > 0) ? easeCurve.Evaluate(p) : Mathf.SmoothStep(0f, 1f, p);

            t.position = Vector3.Lerp(startPos, targetPos, e);
            t.rotation = Quaternion.Slerp(startRot, targetRot, e);
            t.localScale = Vector3.Lerp(startScale, targetScale, e);

            yield return null;
        }

        // snap final
        t.position = targetPos;
        t.rotation = targetRot;
        t.localScale = targetScale;
    }

    private void HandleAudio(bool connected1, bool connected2)
    {
        bool anyJustBecameConnected =
            ((!lastConnected1 && connected1) || (!lastConnected2 && connected2));

        if (anyJustBecameConnected && !firstEverTriggeredThisRun)
        {
            firstEverTriggeredThisRun = true;
            TryPlayCueOnce(cueFirstMonitorEver);
        }

        bool bothNow = connected1 && connected2;
        bool bothBefore = lastConnected1 && lastConnected2;

        if (!bothBefore && bothNow)
        {
            TryPlayCue(cueBothMonitorsConnected);
        }

        lastConnected1 = connected1;
        lastConnected2 = connected2;
    }

    private void TryPlayCue(string id)
    {
        if (AudioCueManager.Instance != null)
            AudioCueManager.Instance.Play(id);
        else
            Debug.LogWarning("[jc_api] No existe AudioCueManager en escena (Instance null).");
    }

    private void TryPlayCueOnce(string id)
    {
        if (AudioCueManager.Instance != null)
            AudioCueManager.Instance.PlayOnce(id);
        else
            Debug.LogWarning("[jc_api] No existe AudioCueManager en escena (Instance null).");
    }

    private void SetWebViewVisibility(GameObject webView, bool shouldShow)
    {
        if (webView == null) return;

        if (webView.activeSelf != shouldShow)
        {
            webView.SetActive(shouldShow);
            Debug.Log(webView.name + " ahora está " + (shouldShow ? "VISIBLE" : "OCULTO"));
        }
    }

    private void OnDestroy()
    {
        if (mappingCoroutine != null)
        {
            StopCoroutine(mappingCoroutine);
            mappingCoroutine = null;
        }

        StopAnim(ref anim1);
        StopAnim(ref anim2);
    }
}

[System.Serializable]
public class Mapping
{
    public int waiting_reconnection;
    public int device;
    public int screen;
}

[System.Serializable]
public class MappingArray
{
    public Mapping[] items;
}
