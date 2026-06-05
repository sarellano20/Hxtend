using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorWorldCalibrator : MonoBehaviour
    {
        [SerializeField] private Transform worldRoot;
        [SerializeField] private HxtendSpectatorPoseReceiver poseReceiver;
        [SerializeField] private bool showControls = true;
        [SerializeField] private float moveStep = 0.01f;
        [SerializeField] private float rotationStep = 0.25f;
        [SerializeField] private float scaleStep = 0.001f;
        [SerializeField] private string prefsKey = "HxtendSpectatorCalibration";

        private Rect window = new Rect(16f, 16f, 330f, 330f);

        private void Awake()
        {
            if (poseReceiver == null)
                poseReceiver = FindObjectOfType<HxtendSpectatorPoseReceiver>();

            if (worldRoot == null && poseReceiver != null)
                worldRoot = poseReceiver.WorldRoot;

            Load();
        }

        private void Update()
        {
            if (GetKeyDown(KeyCode.F1))
                showControls = !showControls;

            if (worldRoot == null)
                return;

            if (GetKey(KeyCode.LeftArrow))
                worldRoot.position += Vector3.left * moveStep;
            if (GetKey(KeyCode.RightArrow))
                worldRoot.position += Vector3.right * moveStep;
            if (GetKey(KeyCode.UpArrow))
                worldRoot.position += Vector3.forward * moveStep;
            if (GetKey(KeyCode.DownArrow))
                worldRoot.position += Vector3.back * moveStep;
            if (GetKey(KeyCode.PageUp))
                worldRoot.position += Vector3.up * moveStep;
            if (GetKey(KeyCode.PageDown))
                worldRoot.position += Vector3.down * moveStep;
            if (GetKey(KeyCode.Q))
                worldRoot.Rotate(Vector3.up, -rotationStep, Space.World);
            if (GetKey(KeyCode.E))
                worldRoot.Rotate(Vector3.up, rotationStep, Space.World);
        }

        private void OnGUI()
        {
            if (!showControls)
                return;

            window = GUI.Window(GetInstanceID(), window, DrawWindow, "Hxtend Spectator");
        }

        private void DrawWindow(int id)
        {
            if (worldRoot == null)
            {
                GUILayout.Label("World root missing");
                GUI.DragWindow();
                return;
            }

            GUILayout.Label(poseReceiver != null ? poseReceiver.LastStatus : "Calibration");

            GUILayout.Space(6f);
            GUILayout.Label("Position");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Left"))
                worldRoot.position += Vector3.left * moveStep;
            if (GUILayout.Button("Right"))
                worldRoot.position += Vector3.right * moveStep;
            if (GUILayout.Button("Up"))
                worldRoot.position += Vector3.up * moveStep;
            if (GUILayout.Button("Down"))
                worldRoot.position += Vector3.down * moveStep;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Forward"))
                worldRoot.position += Vector3.forward * moveStep;
            if (GUILayout.Button("Back"))
                worldRoot.position += Vector3.back * moveStep;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("Rotation");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Yaw -"))
                worldRoot.Rotate(Vector3.up, -rotationStep, Space.World);
            if (GUILayout.Button("Yaw +"))
                worldRoot.Rotate(Vector3.up, rotationStep, Space.World);
            if (GUILayout.Button("Pitch -"))
                worldRoot.Rotate(Vector3.right, -rotationStep, Space.World);
            if (GUILayout.Button("Pitch +"))
                worldRoot.Rotate(Vector3.right, rotationStep, Space.World);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("Scale");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-"))
                NudgeScale(-scaleStep);
            if (GUILayout.Button("+"))
                NudgeScale(scaleStep);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save"))
                Save();
            if (GUILayout.Button("Load"))
                Load();
            if (GUILayout.Button("Reset"))
                ResetCalibration();
            GUILayout.EndHorizontal();

            GUI.DragWindow();
        }

        public void Save()
        {
            if (worldRoot == null)
                return;

            PlayerPrefs.SetFloat(prefsKey + ".px", worldRoot.position.x);
            PlayerPrefs.SetFloat(prefsKey + ".py", worldRoot.position.y);
            PlayerPrefs.SetFloat(prefsKey + ".pz", worldRoot.position.z);
            PlayerPrefs.SetFloat(prefsKey + ".rx", worldRoot.rotation.x);
            PlayerPrefs.SetFloat(prefsKey + ".ry", worldRoot.rotation.y);
            PlayerPrefs.SetFloat(prefsKey + ".rz", worldRoot.rotation.z);
            PlayerPrefs.SetFloat(prefsKey + ".rw", worldRoot.rotation.w);
            PlayerPrefs.SetFloat(prefsKey + ".s", worldRoot.localScale.x);
            PlayerPrefs.Save();
        }

        public void Load()
        {
            if (worldRoot == null || !PlayerPrefs.HasKey(prefsKey + ".px"))
                return;

            worldRoot.position = new Vector3(
                PlayerPrefs.GetFloat(prefsKey + ".px"),
                PlayerPrefs.GetFloat(prefsKey + ".py"),
                PlayerPrefs.GetFloat(prefsKey + ".pz"));
            worldRoot.rotation = new Quaternion(
                PlayerPrefs.GetFloat(prefsKey + ".rx"),
                PlayerPrefs.GetFloat(prefsKey + ".ry"),
                PlayerPrefs.GetFloat(prefsKey + ".rz"),
                PlayerPrefs.GetFloat(prefsKey + ".rw"));
            float scale = PlayerPrefs.GetFloat(prefsKey + ".s", 1f);
            worldRoot.localScale = Vector3.one * scale;
        }

        private void ResetCalibration()
        {
            worldRoot.position = Vector3.zero;
            worldRoot.rotation = Quaternion.identity;
            worldRoot.localScale = Vector3.one;
        }

        private void NudgeScale(float delta)
        {
            float next = Mathf.Max(0.001f, worldRoot.localScale.x + delta);
            worldRoot.localScale = Vector3.one * next;
        }

        private static bool GetKey(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            KeyControl control = ResolveKey(key);
            return control != null && control.isPressed;
#else
            return Input.GetKey(key);
#endif
        }

        private static bool GetKeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            KeyControl control = ResolveKey(key);
            return control != null && control.wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static KeyControl ResolveKey(KeyCode key)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return null;

            switch (key)
            {
                case KeyCode.F1:
                    return keyboard.f1Key;
                case KeyCode.LeftArrow:
                    return keyboard.leftArrowKey;
                case KeyCode.RightArrow:
                    return keyboard.rightArrowKey;
                case KeyCode.UpArrow:
                    return keyboard.upArrowKey;
                case KeyCode.DownArrow:
                    return keyboard.downArrowKey;
                case KeyCode.PageUp:
                    return keyboard.pageUpKey;
                case KeyCode.PageDown:
                    return keyboard.pageDownKey;
                case KeyCode.Q:
                    return keyboard.qKey;
                case KeyCode.E:
                    return keyboard.eKey;
                default:
                    return null;
            }
        }
#endif
    }
}
