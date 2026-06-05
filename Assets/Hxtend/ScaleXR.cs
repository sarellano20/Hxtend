using UnityEngine;
using TMPro;

public class ScaleXR : MonoBehaviour
{
    private static readonly int[] InchSteps = { 43, 55, 65, 75, 95, 120 };

    [Header("ScaleXR - Scale")]
    [SerializeField] private bool lockRootScale = false;
    [SerializeField] private float growFactor = 1.15f;
    [SerializeField] private float shrinkFactor = 0.85f;
    [SerializeField] private float minScaleMultiplier = 0.35f;
    [SerializeField] private float maxScaleMultiplier = 6.0f;

    [Header("ScaleXR - Monitor Inches")]
    [SerializeField] private int currentInches = 43;
    [SerializeField] private TMP_Text inchesLabel;

    [Header("ScaleXR - Camera / FOV Fit")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool fitToFovAfterScale = true;
    [SerializeField] private bool fitToFovAfterMove = true;
    [SerializeField] private bool faceCameraWhenFitting = true;
    [SerializeField] private bool lockRoll = true;

    [Tooltip("Distancia mínima desde la cámara.")]
    [SerializeField] private float minDistance = 1.10f;

    [Tooltip("Distancia máxima permitida. Sube esto si tienes monitores muy grandes.")]
    [SerializeField] private float maxDistance = 8.0f;

    [Tooltip("Menor a 1 deja más margen dentro del FOV. Recomendado: 0.68 - 0.85")]
    [Range(0.35f, 1.0f)]
    [SerializeField] private float fovPadding = 0.72f;

    [Tooltip("Multiplicador extra de seguridad. Recomendado: 1.05 - 1.20")]
    [SerializeField] private float distanceMultiplier = 1.12f;

    [Tooltip("Distancia extra fija en metros.")]
    [SerializeField] private float extraDistance = 0.10f;

    [Header("ScaleXR - Centering")]
    [Tooltip("Si está activo, al escalar mantiene el monitor centrado en el FOV.")]
    [SerializeField] private bool centerWhenScaling = true;

    [Tooltip("Si está activo, al achicar permite acercarse a la cámara para seguir acoplado al FOV.")]
    [SerializeField] private bool allowMoveCloserWhenShrinking = true;

    [Header("ScaleXR - Follow Me")]
    [SerializeField] private bool followMeEnabled = false;

    [Tooltip("Si está activo, al activar follow en este monitor apaga el follow de los demás ScaleXR.")]
    [SerializeField] private bool exclusiveFollow = true;

    [Tooltip("Velocidad del follow. Más alto = más rápido.")]
    [SerializeField] private float followLerpSpeed = 10.0f;

    [Tooltip("Al activar Follow Me, hace snap inmediato al FOV.")]
    [SerializeField] private bool snapOnFollowEnable = true;

    [Tooltip("Offset manual del monitor en espacio de cámara durante follow.")]
    [SerializeField] private Vector2 followScreenOffset = Vector2.zero;

    [Tooltip("Límite de offset para que el monitor no se salga del FOV.")]
    [SerializeField] private Vector2 maxFollowOffset = new Vector2(1.85f, 0.55f);

    [Tooltip("Multiplicador de distancia usado solo durante Follow Me.")]
    [SerializeField] private float followDistanceMultiplier = 1.0f;

    [Tooltip("Distancia extra usada solo durante Follow Me.")]
    [SerializeField] private float followExtraDistance = 0.0f;

    [Header("ScaleXR - Manual Movement")]
    [Tooltip("Paso para mover arriba/abajo/izquierda/derecha en metros.")]
    [SerializeField] private float moveStep = 0.18f;

    [Tooltip("Paso para acercar/alejar en metros.")]
    [SerializeField] private float depthStep = 0.32f;

    [Tooltip("Cuando Follow Me está activo, los botones de movimiento ajustan el offset del follow en vez de mover directo el objeto.")]
    [SerializeField] private bool movementControlsFollowOffset = true;

    [Header("ScaleXR - Smoothing")]
    [SerializeField] private float fitMoveLerpSpeed = 14.0f;
    [SerializeField] private float fitRotLerpSpeed = 14.0f;

    [Header("ScaleXR - Collider")]
    [SerializeField] private bool keepColliderSizeOriginal = true;

    [Header("ScaleXR - Collision Separation")]
    [SerializeField] private bool separateOnCollision = true;
    [SerializeField] private string targetTag = "Growable";
    [SerializeField] private float separationDistance = 0.25f;

    [Header("ScaleXR - MRTK3 Manipulation")]
    [Tooltip("Activa esto para pausar Follow Me mientras el usuario manipula el monitor con MRTK3.")]
    [SerializeField] private bool pauseFollowWhileManipulating = true;

    [Tooltip("Cuando termina la manipulación, reajusta el monitor al FOV si Follow Me está activo.")]
    [SerializeField] private bool refitAfterManipulationEnds = true;

    private static ScaleXR currentExclusiveFollower;

    private Vector3 originalLocalScale;
    private BoxCollider boxCollider;
    private Vector3 originalColliderSize;

    private bool isBeingManipulated;
    private bool snapThisFrame;

    private bool hasFitTarget;
    private Vector3 fitTargetPosition;

    private bool hasRotationTarget;
    private Quaternion rotationTarget;

    private Bounds lastLocalBounds;

    public float CurrentScaleMultiplier => GetCurrentScaleMultiplier();
    public int CurrentInches => currentInches;
    public float CurrentInchesScaleMultiplier => InchesToScaleMultiplier(currentInches);

    public void SetRootScaleLocked(bool locked)
    {
        lockRootScale = locked;
        ClearPendingFit();
    }

    private void Awake()
    {
        originalLocalScale = transform.localScale;

        boxCollider = GetComponent<BoxCollider>();
        if (boxCollider != null)
            originalColliderSize = boxCollider.size;

        FindInchesLabelIfNeeded();
        UpdateInchesLabel();
        FindCameraIfNeeded();
    }

    private void OnEnable()
    {
        FindCameraIfNeeded();
        FindInchesLabelIfNeeded();
        UpdateInchesLabel();
    }

    private void Update()
    {
        FindCameraIfNeeded();

        if (hasFitTarget)
        {
            transform.position = Vector3.Lerp(
                transform.position,
                fitTargetPosition,
                Time.deltaTime * fitMoveLerpSpeed
            );

            if ((transform.position - fitTargetPosition).sqrMagnitude < 0.000001f)
            {
                transform.position = fitTargetPosition;
                hasFitTarget = false;
            }
        }

        if (hasRotationTarget)
        {
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                rotationTarget,
                Time.deltaTime * fitRotLerpSpeed
            );

            if (Quaternion.Angle(transform.rotation, rotationTarget) < 0.05f)
            {
                transform.rotation = rotationTarget;
                hasRotationTarget = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (!followMeEnabled) return;
        if (targetCamera == null) return;

        if (pauseFollowWhileManipulating && isBeingManipulated)
            return;

        ApplyFollowMe();

        if (snapThisFrame)
            snapThisFrame = false;
    }

    // =========================================================
    // PUBLIC SCALE FUNCTIONS
    // =========================================================

    public void Grow()
    {
        IncreaseInches();
    }

    public void Shrink()
    {
        DecreaseInches();
    }

    public void SetScaleMultiplier(float multiplier)
    {
        multiplier = Mathf.Clamp(multiplier, minScaleMultiplier, maxScaleMultiplier);

        if (!lockRootScale)
        {
            transform.localScale = originalLocalScale * multiplier;
            UpdateColliderSize();
        }

        if (!lockRootScale && fitToFovAfterScale)
            FitToCameraFov(centerWhenScaling, allowMoveCloserWhenShrinking);
    }

    public void ResetScale()
    {
        if (!lockRootScale)
            transform.localScale = originalLocalScale;

        currentInches = 43;
        UpdateColliderSize();
        UpdateInchesLabel();

        if (!lockRootScale && fitToFovAfterScale)
            FitToCameraFov(centerWhenScaling, true);
    }

    public void SetInches(int inches)
    {
        currentInches = Mathf.Clamp(inches, 43, 120);
        SetScaleMultiplier(InchesToScaleMultiplier(currentInches));
        UpdateInchesLabel();
        FindObjectOfType<jc_api>()?.RequestMonitorSnapIfNeeded();
    }

    public void Set55Inches() => SetInches(55);
    public void Set65Inches() => SetInches(65);
    public void Set75Inches() => SetInches(75);
    public void Set95Inches() => SetInches(95);
    public void Set120Inches() => SetInches(120);

    public void IncreaseInches()
    {
        SetInches(NextInchStep(currentInches));
    }

    public void DecreaseInches()
    {
        SetInches(PreviousInchStep(currentInches));
    }

    private static int NextInchStep(int inches)
    {
        for (int i = 0; i < InchSteps.Length; i++)
        {
            if (inches < InchSteps[i])
                return InchSteps[i];
        }

        return InchSteps[InchSteps.Length - 1];
    }

    private static int PreviousInchStep(int inches)
    {
        for (int i = InchSteps.Length - 1; i >= 0; i--)
        {
            if (inches > InchSteps[i])
                return InchSteps[i];
        }

        return InchSteps[0];
    }

    private float GetCurrentScaleMultiplier()
    {
        if (Mathf.Abs(originalLocalScale.x) < 0.0001f)
            return 1f;

        return transform.localScale.x / originalLocalScale.x;
    }

    private static float InchesToScaleMultiplier(int inches)
    {
        switch (inches)
        {
            case 43:
                return 1f;
            case 55:
                return 1.14f;
            case 65:
                return 1.26f;
            case 75:
                return 1.38f;
            case 95:
                return 1.55f;
            case 120:
                return 1.72f;
            default:
                return Mathf.Lerp(1f, 1.72f, Mathf.InverseLerp(43f, 120f, inches));
        }
    }

    private void SetCurrentInchesFromScale()
    {
        float multiplier = GetCurrentScaleMultiplier();
        if (multiplier < 1.08f) currentInches = 43;
        else if (multiplier < 1.20f) currentInches = 55;
        else if (multiplier < 1.32f) currentInches = 65;
        else if (multiplier < 1.46f) currentInches = 75;
        else if (multiplier < 1.64f) currentInches = 95;
        else currentInches = 120;

        UpdateInchesLabel();
        FindObjectOfType<jc_api>()?.RequestMonitorSnapIfNeeded();
    }

    private void FindInchesLabelIfNeeded()
    {
        if (inchesLabel != null)
            return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null)
                continue;

            string labelName = labels[i].name.ToLowerInvariant();
            if (labelName.Contains("inch") || labelName.Contains("pulgada"))
            {
                inchesLabel = labels[i];
                return;
            }
        }

        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] != null && labels[i].text != null && labels[i].text.Trim().EndsWith("in"))
            {
                inchesLabel = labels[i];
                return;
            }
        }
    }

    private void UpdateInchesLabel()
    {
        if (inchesLabel != null)
            inchesLabel.text = currentInches + " in";
    }

    // =========================================================
    // PUBLIC FOLLOW FUNCTIONS
    // =========================================================

    public void EnableFollowMe()
    {
        EnableFollowMeInternal(true);
    }

    public void EnableSharedFollowMe()
    {
        EnableFollowMeInternal(false);
    }

    private void EnableFollowMeInternal(bool useExclusiveFollow)
    {
        followMeEnabled = true;

        if (useExclusiveFollow && exclusiveFollow)
        {
            if (currentExclusiveFollower != null && currentExclusiveFollower != this)
                currentExclusiveFollower.DisableFollowMe();

            currentExclusiveFollower = this;
        }
        else if (currentExclusiveFollower == this)
        {
            currentExclusiveFollower = null;
        }

        if (snapOnFollowEnable)
            snapThisFrame = true;

        hasFitTarget = false;
        hasRotationTarget = false;
    }

    public void DisableFollowMe()
    {
        followMeEnabled = false;
        snapThisFrame = false;

        if (currentExclusiveFollower == this)
            currentExclusiveFollower = null;
    }

    public void ToggleFollowMe()
    {
        if (followMeEnabled)
            DisableFollowMe();
        else
            EnableFollowMe();
    }

    public bool IsFollowing()
    {
        return followMeEnabled;
    }

    public void ClearPendingFit()
    {
        hasFitTarget = false;
        hasRotationTarget = false;
        snapThisFrame = false;
    }

    // =========================================================
    // PUBLIC MOVEMENT FUNCTIONS
    // Useful for buttons, voice commands, UnityEvents
    // =========================================================

    public void MoveUp()
    {
        MoveCameraSpace(new Vector3(0f, moveStep, 0f));
    }

    public void MoveDown()
    {
        MoveCameraSpace(new Vector3(0f, -moveStep, 0f));
    }

    public void MoveLeft()
    {
        MoveCameraSpace(new Vector3(-moveStep, 0f, 0f));
    }

    public void MoveRight()
    {
        MoveCameraSpace(new Vector3(moveStep, 0f, 0f));
    }

    public void MoveCloser()
    {
        MoveCameraSpace(new Vector3(0f, 0f, -depthStep));
    }

    public void MoveFarther()
    {
        MoveCameraSpace(new Vector3(0f, 0f, depthStep));
    }

    public void MoveCameraSpace(Vector3 cameraSpaceDelta)
    {
        if (targetCamera == null)
            return;

        if (followMeEnabled && movementControlsFollowOffset)
        {
            followScreenOffset += new Vector2(cameraSpaceDelta.x, cameraSpaceDelta.y);
            followScreenOffset.x = Mathf.Clamp(followScreenOffset.x, -maxFollowOffset.x, maxFollowOffset.x);
            followScreenOffset.y = Mathf.Clamp(followScreenOffset.y, -maxFollowOffset.y, maxFollowOffset.y);

            if (Mathf.Abs(cameraSpaceDelta.z) > 0.0001f)
            {
                Vector3 worldDelta = targetCamera.transform.TransformVector(new Vector3(0f, 0f, cameraSpaceDelta.z));
                transform.position += worldDelta;
            }

            snapThisFrame = true;
            return;
        }

        Vector3 deltaWorld = targetCamera.transform.TransformVector(cameraSpaceDelta);
        transform.position += deltaWorld;

        if (!lockRootScale && fitToFovAfterMove)
            FitToCameraFov(false, true);
    }

    public void SetFollowOffset(Vector2 offset)
    {
        followScreenOffset = offset;
        followScreenOffset.x = Mathf.Clamp(followScreenOffset.x, -maxFollowOffset.x, maxFollowOffset.x);
        followScreenOffset.y = Mathf.Clamp(followScreenOffset.y, -maxFollowOffset.y, maxFollowOffset.y);

        if (followMeEnabled)
            snapThisFrame = true;
    }

    public void ResetFollowOffset()
    {
        followScreenOffset = Vector2.zero;

        if (followMeEnabled)
            snapThisFrame = true;
    }

    public void SetFollowDistanceFit(float multiplier, float extraDistanceMeters)
    {
        followDistanceMultiplier = Mathf.Max(1.0f, multiplier);
        followExtraDistance = Mathf.Max(0.0f, extraDistanceMeters);

        if (followMeEnabled)
            snapThisFrame = true;
    }

    public void ResetFollowDistanceFit()
    {
        followDistanceMultiplier = 1.0f;
        followExtraDistance = 0.0f;

        if (followMeEnabled)
            snapThisFrame = true;
    }

    // =========================================================
    // MRTK3 MANIPULATION HOOKS
    // Connect these from MRTK3 ObjectManipulator events if needed.
    // =========================================================

    public void BeginManipulation()
    {
        isBeingManipulated = true;
    }

    public void EndManipulation()
    {
        isBeingManipulated = false;

        if (!lockRootScale && refitAfterManipulationEnds)
        {
            if (followMeEnabled)
                snapThisFrame = true;
            else
                FitToCameraFov(false, true);
        }
    }

    // Alternative names, useful for UnityEvents
    public void OnManipulationStarted()
    {
        BeginManipulation();
    }

    public void OnManipulationEnded()
    {
        EndManipulation();
    }

    // =========================================================
    // CORE FOLLOW ME
    // =========================================================

    private void ApplyFollowMe()
    {
        if (!TryGetCombinedLocalBounds(transform, out Bounds localBounds))
            return;

        lastLocalBounds = localBounds;

        if (faceCameraWhenFitting)
            ApplyFacingToCamera(snapThisFrame);

        float requiredDistance = CalculateRequiredDistanceToFit(localBounds);
        requiredDistance = requiredDistance * Mathf.Max(1.0f, followDistanceMultiplier) + Mathf.Max(0.0f, followExtraDistance);
        requiredDistance = Mathf.Clamp(requiredDistance, minDistance, maxDistance);

        Vector2 safeOffset = ClampOffsetForFov(followScreenOffset, requiredDistance, localBounds);

        Vector3 desiredCenterCam = new Vector3(
            safeOffset.x,
            safeOffset.y,
            requiredDistance
        );

        MoveBoundsCenterToCameraSpace(localBounds, desiredCenterCam, snapThisFrame);
    }

    // =========================================================
    // CORE FIT TO FOV
    // =========================================================

    public void FitToCameraFov()
    {
        FitToCameraFov(centerWhenScaling, true);
    }

    public void FitToCameraFov(bool centerInFov, bool allowMoveCloser)
    {
        if (targetCamera == null)
            return;

        if (!TryGetCombinedLocalBounds(transform, out Bounds localBounds))
            return;

        lastLocalBounds = localBounds;

        if (faceCameraWhenFitting)
            QueueFacingToCamera();

        Vector3 centerWorld = transform.TransformPoint(localBounds.center);
        Vector3 centerCam = targetCamera.transform.InverseTransformPoint(centerWorld);

        float currentDistance = Mathf.Max(centerCam.z, minDistance);

        float requiredDistance = CalculateRequiredDistanceToFit(localBounds);
        requiredDistance = Mathf.Clamp(requiredDistance, minDistance, maxDistance);

        float targetDistance;

        if (allowMoveCloser)
            targetDistance = requiredDistance;
        else
            targetDistance = Mathf.Max(currentDistance, requiredDistance);

        Vector2 targetOffset;

        if (centerInFov)
        {
            targetOffset = Vector2.zero;
        }
        else
        {
            targetOffset = new Vector2(centerCam.x, centerCam.y);
            targetOffset = ClampOffsetForFov(targetOffset, targetDistance, localBounds);
        }

        Vector3 desiredCenterCam = new Vector3(
            targetOffset.x,
            targetOffset.y,
            targetDistance
        );

        QueueMoveBoundsCenterToCameraSpace(localBounds, desiredCenterCam);
    }

    private float CalculateRequiredDistanceToFit(Bounds localBounds)
    {
        if (targetCamera == null)
            return minDistance;

        float verticalFovRad = targetCamera.fieldOfView * Mathf.Deg2Rad;
        float horizontalFovRad = 2f * Mathf.Atan(Mathf.Tan(verticalFovRad * 0.5f) * targetCamera.aspect);

        float tanVertical = Mathf.Tan(verticalFovRad * 0.5f);
        float tanHorizontal = Mathf.Tan(horizontalFovRad * 0.5f);

        GetCameraSpaceHalfExtents(localBounds, out float halfWidth, out float halfHeight, out float halfDepth);

        float padding = Mathf.Clamp(fovPadding, 0.05f, 1f);

        float distanceByWidth = halfWidth / (tanHorizontal * padding);
        float distanceByHeight = halfHeight / (tanVertical * padding);

        float required = Mathf.Max(distanceByWidth, distanceByHeight) + halfDepth;
        required = required * Mathf.Max(1f, distanceMultiplier) + Mathf.Max(0f, extraDistance);
        required = Mathf.Max(required, targetCamera.nearClipPlane + 0.15f);

        return required;
    }

    private Vector2 ClampOffsetForFov(Vector2 offset, float distance, Bounds localBounds)
    {
        float verticalFovRad = targetCamera.fieldOfView * Mathf.Deg2Rad;
        float horizontalFovRad = 2f * Mathf.Atan(Mathf.Tan(verticalFovRad * 0.5f) * targetCamera.aspect);

        float tanVertical = Mathf.Tan(verticalFovRad * 0.5f);
        float tanHorizontal = Mathf.Tan(horizontalFovRad * 0.5f);

        GetCameraSpaceHalfExtents(localBounds, out float halfWidth, out float halfHeight, out _);

        float padding = Mathf.Clamp(fovPadding, 0.05f, 1f);

        float maxX = Mathf.Max(0f, distance * tanHorizontal * padding - halfWidth);
        float maxY = Mathf.Max(0f, distance * tanVertical * padding - halfHeight);

        offset.x = Mathf.Clamp(offset.x, -maxX, maxX);
        offset.y = Mathf.Clamp(offset.y, -maxY, maxY);

        offset.x = Mathf.Clamp(offset.x, -maxFollowOffset.x, maxFollowOffset.x);
        offset.y = Mathf.Clamp(offset.y, -maxFollowOffset.y, maxFollowOffset.y);

        return offset;
    }

    private void MoveBoundsCenterToCameraSpace(Bounds localBounds, Vector3 desiredCenterCam, bool snap)
    {
        Vector3 desiredCenterWorld = targetCamera.transform.TransformPoint(desiredCenterCam);
        Vector3 currentCenterWorld = transform.TransformPoint(localBounds.center);
        Vector3 delta = desiredCenterWorld - currentCenterWorld;

        Vector3 targetPosition = transform.position + delta;

        if (snap)
            transform.position = targetPosition;
        else
            transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * followLerpSpeed);
    }

    private void QueueMoveBoundsCenterToCameraSpace(Bounds localBounds, Vector3 desiredCenterCam)
    {
        Vector3 desiredCenterWorld = targetCamera.transform.TransformPoint(desiredCenterCam);
        Vector3 currentCenterWorld = transform.TransformPoint(localBounds.center);
        Vector3 delta = desiredCenterWorld - currentCenterWorld;

        fitTargetPosition = transform.position + delta;
        hasFitTarget = true;
    }

    // =========================================================
    // FACING
    // =========================================================

    private void ApplyFacingToCamera(bool snap)
    {
        if (targetCamera == null)
            return;

        Vector3 directionFromCamera = transform.position - targetCamera.transform.position;

        if (directionFromCamera.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(directionFromCamera.normalized, Vector3.up);

        if (lockRoll)
        {
            Vector3 euler = targetRotation.eulerAngles;
            targetRotation = Quaternion.Euler(euler.x, euler.y, 0f);
        }

        if (snap)
            transform.rotation = targetRotation;
        else
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * followLerpSpeed);
    }

    private void QueueFacingToCamera()
    {
        if (targetCamera == null)
            return;

        Vector3 directionFromCamera = transform.position - targetCamera.transform.position;

        if (directionFromCamera.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(directionFromCamera.normalized, Vector3.up);

        if (lockRoll)
        {
            Vector3 euler = targetRotation.eulerAngles;
            targetRotation = Quaternion.Euler(euler.x, euler.y, 0f);
        }

        rotationTarget = targetRotation;
        hasRotationTarget = true;
    }

    // =========================================================
    // COLLIDER
    // =========================================================

    private void UpdateColliderSize()
    {
        if (boxCollider == null)
            return;

        if (keepColliderSizeOriginal)
        {
            boxCollider.size = originalColliderSize;
        }
        else
        {
            Vector3 scaleRatio = new Vector3(
                SafeDivide(transform.localScale.x, originalLocalScale.x),
                SafeDivide(transform.localScale.y, originalLocalScale.y),
                SafeDivide(transform.localScale.z, originalLocalScale.z)
            );

            boxCollider.size = new Vector3(
                originalColliderSize.x * scaleRatio.x,
                originalColliderSize.y * scaleRatio.y,
                originalColliderSize.z * scaleRatio.z
            );
        }
    }

    private float SafeDivide(float a, float b)
    {
        if (Mathf.Abs(b) < 0.0001f)
            return 1f;

        return a / b;
    }

    // =========================================================
    // COLLISION SEPARATION
    // =========================================================

    private void OnCollisionEnter(Collision collision)
    {
        if (!separateOnCollision)
            return;

        if (!collision.gameObject.CompareTag(targetTag))
            return;

        Vector3 direction = collision.transform.position - transform.position;

        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.right;

        direction.Normalize();

        transform.position -= direction * separationDistance;
        collision.transform.position += direction * separationDistance;

        if (followMeEnabled)
            snapThisFrame = true;
        else if (!lockRootScale && fitToFovAfterMove)
            FitToCameraFov(false, true);
    }

    // =========================================================
    // CAMERA / BOUNDS
    // =========================================================

    private void FindCameraIfNeeded()
    {
        if (targetCamera != null)
            return;

        targetCamera = Camera.main;

        if (targetCamera != null)
            return;

        Camera[] cameras = FindObjectsOfType<Camera>();

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null && cameras[i].enabled)
            {
                targetCamera = cameras[i];
                return;
            }
        }
    }

    private void GetCameraSpaceHalfExtents(
        Bounds localBounds,
        out float halfWidth,
        out float halfHeight,
        out float halfDepth
    )
    {
        halfWidth = 0f;
        halfHeight = 0f;
        halfDepth = 0f;

        if (targetCamera == null)
            return;

        Vector3 centerWorld = transform.TransformPoint(localBounds.center);

        Vector3 cameraRight = targetCamera.transform.right;
        Vector3 cameraUp = targetCamera.transform.up;
        Vector3 cameraForward = targetCamera.transform.forward;

        Vector3 c = localBounds.center;
        Vector3 e = localBounds.extents;

        Vector3[] corners =
        {
            c + new Vector3( e.x,  e.y,  e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3(-e.x, -e.y, -e.z)
        };

        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 cornerWorld = transform.TransformPoint(corners[i]);
            Vector3 delta = cornerWorld - centerWorld;

            halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(delta, cameraRight)));
            halfHeight = Mathf.Max(halfHeight, Mathf.Abs(Vector3.Dot(delta, cameraUp)));
            halfDepth = Mathf.Max(halfDepth, Mathf.Abs(Vector3.Dot(delta, cameraForward)));
        }
    }

    private bool TryGetCombinedLocalBounds(Transform root, out Bounds combinedLocal)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);

        bool hasAny = false;
        Bounds combined = default;

        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];

                if (renderer == null)
                    continue;

                Bounds localBounds = renderer.localBounds;

                Vector3 c = localBounds.center;
                Vector3 e = localBounds.extents;

                Vector3[] corners =
                {
                    c + new Vector3( e.x,  e.y,  e.z),
                    c + new Vector3( e.x,  e.y, -e.z),
                    c + new Vector3( e.x, -e.y,  e.z),
                    c + new Vector3( e.x, -e.y, -e.z),
                    c + new Vector3(-e.x,  e.y,  e.z),
                    c + new Vector3(-e.x,  e.y, -e.z),
                    c + new Vector3(-e.x, -e.y,  e.z),
                    c + new Vector3(-e.x, -e.y, -e.z)
                };

                for (int k = 0; k < corners.Length; k++)
                {
                    Vector3 world = renderer.transform.TransformPoint(corners[k]);
                    Vector3 rootLocal = root.InverseTransformPoint(world);

                    if (!hasAny)
                    {
                        combined = new Bounds(rootLocal, Vector3.zero);
                        hasAny = true;
                    }
                    else
                    {
                        combined.Encapsulate(rootLocal);
                    }
                }
            }
        }

        if (!hasAny && boxCollider != null)
        {
            combinedLocal = new Bounds(boxCollider.center, boxCollider.size);
            return true;
        }

        combinedLocal = combined;
        return hasAny;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (targetCamera == null)
            return;

        if (!Application.isPlaying)
            return;

        Gizmos.color = Color.cyan;

        if (TryGetCombinedLocalBounds(transform, out Bounds b))
        {
            Vector3 center = transform.TransformPoint(b.center);
            Gizmos.DrawWireSphere(center, 0.04f);
        }
    }
#endif
}
