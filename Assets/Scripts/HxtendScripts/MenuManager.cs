using UnityEngine;

public class MenuManager : MonoBehaviour
{
    public static MenuManager Instance; // Instancia única para acceder desde otros scripts

    private GameObject currentMenu = null; // Menú actualmente abierto

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void ToggleMenu(GameObject menu)
    {
        // Si el menú actual es el mismo que intentamos abrir, lo cerramos
        if (currentMenu == menu)
        {
            menu.SetActive(false);
            currentMenu = null;
        }
        else
        {
            // Si hay un menú abierto diferente, lo cerramos
            if (currentMenu != null)
            {
                currentMenu.SetActive(false);
            }

            // Activamos el nuevo menú y lo establecemos como el actual
            menu.SetActive(true);
            currentMenu = menu;
        }
    }
}
