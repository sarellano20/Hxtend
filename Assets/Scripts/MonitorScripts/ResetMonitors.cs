using UnityEngine;
using System.Collections.Generic;

public class ResetMonitors : MonoBehaviour
{
    [System.Serializable]
    public class ResettableObject
    {
        public GameObject obj;
        [HideInInspector] public Vector3 originalPosition;
        [HideInInspector] public Quaternion originalRotation;
        [HideInInspector] public Vector3 originalScale;
    }

    public List<ResettableObject> objectsToReset = new List<ResettableObject>();

    private void Awake()
    {
        foreach (var item in objectsToReset)
        {
            if (item.obj != null)
            {
                item.originalPosition = item.obj.transform.position;
                item.originalRotation = item.obj.transform.rotation;
                item.originalScale = item.obj.transform.localScale;
            }
            else
            {
                Debug.LogWarning("Uno de los objetos en 'objectsToReset' no está asignado.");
            }
        }
    }

    public void ResetPositions()
    {
        Debug.Log("ResetPositions() fue llamado.");

        foreach (var item in objectsToReset)
        {
            if (item.obj != null)
            {
                item.obj.transform.SetPositionAndRotation(item.originalPosition, item.originalRotation);
                item.obj.transform.localScale = item.originalScale;
                Debug.Log($"{item.obj.name} ha sido reseteado.");
            }
            else
            {
                Debug.LogWarning("Un objeto en la lista es nulo y no puede resetearse.");
            }
        }
    }
}
