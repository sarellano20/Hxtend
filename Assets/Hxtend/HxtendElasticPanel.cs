using UnityEngine;

public class HxtendElasticPanel : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private float openAnimationSpeed = 46f;
    [SerializeField] private float closeAnimationSpeed = 240f;
    [SerializeField] private float damping = 0.46f;
    [SerializeField] private float overshootScale = 1.035f;

    private bool visible;
    private float value;
    private float velocity;

    private void Awake()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (rectTransform == null)
            rectTransform = transform as RectTransform;

        Apply(visible ? 1f : 0f);
    }

    private void Update()
    {
        float target = visible ? 1f : 0f;
        float animationSpeed = visible ? openAnimationSpeed : closeAnimationSpeed;
        float force = (target - value) * animationSpeed;
        velocity = (velocity + force * Time.deltaTime) * Mathf.Pow(damping, Time.deltaTime * 60f);
        value += velocity * Time.deltaTime;

        float snapThreshold = visible ? 0.001f : 0.045f;
        if (Mathf.Abs(target - value) < snapThreshold && Mathf.Abs(velocity) < 3f)
        {
            value = target;
            velocity = 0f;
        }

        Apply(value);
    }

    public void Show()
    {
        visible = true;
        gameObject.SetActive(true);
        velocity = Mathf.Max(velocity, 9f);
        if (canvasGroup != null)
        {
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
    }

    public void Hide()
    {
        visible = false;
        velocity = Mathf.Min(velocity, -52f);
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    public void Toggle()
    {
        if (visible)
            Hide();
        else
            Show();
    }

    private void Apply(float raw)
    {
        float t = Mathf.Clamp01(raw);
        if (canvasGroup != null)
            canvasGroup.alpha = t;

        if (rectTransform != null)
        {
            float scale = Mathf.Lerp(0.88f, 1f, t);
            if (raw > 1f)
                scale = Mathf.Lerp(1f, overshootScale, Mathf.Clamp01(raw - 1f));

            rectTransform.localScale = Vector3.one * scale;
        }

        if (!visible && t <= 0.001f)
            gameObject.SetActive(false);
    }
}
