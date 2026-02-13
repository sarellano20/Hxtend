using System;
using UnityEngine;
using TMPro;

public class RealTimeClock : MonoBehaviour
{
    [Header("UI (TextMeshProUGUI)")]
    [SerializeField] private TextMeshPro clockText;

    [Header("Format")]
    [Tooltip("Si está activo: HH:mm:ss. Si no: HH:mm")]
    [SerializeField] private bool showSeconds = false;

    [Tooltip("Usar hora local del dispositivo (recomendado). Si no: UTC.")]
    [SerializeField] private bool useLocalTime = true;

    private void Reset()
    {
        clockText = GetComponent<TextMeshPro>();
    }

    private void Update()
    {
        if (clockText == null) return;

        DateTime now = useLocalTime ? DateTime.Now : DateTime.UtcNow;
        clockText.text = showSeconds ? now.ToString("HH:mm:ss") : now.ToString("HH:mm");
    }
}
