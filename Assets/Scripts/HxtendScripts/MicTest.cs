using UnityEngine;

public class MicTest : MonoBehaviour
{
    void Start()
    {
        if (Microphone.devices.Length > 0)
        {
            foreach (string device in Microphone.devices)
            {
                Debug.Log("Micrófono detectado: " + device);
            }
        }
        else
        {
            Debug.LogError("⚠️ No se detectó ningún micrófono. Revisa permisos.");
        }
    }
}
