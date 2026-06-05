using UnityEngine;

public class HxtendSpinner : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = -180f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
