using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;

public class DoctorProfileManagerMRTK3 : MonoBehaviour
{
    [Header("Main Panel")]
    public GameObject profilesPanel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI statusText;

    [Header("Profile List")]
    public DoctorProfileMRTK3 profileTemplate;
    public RectTransform container;

    [Header("Layout")]
    public bool useGridLayout = true;
    public Vector2 cellSize = new Vector2(180f, 230f);
    public Vector2 spacing = new Vector2(25f, 25f);
    public int profilesPerRow = 4;

    [Header("API")]
    public string apiUrl = "";
    public string dashboardBaseUrl = "";
    public bool preferDashboardProfilesApi = true;
    public float firstLoadRetryDelay = 5f;
    public float loadingDelay = 0.5f;
    public bool autoRefreshProfiles = true;
    public float profileRefreshInterval = 10f;

    [Header("Flow")]
    public UserProfileSelectorMRTK3 profileSelector;

    private string jsonPath => Path.Combine(Application.persistentDataPath, "doctors.json");
    private string imagePath => Path.Combine(Application.persistentDataPath, "doctor_images");

    private Coroutine initialLoadRoutine;
    private Coroutine autoRefreshRoutine;
    private bool profilesLoadedOnce;
    private bool isLoadingProfiles;
    private string lastFetchedProfilesUpdatedAt = "";
    private string lastBuiltProfilesUpdatedAt = "";

    private readonly List<DoctorProfileMRTK3> loadedProfiles = new List<DoctorProfileMRTK3>();

    private void Start()
    {
        InitializePanel();

        if (profileSelector == null)
            profileSelector = FindObjectOfType<UserProfileSelectorMRTK3>();

        initialLoadRoutine = StartCoroutine(InitialLoadLoop());

        if (autoRefreshProfiles)
            autoRefreshRoutine = StartCoroutine(AutoRefreshLoop());
    }

    private void OnDestroy()
    {
        if (initialLoadRoutine != null)
        {
            StopCoroutine(initialLoadRoutine);
            initialLoadRoutine = null;
        }

        if (autoRefreshRoutine != null)
        {
            StopCoroutine(autoRefreshRoutine);
            autoRefreshRoutine = null;
        }
    }

    private void InitializePanel()
    {
        if (profilesPanel != null)
            profilesPanel.SetActive(true);

        if (titleText != null)
            titleText.text = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance.Translate("Profiles") : "Profiles";

        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance.Translate("Loading profiles...") : "Loading profiles...";
        }

        if (profileTemplate != null)
            profileTemplate.gameObject.SetActive(false);

        ConfigureGridLayout();
    }

    private void ConfigureGridLayout()
    {
        if (!useGridLayout || container == null)
            return;

        GridLayoutGroup grid = container.GetComponent<GridLayoutGroup>();
        if (grid == null)
            grid = container.gameObject.AddComponent<GridLayoutGroup>();

        grid.cellSize = cellSize;
        grid.spacing = spacing;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Mathf.Max(1, profilesPerRow);
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;

        ContentSizeFitter fitter = container.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = container.gameObject.AddComponent<ContentSizeFitter>();

        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private IEnumerator InitialLoadLoop()
    {
        while (!profilesLoadedOnce)
        {
            yield return StartCoroutine(LoadProfilesRoutine(true));

            if (!profilesLoadedOnce)
                yield return new WaitForSeconds(firstLoadRetryDelay);
        }
    }

    public void RefreshProfiles()
    {
        if (initialLoadRoutine != null)
        {
            StopCoroutine(initialLoadRoutine);
            initialLoadRoutine = null;
        }

        StartCoroutine(LoadProfilesRoutine(false));
    }

    private IEnumerator AutoRefreshLoop()
    {
        yield return new WaitForSeconds(Mathf.Max(1f, profileRefreshInterval));

        while (true)
        {
            if (!Application.isFocused)
            {
                yield return new WaitForSeconds(Mathf.Max(4f, profileRefreshInterval));
                continue;
            }

            if (profilesPanel != null && profilesPanel.activeInHierarchy && profilesLoadedOnce && !isLoadingProfiles)
                yield return StartCoroutine(LoadProfilesRoutine(false, true));

            yield return new WaitForSeconds(Mathf.Max(4f, profileRefreshInterval));
        }
    }

    private IEnumerator LoadProfilesRoutine(bool initialLoad)
    {
        yield return LoadProfilesRoutine(initialLoad, false);
    }

    private IEnumerator LoadProfilesRoutine(bool initialLoad, bool silentRefresh)
    {
        if (isLoadingProfiles)
            yield break;

        isLoadingProfiles = true;

        if (!silentRefresh)
            SetStatus("Loading profiles...", true);

        if (!silentRefresh && loadingDelay > 0f)
            yield return new WaitForSeconds(loadingDelay);

        yield return StartCoroutine(FetchDoctorsFromServer());

        if (silentRefresh && !string.IsNullOrWhiteSpace(lastFetchedProfilesUpdatedAt) &&
            string.Equals(lastFetchedProfilesUpdatedAt, lastBuiltProfilesUpdatedAt, StringComparison.Ordinal))
        {
            isLoadingProfiles = false;
            yield break;
        }

        bool hasProfiles = false;
        yield return StartCoroutine(BuildProfilesFromCache(result => hasProfiles = result));

        if (hasProfiles)
        {
            profilesLoadedOnce = true;
            lastBuiltProfilesUpdatedAt = lastFetchedProfilesUpdatedAt;
            SetStatus("", false);
        }
        else
        {
            SetStatus("No registered profiles", true);
        }

        isLoadingProfiles = false;
    }

    private void SetStatus(string message, bool visible)
    {
        if (statusText == null)
            return;

        statusText.text = message;
        statusText.gameObject.SetActive(visible);
    }

    private IEnumerator FetchDoctorsFromServer()
    {
        List<string> candidateUrls = ResolveProfilesApiUrls();

        for (int candidateIndex = 0; candidateIndex < candidateUrls.Count; candidateIndex++)
        {
            string resolvedApiUrl = candidateUrls[candidateIndex];

            using (UnityWebRequest request = UnityWebRequest.Get(resolvedApiUrl))
            {
                request.timeout = 8;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"Could not connect to profiles server at {resolvedApiUrl}. Error: {request.error}");
                    continue;
                }

                string json = NormalizeDoctorsJson(request.downloadHandler.text);
                DoctorDataList remoteList = ParseDoctorList(json);

                if (remoteList == null || remoteList.doctors == null || remoteList.doctors.Count == 0)
                {
                    Debug.LogWarning($"Profiles server at {resolvedApiUrl} returned no doctors.");
                    continue;
                }

                lastFetchedProfilesUpdatedAt = remoteList.updatedAt ?? DateTime.UtcNow.Ticks.ToString();

                try
                {
                    File.WriteAllText(jsonPath, json);
                }
                catch (Exception e)
                {
                    Debug.LogError($"Could not save doctors JSON: {e.Message}");
                    yield break;
                }

                yield return StartCoroutine(DownloadDoctorImages(remoteList, resolvedApiUrl));
                Debug.Log($"Loaded {remoteList.doctors.Count} Hxtend profiles from {resolvedApiUrl}");
                yield break;
            }
        }

        Debug.LogWarning("Could not load profiles from any dashboard URL. Using local cache if available.");
    }

    private IEnumerator DownloadDoctorImages(DoctorDataList doctorList, string resolvedApiUrl)
    {
        if (!Directory.Exists(imagePath))
        {
            try
            {
                Directory.CreateDirectory(imagePath);
            }
            catch (Exception e)
            {
                Debug.LogError($"Could not create image folder: {e.Message}");
                yield break;
            }
        }

        string baseUrl = GetBaseUrl(resolvedApiUrl);

        foreach (DoctorData doctor in doctorList.doctors)
        {
            if (doctor == null || string.IsNullOrWhiteSpace(doctor.DisplayName))
                continue;

            if (string.IsNullOrWhiteSpace(doctor.ImageUrl))
                continue;

            string filePath = Path.Combine(imagePath, SanitizeFileName(doctor.DisplayName) + ".png");

            string versionKey = "DOCTOR_IMAGE_VERSION_" + doctor.DisplayName;
            long lastVersion = 0;

            if (PlayerPrefs.HasKey(versionKey))
                long.TryParse(PlayerPrefs.GetString(versionKey, "0"), out lastVersion);

            bool imageAlreadyExists = File.Exists(filePath);
            bool sameVersion = doctor.image_version > 0 && doctor.image_version == lastVersion;

            if (imageAlreadyExists && sameVersion)
                continue;

            string fullImageUrl = doctor.ImageUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? doctor.ImageUrl
                : baseUrl + doctor.ImageUrl;

            if (doctor.image_version > 0)
                fullImageUrl += (fullImageUrl.Contains("?") ? "&" : "?") + "v=" + doctor.image_version;

            using (UnityWebRequest imageRequest = UnityWebRequestTexture.GetTexture(fullImageUrl))
            {
                imageRequest.timeout = 20;
                yield return imageRequest.SendWebRequest();

                if (imageRequest.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"Could not download image for {doctor.DisplayName}: {imageRequest.error}");
                    continue;
                }

                Texture2D texture = DownloadHandlerTexture.GetContent(imageRequest);

                if (texture == null)
                    continue;

                try
                {
                    File.WriteAllBytes(filePath, texture.EncodeToPNG());

                    PlayerPrefs.SetString(versionKey, doctor.image_version.ToString());
                    PlayerPrefs.Save();
                }
                catch (Exception e)
                {
                    Debug.LogError($"Could not save image for {doctor.username}: {e.Message}");
                }
            }
        }
    }

    private IEnumerator BuildProfilesFromCache(Action<bool> onDone)
    {
        ClearProfiles();

        if (container == null || profileTemplate == null)
        {
            Debug.LogError("Container or Profile Template is missing.");
            onDone(false);
            yield break;
        }

        if (!File.Exists(jsonPath))
        {
            Debug.LogWarning("No local doctors JSON found.");
            onDone(false);
            yield break;
        }

        string json = File.ReadAllText(jsonPath);
            DoctorDataList doctorList = ParseDoctorList(json);

        if (doctorList == null || doctorList.doctors == null || doctorList.doctors.Count == 0)
        {
            onDone(false);
            yield break;
        }

        int validCount = 0;

        for (int i = 0; i < doctorList.doctors.Count; i++)
        {
            DoctorData doctor = doctorList.doctors[i];

            if (doctor == null || string.IsNullOrWhiteSpace(doctor.DisplayName))
                continue;

            Texture2D texture = LoadDoctorTexture(doctor.DisplayName);

            DoctorProfileMRTK3 card = Instantiate(profileTemplate, container);
            card.gameObject.name = $"Doctor_Profile_{doctor.DisplayName}";
            card.gameObject.SetActive(true);
            card.transform.localScale = Vector3.one;

            int profileIndex = validCount;
            string doctorName = doctor.DisplayName;
            string doctorProfileId = doctor.ProfileId;

            card.Setup(doctorName, texture);

            card.OnSelected.RemoveAllListeners();
            card.OnSelected.AddListener(() =>
            {
                SelectDoctor(profileIndex, doctorName, doctorProfileId, card.CurrentSprite);
            });

            loadedProfiles.Add(card);
            validCount++;

            yield return null;
        }

        Canvas.ForceUpdateCanvases();

        onDone(validCount > 0);
    }

    private Texture2D LoadDoctorTexture(string doctorName)
    {
        string filePath = Path.Combine(imagePath, SanitizeFileName(doctorName) + ".png");

        if (!File.Exists(filePath))
            return null;

        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(bytes);
            return texture;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Could not load cached image for {doctorName}: {e.Message}");
            return null;
        }
    }

    private void SelectDoctor(int profileIndex, string doctorName, string doctorProfileId, Sprite doctorSprite)
    {
        PlayerPrefs.SetInt("SelectedProfile", profileIndex);
        PlayerPrefs.SetString("SelectedDoctorName", doctorName);
        PlayerPrefs.SetString("SelectedDashboardProfileId", string.IsNullOrWhiteSpace(doctorProfileId) ? doctorName : doctorProfileId);
        PlayerPrefs.Save();

        SetProfilesInteractable(false);

        if (profileSelector != null)
        {
            profileSelector.ShowWelcome(doctorName, doctorSprite, string.IsNullOrWhiteSpace(doctorProfileId) ? doctorName : doctorProfileId);
        }
        else
        {
            Debug.LogWarning("UserProfileSelectorMRTK3 not found.");
        }
    }

    public void SetProfilesInteractable(bool interactable)
    {
        foreach (DoctorProfileMRTK3 profile in loadedProfiles)
        {
            if (profile == null)
                continue;

            profile.SetInteractable(interactable);
        }
    }

    private void ClearProfiles()
    {
        loadedProfiles.Clear();

        if (container == null)
            return;

        for (int i = container.childCount - 1; i >= 0; i--)
        {
            Transform child = container.GetChild(i);

            if (profileTemplate != null && child.gameObject == profileTemplate.gameObject)
                continue;

            Destroy(child.gameObject);
        }
    }

    private string GetBaseUrl(string fullApiUrl)
    {
        try
        {
            Uri uri = new Uri(fullApiUrl);

            if (uri.IsDefaultPort)
                return $"{uri.Scheme}://{uri.Host}";

            return $"{uri.Scheme}://{uri.Host}:{uri.Port}";
        }
        catch
        {
            return "";
        }
    }

    public string ResolveDashboardBaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(dashboardBaseUrl))
            return dashboardBaseUrl.TrimEnd('/');

        if (!string.IsNullOrWhiteSpace(apiUrl) && apiUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Uri uri = new Uri(apiUrl);
                int port = uri.Port == 3000 ? 3000 : 3000;
                return $"{uri.Scheme}://{uri.Host}:{port}";
            }
            catch { }
        }

        if (profileSelector != null && profileSelector.monitorApi != null)
            return profileSelector.monitorApi.ResolveDashboardBaseUrl();

        return "";
    }

    private string ResolveProfilesApiUrl()
    {
        List<string> urls = ResolveProfilesApiUrls();
        return urls.Count > 0 ? urls[0] : "http://localhost:3000/api/hxtend/profiles";
    }

    private List<string> ResolveProfilesApiUrls()
    {
        List<string> urls = new List<string>();

        AddProfilesUrlFromBase(urls, dashboardBaseUrl);

        if (profileSelector != null && profileSelector.monitorApi != null)
            AddProfilesUrlFromBase(urls, profileSelector.monitorApi.ResolveDashboardBaseUrl());

        if (!preferDashboardProfilesApi && !string.IsNullOrWhiteSpace(apiUrl))
            AddUniqueUrl(urls, apiUrl);

        string baseUrl = ResolveDashboardBaseUrl();
        if (!string.IsNullOrWhiteSpace(baseUrl))
            AddProfilesUrlFromBase(urls, baseUrl);

        if (!string.IsNullOrWhiteSpace(apiUrl))
        {
            AddProfilesUrlFromApiUrl(urls, apiUrl);

            if (!preferDashboardProfilesApi)
                AddUniqueUrl(urls, apiUrl);
        }

#if UNITY_EDITOR
        AddProfilesUrlFromBase(urls, "http://127.0.0.1:3000");
        AddProfilesUrlFromBase(urls, "http://localhost:3000");
#endif

        return urls;
    }

    private void AddProfilesUrlFromBase(List<string> urls, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return;

        AddUniqueUrl(urls, baseUrl.TrimEnd('/') + "/api/hxtend/profiles");
    }

    private void AddProfilesUrlFromApiUrl(List<string> urls, string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;

        try
        {
            Uri uri = new Uri(source);
            AddProfilesUrlFromBase(urls, $"{uri.Scheme}://{uri.Host}:3000");
        }
        catch
        {
        }
    }

    private static void AddUniqueUrl(List<string> urls, string url)
    {
        if (urls == null || string.IsNullOrWhiteSpace(url))
            return;

        string normalized = url.Trim();

        for (int i = 0; i < urls.Count; i++)
        {
            if (string.Equals(urls[i], normalized, StringComparison.OrdinalIgnoreCase))
                return;
        }

        urls.Add(normalized);
    }

    private string SanitizeFileName(string input)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            input = input.Replace(c, '_');

        return input;
    }

    private string NormalizeDoctorsJson(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return "{\"doctors\":[]}";

        string trimmed = rawJson.Trim();

        if (trimmed.StartsWith("[", StringComparison.Ordinal))
            return "{\"doctors\":" + trimmed + "}";

        return trimmed;
    }

    private DoctorDataList ParseDoctorList(string json)
    {
        DoctorDataList parsed = JsonUtility.FromJson<DoctorDataList>(json);

        if (parsed == null)
            return new DoctorDataList();

        if (parsed.doctors == null || parsed.doctors.Count == 0)
        {
            if (parsed.users != null && parsed.users.Count > 0)
                parsed.doctors = parsed.users;
            else if (parsed.profiles != null && parsed.profiles.Count > 0)
                parsed.doctors = parsed.profiles;
            else if (parsed.data != null && parsed.data.Count > 0)
                parsed.doctors = parsed.data;
            else if (parsed.items != null && parsed.items.Count > 0)
                parsed.doctors = parsed.items;
        }

        if (parsed.doctors == null)
            parsed.doctors = new List<DoctorData>();

        return parsed;
    }

    [Serializable]
    public class DoctorData
    {
        public string id;
        public string email;
        public string username;
        public string name;
        public string first_name;
        public string last_name;
        public string firstName;
        public string lastName;
        public string firstname;
        public string lastname;
        public string full_name;
        public string display_name;
        public string image_url;
        public string image;
        public string imageUrl;
        public string photo;
        public string photo_url;
        public string avatar;
        public string avatar_url;
        public long image_version;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(display_name)) return display_name;
                if (!string.IsNullOrWhiteSpace(full_name)) return full_name;
                string combinedName = CombineNameParts(first_name, last_name);
                if (!string.IsNullOrWhiteSpace(combinedName)) return combinedName;
                combinedName = CombineNameParts(firstName, lastName);
                if (!string.IsNullOrWhiteSpace(combinedName)) return combinedName;
                combinedName = CombineNameParts(firstname, lastname);
                if (!string.IsNullOrWhiteSpace(combinedName)) return combinedName;
                if (!string.IsNullOrWhiteSpace(name) && !IsGenericDoctorName(name)) return name;
                if (!string.IsNullOrWhiteSpace(username)) return username;
                return "";
            }
        }

        public string ImageUrl
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(image_url)) return image_url;
                if (!string.IsNullOrWhiteSpace(image)) return image;
                if (!string.IsNullOrWhiteSpace(imageUrl)) return imageUrl;
                if (!string.IsNullOrWhiteSpace(photo)) return photo;
                if (!string.IsNullOrWhiteSpace(photo_url)) return photo_url;
                if (!string.IsNullOrWhiteSpace(avatar)) return avatar;
                if (!string.IsNullOrWhiteSpace(avatar_url)) return avatar_url;
                return "";
            }
        }

        public string ProfileId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(id)) return id;
                if (!string.IsNullOrWhiteSpace(email)) return email;
                if (!string.IsNullOrWhiteSpace(username)) return username;
                if (!string.IsNullOrWhiteSpace(name)) return name;
                return DisplayName;
            }
        }

        private static bool IsGenericDoctorName(string value)
        {
            string clean = value == null ? "" : value.Trim();
            return string.Equals(clean, "Doctor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(clean, "Dr. Doctor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(clean, "Dr Doctor", StringComparison.OrdinalIgnoreCase);
        }

        private static string CombineNameParts(string first, string last)
        {
            string cleanFirst = string.IsNullOrWhiteSpace(first) ? "" : first.Trim();
            string cleanLast = string.IsNullOrWhiteSpace(last) ? "" : last.Trim();
            string combined = (cleanFirst + " " + cleanLast).Trim();
            return IsGenericDoctorName(combined) ? "" : combined;
        }
    }

    [Serializable]
    public class DoctorDataList
    {
        public string updatedAt;
        public List<DoctorData> doctors;
        public List<DoctorData> users;
        public List<DoctorData> profiles;
        public List<DoctorData> data;
        public List<DoctorData> items;
    }
}
