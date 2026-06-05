using System.IO;
using System.Collections.Generic;
using Hxtend.SpectatorView;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hxtend.SpectatorView.Editor
{
    public static class HxtendSpectatorSceneBuilder
    {
        private const string SceneFolder = "Assets/Hxtend/SpectatorView/Scenes";
        private const string BootstrapScenePath = "Assets/Hxtend/HxtendBootstrap.unity";
        private const string FlowScenePath = "Assets/Hxtend/HxtendXR_Flow.unity";
        private const string RuntimeScenePath = "Assets/Hxtend/HxtendXR_Runtime.unity";
        private const string DesktopScenePath = SceneFolder + "/HxtendSpectatorDesktop.unity";
        private const string KinectScenePath = SceneFolder + "/HxtendKinectCameraServer.unity";
        private const string MacAllInOneScenePath = SceneFolder + "/HxtendSpectatorMacAllInOne.unity";

        private static readonly string[] HxtendScenePaths =
        {
            BootstrapScenePath,
            FlowScenePath,
            RuntimeScenePath
        };

        private static readonly HashSet<string> ImportantSyncNames = new HashSet<string>
        {
            "HxtendExperience",
            "HxtendMenuBar",
            "HxtendLEDController",
            "HxtendProcessorHandMenu",
            "ProcessorPalmHandMenu",
            "EyeMaxProcessorPanel",
            "Monitor_One",
            "Monitor_Two",
            "AITROL",
            "AitrolSystem",
            "HxtendMonitorLayoutSlots",
            "ApplicationRoot",
            "WelcomePanel",
            "InitialLoadingPanel",
            "LanguageSelectionPanel",
            "LanguageLoadingPanel",
            "ProfileSelectionPanel",
            "VoiceCommandsPanel",
            "TutorialReplayPromptPanel",
            "MRTK LeftHand Controller",
            "MRTK RightHand Controller",
            "Far Ray",
            "BendyRay",
            "RayReticle",
            "PokeReticle",
            "GrabInteractor",
            "IndexTip PokeInteractor",
            "GazePinchInteractor",
            "LeftHand",
            "RightHand",
            "Pointer"
        };

        [MenuItem("Hxtend/Spectator View/Configure Full Hxtend Spectator")]
        public static void ConfigureFullHxtendSpectator()
        {
            Directory.CreateDirectory(SceneFolder);

            ConfigureBootstrapBroadcaster();

            Dictionary<string, List<string>> mirrorPathsByScene = new Dictionary<string, List<string>>();
            for (int i = 0; i < HxtendScenePaths.Length; i++)
            {
                List<string> paths = ConfigureSceneSyncTargets(HxtendScenePaths[i]);
                mirrorPathsByScene[Path.GetFileNameWithoutExtension(HxtendScenePaths[i])] = paths;
            }

            CreateDesktopSpectatorSceneInternal(true, mirrorPathsByScene);
            CreateMacAllInOneSpectatorSceneInternal(true, mirrorPathsByScene);
            CreateKinectCameraServerSceneInternal(true);
            ConfigureBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Hxtend Spectator] Full Hxtend spectator configured.");
        }

        [MenuItem("Hxtend/Spectator View/Add XREAL Pose Broadcaster")]
        public static void AddBroadcasterToCurrentScene()
        {
            GameObject broadcaster = new GameObject("Hxtend Spectator Pose Broadcaster");
            broadcaster.AddComponent<HxtendSpectatorPoseBroadcaster>();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = broadcaster;
        }

        [MenuItem("Hxtend/Spectator View/Mark Selected Objects As Synced")]
        public static void MarkSelectedObjectsAsSynced()
        {
            for (int i = 0; i < Selection.gameObjects.Length; i++)
            {
                GameObject selected = Selection.gameObjects[i];
                if (selected.GetComponent<HxtendSpectatorSyncedObject>() == null)
                    selected.AddComponent<HxtendSpectatorSyncedObject>();
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        [MenuItem("Hxtend/Spectator View/Create Desktop Spectator Scene")]
        public static void CreateDesktopSpectatorScene()
        {
            CreateDesktopSpectatorSceneInternal(false, null);
        }

        [MenuItem("Hxtend/Spectator View/Create Mac All-In-One Spectator Scene")]
        public static void CreateMacAllInOneSpectatorScene()
        {
            CreateMacAllInOneSpectatorSceneInternal(false, null);
        }

        private static void CreateDesktopSpectatorSceneInternal(bool replaceExisting, Dictionary<string, List<string>> mirrorPathsByScene)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera backgroundCamera = CreateBackgroundCamera();

            GameObject cameraObject = new GameObject("Spectator Camera", typeof(Camera), typeof(AudioListener));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Depth;
            camera.depth = 0f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100f;
            cameraObject.tag = "MainCamera";

            GameObject worldRoot = new GameObject("Hxtend Spectator World Root");

            GameObject videoRig = new GameObject("Hxtend Spectator Video Receiver");
            HxtendJpegVideoReceiver videoReceiver = videoRig.AddComponent<HxtendJpegVideoReceiver>();

            GameObject qrObject = new GameObject("Hxtend Spectator Session QR");
            qrObject.AddComponent<HxtendSpectatorQrSessionDisplay>();

            GameObject receiverObject = new GameObject("Hxtend Spectator Pose Receiver");
            HxtendSpectatorPoseReceiver poseReceiver = receiverObject.AddComponent<HxtendSpectatorPoseReceiver>();
            HxtendSpectatorWorldCalibrator calibrator = receiverObject.AddComponent<HxtendSpectatorWorldCalibrator>();
            SetPrivateField(poseReceiver, "worldRoot", worldRoot.transform);
            SetPrivateField(poseReceiver, "spectatorCamera", camera);
            SetPrivateField(poseReceiver, "trustAnchorSpaceFromGlasses", true);
            SetPrivateField(calibrator, "worldRoot", worldRoot.transform);
            SetPrivateField(calibrator, "poseReceiver", poseReceiver);
            SetPrivateField(calibrator, "showControls", false);

            RawImage background = CreateFullscreenRawImage("Spectator Video Background", backgroundCamera);
            SetPrivateField(videoReceiver, "target", background);
            SetPrivateField(videoReceiver, "aspectRatioFitter", background.GetComponent<AspectRatioFitter>());

            if (mirrorPathsByScene != null)
                AddMirroredHxtendScenes(scene, worldRoot.transform, mirrorPathsByScene);

            SaveScene(scene, DesktopScenePath, replaceExisting);
        }

        private static void CreateMacAllInOneSpectatorSceneInternal(bool replaceExisting, Dictionary<string, List<string>> mirrorPathsByScene)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera backgroundCamera = CreateBackgroundCamera();

            GameObject cameraObject = new GameObject("Spectator Camera", typeof(Camera), typeof(AudioListener));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Depth;
            camera.depth = 0f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100f;
            cameraObject.tag = "MainCamera";

            GameObject worldRoot = new GameObject("Hxtend Spectator World Root");

            GameObject cameraRig = new GameObject("Hxtend Local Camera Background");
            HxtendLocalCameraBackground localCamera = cameraRig.AddComponent<HxtendLocalCameraBackground>();

            GameObject qrObject = new GameObject("Hxtend Spectator Session QR");
            qrObject.AddComponent<HxtendSpectatorQrSessionDisplay>();

            GameObject receiverObject = new GameObject("Hxtend Spectator Pose Receiver");
            HxtendSpectatorPoseReceiver poseReceiver = receiverObject.AddComponent<HxtendSpectatorPoseReceiver>();
            HxtendSpectatorWorldCalibrator calibrator = receiverObject.AddComponent<HxtendSpectatorWorldCalibrator>();
            SetPrivateField(poseReceiver, "worldRoot", worldRoot.transform);
            SetPrivateField(poseReceiver, "spectatorCamera", camera);
            SetPrivateField(poseReceiver, "trustAnchorSpaceFromGlasses", true);
            SetPrivateField(calibrator, "worldRoot", worldRoot.transform);
            SetPrivateField(calibrator, "poseReceiver", poseReceiver);
            SetPrivateField(calibrator, "showControls", false);

            RawImage background = CreateFullscreenRawImage("Spectator Local Camera Background", backgroundCamera);
            SetPrivateField(localCamera, "target", background);
            SetPrivateField(localCamera, "aspectRatioFitter", background.GetComponent<AspectRatioFitter>());

            if (mirrorPathsByScene != null)
                AddMirroredHxtendScenes(scene, worldRoot.transform, mirrorPathsByScene);

            SaveScene(scene, MacAllInOneScenePath, replaceExisting);
        }

        [MenuItem("Hxtend/Spectator View/Create Kinect Camera Server Scene")]
        public static void CreateKinectCameraServerScene()
        {
            CreateKinectCameraServerSceneInternal(false);
        }

        private static void CreateKinectCameraServerSceneInternal(bool replaceExisting)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera previewCamera = CreateBackgroundCamera();
            previewCamera.name = "Preview Camera";
            previewCamera.gameObject.AddComponent<AudioListener>();
            previewCamera.gameObject.tag = "MainCamera";

            RawImage preview = CreateFullscreenRawImage("Kinect Server Preview", previewCamera);
            GameObject serverObject = new GameObject("Hxtend JPEG Camera Server");
            HxtendJpegCameraServer server = serverObject.AddComponent<HxtendJpegCameraServer>();
            SetPrivateField(server, "preview", preview);

            SaveScene(scene, KinectScenePath, replaceExisting);
        }

        private static void ConfigureBootstrapBroadcaster()
        {
            Scene scene = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
            HxtendSpectatorPoseBroadcaster broadcaster = Object.FindObjectOfType<HxtendSpectatorPoseBroadcaster>(true);

            if (broadcaster == null)
            {
                GameObject broadcasterObject = new GameObject("Hxtend Spectator Pose Broadcaster");
                broadcaster = broadcasterObject.AddComponent<HxtendSpectatorPoseBroadcaster>();
            }

            HxtendSpectatorCameraAnchor cameraAnchor = Object.FindObjectOfType<HxtendSpectatorCameraAnchor>(true);
            if (cameraAnchor == null)
            {
                GameObject anchorObject = new GameObject("Hxtend Spectator Camera Anchor Controller");
                cameraAnchor = anchorObject.AddComponent<HxtendSpectatorCameraAnchor>();
            }

            HxtendSpectatorQrJoinClient joinClient = Object.FindObjectOfType<HxtendSpectatorQrJoinClient>(true);
            if (joinClient == null)
                joinClient = cameraAnchor.gameObject.AddComponent<HxtendSpectatorQrJoinClient>();

            HxtendSpectatorQrSpatialLocalizer spatialLocalizer = Object.FindObjectOfType<HxtendSpectatorQrSpatialLocalizer>(true);
            if (spatialLocalizer == null)
                spatialLocalizer = cameraAnchor.gameObject.AddComponent<HxtendSpectatorQrSpatialLocalizer>();

            SetSerializedBool(broadcaster, "persistAcrossSceneLoads", true);
            SetSerializedBool(broadcaster, "sendCameraPose", false);
            SetSerializedBool(broadcaster, "sendSpatialAnchors", true);
            SetSerializedBool(broadcaster, "sendPoseInAnchorSpace", true);
            SetSerializedString(broadcaster, "originAnchorNameContains", "Spectator");
            SetSerializedBool(cameraAnchor, "showRuntimeControls", false);
            SetPrivateField(joinClient, "broadcaster", broadcaster);
            SetPrivateField(spatialLocalizer, "cameraAnchor", cameraAnchor);

            EditorUtility.SetDirty(broadcaster);
            EditorUtility.SetDirty(cameraAnchor);
            EditorUtility.SetDirty(joinClient);
            EditorUtility.SetDirty(spatialLocalizer);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static List<string> ConfigureSceneSyncTargets(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = scene.name;
            List<Transform> targets = CollectSyncTargets(scene);
            List<string> paths = new List<string>(targets.Count);

            for (int i = 0; i < targets.Count; i++)
            {
                Transform target = targets[i];
                string path = BuildPath(target);
                string syncId = sceneName + ":" + path;

                HxtendSpectatorSyncedObject synced = target.GetComponent<HxtendSpectatorSyncedObject>();
                if (synced == null)
                    synced = target.gameObject.AddComponent<HxtendSpectatorSyncedObject>();

                SetSerializedString(synced, "syncId", syncId);
                SetSerializedBool(synced, "syncWhenInactive", true);
                EditorUtility.SetDirty(synced);
                paths.Add(path);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return paths;
        }

        private static List<Transform> CollectSyncTargets(Scene scene)
        {
            List<Transform> targets = new List<Transform>();
            GameObject[] roots = scene.GetRootGameObjects();

            for (int i = 0; i < roots.Length; i++)
                CollectSyncTargetsRecursive(roots[i].transform, targets);

            return targets;
        }

        private static void CollectSyncTargetsRecursive(Transform current, List<Transform> targets)
        {
            if (current == null || ShouldSkipForSpectator(current.gameObject))
                return;

            if (ImportantSyncNames.Contains(current.name) || IsVisualSceneRoot(current))
                targets.Add(current);

            for (int i = 0; i < current.childCount; i++)
                CollectSyncTargetsRecursive(current.GetChild(i), targets);
        }

        private static bool IsVisualSceneRoot(Transform current)
        {
            if (current.parent != null)
                return false;

            return HasVisualDescendant(current);
        }

        private static bool HasVisualDescendant(Transform current)
        {
            return current.GetComponentInChildren<Renderer>(true) != null ||
                   current.GetComponentInChildren<Canvas>(true) != null ||
                   current.GetComponentInChildren<Light>(true) != null ||
                   current.GetComponentInChildren<ParticleSystem>(true) != null;
        }

        private static bool ShouldSkipForSpectator(GameObject obj)
        {
            if (obj == null)
                return true;

            string name = obj.name;
            if (ImportantSyncNames.Contains(name))
                return false;

            return name == "Main Camera" ||
                   name == "XR Origin" ||
                   name == "MRTK XR Rig" ||
                   name == "EventSystem" ||
                   name.IndexOf("Camera", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Input", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("SolverHandler Tracking Target", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Spectator", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void AddMirroredHxtendScenes(Scene spectatorScene, Transform worldRoot, Dictionary<string, List<string>> mirrorPathsByScene)
        {
            GameObject mirrorRoot = new GameObject("Hxtend Mirrored Scenes");
            mirrorRoot.transform.SetParent(worldRoot, false);

            for (int i = 0; i < HxtendScenePaths.Length; i++)
            {
                string scenePath = HxtendScenePaths[i];
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                List<string> mirrorPaths;

                if (!mirrorPathsByScene.TryGetValue(sceneName, out mirrorPaths))
                    continue;

                Scene sourceScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                GameObject sceneContainer = new GameObject(sceneName);
                SceneManager.MoveGameObjectToScene(sceneContainer, spectatorScene);
                sceneContainer.transform.SetParent(mirrorRoot.transform, false);

                GameObject[] roots = sourceScene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (ShouldSkipForSpectator(roots[r]))
                        continue;

                    if (!HasVisualDescendant(roots[r].transform) && !ImportantSyncNames.Contains(roots[r].name))
                        continue;

                    GameObject copy = Object.Instantiate(roots[r]);
                    copy.name = roots[r].name;
                    SceneManager.MoveGameObjectToScene(copy, spectatorScene);
                    copy.transform.SetParent(sceneContainer.transform, false);

                    AddMirrorComponents(copy.transform, sceneName, mirrorPaths);
                    StripRuntimeBehaviours(copy);
                }

                EditorSceneManager.CloseScene(sourceScene, true);
            }

            SceneManager.SetActiveScene(spectatorScene);
        }

        private static void AddMirrorComponents(Transform copyRoot, string sceneName, List<string> mirrorPaths)
        {
            for (int i = 0; i < mirrorPaths.Count; i++)
            {
                string path = mirrorPaths[i];
                Transform target = FindByPath(copyRoot, path);

                if (target == null && path == copyRoot.name)
                    target = copyRoot;

                if (target == null)
                    continue;

                HxtendSpectatorMirroredObject mirror = target.GetComponent<HxtendSpectatorMirroredObject>();
                if (mirror == null)
                    mirror = target.gameObject.AddComponent<HxtendSpectatorMirroredObject>();

                mirror.Configure(sceneName + ":" + path, sceneName, path);
                EditorUtility.SetDirty(mirror);
            }
        }

        private static Transform FindByPath(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path))
                return null;

            if (path == root.name)
                return root;

            string prefix = root.name + "/";
            if (!path.StartsWith(prefix))
                return null;

            return root.Find(path.Substring(prefix.Length));
        }

        private static void StripRuntimeBehaviours(GameObject root)
        {
            Behaviour[] behaviours = root.GetComponentsInChildren<Behaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null || ShouldKeepVisualBehaviour(behaviour))
                    continue;

                behaviour.enabled = false;
            }
        }

        private static bool ShouldKeepVisualBehaviour(Behaviour behaviour)
        {
            if (behaviour is HxtendSpectatorMirroredObject)
                return true;

            if (behaviour is Canvas ||
                behaviour is CanvasScaler ||
                behaviour is GraphicRaycaster ||
                behaviour is Graphic ||
                behaviour is Mask ||
                behaviour is RectMask2D ||
                behaviour is Selectable ||
                behaviour is Animator ||
                behaviour is Animation)
                return true;

            System.Type type = behaviour.GetType();
            string ns = type.Namespace;
            if (!string.IsNullOrEmpty(ns) && (ns.StartsWith("TMPro") || ns.StartsWith("Vuplex.WebView")))
                return true;

            string typeName = type.Name;
            return typeName == "HxtendMonitorFeedWebView" ||
                   typeName == "HxtendDeferredWebViewLoader";
        }

        private static string BuildPath(Transform current)
        {
            string path = current.name;
            Transform parent = current.parent;

            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }

        private static Camera CreateBackgroundCamera()
        {
            GameObject cameraObject = new GameObject("Background Camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            int uiLayer = GetUiLayer();
            camera.cullingMask = uiLayer >= 0 ? 1 << uiLayer : -1;
            camera.depth = -100f;
            return camera;
        }

        private static RawImage CreateFullscreenRawImage(string name, Camera camera)
        {
            int uiLayer = GetUiLayer();
            GameObject canvasObject = new GameObject(name + " Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SetLayerRecursively(canvasObject, uiLayer);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = 0;

            GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            imageObject.transform.SetParent(canvasObject.transform, false);
            SetLayerRecursively(imageObject, uiLayer);

            RectTransform rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            RawImage image = imageObject.GetComponent<RawImage>();
            image.color = Color.white;

            AspectRatioFitter fitter = imageObject.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            return image;
        }

        private static void SetLayerRecursively(GameObject targetObject, int layer)
        {
            if (layer < 0)
                return;

            targetObject.layer = layer;
            Transform targetTransform = targetObject.transform;

            for (int i = 0; i < targetTransform.childCount; i++)
                SetLayerRecursively(targetTransform.GetChild(i).gameObject, layer);
        }

        private static int GetUiLayer()
        {
            return LayerMask.NameToLayer("UI");
        }

        private static void SaveScene(Scene scene, string path, bool replaceExisting)
        {
            if (!Directory.Exists(SceneFolder))
                Directory.CreateDirectory(SceneFolder);

            if (!replaceExisting)
                path = AssetDatabase.GenerateUniqueAssetPath(path);

            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.Refresh();
            Debug.Log("[Hxtend Spectator] Scene created: " + path);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            System.Reflection.FieldInfo field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (field != null)
                field.SetValue(target, value);
        }

        private static void SetSerializedString(Object target, string propertyName, string value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedBool(Object target, string propertyName, bool value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            AddBuildScene(scenes, BootstrapScenePath);
            AddBuildScene(scenes, FlowScenePath);
            AddBuildScene(scenes, RuntimeScenePath);
            AddBuildScene(scenes, DesktopScenePath);
            AddBuildScene(scenes, MacAllInOneScenePath);
            AddBuildScene(scenes, KinectScenePath);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void AddBuildScene(List<EditorBuildSettingsScene> scenes, string path)
        {
            if (File.Exists(path))
                scenes.Add(new EditorBuildSettingsScene(path, true));
        }
    }
}
