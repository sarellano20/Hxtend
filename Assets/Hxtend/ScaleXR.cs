using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using MixedReality.Toolkit;
using MixedReality.Toolkit.SpatialManipulation;
using MixedReality.Toolkit.UX;

public class ScaleXR : MonoBehaviour
{
    private static readonly int[] InchSteps = { 43, 50, 60, 70, 80, 90, 120, 150 };
    private const string InchesDropdownButtonName = "InchesDropdownButton";
    private const string InchesDropdownMenuName = "InchesDropdownMenu";

    [Header("ScaleXR - Scale")]
    [SerializeField] private bool lockRootScale = false;
    [SerializeField] private float minScaleMultiplier = 0.35f;
    [SerializeField] private float maxScaleMultiplier = 6.0f;

    [Header("ScaleXR - Monitor Inches")]
    [SerializeField] private int currentInches = 43;
    [SerializeField] private TMP_Text inchesLabel;

    [Header("ScaleXR - Camera / FOV Fit")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool fitToFovAfterScale = true;
    [SerializeField] private bool fitToFovAfterMove = false;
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

    [Tooltip("Limita la manipulación manual de MRTK al plano de pantalla y conserva la orientación.")]
    [SerializeField] private bool lockManipulationToScreenPlane = true;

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
    [SerializeField] private bool refitAfterManipulationEnds = false;

    private static ScaleXR currentExclusiveFollower;

    private Vector3 originalLocalScale;
    private BoxCollider boxCollider;
    private Vector3 originalColliderSize;

    private bool isBeingManipulated;
    private bool snapThisFrame;
    private bool hasManipulationLockAnchor;
    private Vector3 manipulationLockCameraPosition;
    private Quaternion manipulationFacingRotation;
    private TMP_Text inchesDropdownText;
    private GameObject inchesDropdownMenu;
    private bool inchesDropdownOpen;
    private jc_api cachedMonitorApi;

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

    public void PrepareForFreeMove()
    {
        followMeEnabled = false;
        movementControlsFollowOffset = false;
        lockManipulationToScreenPlane = false;
        refitAfterManipulationEnds = false;
        snapThisFrame = false;
        hasFitTarget = false;
        hasRotationTarget = false;
        hasManipulationLockAnchor = false;

        if (currentExclusiveFollower == this)
            currentExclusiveFollower = null;
    }

    private void Awake()
    {
        originalLocalScale = transform.localScale;

        boxCollider = GetComponent<BoxCollider>();
        if (boxCollider != null)
            originalColliderSize = boxCollider.size;

        FindInchesLabelIfNeeded();
        EnsureInchesDropdown();
        UpdateInchesLabel();
        FindCameraIfNeeded();
    }

    private void OnEnable()
    {
        FindCameraIfNeeded();
        FindInchesLabelIfNeeded();
        EnsureInchesDropdown();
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
        if (isBeingManipulated)
            ConstrainManipulationToScreenPlane();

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
        currentInches = Mathf.Clamp(inches, 43, 150);
        SetScaleMultiplier(InchesToScaleMultiplier(currentInches));
        UpdateInchesLabel();
        if (!lockRootScale && fitToFovAfterScale)
        {
            SnapIntoFovNow(false);
        }
    }

    /// <summary>
    /// Changes the physical monitor size without allowing ScaleXR's generic
    /// FOV fitter to move or rotate the object. The runtime dashboard applies
    /// its own target-only depth fit afterwards, which keeps every other
    /// monitor exactly where the active layout placed it.
    /// </summary>
    public void SetInchesPreservingPose(int inches)
    {
        bool previousFitToFovAfterScale = fitToFovAfterScale;
        bool previousFaceCameraWhenFitting = faceCameraWhenFitting;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;

        fitToFovAfterScale = false;
        faceCameraWhenFitting = false;
        try
        {
            SetInches(inches);
        }
        finally
        {
            transform.SetPositionAndRotation(position, rotation);
            fitToFovAfterScale = previousFitToFovAfterScale;
            faceCameraWhenFitting = previousFaceCameraWhenFitting;
        }
    }

    public void Set50Inches() => SetInches(50);
    public void Set55Inches() => SetInches(55);
    public void Set60Inches() => SetInches(60);
    public void Set65Inches() => SetInches(65);
    public void Set70Inches() => SetInches(70);
    public void Set75Inches() => SetInches(75);
    public void Set80Inches() => SetInches(80);
    public void Set90Inches() => SetInches(90);
    public void Set95Inches() => SetInches(95);
    public void Set120Inches() => SetInches(120);
    public void Set150Inches() => SetInches(150);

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
            case 50:
                return 1.09f;
            case 60:
                return 1.2f;
            case 70:
                return 1.32f;
            case 80:
                return 1.44f;
            case 90:
                return 1.55f;
            case 120:
                return 1.72f;
            case 150:
                return 1.94f;
            default:
                return Mathf.Lerp(1f, 1.94f, Mathf.InverseLerp(43f, 150f, inches));
        }
    }

    private void SetCurrentInchesFromScale()
    {
        float multiplier = GetCurrentScaleMultiplier();
        if (multiplier < 1.08f) currentInches = 43;
        else if (multiplier < 1.15f) currentInches = 50;
        else if (multiplier < 1.26f) currentInches = 60;
        else if (multiplier < 1.38f) currentInches = 70;
        else if (multiplier < 1.50f) currentInches = 80;
        else if (multiplier < 1.64f) currentInches = 90;
        else if (multiplier < 1.84f) currentInches = 120;
        else currentInches = 150;

        UpdateInchesLabel();
    }

    private void FindInchesLabelIfNeeded()
    {
        if (inchesLabel != null && HasAncestorNamed(inchesLabel.transform, "SterisDynamicHeaderCanvas"))
            return;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null)
                continue;

            string labelName = labels[i].name.ToLowerInvariant();
            if ((labelName.Contains("inch") || labelName.Contains("pulgada")) &&
                HasAncestorNamed(labels[i].transform, "SterisDynamicHeaderCanvas"))
            {
                inchesLabel = labels[i];
                return;
            }
        }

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
        string value = currentInches + " in";
        if (inchesLabel != null)
            inchesLabel.text = value;

        if (inchesDropdownText != null && inchesDropdownText != inchesLabel)
            inchesDropdownText.text = value;

        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < labels.Length; i++)
        {
            TMP_Text label = labels[i];
            if (label == null || label == inchesLabel || label == inchesDropdownText)
                continue;

            if (IsInchesLabel(label))
            {
                label.text = value;
                if (!HasAncestorNamed(label.transform, "SterisDynamicHeaderCanvas") &&
                    !HasAncestorNamed(label.transform, "InchesDropdown"))
                {
                    label.enabled = false;
                    label.gameObject.SetActive(false);
                }
            }
        }
    }

    private static bool IsInchesLabel(TMP_Text label)
    {
        if (label == null)
            return false;

        string objectName = label.gameObject.name ?? string.Empty;
        if (objectName.IndexOf("inch", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objectName.IndexOf("pulgada", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objectName.IndexOf("sizebadge", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        string currentText = label.text != null ? label.text.Trim() : string.Empty;
        return currentText.EndsWith(" in", System.StringComparison.OrdinalIgnoreCase) ||
               currentText.EndsWith("in", System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasAncestorNamed(Transform transform, string name)
    {
        if (transform == null || string.IsNullOrWhiteSpace(name))
            return false;

        Transform current = transform;
        while (current != null)
        {
            if (string.Equals(current.name, name, System.StringComparison.OrdinalIgnoreCase))
                return true;

            current = current.parent;
        }

        return false;
    }

    private void EnsureInchesDropdown()
    {
        if (inchesDropdownText != null || inchesLabel == null)
            return;

        RectTransform sourceRect = inchesLabel.transform as RectTransform;
        RectTransform parentRect = inchesLabel.transform.parent as RectTransform;
        if (sourceRect == null || parentRect == null)
            return;

        Transform existing = parentRect.Find(InchesDropdownButtonName);
        if (existing != null)
        {
            RectTransform existingRect = existing as RectTransform;
            inchesDropdownText = existing.GetComponentInChildren<TMP_Text>(true);
            Transform menu = parentRect.Find(InchesDropdownMenuName);
            if (menu != null)
            {
                inchesDropdownMenu = menu.gameObject;
                EnsureDropdownOptionInteractables(menu);
            }

            ConfigureDropdownCanvas(parentRect);
            RepairDropdownButton(existingRect);

            if (menu is RectTransform existingMenuRect)
                RepairDropdownMenu(existingMenuRect, existingRect);

            HxtendDirectTapProxy existingProxy = existing.GetComponent<HxtendDirectTapProxy>();
            Button existingButton = existing.GetComponent<Button>();
            if (existingProxy != null && existingRect != null)
            {
                if (existingButton != null)
                {
                    existingButton.onClick.RemoveListener(existingProxy.InvokeFromUnityEvent);
                    existingButton.onClick.AddListener(existingProxy.InvokeFromUnityEvent);
                }

                EnsureTapInteractable(existingRect, existingProxy, new Vector3(existingRect.sizeDelta.x + 34f, existingRect.sizeDelta.y + 24f, 58f));
            }

            inchesLabel.gameObject.SetActive(false);
            return;
        }

        Vector2 size = new Vector2(Mathf.Max(150f, sourceRect.sizeDelta.x), Mathf.Max(46f, sourceRect.sizeDelta.y));
        RectTransform buttonRect = CreateUiRect(parentRect, InchesDropdownButtonName, sourceRect.anchoredPosition, size);
        ConfigureDropdownCanvas(parentRect);
        Image background = buttonRect.gameObject.AddComponent<Image>();
        background.color = new Color32(4, 30, 36, 235);
        Outline outline = buttonRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(76, 224, 240, 170);
        outline.effectDistance = new Vector2(1f, -1f);

        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        ConfigureButtonColors(button, background.color, new Color32(16, 74, 84, 245), new Color32(32, 134, 148, 255));

        HxtendDirectTapProxy tapProxy = buttonRect.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(ToggleInchesDropdown, 0.18f, 0.05f);
        button.onClick.RemoveListener(tapProxy.InvokeFromUnityEvent);
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);
        buttonRect.gameObject.AddComponent<HxtendMonitorUiDragBlocker>();
        EnsureTapInteractable(buttonRect, tapProxy, new Vector3(size.x + 34f, size.y + 24f, 58f));

        inchesDropdownText = CreateUiText(buttonRect, "CurrentInchesText", currentInches + " in", 24, FontStyles.Bold, Vector2.zero, size);
        inchesDropdownText.color = new Color32(202, 250, 255, 255);

        RectTransform menuRect = CreateUiRect(parentRect, InchesDropdownMenuName, sourceRect.anchoredPosition + new Vector2(0f, -60f), new Vector2(size.x, 260f));
        Image menuBackground = menuRect.gameObject.AddComponent<Image>();
        menuBackground.color = new Color32(3, 22, 28, 246);
        Outline menuOutline = menuRect.gameObject.AddComponent<Outline>();
        menuOutline.effectColor = new Color32(76, 224, 240, 150);
        menuOutline.effectDistance = new Vector2(1f, -1f);
        inchesDropdownMenu = menuRect.gameObject;
        RepairDropdownButton(buttonRect);
        RepairDropdownMenu(menuRect, buttonRect);

        for (int i = 0; i < InchSteps.Length; i++)
        {
            int captured = InchSteps[i];
            CreateDropdownOption(menuRect, captured, new Vector2(0f, 102f - i * 41f), new Vector2(size.x - 16f, 34f));
        }

        inchesDropdownMenu.SetActive(false);
        inchesLabel.gameObject.SetActive(false);
    }

    private void ToggleInchesDropdown()
    {
        if (inchesDropdownMenu == null)
            return;

        inchesDropdownOpen = !inchesDropdownOpen;
        if (inchesDropdownOpen)
        {
            RectTransform buttonRect = inchesDropdownText != null ? inchesDropdownText.transform.parent as RectTransform : null;
            RectTransform menuRect = inchesDropdownMenu.transform as RectTransform;
            RepairDropdownButton(buttonRect);
            RepairDropdownMenu(menuRect, buttonRect);
        }

        inchesDropdownMenu.SetActive(inchesDropdownOpen);
        FaceMainCameraNow();
    }

    private void HideInchesDropdown()
    {
        inchesDropdownOpen = false;
        if (inchesDropdownMenu != null)
            inchesDropdownMenu.SetActive(false);
    }

    private void SetInchesFromDropdown(int inches)
    {
        SetInches(inches);
        HideInchesDropdown();
        FaceMainCameraNow();
    }

    private void CreateDropdownOption(RectTransform parent, int inches, Vector2 position, Vector2 size)
    {
        RectTransform optionRect = CreateUiRect(parent, "InchesOption_" + inches, position, size);
        Image image = optionRect.gameObject.AddComponent<Image>();
        image.color = new Color32(8, 48, 56, 238);

        Button button = optionRect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ConfigureButtonColors(button, image.color, new Color32(18, 88, 98, 245), new Color32(43, 166, 180, 255));

        HxtendDirectTapProxy tapProxy = optionRect.gameObject.AddComponent<HxtendDirectTapProxy>();
        tapProxy.Configure(() => SetInchesFromDropdown(inches), 0.16f, 0.04f);
        button.onClick.RemoveListener(tapProxy.InvokeFromUnityEvent);
        button.onClick.AddListener(tapProxy.InvokeFromUnityEvent);
        optionRect.gameObject.AddComponent<HxtendMonitorUiDragBlocker>();
        EnsureTapInteractable(optionRect, tapProxy, new Vector3(size.x + 16f, size.y + 16f, 50f));

        TMP_Text text = CreateUiText(optionRect, "Label", inches + " in", 22, FontStyles.Bold, Vector2.zero, size);
        text.color = new Color32(218, 252, 255, 255);
    }

    private void EnsureDropdownOptionInteractables(Transform menuRoot)
    {
        if (menuRoot == null)
            return;

        HxtendDirectTapProxy[] proxies = menuRoot.GetComponentsInChildren<HxtendDirectTapProxy>(true);
        for (int i = 0; i < proxies.Length; i++)
        {
            HxtendDirectTapProxy proxy = proxies[i];
            if (proxy == null)
                continue;

            RectTransform rect = proxy.transform as RectTransform;
            if (rect == null)
                continue;

            Button button = proxy.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveListener(proxy.InvokeFromUnityEvent);
                button.onClick.AddListener(proxy.InvokeFromUnityEvent);
            }

            EnsureTapInteractable(rect, proxy, new Vector3(rect.sizeDelta.x + 16f, rect.sizeDelta.y + 16f, 50f));
        }
    }

    private void ConfigureDropdownCanvas(RectTransform parentRect)
    {
        if (parentRect == null)
            return;

        Canvas parentCanvas = parentRect.GetComponentInParent<Canvas>();
        if (parentCanvas == null)
            return;

        parentCanvas.overrideSorting = true;
        if (parentCanvas.sortingOrder < 24000)
            parentCanvas.sortingOrder = 24000;
    }

    private static void RepairDropdownButton(RectTransform buttonRect)
    {
        if (buttonRect == null)
            return;

        buttonRect.SetAsLastSibling();
        Vector3 localPosition = buttonRect.localPosition;
        buttonRect.localPosition = new Vector3(localPosition.x, localPosition.y, -12f);
    }

    private static void RepairDropdownMenu(RectTransform menuRect, RectTransform buttonRect)
    {
        if (menuRect == null)
            return;

        menuRect.SetAsLastSibling();
        if (buttonRect != null)
            menuRect.anchoredPosition = buttonRect.anchoredPosition + new Vector2(0f, -166f);

        Vector3 localPosition = menuRect.localPosition;
        menuRect.localPosition = new Vector3(localPosition.x, localPosition.y, -18f);
    }

    private static void EnsureTapInteractable(RectTransform rect, HxtendDirectTapProxy tapProxy, Vector3 colliderSize)
    {
        if (rect == null || tapProxy == null)
            return;

        BoxCollider collider = rect.GetComponent<BoxCollider>();
        if (collider == null)
            collider = rect.gameObject.AddComponent<BoxCollider>();

        collider.size = colliderSize;
        collider.center = new Vector3(0f, 0f, -6f);

        StatefulInteractable interactable = rect.GetComponent<StatefulInteractable>();
        if (interactable == null)
            interactable = rect.gameObject.AddComponent<StatefulInteractable>();

        interactable.SelectThreshold = 0.55f;
        interactable.TriggerOnRelease = false;

        if (!interactable.colliders.Contains(collider))
            interactable.colliders.Add(collider);

        interactable.OnClicked.RemoveListener(tapProxy.InvokeFromUnityEvent);
        interactable.OnClicked.AddListener(tapProxy.InvokeFromUnityEvent);
    }

    private static RectTransform CreateUiRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        return rect;
    }

    private static TMP_Text CreateUiText(Transform parent, string name, string value, int fontSize, FontStyles style, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateUiRect(parent, name, position, size);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static void ConfigureButtonColors(Button button, Color normal, Color highlighted, Color pressed)
    {
        if (button == null)
            return;

        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.selectedColor = highlighted;
        colors.pressedColor = pressed;
        colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.45f);
        colors.fadeDuration = 0.04f;
        button.colors = colors;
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
        {
            snapThisFrame = true;
            SnapIntoFovNow(false);
        }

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

    public void SnapIntoFovNow(bool centerInFov = true)
    {
        FindCameraIfNeeded();
        if (targetCamera == null)
            return;

        if (!TryGetCombinedLocalBounds(transform, out Bounds localBounds))
            return;

        lastLocalBounds = localBounds;

        if (faceCameraWhenFitting)
            ApplyFacingToCamera(true);

        float requiredDistance = CalculateRequiredDistanceToFit(localBounds);
        if (followMeEnabled)
            requiredDistance = requiredDistance * Mathf.Max(1.0f, followDistanceMultiplier) + Mathf.Max(0.0f, followExtraDistance);

        requiredDistance = Mathf.Clamp(requiredDistance, minDistance, maxDistance);

        Vector2 targetOffset;
        if (centerInFov)
        {
            targetOffset = Vector2.zero;
        }
        else if (followMeEnabled)
        {
            targetOffset = ClampOffsetForFov(followScreenOffset, requiredDistance, localBounds);
        }
        else
        {
            Vector3 centerWorld = transform.TransformPoint(localBounds.center);
            Vector3 centerCam = targetCamera.transform.InverseTransformPoint(centerWorld);
            targetOffset = ClampOffsetForFov(new Vector2(centerCam.x, centerCam.y), requiredDistance, localBounds);
        }

        if (followMeEnabled)
            followScreenOffset = targetOffset;

        MoveBoundsCenterToCameraSpace(localBounds, new Vector3(targetOffset.x, targetOffset.y, requiredDistance), true);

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
        FindCameraIfNeeded();
        if (targetCamera == null)
            return;

        PrepareForFreeMove();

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
        FindCameraIfNeeded();
        PrepareForFreeMove();
        isBeingManipulated = true;
        hasManipulationLockAnchor = false;
        ClearPendingFit();

        if (lockManipulationToScreenPlane && targetCamera != null)
        {
            manipulationLockCameraPosition = targetCamera.transform.InverseTransformPoint(transform.position);
            manipulationFacingRotation = CalculateFacingCameraRotation();
            transform.rotation = manipulationFacingRotation;
            hasManipulationLockAnchor = true;
        }
    }

    public void EndManipulation()
    {
        ConstrainManipulationToScreenPlane();
        isBeingManipulated = false;
        hasManipulationLockAnchor = false;

        if (!lockRootScale && refitAfterManipulationEnds && followMeEnabled)
        {
            snapThisFrame = true;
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

    private void ConstrainManipulationToScreenPlane()
    {
        if (!lockManipulationToScreenPlane || !hasManipulationLockAnchor || targetCamera == null)
            return;

        Vector3 cameraPosition = targetCamera.transform.InverseTransformPoint(transform.position);
        cameraPosition.z = manipulationLockCameraPosition.z;
        transform.position = targetCamera.transform.TransformPoint(cameraPosition);
        manipulationFacingRotation = CalculateFacingCameraRotation();
        transform.rotation = manipulationFacingRotation;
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

        Quaternion targetRotation = CalculateFacingCameraRotation();
        if (targetRotation == Quaternion.identity)
            return;

        if (snap)
            transform.rotation = targetRotation;
        else
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * followLerpSpeed);
    }

    private void QueueFacingToCamera()
    {
        if (targetCamera == null)
            return;

        Quaternion targetRotation = CalculateFacingCameraRotation();
        if (targetRotation == Quaternion.identity)
            return;

        rotationTarget = targetRotation;
        hasRotationTarget = true;
    }

    private void FaceMainCameraNow()
    {
        FindCameraIfNeeded();
        if (targetCamera == null)
            return;

        transform.rotation = CalculateFacingCameraRotation();
        hasRotationTarget = false;
    }

    private Quaternion CalculateFacingCameraRotation()
    {
        if (targetCamera == null)
            return Quaternion.identity;

        Vector3 directionFromCamera = transform.position - targetCamera.transform.position;
        directionFromCamera.y = 0f;

        if (directionFromCamera.sqrMagnitude < 0.0001f)
            directionFromCamera = Vector3.ProjectOnPlane(targetCamera.transform.forward, Vector3.up);

        if (directionFromCamera.sqrMagnitude < 0.0001f)
            return Quaternion.identity;

        return Quaternion.LookRotation(directionFromCamera.normalized, Vector3.up);
    }

    private jc_api MonitorApi()
    {
        if (cachedMonitorApi == null)
            cachedMonitorApi = FindObjectOfType<jc_api>();

        return cachedMonitorApi;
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

public sealed class HxtendMonitorUiDragBlocker : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    private ObjectManipulator parentManipulator;
    private float releaseAt = -1f;

    public void OnPointerDown(PointerEventData eventData)
    {
        BlockManipulator();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ScheduleRelease();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        ScheduleRelease();
    }

    private void Update()
    {
        if (releaseAt > 0f && Time.unscaledTime >= releaseAt)
            ReleaseManipulator();
    }

    private void BlockManipulator()
    {
        if (parentManipulator == null)
            parentManipulator = GetComponentInParent<ObjectManipulator>();

        if (parentManipulator != null)
            parentManipulator.enabled = false;

        releaseAt = Time.unscaledTime + 0.35f;
    }

    private void ScheduleRelease()
    {
        releaseAt = Time.unscaledTime + 0.12f;
    }

    private void ReleaseManipulator()
    {
        releaseAt = -1f;
        if (parentManipulator != null)
            parentManipulator.enabled = true;
    }

    private void OnDisable()
    {
        ReleaseManipulator();
    }
}
