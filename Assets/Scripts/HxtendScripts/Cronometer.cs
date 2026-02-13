using UnityEngine;
using TMPro;

public class Cronometer : MonoBehaviour
{
    [Header("UI (TextMeshProUGUI)")]
    [SerializeField] private TextMeshPro timerText;

    private float elapsedSeconds = 0f;
    private bool running = false;

    private void Reset()
    {
        timerText = GetComponent<TextMeshPro>();
    }

    private void Start()
    {
        UpdateText();
        SetVisible(false); // oculto al inicio
    }

    private void Update()
    {
        if (!running) return;

        elapsedSeconds += Time.deltaTime;
        UpdateText();
    }

    // ---------------- ONCLICK FUNCTIONS ----------------

    // Start: aparece y empieza / continúa
    public void StartTimer()
    {
        SetVisible(true);
        running = true;
    }

    // Stop: se frena (pausa) pero no se borra
    public void StopTimer()
    {
        running = false;
        // se queda visible con el tiempo actual
    }

    // Finish: se desaparece y se reinicia a cero
    public void FinishTimer()
    {
        running = false;
        elapsedSeconds = 0f;
        UpdateText();
        SetVisible(false);
    }

    // Reset: solo resetea (no cambia running ni visibilidad)
    public void ResetTimer()
    {
        elapsedSeconds = 0f;
        UpdateText();
    }

    // ---------------------------------------------------

    private void SetVisible(bool visible)
    {
        if (timerText == null) return;
        timerText.gameObject.SetActive(visible);
    }

    private void UpdateText()
    {
        if (timerText == null) return;

        int total = Mathf.FloorToInt(elapsedSeconds);
        int hours = total / 3600;
        int minutes = (total % 3600) / 60;
        int seconds = total % 60;

        timerText.text = $"{hours:00}:{minutes:00}:{seconds:00}";
    }

    // Opcional
    public bool IsRunning() => running;
    public float GetElapsedSeconds() => elapsedSeconds;
}
