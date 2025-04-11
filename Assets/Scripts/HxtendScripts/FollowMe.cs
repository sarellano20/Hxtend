using UnityEngine;
using Microsoft.MixedReality.Toolkit.UI;
using Microsoft.MixedReality.Toolkit.Utilities.Solvers;

public class FollowMe : MonoBehaviour
{
    [SerializeField]
    private GameObject[] objectsToFollow;

    private Camera mainCamera;
    private Vector3[] initialOffsets;
    private Vector3[] lastKnownPositions; 

    [SerializeField]
    private bool is2DMode = true;
    private bool isFollowing = false;
    private bool isBeingManipulated = false;

    [SerializeField]
    private GameObject visualizationObject;

    void Start()
    {
        FindCamera();
        SaveInitialOffsets();
        AttachManipulationHandlers();
    }

    void FixedUpdate()
    {
        if (mainCamera == null || !isFollowing || isBeingManipulated) return;

        for (int i = 0; i < objectsToFollow.Length; i++)
        {
            if (objectsToFollow[i] == null) continue;

            Vector3 targetPosition = mainCamera.transform.position + mainCamera.transform.rotation * initialOffsets[i];

            if (is2DMode)
            {
                objectsToFollow[i].transform.position = new Vector3(targetPosition.x, targetPosition.y, lastKnownPositions[i].z);
            }
            else
            {
                objectsToFollow[i].transform.position = targetPosition;
            }

            Vector3 directionToCamera = mainCamera.transform.position - objectsToFollow[i].transform.position;
            if (directionToCamera.sqrMagnitude > 0.01f) // Evitar errores de rotación
            {
                Quaternion lookRotation = Quaternion.LookRotation(directionToCamera);
                objectsToFollow[i].transform.rotation = Quaternion.Euler(0, lookRotation.eulerAngles.y + 180f, 0);
            }
        }
    }

    public void ToggleFollowMode()
    {
        isFollowing = !isFollowing;
        if (visualizationObject != null)
        {
            visualizationObject.SetActive(isFollowing);
        }
    }

    void FindCamera()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main ?? FindObjectOfType<Camera>();
        }
    }

    void SaveInitialOffsets()
    {
        if (mainCamera == null) return;

        initialOffsets = new Vector3[objectsToFollow.Length];
        lastKnownPositions = new Vector3[objectsToFollow.Length];

        for (int i = 0; i < objectsToFollow.Length; i++)
        {
            if (objectsToFollow[i] != null)
            {
                initialOffsets[i] = Quaternion.Inverse(mainCamera.transform.rotation) * 
                                    (objectsToFollow[i].transform.position - mainCamera.transform.position);
                lastKnownPositions[i] = objectsToFollow[i].transform.position;
            }
        }
    }

    void AttachManipulationHandlers()
    {
        for (int i = 0; i < objectsToFollow.Length; i++)
        {
            GameObject obj = objectsToFollow[i];
            if (obj == null) continue;

            ObjectManipulator manipulator = obj.GetComponent<ObjectManipulator>() ?? obj.AddComponent<ObjectManipulator>();

            int index = i;

            manipulator.OnManipulationStarted.AddListener((_) => isBeingManipulated = true);
            manipulator.OnManipulationEnded.AddListener((_) =>
            {
                isBeingManipulated = false;
                lastKnownPositions[index] = obj.transform.position;
                initialOffsets[index] = Quaternion.Inverse(mainCamera.transform.rotation) * 
                                        (obj.transform.position - mainCamera.transform.position);
            });
        }
    }
}