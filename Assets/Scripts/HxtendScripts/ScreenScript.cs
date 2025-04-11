using UnityEngine;
using UnityEngine.Android;

public class ScreenScript : MonoBehaviour
{
    private AndroidJavaObject activity;
    private AndroidJavaObject powerManager;
    private AndroidJavaObject wakeLock;
    private AndroidJavaObject overlayView;

    void Start()
    {
        // Solicitar permisos necesarios
        if (!Permission.HasUserAuthorizedPermission("android.permission.WAKE_LOCK"))
        {
            Permission.RequestUserPermission("android.permission.WAKE_LOCK");
        }
        if (!Permission.HasUserAuthorizedPermission("android.permission.SYSTEM_ALERT_WINDOW"))
        {
            Permission.RequestUserPermission("android.permission.SYSTEM_ALERT_WINDOW");
        }

        // Obtener la actividad de Unity en Android
        using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        {
            activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
        }

        // Obtener el PowerManager
        using (AndroidJavaClass pmClass = new AndroidJavaClass("android.content.Context"))
        {
            string powerService = pmClass.GetStatic<string>("POWER_SERVICE");
            powerManager = activity.Call<AndroidJavaObject>("getSystemService", powerService);
        }

        // Evitar que la pantalla y las XREAL Ultra 2 se apaguen
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    void Update()
    {
        // Si el usuario presiona el botón de bloqueo (Escape para pruebas)
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SimularPantallaApagada();
        }
    }

    void SimularPantallaApagada()
    {
        if (powerManager != null)
        {
            // Mantener la aplicación en ejecución con un Wake Lock
            wakeLock = powerManager.Call<AndroidJavaObject>("newWakeLock", 10, "MyWakelock"); // SCREEN_DIM_WAKE_LOCK
            wakeLock.Call("acquire");

            // Crear una superposición negra en la pantalla del teléfono
            using (AndroidJavaClass layoutParamsClass = new AndroidJavaClass("android.view.WindowManager$LayoutParams"))
            {
                int flagNotTouchable = layoutParamsClass.GetStatic<int>("FLAG_NOT_TOUCHABLE");
                int flagNotFocusable = layoutParamsClass.GetStatic<int>("FLAG_NOT_FOCUSABLE");
                int flagFullscreen = layoutParamsClass.GetStatic<int>("FLAG_FULLSCREEN");
                int flagDimBehind = layoutParamsClass.GetStatic<int>("FLAG_DIM_BEHIND");

                // Obtener el color negro correctamente
                int colorBlack;
                using (AndroidJavaClass colorClass = new AndroidJavaClass("android.graphics.Color"))
                {
                    colorBlack = colorClass.GetStatic<int>("BLACK");
                }

                using (AndroidJavaObject colorDrawable = new AndroidJavaObject("android.graphics.drawable.ColorDrawable", colorBlack))
                {
                    overlayView = new AndroidJavaObject("android.widget.FrameLayout", activity);
                    overlayView.Call("setBackground", colorDrawable);
                    
                    using (AndroidJavaObject windowManager = activity.Call<AndroidJavaObject>("getSystemService", "window"))
                    {
                        AndroidJavaObject layoutParams = new AndroidJavaObject(
                            "android.view.WindowManager$LayoutParams",
                            -1, // MATCH_PARENT
                            -1, // MATCH_PARENT
                            2002, // TYPE_SYSTEM_OVERLAY
                            flagNotTouchable | flagNotFocusable | flagFullscreen | flagDimBehind,
                            -3 // PIXEL_FORMAT_TRANSPARENT
                        );

                        windowManager.Call("addView", overlayView, layoutParams);
                    }
                }
            }
        }
    }

    private void OnApplicationQuit()
    {
        if (wakeLock != null)
        {
            wakeLock.Call("release");
        }

        if (overlayView != null)
        {
            using (AndroidJavaObject windowManager = activity.Call<AndroidJavaObject>("getSystemService", "window"))
            {
                windowManager.Call("removeView", overlayView);
            }
        }
    }
}
