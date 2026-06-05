using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UserProfileSelectorMRTK3))]
public sealed class UserProfileSelectorMRTK3Editor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Development Reset", EditorStyles.boldLabel);

        UserProfileSelectorMRTK3 selector = (UserProfileSelectorMRTK3)target;
        if (GUILayout.Button("Reset Hand Tracking Tutorial"))
        {
            selector.ResetHandTrackingTutorial();
            EditorUtility.SetDirty(selector);
        }
    }
}

[CustomEditor(typeof(HxtendHandTrackingTutorial))]
public sealed class HxtendHandTrackingTutorialEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Development Reset", EditorStyles.boldLabel);

        HxtendHandTrackingTutorial tutorial = (HxtendHandTrackingTutorial)target;
        if (GUILayout.Button("Reset Tutorial On This Device"))
        {
            tutorial.ResetTutorialProgress();
            EditorUtility.SetDirty(tutorial);
        }

        if (GUILayout.Button("Mark Tutorial Completed"))
        {
            tutorial.MarkTutorialCompleted();
            EditorUtility.SetDirty(tutorial);
        }

        EditorGUILayout.HelpBox("The tutorial is launched by the startup flow after the logo/loading panel. In Editor, timed preview can advance the guide without MRTKInputSimulator hand validation; on Quest Pro it advances early when real hands and air tap are detected.", MessageType.Info);
    }
}

[CustomEditor(typeof(VoiceCalibrationMRTK3))]
public sealed class VoiceCalibrationMRTK3Editor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Development Reset", EditorStyles.boldLabel);

        VoiceCalibrationMRTK3 calibration = (VoiceCalibrationMRTK3)target;
        if (GUILayout.Button("Reset Voice Calibration"))
        {
            calibration.ResetCalibration();
            EditorUtility.SetDirty(calibration);
        }
    }
}

[CustomEditor(typeof(HxtendQrPairingClient))]
public sealed class HxtendQrPairingClientEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Development Reset", EditorStyles.boldLabel);

        if (GUILayout.Button("Reset QR Pairing On This Device"))
        {
            HxtendQrPairingClient.ResetStoredPairing();
            HxtendQrPairingClient client = (HxtendQrPairingClient)target;
            client.isPaired = false;
            client.feed1Url = string.Empty;
            client.feed2Url = string.Empty;
            client.feed3Url = string.Empty;
            client.heartbeatUrl = string.Empty;
            client.disconnectUrl = string.Empty;
            EditorUtility.SetDirty(client);
            Debug.Log("[Hxtend QR] Stored QR pairing reset for editor testing.");
        }
    }
}

public static class HxtendQrPairingEditorMenu
{
    [MenuItem("Hxtend/Development/Reset QR Pairing")]
    public static void ResetQrPairing()
    {
        HxtendQrPairingClient.ResetStoredPairing();
        Debug.Log("[Hxtend QR] Stored QR pairing reset from editor menu.");
    }
}
