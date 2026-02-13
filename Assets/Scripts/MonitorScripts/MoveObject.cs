using UnityEngine;

public class MoveObjectsOnClick : MonoBehaviour
{
    [Header("Objetos a controlar")]
    public Transform object1;
    public Transform object2;
    public Transform object3;

    [Header("Posiciones target (tal como las tenías antes)")]
    public Vector3 newPosition1;
    public Vector3 newPosition2;
    public Vector3 newPosition3;

    [Header("Object3 Fixed Pose on Move (AHORA CON TRANSFORM)")]
    [Tooltip("Si está activo, al ejecutar MoveObjects() se fuerza object3 a la pose del Transform (WORLD). En ResetObjects() no se toca.")]
    [SerializeField] private bool forceObject3FixedPoseOnMove = true;

    [Tooltip("Crea un Empty en la Hierarchy (ej: Object3_MoveTarget) y arrástralo aquí. Esa será la pose exacta de object3 al hacer MoveObjects().")]
    [SerializeField] private Transform object3MoveTarget;

    [Tooltip("Si está activo, también copiará la rotación del target.")]
    [SerializeField] private bool copyRotationFromTarget = true;

    [Header("Modo Reset (XR) - igual que ResetPosition")]
    [Tooltip("Si está activo, Move/Reset re-coloca usando la cámara actual (offsets relativos), en vez de posiciones fijas en mundo.")]
    [SerializeField] private bool recenterConCamara = true;

    [Tooltip("Si recenterConCamara está activo, usa solo yaw (giro horizontal), ignorando inclinación arriba/abajo).")]
    [SerializeField] private bool recenterSoloYaw = true;

    [Header("Rotación al mover")]
    [Tooltip("Rotación que aplicará al hacer MoveObjects(). Por defecto (0,0,0).")]
    [SerializeField] private Vector3 targetEulerRotation = Vector3.zero;

    private Transform userCamera;

    // ===== ORIGINAL (world) =====
    private Vector3[] originalPosWorld;
    private Quaternion[] originalRotWorld;

    // ===== TARGET (world) =====
    private Vector3[] targetPosWorld;
    private Quaternion[] targetRotWorld;

    // ===== Para “reinicio tipo escena” (offset respecto a cámara) =====
    private Vector3 camPosInicial;
    private Quaternion camRotInicial; // yaw o full

    private Vector3[] originalPosRelCam;
    private Quaternion[] originalRotRelCam;

    private Vector3[] targetPosRelCam;
    private Quaternion[] targetRotRelCam;

    private bool initialized = false;

    private void Awake()
    {
        originalPosWorld = new Vector3[3];
        originalRotWorld = new Quaternion[3];

        targetPosWorld = new Vector3[3];
        targetRotWorld = new Quaternion[3];

        originalPosRelCam = new Vector3[3];
        originalRotRelCam = new Quaternion[3];

        targetPosRelCam = new Vector3[3];
        targetRotRelCam = new Quaternion[3];
    }

    private void Start()
    {
        TryFindCameraFast();
        SaveInitialAndTargets();
        initialized = true;
    }

    private void Update()
    {
        if (recenterConCamara && userCamera == null)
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

    private Transform GetObj(int index)
    {
        if (index == 0) return object1;
        if (index == 1) return object2;
        return object3;
    }

    private Vector3 GetTargetPosWorld(int index)
    {
        if (index == 0) return newPosition1;
        if (index == 1) return newPosition2;
        return newPosition3;
    }

    private void SaveInitialAndTargets()
    {
        Quaternion desiredTargetRot = Quaternion.Euler(targetEulerRotation);

        if (userCamera != null)
        {
            camPosInicial = userCamera.position;
            camRotInicial = GetCamBasisRotation(userCamera, recenterSoloYaw);
        }
        else
        {
            camPosInicial = Vector3.zero;
            camRotInicial = Quaternion.identity;
        }

        for (int i = 0; i < 3; i++)
        {
            Transform t = GetObj(i);
            if (t == null) continue;

            originalPosWorld[i] = t.position;
            originalRotWorld[i] = t.rotation;

            targetPosWorld[i] = GetTargetPosWorld(i);
            targetRotWorld[i] = desiredTargetRot;

            if (userCamera != null)
            {
                Vector3 deltaO = originalPosWorld[i] - camPosInicial;
                originalPosRelCam[i] = Quaternion.Inverse(camRotInicial) * deltaO;
                originalRotRelCam[i] = Quaternion.Inverse(camRotInicial) * originalRotWorld[i];

                Vector3 deltaT = targetPosWorld[i] - camPosInicial;
                targetPosRelCam[i] = Quaternion.Inverse(camRotInicial) * deltaT;
                targetRotRelCam[i] = Quaternion.Inverse(camRotInicial) * targetRotWorld[i];
            }
            else
            {
                originalPosRelCam[i] = Vector3.zero;
                originalRotRelCam[i] = Quaternion.identity;

                targetPosRelCam[i] = Vector3.zero;
                targetRotRelCam[i] = Quaternion.identity;
            }
        }
    }

    // === BOTÓN 1: Mover a la “formación target” ===
    public void MoveObjects()
    {
        if (!initialized)
        {
            TryFindCameraFast();
            SaveInitialAndTargets();
            initialized = true;
        }

        bool usarRecenter = recenterConCamara && userCamera != null;

        Vector3 camPosActual = usarRecenter ? userCamera.position : Vector3.zero;
        Quaternion camRotActual = usarRecenter ? GetCamBasisRotation(userCamera, recenterSoloYaw) : Quaternion.identity;

        // 1) mover los 3 a targets (tu lógica original)
        for (int i = 0; i < 3; i++)
        {
            Transform t = GetObj(i);
            if (t == null) continue;

            if (usarRecenter)
            {
                t.position = camPosActual + (camRotActual * targetPosRelCam[i]);
                t.rotation = camRotActual * targetRotRelCam[i];
            }
            else
            {
                t.position = targetPosWorld[i];
                t.rotation = targetRotWorld[i];
            }
        }

        // 2) LO NUEVO: object3 se va a un Transform exacto en la escena (WORLD)
        if (forceObject3FixedPoseOnMove && object3 != null)
        {
            if (object3MoveTarget == null)
            {
                Debug.LogWarning("[MoveObjectsOnClick] Falta asignar object3MoveTarget (Transform) en el Inspector.");
                return;
            }

            object3.position = object3MoveTarget.position;

            if (copyRotationFromTarget)
                object3.rotation = object3MoveTarget.rotation;
        }
    }

    // === BOTÓN 2: Reset a la formación original ===
    public void ResetObjects()
    {
        if (!initialized)
        {
            TryFindCameraFast();
            SaveInitialAndTargets();
            initialized = true;
        }

        bool usarRecenter = recenterConCamara && userCamera != null;

        Vector3 camPosActual = usarRecenter ? userCamera.position : Vector3.zero;
        Quaternion camRotActual = usarRecenter ? GetCamBasisRotation(userCamera, recenterSoloYaw) : Quaternion.identity;

        for (int i = 0; i < 3; i++)
        {
            Transform t = GetObj(i);
            if (t == null) continue;

            if (usarRecenter)
            {
                t.position = camPosActual + (camRotActual * originalPosRelCam[i]);
                t.rotation = camRotActual * originalRotRelCam[i];
            }
            else
            {
                t.position = originalPosWorld[i];
                t.rotation = originalRotWorld[i];
            }
        }
    }

    public void RebuildTargetsFromCurrentNewPositions()
    {
        TryFindCameraFast();
        SaveInitialAndTargets();
        initialized = true;
    }
}
