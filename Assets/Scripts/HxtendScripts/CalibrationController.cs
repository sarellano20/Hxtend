using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class CalibrationController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text uiText;
    [SerializeField] private GameObject loader;

    [Header("Timing")]
    [SerializeField] private float alreadyDoneSeconds = 3f;
    [SerializeField] private float postCompleteSeconds = 2.5f;

    [Header("Fallback scene if return is missing")]
    [SerializeField] private string fallbackSceneName = "MainScene";

    // Cache key para saber a qué escena regresar
    private const string KEY_RETURN_SCENE = "VCAL_RETURN_SCENE";

    // Cache file (igual a tu lógica anterior)
    private string CacheFilePath =>
        Path.Combine(Application.persistentDataPath,
            $"voice_calib_done_{Application.identifier}_{SystemInfo.deviceUniqueIdentifier}.flag");

    private void Start()
    {
        // Si ya calibró antes -> mensaje + volver en 3s
        if (IsCalibrated())
        {
            if (loader) loader.SetActive(false);
            StartCoroutine(ShowAlreadyDoneAndReturn());
        }
        else
        {
            // Estado normal inicial de calibración
            if (loader) loader.SetActive(true);
            if (uiText) uiText.text = "Voice Calibration\nSay: TEST";
        }
    }

    // =========================================================
    // CALLBACKS (tu lógica de pasos aquí si quieres)
    // =========================================================
    public void OnTestSpoken()
    {
        // Aquí podrías avanzar step 1->2
        if (uiText) uiText.text = "Step 2 of 3\nSay: MONITOR";
    }

    public void OnMonitorSpoken()
    {
        // Aquí podrías avanzar step 2->3
        if (uiText) uiText.text = "Step 3 of 3\nSay: FIVE";
    }

    public void OnFiveSpoken()
    {
        // Completar calibración
        StartCoroutine(CompleteAndReturn());
    }

    public void CancelAndReturn()
    {
        ReturnToPreviousScene();
    }

    // =========================================================
    // FLOWS
    // =========================================================
    private IEnumerator ShowAlreadyDoneAndReturn()
    {
        float t = alreadyDoneSeconds;
        while (t > 0f)
        {
            if (uiText)
                uiText.text = $"Calibration already completed ✓\nReturning in {Mathf.CeilToInt(t)}s...";
            t -= Time.unscaledDeltaTime;
            yield return null;
        }

        ReturnToPreviousScene();
    }

    private IEnumerator CompleteAndReturn()
    {
        if (loader) loader.SetActive(false);
        MarkCalibrated();

        float t = postCompleteSeconds;
        while (t > 0f)
        {
            if (uiText)
                uiText.text = $"Calibration completed ✓\nReturning in {Mathf.CeilToInt(t)}s...";
            t -= Time.unscaledDeltaTime;
            yield return null;
        }

        ReturnToPreviousScene();
    }

    private void ReturnToPreviousScene()
    {
        string returnScene = PlayerPrefs.GetString(KEY_RETURN_SCENE, "");

        if (string.IsNullOrEmpty(returnScene))
            returnScene = fallbackSceneName;

        SceneManager.LoadScene(returnScene, LoadSceneMode.Single);
    }

    // =========================================================
    // CACHE
    // =========================================================
    private bool IsCalibrated() => File.Exists(CacheFilePath);

    private void MarkCalibrated()
    {
        try
        {
            var dir = Path.GetDirectoryName(CacheFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(CacheFilePath, "done");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[CalibrationSceneController] Could not write cache: {e.Message}");
        }
    }
}
