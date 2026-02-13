using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class DoctorProfile : MonoBehaviour {
    [Header("UI")]
    public Image profileImage;              // Imagen del doctor (dentro de contenedor con Mask)
    public TextMeshProUGUI nameText;        // CAMBIO: Usar TextMeshProUGUI en lugar de TextMeshPro
    public Sprite defaultSprite;            // Imagen por defecto (placeholder circular)

    public void Setup(string doctorName, Texture2D image) {
        // Asegurar que el texto se muestre
        if (nameText != null) {
            nameText.text = doctorName;
            nameText.gameObject.SetActive(true);
        }

        // Configurar imagen
        if (profileImage != null) {
            if (image != null) {
                // Crear sprite desde la textura
                Sprite sprite = Sprite.Create(
                    image,
                    new Rect(0, 0, image.width, image.height),
                    new Vector2(0.5f, 0.5f)
                );
                
                profileImage.sprite = sprite;
                profileImage.preserveAspect = true;
                profileImage.gameObject.SetActive(true);
                
                // Forzar actualización del Canvas
                Canvas.ForceUpdateCanvases();
            }
            else if (defaultSprite != null) {
                profileImage.sprite = defaultSprite;
                profileImage.preserveAspect = true;
                profileImage.gameObject.SetActive(true);
                
                // Forzar actualización del Canvas
                Canvas.ForceUpdateCanvases();
            }
            else {
                profileImage.gameObject.SetActive(false);
            }
        }
    }
}