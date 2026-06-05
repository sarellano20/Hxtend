using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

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
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            Permission.RequestUserPermission(Permission.Microphone);
#endif
        yield return new WaitForSeconds(loadDelaySeconds);
        SceneManager.LoadScene(experienceSceneName, LoadSceneMode.Single);
    }
}
