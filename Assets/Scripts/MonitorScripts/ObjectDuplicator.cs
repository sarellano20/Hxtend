using UnityEngine;

public class ObjectDuplicator : MonoBehaviour {

    public GameObject objeto1;
    public GameObject objeto2;

    private bool objetosVisibles = false;

    private Vector3 posicionInicial1, posicionInicial2;
    private Quaternion rotacionInicial1, rotacionInicial2;

    void Start() {
        posicionInicial1 = objeto1.transform.position;
        posicionInicial2 = objeto2.transform.position;

        rotacionInicial1 = objeto1.transform.rotation;
        rotacionInicial2 = objeto2.transform.rotation;

        objeto1.SetActive(false);
        objeto2.SetActive(false);
    }

    public void ToggleVisibilidad() {
        objetosVisibles = !objetosVisibles;

        if (objetosVisibles) {
            ActivarObjeto(objeto1, posicionInicial1, rotacionInicial1);
            ActivarObjeto(objeto2, posicionInicial2, rotacionInicial2);
        } else {
            GuardarYDesactivar(objeto1, out posicionInicial1, out rotacionInicial1);
            GuardarYDesactivar(objeto2, out posicionInicial2, out rotacionInicial2);
        }
    }

    void ActivarObjeto(GameObject obj, Vector3 posicion, Quaternion rotacion) {
        obj.transform.position = posicion;
        obj.transform.rotation = rotacion;
        obj.SetActive(true);
    }

    void GuardarYDesactivar(GameObject obj, out Vector3 posicion, out Quaternion rotacion) {
        posicion = obj.transform.position;
        rotacion = obj.transform.rotation;
        obj.SetActive(false);
    }
}
