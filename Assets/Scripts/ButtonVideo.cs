using UnityEngine;

public class ButtonVideo : MonoBehaviour

{

    public GameObject objeto;

    private bool visible = true; 

    public void ToggleVisibility()
    {
        visible = !visible;
        objeto.SetActive(visible);
    }
}