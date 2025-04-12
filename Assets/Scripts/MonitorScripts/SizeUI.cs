using UnityEngine;
using TMPro;

public class SizeText : MonoBehaviour
{
    public TextMeshPro sizeText;  // Asigna aquí el TextMeshPro en el inspector.
    private Vector3 lastScale;

    private const float UnityUnitsToInches = 39.37f; // 1 unidad de Unity ≈ 39.37 pulgadas

    void Start()
    {
        if (sizeText == null)
        {
            Debug.LogError("Asigna un TextMeshPro en el inspector.");
            return;
        }

        lastScale = transform.localScale;
        UpdateSizeText();
    }

    void Update()
    {
        if (transform.localScale != lastScale)
        {
            lastScale = transform.localScale;
            UpdateSizeText();
        }
    }

    void UpdateSizeText()
    {
        int sizeInches = Mathf.RoundToInt(((transform.localScale.x + transform.localScale.y) / 2) * UnityUnitsToInches);
        sizeText.text = $"{sizeInches}\""; // Muestra el tamaño sin decimales
    }
}