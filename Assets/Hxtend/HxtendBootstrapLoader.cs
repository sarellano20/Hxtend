using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class HxtendBootstrapLoader : MonoBehaviour
{
    [SerializeField]
    private string experienceSceneName = "HxtendXR_Experience";

    [SerializeField]
    private float loadDelaySeconds = 0.5f;

    private IEnumerator Start()
    {
        yield return null;
        HxtendVoiceCommandController.EnsureActiveAndListening();
        yield return new WaitForSeconds(loadDelaySeconds);
        SceneManager.LoadScene(experienceSceneName, LoadSceneMode.Single);
    }
}
