using UnityEngine;

public class HxtendMonitorControls : MonoBehaviour
{
    [SerializeField] private GameObject monitorRoot;
    [SerializeField] private jc_api monitorApi;

    public void Close()
    {
        if (monitorApi != null)
        {
            monitorApi.CloseMonitor(monitorRoot != null ? monitorRoot : gameObject);
            return;
        }

        if (monitorRoot != null)
            monitorRoot.SetActive(false);
        else
            gameObject.SetActive(false);
    }
}
