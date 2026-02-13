using UnityEngine;
using Microsoft.MixedReality.Toolkit.Input;
using Microsoft.MixedReality.Toolkit.UI;

public class AlingCenter : MonoBehaviour
{
    private Transform mainCamera;
    private NearInteractionGrabbable grabbable;

    void Start()
    {
        mainCamera = Camera.main.transform;
        grabbable = GetComponent<NearInteractionGrabbable>();

        if (grabbable == null)
        {
            Debug.LogWarning("NearInteractionGrabbable no encontrado en " + gameObject.name);
        }
    }

    void Update()
    {
        if (IsBeingGrabbed())
        {
            AlignToCamera();
        }
    }

    private bool IsBeingGrabbed()
    {
        foreach (var pointer in PointerUtils.GetPointers<SpherePointer>())
        {
            if (pointer.IsFocusLocked && pointer.Result?.CurrentPointerTarget == gameObject)
            {
                return true;
            }
        }
        return false;
    }

    private void AlignToCamera()
    {
        Vector3 cameraForward = mainCamera.forward;
        cameraForward.y = 0; // Mantiene la orientación en el mismo nivel
        transform.rotation = Quaternion.LookRotation(cameraForward);
    }
}
