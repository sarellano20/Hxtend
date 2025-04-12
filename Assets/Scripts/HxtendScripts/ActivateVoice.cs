using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Meta.WitAi;

public class ActivateVoice : MonoBehaviour
{
    [SerializeField] 
    private Wit witl;

    private void Start()
    {
        if (witl == null) witl = GetComponent<Wit>();

        if (witl != null)
        {
            witl.Activate(); // Activa Wit automáticamente al iniciar
        }
        else
        {
            Debug.LogError("Wit is not assigned.");
        }
    }

    private void Update()
    {
        if (witl == null) witl = GetComponent<Wit>();

        if (witl != null && !witl.IsRequestActive) // Verifica si no está procesando una solicitud
        {
            witl.Activate(); // Asegura que siempre esté activo
        }
    }
}
