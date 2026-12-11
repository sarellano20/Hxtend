using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HxtendVoiceListeningIndicator : MonoBehaviour
{
    [SerializeField] private RectTransform[] bars;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private bool listening;
    [SerializeField] private float pulseSpeed = 4.2f;

    private readonly Vector2[] baseSizes = new Vector2[5];

    private void Awake()
    {
        if (bars == null || bars.Length == 0)
        {
            bars = GetComponentsInChildren<RectTransform>(true);
        }

        CacheBaseSizes();
    }

    private void OnEnable()
    {
        CacheBaseSizes();
    }

    private void Update()
    {
        if (bars == null)
            return;

        float time = Time.unscaledTime * pulseSpeed;
        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = bars[i];
            if (bar == null || bar == transform)
                continue;

            float wave = listening
                ? 0.48f + Mathf.Abs(Mathf.Sin(time + i * 0.72f)) * 0.38f
                : 0.32f + Mathf.Abs(Mathf.Sin(time * 0.55f + i * 0.35f)) * 0.18f;

            int index = Mathf.Clamp(i, 0, baseSizes.Length - 1);
            Vector2 baseSize = baseSizes[index] == Vector2.zero ? new Vector2(10f, 34f) : baseSizes[index];
            bar.sizeDelta = new Vector2(baseSize.x, baseSize.y * wave);

            Image image = bar.GetComponent<Image>();
            if (image != null)
            {
                Color color = listening ? new Color32(113, 255, 183, 255) : new Color32(91, 235, 248, 210);
                color.a = listening ? Mathf.Lerp(0.55f, 1f, wave) : Mathf.Lerp(0.32f, 0.72f, wave);
                image.color = color;
            }
        }
    }

    public void SetListening(bool value)
    {
        listening = value;
        if (statusText != null)
            statusText.text = value ? "Speak now" : "Preparing microphone";
    }

    public void Configure(RectTransform[] indicatorBars, TMP_Text label)
    {
        bars = indicatorBars;
        statusText = label;
        CacheBaseSizes();
        SetListening(listening);
    }

    private void CacheBaseSizes()
    {
        if (bars == null)
            return;

        for (int i = 0; i < bars.Length && i < baseSizes.Length; i++)
        {
            if (bars[i] != null && bars[i] != transform)
                baseSizes[i] = bars[i].sizeDelta;
        }
    }
}
