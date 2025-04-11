using UnityEngine;
using System.Collections;
using System.Net.Sockets;
using System.Text;
using System.IO;

public class VoiceCommandController : MonoBehaviour
{
    private AudioSource audioSource;
    private string serverIP = "192.168.110.230"; // Cambia esto a la IP de tu PC
    private int serverPort = 3000;

    void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
    }

    public void StartRecording()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("⚠️ No hay micrófono disponible.");
            return;
        }

        Debug.Log("🎙️ Iniciando grabación...");
        audioSource.clip = Microphone.Start(null, false, 3, 16000); // 16kHz de tasa de muestreo, ajusta según tus necesidades
        StartCoroutine(SendAudio());
    }

    IEnumerator SendAudio()
    {
        yield return new WaitForSeconds(3); // Espera para grabar 3 segundos
        Microphone.End(null);

        byte[] audioData = WavUtility.FromAudioClip(audioSource.clip);
        SendToServer(audioData);
    }

    void SendToServer(byte[] audioData)
    {
        try
        {
            TcpClient client = new TcpClient(serverIP, serverPort);
            NetworkStream stream = client.GetStream();
            stream.Write(audioData, 0, audioData.Length);
            Debug.Log("✅ Audio enviado al servidor.");

            byte[] responseBuffer = new byte[1024];
            int bytesRead = stream.Read(responseBuffer, 0, responseBuffer.Length);
            string response = Encoding.UTF8.GetString(responseBuffer, 0, bytesRead);

            Debug.Log("🔄 Respuesta del servidor: " + response);
            ExecuteCommand(response.Trim());

            client.Close();
        }
        catch (System.Exception e)
        {
            Debug.LogError("❌ Error enviando audio: " + e.Message);
        }
    }

    void ExecuteCommand(string intent)
    {
        if (intent == "recenter_objects")
        {
            FindObjectOfType<RecenterObjects>()?.Recenter();
        }
        else if (intent == "follow_me")
        {
            FindObjectOfType<FollowMe>()?.ToggleFollowMode();
        }
        else if (intent == "stop_follow")
        {
            FindObjectOfType<FollowMe>()?.ToggleFollowMode();
        }
        else
        {
            Debug.Log("⚠️ Comando no reconocido: " + intent);
        }
    }
}
