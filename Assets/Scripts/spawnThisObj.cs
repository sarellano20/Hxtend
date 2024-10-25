using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class spawnThisObj : MonoBehaviour
{
    // Lista de objetos para spawnear
    public GameObject[] Obj_toSpawn = new GameObject[3]; // Hasta 3 objetos diferentes
    public Transform plane;
    GameObject theCamera, HouseMenu;

    public GameObject[] LofO;
    public int Idx;

    // Transformaciones individuales para cada objeto, asignadas desde el editor
    public Transform[] objectTransforms = new Transform[3]; // Transformaciones individuales para cada objeto (MRTK)

    void Start()
    {
        theCamera = GameObject.Find("Main Camera");
        HouseMenu = GameObject.Find("PalmUpHouseMenu");

        LofO = HouseMenu.GetComponent<DeleteAll>().ListOfObjects;
    }

    public void Spawner(int objectIndex)
    {
        // Validar que el índice esté dentro del rango de los objetos disponibles
        if (objectIndex < 0 || objectIndex >= Obj_toSpawn.Length)
        {
            Debug.LogWarning("Índice fuera de rango");
            return;
        }

        // Instanciar el objeto seleccionado por índice
        GameObject objectSpawned = Instantiate(Obj_toSpawn[objectIndex]);

        // Asegurar que el objeto instanciado tenga una transformación válida en el espacio 3D de MRTK
        Transform objectTransform = objectTransforms[objectIndex];

        if (objectTransform != null)
        {
            // Aplicar la transformación personalizada asignada desde el editor
            objectSpawned.transform.position = objectTransform.position;
            objectSpawned.transform.rotation = objectTransform.rotation;
            objectSpawned.transform.localScale = objectTransform.localScale;
        }

        // Continuar con las funcionalidades originales
        Idx = HouseMenu.GetComponent<DeleteAll>().listIdx;
        LofO[Idx] = objectSpawned;

        HouseMenu.GetComponent<DeleteAll>().listIdx++;
    }
}
