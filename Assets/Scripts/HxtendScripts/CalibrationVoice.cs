using UnityEngine;
using UnityEngine.SceneManagement;

public class CalibrationVoice : MonoBehaviour
{
    [Header("Scene name of the calibration scene (exact)")]
    [SerializeField] private string calibrationSceneName = "CalibrationScene";

    private const string KEY_RETURN_SCENE = "VCAL_RETURN_SCENE";

    // OnClick del botón
    public void StartCalibration()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        PlayerPrefs.SetString(KEY_RETURN_SCENE, currentScene);
        PlayerPrefs.Save();

        SceneManager.LoadScene(calibrationSceneName, LoadSceneMode.Single);
    }
}
