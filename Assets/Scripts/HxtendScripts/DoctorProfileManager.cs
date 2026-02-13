using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;

// ✅ MRTK
using Microsoft.MixedReality.Toolkit.UI;

public class DoctorProfileManager : MonoBehaviour
{
    public DoctorProfile profileTemplate;
    public Transform container;
    public float spacing = 1.5f;
    public string apiUrl = "http://192.168.110.19:3000/get_users";
    public TextMeshProUGUI loadingText;

    private string jsonPath => Path.Combine(Application.persistentDataPath, "doctores.json");
    private string imagePath => Path.Combine(Application.persistentDataPath, "images");

    private Coroutine autoRefreshCoroutine = null;
    private bool yaSeCargaron = false;

    [Header("Dynamic Pressable Buttons (MRTK)")]
    public GameObject pressableButtonPrefab;
    public Vector3 buttonLocalOffset = new Vector3(0f, 0f, -0.02f);
    public Vector3 buttonLocalScale = Vector3.one;

    private UserProfileSelector userProfileSelector;

    void Start()
    {
        if (loadingText != null)
        {
            loadingText.gameObject.SetActive(true);
            loadingText.text = "Initializing...";
        }

        userProfileSelector = FindObjectOfType<UserProfileSelector>();
        autoRefreshCoroutine = StartCoroutine(CargaCiclicaCada5s());
    }

    IEnumerator CargaCiclicaCada5s()
    {
        while (!yaSeCargaron)
        {
            yield return StartCoroutine(CargarPerfiles(true));
            yield return new WaitForSeconds(5f);
        }
    }

    public void ActualizarDoctores()
    {
        if (autoRefreshCoroutine != null)
        {
            StopCoroutine(autoRefreshCoroutine);
            autoRefreshCoroutine = null;
        }

        StartCoroutine(CargarPerfiles(false));
    }

    IEnumerator CargarPerfiles(bool esCargaInicial)
    {
        if (loadingText != null)
        {
            loadingText.gameObject.SetActive(true);
            loadingText.text = "Loading profiles...";
        }

        yield return new WaitForSeconds(1.5f);

        yield return StartCoroutine(FetchDoctors());

        bool hayPerfiles = false;
        yield return StartCoroutine(CargarDesdeCache(result => hayPerfiles = result));

        if (loadingText != null)
        {
            if (!hayPerfiles)
            {
                loadingText.gameObject.SetActive(true);
                loadingText.text = "No registered profiles";
            }
            else
            {
                loadingText.gameObject.SetActive(false);
            }
        }

        if (hayPerfiles && !yaSeCargaron)
            yaSeCargaron = true;
    }

    // ✅ Construye base URL desde apiUrl
    private string GetBaseUrlFromApi(string fullApiUrl)
    {
        // Ej: http://192.168.110.19:3000/get_users -> http://192.168.110.19:3000
        var uri = new System.Uri(fullApiUrl);
        return uri.Scheme + "://" + uri.Host + ":" + uri.Port;
    }

    IEnumerator FetchDoctors()
    {
        using (UnityWebRequest request = UnityWebRequest.Get(apiUrl))
        {
            request.timeout = 15;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("Sin conexión. No se pudo obtener datos del servidor: " + request.error);
                yield break; // se queda con cache local
            }

            string json = "{\"doctors\":" + request.downloadHandler.text + "}";

            try
            {
                File.WriteAllText(jsonPath, json);
                Debug.Log("JSON guardado en: " + jsonPath);
            }
            catch (System.Exception e)
            {
                Debug.LogError("Error al guardar JSON: " + e.Message);
                yield break;
            }

            if (!Directory.Exists(imagePath))
            {
                try
                {
                    Directory.CreateDirectory(imagePath);
                    Debug.Log("Directorio de imágenes creado: " + imagePath);
                }
                catch (System.Exception e)
                {
                    Debug.LogError("Error al crear directorio: " + e.Message);
                    yield break;
                }
            }

            DoctorDataList doctorList = JsonUtility.FromJson<DoctorDataList>(json);
            if (doctorList == null || doctorList.doctors == null) yield break;

            string baseUrl = GetBaseUrlFromApi(apiUrl);

            foreach (var doctor in doctorList.doctors)
            {
                if (doctor == null || string.IsNullOrEmpty(doctor.username) || string.IsNullOrEmpty(doctor.image_url))
                    continue;

                string imgFilePath = Path.Combine(imagePath, doctor.username + ".png");

                // ✅ clave de versión por usuario
                string verKey = "IMG_VER_" + doctor.username;
                long lastVer = 0;
                if (PlayerPrefs.HasKey(verKey))
                    lastVer = long.Parse(PlayerPrefs.GetString(verKey, "0"));

                bool fileExists = File.Exists(imgFilePath);
                bool sameVersion = (doctor.image_version == lastVer);

                // ✅ si ya existe y es misma versión, no descargar
                if (fileExists && sameVersion)
                {
                    // Debug.Log($"Skip download (cached): {doctor.username}");
                    continue;
                }

                // ✅ Armar URL real
                string fullImageUrl = doctor.image_url.StartsWith("http")
                    ? doctor.image_url
                    : (baseUrl + doctor.image_url);

                // ✅ cache-busting por versión (evita que Android cachee la misma URL)
                if (doctor.image_version > 0)
                    fullImageUrl += "?v=" + doctor.image_version;

                Debug.Log("Descargando imagen para: " + doctor.username + " => " + fullImageUrl);

                using (UnityWebRequest imgReq = UnityWebRequestTexture.GetTexture(fullImageUrl))
                {
                    imgReq.timeout = 20;
                    yield return imgReq.SendWebRequest();

                    if (imgReq.result == UnityWebRequest.Result.Success)
                    {
                        Texture2D tex = DownloadHandlerTexture.GetContent(imgReq);
                        if (tex == null) continue;

                        byte[] png = tex.EncodeToPNG();

                        try
                        {
                            File.WriteAllBytes(imgFilePath, png);
                            Debug.Log("Imagen guardada: " + imgFilePath);

                            // ✅ guardar versión
                            PlayerPrefs.SetString(verKey, doctor.image_version.ToString());
                            PlayerPrefs.Save();
                        }
                        catch (System.Exception e)
                        {
                            Debug.LogError("Error al guardar imagen: " + e.Message);
                        }
                    }
                    else
                    {
                        Debug.LogError("Error al descargar imagen para " + doctor.username + ": " + imgReq.error);
                    }
                }
            }
        }
    }

    IEnumerator CargarDesdeCache(System.Action<bool> onDone)
    {
        if (container == null || profileTemplate == null)
        {
            onDone(false);
            yield break;
        }

        foreach (Transform child in container)
            Destroy(child.gameObject);

        yield return null;

        if (!File.Exists(jsonPath))
        {
            Debug.LogWarning("No existe archivo JSON: " + jsonPath);
            onDone(false);
            yield break;
        }

        string json = File.ReadAllText(jsonPath);
        DoctorDataList doctorList = JsonUtility.FromJson<DoctorDataList>(json);

        if (doctorList == null || doctorList.doctors == null || doctorList.doctors.Count == 0)
        {
            Debug.LogWarning("No hay doctores en la lista");
            onDone(false);
            yield break;
        }

        Vector3 basePosition = profileTemplate.transform.position;
        Quaternion baseRotation = profileTemplate.transform.rotation;

        if (userProfileSelector == null)
            userProfileSelector = FindObjectOfType<UserProfileSelector>();

        for (int i = 0; i < doctorList.doctors.Count; i++)
        {
            var doctor = doctorList.doctors[i];
            if (doctor == null || string.IsNullOrEmpty(doctor.username))
                continue;

            Texture2D tex = null;

            string imgFile = Path.Combine(imagePath, doctor.username + ".png");
            if (File.Exists(imgFile))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(imgFile);
                    tex = new Texture2D(2, 2);
                    tex.LoadImage(bytes);
                }
                catch (System.Exception e)
                {
                    Debug.LogError("Error al cargar imagen para " + doctor.username + ": " + e.Message);
                }
            }

            GameObject clone = Instantiate(profileTemplate.gameObject);
            clone.transform.SetParent(container, false);
            clone.SetActive(true);
            clone.transform.localScale = Vector3.one;

            Vector3 offset = Vector3.right * (i * spacing);
            clone.transform.position = basePosition + offset;
            clone.transform.rotation = baseRotation;

            var profile = clone.GetComponent<DoctorProfile>();
            if (profile != null)
                profile.Setup(doctor.username, tex);

            CreateDynamicPressableButton(clone, i, doctor.username);

            yield return null;
        }

        Canvas.ForceUpdateCanvases();
        onDone(true);
    }

    private void CreateDynamicPressableButton(GameObject profileRoot, int profileIndex, string doctorName)
            {
                // Acción única (reutilizable)
                void SelectProfile()
                {
                    PlayerPrefs.SetInt("SelectedProfile", profileIndex);
                    PlayerPrefs.SetString("SelectedDoctorName", doctorName);
                    PlayerPrefs.Save();

                    if (userProfileSelector == null)
                        userProfileSelector = FindObjectOfType<UserProfileSelector>();

                    if (userProfileSelector != null)
                        userProfileSelector.ShowRestOfScene();
                    else
                        Debug.LogWarning("UserProfileSelector no encontrado. No se pudo llamar ShowRestOfScene().");
                }

                // ---------------------------------------------------------
                // ✅ 1) HAZ CLICKEABLE TODO EL PERFIL (incluida la imagen)
                // ---------------------------------------------------------
                // Si el perfil tiene collider grande, el click llega aquí igual
                var relayProfile = profileRoot.GetComponent<MRTKClickRelay>();
                if (relayProfile == null) relayProfile = profileRoot.AddComponent<MRTKClickRelay>();

                relayProfile.OnClicked.RemoveAllListeners();
                relayProfile.OnClicked.AddListener(() => SelectProfile());

                // Asegurar collider en el root (si no hay, lo creamos)
                // Esto hace que al apuntar/tocar el perfil, dispare el relay.
                if (profileRoot.GetComponent<Collider>() == null)
                {
                    // BoxCollider "genérico": ajusta size/center si quieres más preciso
                    var bc = profileRoot.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.25f, 0.25f, 0.02f);
                    bc.center = new Vector3(0f, 0f, 0f);
                }

                // ---------------------------------------------------------
                // ✅ 2) CREAR BOTÓN MRTK (opcional visual, pero ahora sí funciona)
                // ---------------------------------------------------------
                if (pressableButtonPrefab == null)
                {
                    Debug.LogWarning("pressableButtonPrefab no asignado (PressableButtonHoloLens2Circular_32x32).");
                    return;
                }

                // Evitar duplicados
                Transform existing = profileRoot.transform.Find($"PressableButton_{doctorName}");
                if (existing != null) Destroy(existing.gameObject);

                GameObject btn = Instantiate(pressableButtonPrefab);
                btn.name = $"PressableButton_{doctorName}";
                btn.transform.SetParent(profileRoot.transform, false);
                btn.SetActive(true);

                // 🔥 IMPORTANTE: empujar HACIA ADELANTE (muchas UI miran hacia -Z)
                // Probamos con +Z primero; si tu UI mira al revés, cambia a -0.02f.
                Vector3 safeOffset = buttonLocalOffset;
                safeOffset.z = Mathf.Abs(safeOffset.z);     // fuerza positivo
                safeOffset.z += 0.02f;                      // extra al frente

                btn.transform.localPosition = safeOffset;
                btn.transform.localRotation = Quaternion.identity;
                btn.transform.localScale = buttonLocalScale;

                // Asegurar collider por si el prefab vino raro o quedó desactivado
                if (btn.GetComponentInChildren<Collider>(true) == null)
                {
                    var bc = btn.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.04f, 0.04f, 0.02f);
                    bc.center = Vector3.zero;
                }

                // Hook OnClick del Interactable (si existe)
                Interactable interactable = btn.GetComponent<Interactable>();
                if (interactable == null) interactable = btn.GetComponentInChildren<Interactable>(true);

                if (interactable != null)
                {
                    interactable.OnClick.RemoveAllListeners();
                    interactable.OnClick.AddListener(() => SelectProfile());
                }

                // ✅ Fallback súper confiable: relay también en el botón
                var relayBtn = btn.GetComponent<MRTKClickRelay>();
                if (relayBtn == null) relayBtn = btn.AddComponent<MRTKClickRelay>();

                relayBtn.OnClicked.RemoveAllListeners();
                relayBtn.OnClicked.AddListener(() => SelectProfile());
            }


    [System.Serializable]
    public class DoctorData
    {
        public string username;
        public string image_url;

        // ✅ NUEVO: versión de imagen (del Flask)
        public long image_version;
    }

    [System.Serializable]
    public class DoctorDataList
    {
        public List<DoctorData> doctors;
    }
}
