using UnityEngine;

public sealed class HxtendVoiceRuntimeGuardian : MonoBehaviour
{
    private const string GuardianName = "HxtendVoiceRuntimeGuardian";
    private float nextCheckAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureGuardian()
    {
        if (FindObjectOfType<HxtendVoiceRuntimeGuardian>() != null)
            return;

        GameObject guardianObject = new GameObject(GuardianName);
        DontDestroyOnLoad(guardianObject);
        guardianObject.AddComponent<HxtendVoiceRuntimeGuardian>();
    }

    private void Awake()
    {
        if (gameObject.name != GuardianName)
            gameObject.name = GuardianName;

        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (Time.realtimeSinceStartup < nextCheckAt)
            return;

        nextCheckAt = Time.realtimeSinceStartup + 1.0f;

        HxtendVoiceCommandController controller = HxtendVoiceCommandController.EnsureActiveAndListening(false);
        if (controller != null)
            controller.EnsureRuntimeListening(false);
    }
}
