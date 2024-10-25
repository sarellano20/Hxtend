using UnityEngine;
using UnityEngine.Android;
using System.Collections;
using Microsoft.MixedReality.Toolkit.UI; // Importar MRTK para usar el botón interactable

public class VoiceCommandController : MonoBehaviour
{
    public GameObject objectToMove; // El objeto que se moverá
    public float moveDistance = 0.1f; // La distancia que se moverá el objeto
    public Interactable toggleVoiceCommandButton; // Botón interactable de MRTK
    public TextMesh buttonText; // Texto del botón para mostrar el estado (usar TextMesh para MRTK)

    private string[] recognizedCommands = { "move forward", "move back" };
    private const int VOICE_RECOGNITION_REQUEST_CODE = 10;
    private bool isVoiceCommandActive = false; // Estado del reconocimiento de voz

    void Start()
    {
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
        }

        // Configurar el botón interactable para activar/desactivar el reconocimiento de voz
        toggleVoiceCommandButton.OnClick.AddListener(ToggleVoiceCommand);
    }

    public void ToggleVoiceCommand()
    {
        isVoiceCommandActive = !isVoiceCommandActive; // Cambiar el estado
        buttonText.text = isVoiceCommandActive ? "Disable Voice Command" : "Enable Voice Command"; // Actualizar el texto del botón

        if (isVoiceCommandActive)
        {
            StartVoiceCommand();
        }
    }

    public void StartVoiceCommand()
    {
        StartCoroutine(StartSpeechRecognition());
    }

    IEnumerator StartSpeechRecognition()
    {
        using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        {
            AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            
            // Crear el Intent para el reconocimiento de voz
            AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
            
            // Agregar extras al Intent
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form");
            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PROMPT", "Say a command");

            // Usar activity.Call para lanzar el intent correctamente
            activity.Call("startActivityForResult", intent, VOICE_RECOGNITION_REQUEST_CODE);
        }

        yield return null;
    }

    void OnActivityResult(int requestCode, int resultCode, AndroidJavaObject data)
    {
        if (isVoiceCommandActive && requestCode == VOICE_RECOGNITION_REQUEST_CODE && resultCode == -1) // Resultado de voz exitoso
        {
            AndroidJavaObject results = data.Call<AndroidJavaObject>("getStringArrayListExtra", "android.speech.extra.RESULTS");
            if (results != null)
            {
                string recognizedText = results.Call<string>("get", 0).ToLower();
                Debug.Log("Command recognized: " + recognizedText);
                HandleCommand(recognizedText);
            }
        }
    }

    void HandleCommand(string command)
    {
        if (command.Contains("move forward")) // Comando "move forward"
        {
            MoveObject(Vector3.forward); // Mover el objeto hacia adelante
        }
        else if (command.Contains("move back")) // Comando "move back"
        {
            MoveObject(Vector3.back); // Mover el objeto hacia atrás
        }
    }

    void MoveObject(Vector3 direction)
    {
        if (objectToMove != null)
        {
            objectToMove.transform.Translate(direction * moveDistance);
        }
    }
}
