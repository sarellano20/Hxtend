using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[ExecuteAlways]
public class HxtendVoiceCommandController : MonoBehaviour
{
    private static HxtendVoiceCommandController activeInstance;

    [SerializeField] private HxtendLanguageManager languageManager;
    [SerializeField] private ResetSceneMRTK3 resetScene;
    [SerializeField] private HxtendMenuBarController menuBar;
    [SerializeField] private LED ledController;
    [SerializeField] private HxtendProcessorHandMenu processorHandMenu;
    [SerializeField] private HxtendMonitorVoiceTarget[] monitorTargets;
    [SerializeField] private bool autoStart = true;
    [SerializeField] private bool keepMicrophoneAlive = false;
    [SerializeField] private bool includeEnglishFallbackCommands = false;

    private HxtendMonitorVoiceTarget selectedMonitor;
    private bool hasUserSelectedMonitor;
    private int selectedMonitorIndex;
    private bool createdAtRuntime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureVoiceCommandsStartWithApp()
    {
        EnsureActiveAndListening(false);
    }

    public static HxtendVoiceCommandController EnsureActiveAndListening(bool forceRestart = true)
    {
        if (activeInstance == null)
            activeInstance = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (activeInstance == null)
        {
            GameObject root = new GameObject("HxtendVoiceCommandController");
            activeInstance = root.AddComponent<HxtendVoiceCommandController>();
            activeInstance.createdAtRuntime = true;
        }

        activeInstance.gameObject.SetActive(true);
        activeInstance.enabled = true;
        activeInstance.MakePersistentRuntimeRoot();
        activeInstance.EnsureRuntimeListening(forceRestart);

        SceneManager.sceneLoaded -= OnAnySceneLoaded;
        SceneManager.sceneLoaded += OnAnySceneLoaded;

        return activeInstance;
    }

    private static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (activeInstance == null)
            activeInstance = FindObjectOfType<HxtendVoiceCommandController>(true);

        if (activeInstance == null)
            return;

        activeInstance.gameObject.SetActive(true);
        activeInstance.enabled = true;
        activeInstance.ResolveReferences();
        activeInstance.RefreshMonitorTargets();
    }

    private void Awake()
    {
        if (activeInstance != null && activeInstance != this)
        {
            if (Application.isPlaying)
            {
                Destroy(gameObject);
                return;
            }
        }

        activeInstance = this;
        MakePersistentRuntimeRoot();
        ResolveReferences();
        ConfigureInspectorCommands();
    }

    private void OnEnable()
    {
        activeInstance = this;
        ResolveReferences();
        RefreshMonitorTargets();
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
            activeInstance = null;

        SceneManager.sceneLoaded -= OnAnySceneLoaded;
    }

    private void MakePersistentRuntimeRoot()
    {
        if (!Application.isPlaying)
            return;

        if (transform.parent != null)
            transform.SetParent(null, true);

        DontDestroyOnLoad(gameObject);
    }

    private void ResolveReferences()
    {
        if (languageManager == null)
            languageManager = HxtendLanguageManager.Instance != null ? HxtendLanguageManager.Instance : FindObjectOfType<HxtendLanguageManager>(true);

        if (resetScene == null)
            resetScene = FindObjectOfType<ResetSceneMRTK3>(true);

        if (menuBar == null)
            menuBar = FindObjectOfType<HxtendMenuBarController>(true);

        if (ledController == null)
            ledController = LED.EnsureRemoteController();

        if (processorHandMenu == null)
            processorHandMenu = FindObjectOfType<HxtendProcessorHandMenu>(true);

        RefreshMonitorTargets();
    }

    private void RefreshMonitorTargets()
    {
        bool needsRefresh = monitorTargets == null || monitorTargets.Length == 0;

        if (!needsRefresh)
        {
            for (int i = 0; i < monitorTargets.Length; i++)
            {
                if (monitorTargets[i] == null)
                {
                    needsRefresh = true;
                    break;
                }
            }
        }

        if (needsRefresh)
        {
            HxtendMonitorVoiceTarget[] found = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
            List<HxtendMonitorVoiceTarget> sorted = new List<HxtendMonitorVoiceTarget>(found);
            sorted.Sort((a, b) => a.MonitorIndex.CompareTo(b.MonitorIndex));
            monitorTargets = sorted.ToArray();
        }

        if (selectedMonitorIndex > 0)
            selectedMonitor = FindTarget(selectedMonitorIndex);
    }

    private HxtendMonitorVoiceTarget FindTarget(int monitorIndex)
    {
        if (monitorIndex <= 0)
            return null;

        if (monitorTargets != null)
        {
            for (int i = 0; i < monitorTargets.Length; i++)
            {
                HxtendMonitorVoiceTarget target = monitorTargets[i];
                if (target != null && target.MonitorIndex == monitorIndex)
                    return target;
            }
        }

        HxtendMonitorVoiceTarget[] found = FindObjectsOfType<HxtendMonitorVoiceTarget>(true);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null && found[i].MonitorIndex == monitorIndex)
                return found[i];
        }

        return null;
    }

    private ScaleXR SelectedScale()
    {
        RefreshMonitorTargets();

        if (selectedMonitor == null && selectedMonitorIndex > 0)
            selectedMonitor = FindTarget(selectedMonitorIndex);

        if (selectedMonitor == null || !selectedMonitor.gameObject.activeInHierarchy)
        {
            HxtendMonitorVoiceTarget first = FirstVisibleTarget();
            if (first != null)
                SelectMonitor(first.MonitorIndex);
        }

        return selectedMonitor != null ? selectedMonitor.GetComponent<ScaleXR>() : null;
    }

    private HxtendMonitorVoiceTarget FirstVisibleTarget()
    {
        if (monitorTargets == null)
            return null;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target != null && target.gameObject.activeInHierarchy)
                return target;
        }

        return null;
    }

    private IEnumerable<HxtendMonitorVoiceTarget> VisibleTargets()
    {
        RefreshMonitorTargets();

        if (monitorTargets == null)
            yield break;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target != null && target.gameObject.activeInHierarchy)
                yield return target;
        }
    }

    private void RefreshSelectionVisuals()
    {
        if (monitorTargets == null)
            return;

        for (int i = 0; i < monitorTargets.Length; i++)
        {
            HxtendMonitorVoiceTarget target = monitorTargets[i];
            if (target != null)
                target.SetVoiceSelected(target == selectedMonitor);
        }
    }

    private void ConfigureInspectorCommands()
    {
        ResolveReferences();
        RefreshMonitorTargets();
    }

    public void EnsureRuntimeListening(bool forceRestart = false)
    {
        ResolveReferences();
        RefreshMonitorTargets();
    }

    public void ResumeRecognition(bool forceRestart = false)
    {
        EnsureRuntimeListening(forceRestart);
    }

    public void PauseRecognition()
    {
    }

    public bool IsRuntimeListeningReady()
    {
        return true;
    }

    public void SetMonitorTargets(params HxtendMonitorVoiceTarget[] targets)
    {
        monitorTargets = targets;
        RefreshMonitorTargets();
        RefreshSelectionVisuals();
    }

    public void ClearSelectedMonitor()
    {
        selectedMonitor = null;
        selectedMonitorIndex = 0;
        hasUserSelectedMonitor = false;
        RefreshSelectionVisuals();
    }

    public void SelectMonitorOne() => SelectMonitor(1);
    public void SelectMonitorTwo() => SelectMonitor(2);

    public void SelectMonitor(int monitorIndex)
    {
        RefreshMonitorTargets();
        selectedMonitor = FindTarget(monitorIndex);
        selectedMonitorIndex = monitorIndex;
        hasUserSelectedMonitor = selectedMonitor != null;
        RefreshSelectionVisuals();
        Debug.Log("[HxtendVoiceCommandController] Selected monitor: " + monitorIndex);
    }

    public void MoveUp() => SelectedScale()?.MoveUp();
    public void MoveDown() => SelectedScale()?.MoveDown();
    public void MoveLeft() => SelectedScale()?.MoveLeft();
    public void MoveRight() => SelectedScale()?.MoveRight();
    public void MoveForward() => SelectedScale()?.MoveCloser();
    public void MoveBackward() => SelectedScale()?.MoveFarther();

    public void ZoomIn()
    {
        ScaleXR scale = SelectedScale();
        if (scale != null)
            scale.IncreaseInches();
    }

    public void ZoomOut()
    {
        ScaleXR scale = SelectedScale();
        if (scale != null)
            scale.DecreaseInches();
    }

    public void FollowMe()
    {
        ScaleXR scale = SelectedScale();
        if (scale == null)
            return;

        scale.ResetFollowOffset();
        scale.ResetFollowDistanceFit();
        scale.EnableFollowMe();
    }

    public void FollowMeAllMonitors()
    {
        foreach (HxtendMonitorVoiceTarget target in VisibleTargets())
        {
            ScaleXR scale = target.GetComponent<ScaleXR>();
            if (scale == null)
                continue;

            scale.ResetFollowOffset();
            scale.ResetFollowDistanceFit();
            scale.EnableSharedFollowMe();
        }
    }

    public void StopFollowMe()
    {
        ScaleXR scale = SelectedScale();
        if (scale == null)
            return;

        scale.DisableFollowMe();
        scale.ResetFollowOffset();
        scale.ResetFollowDistanceFit();
        scale.ClearPendingFit();
    }

    public void StopFollowMeAllMonitors()
    {
        foreach (HxtendMonitorVoiceTarget target in VisibleTargets())
        {
            ScaleXR scale = target.GetComponent<ScaleXR>();
            if (scale == null)
                continue;

            scale.DisableFollowMe();
            scale.ResetFollowOffset();
            scale.ResetFollowDistanceFit();
            scale.ClearPendingFit();
        }
    }

    public void ResetPosition()
    {
        if (menuBar != null)
            menuBar.ResetPosition();
        else
            resetScene?.ResetearSoloMonitores();
    }

    public void RecenterObjects()
    {
        jc_api api = FindObjectOfType<jc_api>(true);
        if (api != null)
            api.RecenterObjectsToCurrentCamera();
        else
            ResetPosition();
    }

    public void LayoutOne() => menuBar?.LayoutOne();
    public void LayoutTwo() => menuBar?.LayoutTwo();
    public void ShowAitrol() => menuBar?.ShowAitrol();
    public void CloseAitrol() => menuBar?.CloseAitrol();
    public void ShowVoiceCommands() => menuBar?.ShowVoiceCommands();
    public void CloseVoiceCommands() => menuBar?.CloseVoiceCommands();
    public void Settings() => menuBar?.Settings();

    public void SetSelectedMonitor43Inches() => SetSelectedMonitorInches(43);
    public void SetSelectedMonitor50Inches() => SetSelectedMonitorInches(50);
    public void SetSelectedMonitor55Inches() => SetSelectedMonitorInches(55);
    public void SetSelectedMonitor60Inches() => SetSelectedMonitorInches(60);
    public void SetSelectedMonitor65Inches() => SetSelectedMonitorInches(65);
    public void SetSelectedMonitor70Inches() => SetSelectedMonitorInches(70);
    public void SetSelectedMonitor75Inches() => SetSelectedMonitorInches(75);
    public void SetSelectedMonitor80Inches() => SetSelectedMonitorInches(80);
    public void SetSelectedMonitor90Inches() => SetSelectedMonitorInches(90);
    public void SetSelectedMonitor95Inches() => SetSelectedMonitorInches(95);
    public void SetSelectedMonitor120Inches() => SetSelectedMonitorInches(120);
    public void SetSelectedMonitor150Inches() => SetSelectedMonitorInches(150);

    public void SetSelectedMonitorInches(int inches)
    {
        ScaleXR scale = SelectedScale();
        if (scale == null)
            return;

        scale.SetInches(inches);
        RefreshMonitorBadges();
    }

    public void Capture()
    {
        menuBar?.Capture();
    }

    public void Record()
    {
        menuBar?.Record();
    }

    public void StopStream()
    {
        menuBar?.Stop();
    }

    public void Stop()
    {
        menuBar?.Stop();
    }

    public void ProcessorWhiteBalance() => ExecuteProcessorCommand(controller => controller.PressWhiteBalance(), "white balance");
    public void ProcessorFlash() => ExecuteProcessorCommand(controller => controller.PressLED(), "flash");
    public void ProcessorMoreFlash() => ExecuteProcessorCommand(controller => controller.PressLEDPlus(), "more flash");
    public void ProcessorLessFlash() => ExecuteProcessorCommand(controller => controller.PressLEDMinus(), "less flash");
    public void ProcessorBorderType() => ExecuteProcessorCommand(controller => controller.PressFrame(), "border type");
    public void ProcessorPowerOn() => ExecuteProcessorCommand(controller => controller.PowerOnToggle(), "power on");
    public void ProcessorPowerOff() => ExecuteProcessorCommand(controller => controller.PowerOffToggle(), "power off");
    public void ProcessorZoom() => ExecuteProcessorCommand(controller => controller.PressInOut(), "zoom");

    private void ExecuteProcessorCommand(System.Action<LED> action, string label)
    {
        if (ledController == null)
            ledController = LED.EnsureRemoteController();

        if (ledController == null)
        {
            Debug.LogWarning("[HxtendVoiceCommandController] Processor command has no LED controller: " + label);
            return;
        }

        action?.Invoke(ledController);
    }

    private void RefreshMonitorBadges()
    {
        HxtendMonitorControls[] controls = FindObjectsOfType<HxtendMonitorControls>(true);
        for (int i = 0; i < controls.Length; i++)
            controls[i]?.RefreshInchesLabel();
    }
}
