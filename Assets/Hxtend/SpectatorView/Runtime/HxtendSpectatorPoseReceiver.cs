using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorPoseReceiver : MonoBehaviour
    {
        [Serializable]
        public sealed class PrefabBinding
        {
            public string prefabId;
            public GameObject prefab;
        }

        [Header("Network")]
        [SerializeField] private int listenPort = 54545;

        [Header("Scene")]
        [SerializeField] private Transform worldRoot;
        [SerializeField] private Camera spectatorCamera;
        [SerializeField] private bool driveSpectatorCamera;
        [SerializeField] private bool trustAnchorSpaceFromGlasses = true;
        [SerializeField, Range(0f, 30f)] private float smoothing = 18f;
        [SerializeField] private PrefabBinding[] prefabs;
        [SerializeField] private bool createFallbackCubes = true;
        [SerializeField] private bool showAnchorMarkers = true;

        private readonly Dictionary<string, Transform> spawnedObjects = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> mirroredObjects = new Dictionary<string, Transform>();
        private readonly Dictionary<string, GameObject> prefabLookup = new Dictionary<string, GameObject>();
        private readonly HashSet<Transform> fixedScaleTargets = new HashSet<Transform>();
        private readonly HashSet<Transform> worldSpaceTargets = new HashSet<Transform>();
        private readonly Queue<string> pendingPackets = new Queue<string>();

        private UdpClient listener;
        private Thread receiveThread;
        private volatile bool receiving;
        private string lastStatus = "Waiting for XREAL pose stream";

        public Transform WorldRoot
        {
            get { return worldRoot; }
        }

        public string LastStatus
        {
            get { return lastStatus; }
        }

        private void Awake()
        {
            EnsureWorldRoot();
            BuildPrefabLookup();
            RebuildMirrorLookup();
        }

        private void OnEnable()
        {
            receiving = true;
            listener = new UdpClient(listenPort);
            receiveThread = new Thread(ReceiveLoop);
            receiveThread.IsBackground = true;
            receiveThread.Start();
            lastStatus = "Listening on UDP :" + listenPort;
        }

        private void OnDisable()
        {
            receiving = false;

            if (listener != null)
            {
                listener.Close();
                listener = null;
            }

            if (receiveThread != null)
            {
                receiveThread.Join(100);
                receiveThread = null;
            }
        }

        private void Update()
        {
            string packet = null;

            lock (pendingPackets)
            {
                while (pendingPackets.Count > 0)
                    packet = pendingPackets.Dequeue();
            }

            if (string.IsNullOrEmpty(packet))
                return;

            ApplyPacket(packet);
        }

        private void ReceiveLoop()
        {
            IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);

            while (receiving)
            {
                try
                {
                    byte[] data = listener.Receive(ref remote);
                    string json = Encoding.UTF8.GetString(data);

                    lock (pendingPackets)
                    {
                        pendingPackets.Enqueue(json);
                        while (pendingPackets.Count > 4)
                            pendingPackets.Dequeue();
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException)
                {
                    if (receiving)
                        Thread.Sleep(10);
                }
                catch (Exception ex)
                {
                    lastStatus = "Receive error: " + ex.Message;
                    Thread.Sleep(50);
                }
            }
        }

        private void ApplyPacket(string packet)
        {
            HxtendSpectatorPoseMessage poseMessage;
            try
            {
                poseMessage = JsonUtility.FromJson<HxtendSpectatorPoseMessage>(packet);
            }
            catch (Exception ex)
            {
                lastStatus = "Bad packet: " + ex.Message;
                return;
            }

            if (poseMessage == null || poseMessage.type != "hxtend.spectator.pose.v1")
                return;

            bool useAnchorSpace = trustAnchorSpaceFromGlasses && poseMessage.anchorSpace;

            if (driveSpectatorCamera && spectatorCamera != null && poseMessage.camera != null && !useAnchorSpace)
                ApplyCameraPose(poseMessage.camera);

            ApplyObjects(poseMessage.objects, false, useAnchorSpace);
            ApplyObjects(poseMessage.anchors, true, useAnchorSpace);

            int count = poseMessage.objects != null ? poseMessage.objects.Length : 0;
            int anchorCount = poseMessage.anchors != null ? poseMessage.anchors.Length : 0;
            lastStatus = useAnchorSpace
                ? "Live anchor-space: " + count + " objects, " + anchorCount + " anchors (" + poseMessage.originAnchorName + ")"
                : "Live: " + count + " objects, " + anchorCount + " anchors";
        }

        private void ApplyCameraPose(HxtendSpectatorPoseDto pose)
        {
            spectatorCamera.transform.position = worldRoot.TransformPoint(pose.Position);
            spectatorCamera.transform.rotation = worldRoot.rotation * pose.Rotation;
        }

        private void ApplyObjects(HxtendSpectatorObjectDto[] objects, bool anchors, bool anchorSpace)
        {
            if (objects == null)
                return;

            for (int i = 0; i < objects.Length; i++)
            {
                HxtendSpectatorObjectDto item = objects[i];
                if (item == null || string.IsNullOrEmpty(item.id) || item.pose == null)
                    continue;

                if (anchors && !showAnchorMarkers)
                    continue;

                Transform target = GetOrCreate(item, anchors);
                if (target == null)
                    continue;

                target.gameObject.SetActive(item.active);
                ApplyLocalPose(target, item.pose, anchorSpace);
            }
        }

        private Transform GetOrCreate(HxtendSpectatorObjectDto item, bool anchor)
        {
            string mirrorKey = BuildMirrorKey(item);
            Transform mirrored;
            if (!anchor && mirroredObjects.TryGetValue(mirrorKey, out mirrored) && mirrored != null)
            {
                worldSpaceTargets.Add(mirrored);
                return mirrored;
            }

            string key = anchor ? "anchor:" + item.id : "object:" + mirrorKey;
            Transform existing;

            if (spawnedObjects.TryGetValue(key, out existing) && existing != null)
                return existing;

            GameObject instance = null;
            GameObject prefab = null;

            if (!string.IsNullOrEmpty(item.prefabId))
                prefabLookup.TryGetValue(item.prefabId, out prefab);

            if (prefab != null)
            {
                instance = Instantiate(prefab, worldRoot);
            }
            else if (createFallbackCubes || anchor)
            {
                instance = GameObject.CreatePrimitive(anchor ? PrimitiveType.Sphere : PrimitiveType.Cube);
                instance.transform.SetParent(worldRoot, false);
                instance.transform.localScale = anchor ? Vector3.one * 0.08f : Vector3.one * 0.18f;
                ApplyMarkerMaterial(instance, anchor);
                fixedScaleTargets.Add(instance.transform);
            }

            if (instance == null)
                return null;

            instance.name = anchor ? "Spectator Anchor - " + item.name : "Spectator Object - " + item.name;
            spawnedObjects[key] = instance.transform;
            return instance.transform;
        }

        private void ApplyLocalPose(Transform target, HxtendSpectatorPoseDto pose, bool anchorSpace)
        {
            float t = smoothing <= 0f ? 1f : 1f - Mathf.Exp(-smoothing * Time.deltaTime);

            if (anchorSpace)
            {
                target.localPosition = Vector3.Lerp(target.localPosition, pose.Position, t);
                target.localRotation = Quaternion.Slerp(target.localRotation, pose.Rotation, t);
            }
            else if (worldSpaceTargets.Contains(target))
            {
                Vector3 worldPosition = worldRoot.TransformPoint(pose.Position);
                Quaternion worldRotation = worldRoot.rotation * pose.Rotation;
                target.position = Vector3.Lerp(target.position, worldPosition, t);
                target.rotation = Quaternion.Slerp(target.rotation, worldRotation, t);
            }
            else
            {
                target.localPosition = Vector3.Lerp(target.localPosition, pose.Position, t);
                target.localRotation = Quaternion.Slerp(target.localRotation, pose.Rotation, t);
            }

            if (!fixedScaleTargets.Contains(target))
                target.localScale = Vector3.Lerp(target.localScale, pose.Scale, t);
        }

        private void RebuildMirrorLookup()
        {
            mirroredObjects.Clear();
            HxtendSpectatorMirroredObject[] mirrors = FindObjectsOfType<HxtendSpectatorMirroredObject>(true);

            for (int i = 0; i < mirrors.Length; i++)
            {
                HxtendSpectatorMirroredObject mirror = mirrors[i];
                if (mirror == null || string.IsNullOrEmpty(mirror.SyncId))
                    continue;

                mirroredObjects[mirror.SyncId] = mirror.transform;
            }
        }

        private static string BuildMirrorKey(HxtendSpectatorObjectDto item)
        {
            if (item == null)
                return string.Empty;

            if (!string.IsNullOrEmpty(item.id) && item.id.IndexOf(":") >= 0)
                return item.id;

            if (!string.IsNullOrEmpty(item.sceneName))
                return item.sceneName + ":" + item.id;

            return item.id;
        }

        private void EnsureWorldRoot()
        {
            if (worldRoot != null)
                return;

            GameObject rootObject = new GameObject("Hxtend Spectator World Root");
            worldRoot = rootObject.transform;
        }

        private void BuildPrefabLookup()
        {
            prefabLookup.Clear();

            if (prefabs == null)
                return;

            for (int i = 0; i < prefabs.Length; i++)
            {
                PrefabBinding binding = prefabs[i];
                if (binding == null || string.IsNullOrEmpty(binding.prefabId) || binding.prefab == null)
                    continue;

                prefabLookup[binding.prefabId] = binding.prefab;
            }
        }

        private static void ApplyMarkerMaterial(GameObject instance, bool anchor)
        {
            Renderer renderer = instance.GetComponent<Renderer>();
            if (renderer == null)
                return;

            Material material = new Material(Shader.Find("Standard"));
            material.color = anchor ? new Color(0.12f, 0.85f, 1f, 0.85f) : new Color(1f, 0.75f, 0.15f, 0.85f);
            renderer.sharedMaterial = material;
        }
    }
}
