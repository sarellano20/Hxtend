using SocketIOClient;
using UnityEngine;
//using Vuplex.WebView;
using System;
using System.Collections;
using UnityEngine.Networking;
using Microsoft.MixedReality.Toolkit.UI; // Para el IndeterminateLoader

public class jc_api : MonoBehaviour
{
    private SocketIOUnity socket;
    public GameObject webViewContainer; // Objeto 1
    public GameObject webViewContainer2; // Objeto 2
    public GameObject loadingIndicator; // IndeterminateLoader de MRTK
    private string apiUrl = "http://192.168.60.100:8000/mappings";
    private Coroutine mappingCoroutine;
//http://10.42.0.1:8001/feed
    void Start()
    {
        // Inicializar la conexión con el servidor
        socket = new SocketIOUnity("http://192.168.60.100:9000", new SocketIOOptions());

        // Conectar eventos
        socket.OnConnected += (sender, e) => OnConnected();
        socket.On("device-assigned", OnDeviceAssigned);
        socket.On("device-disconnected", OnDeviceDisconnected);

        // Conectar al servidor
        socket.Connect();

        // Asegurar que los webView estén ocultos al inicio
        webViewContainer.SetActive(false);
        webViewContainer2.SetActive(false);
        loadingIndicator.SetActive(true); // Mostrar el indicador de carga

        // Iniciar verificación en tiempo real
        mappingCoroutine = StartCoroutine(AutoCheckDeviceMappings());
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

            // Validar las condiciones para cada dispositivo de forma individual
            bool shouldShowScreen1 = false;
            bool shouldShowScreen2 = false;

            // Verificamos las condiciones para cada dispositivo y asignamos visibilidad
            if (mappings.Length > 0 && mappings[0].device != -1 && mappings[0].waiting_reconnection == 0)
            {
                shouldShowScreen1 = true;
            }

            if (mappings.Length > 1 && mappings[1].device != -1 && mappings[1].waiting_reconnection == 0)
            {
                shouldShowScreen2 = true;
            }

            // Aplicar visibilidad a los objetos
            SetWebViewVisibility(webViewContainer, shouldShowScreen1);
            SetWebViewVisibility(webViewContainer2, shouldShowScreen2);

            // Controlar la visibilidad del indicador de carga
            loadingIndicator.SetActive(!(shouldShowScreen1 || shouldShowScreen2));
        }
        catch (Exception ex)
        {
            Debug.LogError("Error al procesar JSON: " + ex.Message);
        }
    }

    private void SetWebViewVisibility(GameObject webView, bool shouldShow)
    {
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
        }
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
