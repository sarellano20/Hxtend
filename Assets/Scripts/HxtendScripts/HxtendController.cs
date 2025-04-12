using UnityEngine;
using TMPro;
using UnityEngine.Networking;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class HxTendController : MonoBehaviour
{
    public TMP_Text devicesText;          // Para mostrar los dispositivos USB conectados
    public TMP_Text screensText;          // Para mostrar las pantallas disponibles
    public TMP_Text mappingsText;         // Para mostrar la asignación de dispositivos
    public Button assignButton;           // Botón para asignar dispositivo a pantalla
    public Button resetButton;            // Botón para resetear pantalla
    public TMP_Dropdown deviceDropdown;   // Dropdown para seleccionar dispositivo USB
    public TMP_Dropdown screenDropdown;   // Dropdown para seleccionar pantalla

    private string apiUrl = "http://192.168.110.143:8000";  // Dirección de la API
    private List<string> deviceIdentifiers = new List<string>();  // Lista para almacenar los identificadores de los dispositivos
    private List<string> screenIndices = new List<string>();     // Lista para almacenar los índices de las pantallas

    // Para obtener los dispositivos USB
    IEnumerator GetDevices()
    {
        UnityWebRequest request = UnityWebRequest.Get(apiUrl + "/devices");
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            string jsonResponse = request.downloadHandler.text;
            devicesText.text = "Dispositivos USB Conectados:\n" + jsonResponse;

            // Verificar si la respuesta está vacía o no contiene dispositivos
            if (string.IsNullOrEmpty(jsonResponse))
            {
                devicesText.text = "Respuesta vacía.";
                yield break; // Termina la ejecución si no hay respuesta válida
            }

            try
            {
                // Ajuste para formatear la respuesta y evitar errores
                DevicesResponse devicesResponse = JsonUtility.FromJson<DevicesResponse>("{\"devices\":" + jsonResponse + "}"); 
                if (devicesResponse.devices == null || devicesResponse.devices.Length == 0)
                {
                    devicesText.text = "No se encontraron dispositivos.";
                    yield break; // Termina si no hay dispositivos
                }

                // Llenar el Dropdown con los dispositivos
                deviceIdentifiers.Clear();
                foreach (var device in devicesResponse.devices)
                {
                    deviceIdentifiers.Add(device.name);
                }
                deviceDropdown.ClearOptions();
                deviceDropdown.AddOptions(deviceIdentifiers);
            }
            catch (System.Exception ex)
            {
                devicesText.text = "Error al procesar la respuesta: " + ex.Message;
            }
        }
        else
        {
            devicesText.text = "Error al obtener dispositivos.";
        }
    }

    // Para obtener las pantallas disponibles
    IEnumerator GetScreens()
    {
        UnityWebRequest request = UnityWebRequest.Get(apiUrl + "/screens");
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            string jsonResponse = request.downloadHandler.text;
            screensText.text = "Pantallas Disponibles:\n" + jsonResponse;

            // Verificar si la respuesta es válida
            if (string.IsNullOrEmpty(jsonResponse))
            {
                screensText.text = "Respuesta vacía.";
                yield break; // Termina si no hay respuesta válida
            }

            // Parsear las pantallas y llenar el Dropdown
            screenIndices.Clear();
            int screenCount = int.Parse(jsonResponse);  // Suponemos que la respuesta es un número de pantallas
            for (int i = 0; i < screenCount; i++)
            {
                screenIndices.Add("Pantalla " + i);  // Asumimos que las pantallas son numeradas de 0 en adelante
            }
            screenDropdown.ClearOptions();
            screenDropdown.AddOptions(screenIndices);
        }
        else
        {
            screensText.text = "Error al obtener pantallas.";
        }
    }

    // Para mostrar la asignación de dispositivos
    IEnumerator GetMappings()
    {
        UnityWebRequest request = UnityWebRequest.Get(apiUrl + "/mappings");
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            string jsonResponse = request.downloadHandler.text;
            mappingsText.text = "Asignaciones de Dispositivos:\n" + jsonResponse;
        }
        else
        {
            mappingsText.text = "Error al obtener asignaciones.";
        }
    }

    // Para asignar un dispositivo a una pantalla
    IEnumerator AssignDeviceToScreen(int screenIndex, int usbIndex)
    {
        UnityWebRequest request = UnityWebRequest.Get(apiUrl + "/setdevice/" + screenIndex + "/" + usbIndex);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Debug.Log("Dispositivo asignado correctamente.");
        }
        else
        {
            Debug.Log("Error al asignar dispositivo.");
        }
    }

    // Para resetear una pantalla
    IEnumerator ResetScreen(int screenIndex)
    {
        UnityWebRequest request = UnityWebRequest.Get(apiUrl + "/resetscreen/" + screenIndex);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Debug.Log("Pantalla resetada correctamente.");
        }
        else
        {
            Debug.Log("Error al resetear pantalla.");
        }
    }

    // Función para el botón de asignación
    public void OnAssignButtonClicked()
    {
        int screenIndex = screenDropdown.value;  // El índice de la pantalla seleccionada
        int usbIndex = deviceDropdown.value;     // El índice del dispositivo USB seleccionado
        StartCoroutine(AssignDeviceToScreen(screenIndex, usbIndex));
    }

    // Función para el botón de resetear pantalla
    public void OnResetButtonClicked()
    {
        int screenIndex = screenDropdown.value;  // El índice de la pantalla seleccionada
        StartCoroutine(ResetScreen(screenIndex));
    }

    // Estructura para la respuesta de dispositivos (de acuerdo al formato de JSON recibido)
    [System.Serializable]
    public class DevicesResponse
    {
        public Device[] devices;  // Arreglo de dispositivos
    }

    [System.Serializable]
    public class Device
    {
        public string identifier;
        public string name;
        public string index;
    }

    // Inicialización
    void Start()
    {
        // Verificar si los objetos están asignados
        if (devicesText == null || deviceDropdown == null || screensText == null || screenDropdown == null)
        {
            Debug.LogError("Algunos objetos no están asignados en el Inspector.");
            return;
        }

        // Llamar a las corutinas para obtener los datos
        StartCoroutine(GetDevices());
        StartCoroutine(GetScreens());
        StartCoroutine(GetMappings());

        // Añadir los listeners de los botones
        if (assignButton != null)
            assignButton.onClick.AddListener(OnAssignButtonClicked);
        if (resetButton != null)
            resetButton.onClick.AddListener(OnResetButtonClicked);
    }
}
