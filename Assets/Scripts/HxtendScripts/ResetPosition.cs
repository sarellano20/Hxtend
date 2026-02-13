using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ResetPosition : MonoBehaviour
{
    [Header("Objetos a controlar (se resetean)")]
    [SerializeField] private GameObject[] objetos;

    [Header("EXCEPCIONES (NO RECENTER)")]
    [Tooltip("Estos objetos SIEMPRE vuelven a su posición inicial exacta (world). Ideal para Monitor1/Monitor2.")]
    [SerializeField] private GameObject[] forzarWorldReset;

    [Header("Modo Reset (XR)")]
    [Tooltip("Si está activo, al resetear se re-colocan al frente del usuario usando la cámara actual (como 'reinicio de escena').")]
    [SerializeField] private bool recenterConCamara = true;

    [Tooltip("Si recenterConCamara está activo, usa solo yaw (giro horizontal), ignorando inclinación arriba/abajo).")]
    [SerializeField] private bool recenterSoloYaw = true;

    [Header("Rotación al reset")]
    [Tooltip("Si está activo, al resetear los objetos miran a la cámara. Si no, vuelven a su rotación inicial (pero relativa a la cámara si recenterConCamara está activo).")]
    [SerializeField] private bool mirarCamaraAlReset = false;

    [Tooltip("Si mirarCamaraAlReset está activo, usa solo yaw (sin inclinación arriba/abajo).")]
    [SerializeField] private bool mirarCamaraSoloYaw = true;

    [Header("Escala")]
    [SerializeField] private bool bloquearEscala = false;
    [SerializeField] private bool detectarCambioEscala = true;

    private Transform userCamera;

    // Guardado ORIGINAL (world) - SIEMPRE válido
    private Vector3[] posInicialWorld;
    private Quaternion[] rotInicialWorld;
    private Vector3[] escalaInicialLocal;

    // Guardado “reinicio tipo escena” (offset respecto a cámara)
    private Vector3 camPosInicial;
    private Quaternion camRotInicial;          // puede ser yaw o full (según recenterSoloYaw)
    private Vector3[] posInicialRelCam;        // posición relativa (en el espacio de la cámara)
    private Quaternion[] rotInicialRelCam;     // rotación relativa a la cámara

    private bool estadoInicialGuardadoWorld = false;
    private bool estadoInicialGuardadoRelCam = false;

    private HashSet<GameObject> forceWorldSet;

    private void Awake()
    {
        int count = objetos != null ? objetos.Length : 0;

        posInicialWorld = new Vector3[count];
        rotInicialWorld = new Quaternion[count];
        escalaInicialLocal = new Vector3[count];

        posInicialRelCam = new Vector3[count];
        rotInicialRelCam = new Quaternion[count];

        // HashSet para lookup rápido
        forceWorldSet = new HashSet<GameObject>();
        if (forzarWorldReset != null)
        {
            for (int i = 0; i < forzarWorldReset.Length; i++)
                if (forzarWorldReset[i] != null) forceWorldSet.Add(forzarWorldReset[i]);
        }

        // ✅ MUY IMPORTANTE:
        // Guardamos el estado inicial WORLD aquí, antes de que jc_api u otros scripts muevan los objetos.
        GuardarEstadoInicialWorld();
        estadoInicialGuardadoWorld = true;
    }

    private IEnumerator Start()
    {
        // Espera 1 frame para que XR termine de inicializar tracking/cámara
        yield return null;

        TryFindCameraFast();

        // Calcula offsets relativos a cámara usando las posiciones WORLD iniciales (no las actuales).
        GuardarEstadoInicialRelCam();
        estadoInicialGuardadoRelCam = true;
    }

    private void Update()
    {
        if ((recenterConCamara || mirarCamaraAlReset) && userCamera == null)
            TryFindCameraFast();
    }

    private void TryFindCameraFast()
    {
        if (Camera.main != null)
        {
            userCamera = Camera.main.transform;
            return;
        }

        var cams = Object.FindObjectsOfType<Camera>(true);
        for (int i = 0; i < cams.Length; i++)
        {
            var c = cams[i];
            if (c != null && c.enabled && c.gameObject.activeInHierarchy)
            {
                userCamera = c.transform;
                return;
            }
        }
    }

    private Quaternion GetCamBasisRotation(Transform cam, bool soloYaw)
    {
        if (cam == null) return Quaternion.identity;
        if (!soloYaw) return cam.rotation;

        Vector3 e = cam.eulerAngles;
        return Quaternion.Euler(0f, e.y, 0f);
    }

    private void GuardarEstadoInicialWorld()
    {
        if (objetos == null) return;

        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] == null) continue;

            Transform t = objetos[i].transform;

            posInicialWorld[i] = t.position;
            rotInicialWorld[i] = t.rotation;
            escalaInicialLocal[i] = t.localScale;
        }
    }

    private void GuardarEstadoInicialRelCam()
    {
        if (objetos == null) return;

        // Si no hay cámara, no se puede calcular relCam (queda identity/zero)
        if (userCamera == null)
        {
            for (int i = 0; i < objetos.Length; i++)
            {
                posInicialRelCam[i] = Vector3.zero;
                rotInicialRelCam[i] = Quaternion.identity;
            }
            return;
        }

        camPosInicial = userCamera.position;
        camRotInicial = GetCamBasisRotation(userCamera, recenterSoloYaw);

        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] == null) continue;

            // ✅ USAMOS la posición WORLD inicial guardada en Awake
            Vector3 worldPosInit = posInicialWorld[i];
            Quaternion worldRotInit = rotInicialWorld[i];

            Vector3 delta = worldPosInit - camPosInicial;
            posInicialRelCam[i] = Quaternion.Inverse(camRotInicial) * delta;

            rotInicialRelCam[i] = Quaternion.Inverse(camRotInicial) * worldRotInit;
        }
    }

    private void LateUpdate()
    {
        if (!estadoInicialGuardadoWorld || objetos == null) return;
        if (!bloquearEscala && !detectarCambioEscala) return;

        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] == null) continue;

            Transform t = objetos[i].transform;

            if (detectarCambioEscala && t.localScale != escalaInicialLocal[i])
                Debug.LogWarning($"[ResetPosition] Escala modificada en {objetos[i].name}.");

            if (bloquearEscala)
                t.localScale = escalaInicialLocal[i];
        }
    }

    // Botón OnClick()
    public void ResetearTodo()
    {
        if (objetos == null) return;

        // Si por alguna razón no se guardó world (raro), guardamos ahora.
        if (!estadoInicialGuardadoWorld)
        {
            GuardarEstadoInicialWorld();
            estadoInicialGuardadoWorld = true;
        }

        // Si recenter está activo, asegura cámara y offsets
        if ((recenterConCamara || mirarCamaraAlReset) && userCamera == null)
            TryFindCameraFast();

        if (recenterConCamara && userCamera != null && !estadoInicialGuardadoRelCam)
        {
            GuardarEstadoInicialRelCam();
            estadoInicialGuardadoRelCam = true;
        }

        bool usarRecenter = recenterConCamara && userCamera != null && estadoInicialGuardadoRelCam;

        Vector3 camPosActual = usarRecenter ? userCamera.position : Vector3.zero;
        Quaternion camRotActual = usarRecenter ? GetCamBasisRotation(userCamera, recenterSoloYaw) : Quaternion.identity;

        for (int i = 0; i < objetos.Length; i++)
        {
            if (objetos[i] == null) continue;

            GameObject go = objetos[i];
            Transform obj = go.transform;

            // ✅ escala vuelve a la inicial
            obj.localScale = escalaInicialLocal[i];

            // ✅ EXCEPCIÓN: estos objetos vuelven SIEMPRE a su world inicial exacto
            bool forceWorld = forceWorldSet != null && forceWorldSet.Contains(go);

            if (forceWorld || !usarRecenter)
            {
                obj.position = posInicialWorld[i];

                if (mirarCamaraAlReset && userCamera != null)
                {
                    Vector3 toCam = userCamera.position - obj.position;
                    if (mirarCamaraSoloYaw) toCam.y = 0f;

                    if (toCam.sqrMagnitude > 0.0001f)
                        obj.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                    else
                        obj.rotation = rotInicialWorld[i];
                }
                else
                {
                    obj.rotation = rotInicialWorld[i];
                }

                continue;
            }

            // ✅ Recenter para el resto: misma formación inicial pero frente a cámara actual
            obj.position = camPosActual + (camRotActual * posInicialRelCam[i]);

            if (mirarCamaraAlReset)
            {
                Vector3 toCam = userCamera.position - obj.position;
                if (mirarCamaraSoloYaw) toCam.y = 0f;

                if (toCam.sqrMagnitude > 0.0001f)
                    obj.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                else
                    obj.rotation = camRotActual * rotInicialRelCam[i];
            }
            else
            {
                obj.rotation = camRotActual * rotInicialRelCam[i];
            }
        }
    }
}
