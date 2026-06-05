using System.Collections;
using Hxtend.SpectatorView;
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

    [SerializeField]
    private bool scanSpectatorQrBeforeExperience = true;

    private IEnumerator Start()
    {
        yield return null;

        if (scanSpectatorQrBeforeExperience)
        {
            HxtendSpectatorQrJoinClient joinClient = FindObjectOfType<HxtendSpectatorQrJoinClient>(true);
            if (joinClient == null)
                joinClient = gameObject.AddComponent<HxtendSpectatorQrJoinClient>();

            yield return joinClient.RunBeforeExperience();
        }

        HxtendVoiceCommandController.EnsureActiveAndListening();
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            Permission.RequestUserPermission(Permission.Microphone);
#endif
        yield return new WaitForSeconds(loadDelaySeconds);
        SceneManager.LoadScene(experienceSceneName, LoadSceneMode.Single);
    }
}
