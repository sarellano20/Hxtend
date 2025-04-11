using UnityEngine;

public class ExitApp : MonoBehaviour
{
    public void ExitApplication()
    {
        Application.Quit();
        
        // Para asegurarte de que funciona en el editor de Unity
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #endif
    }
}
