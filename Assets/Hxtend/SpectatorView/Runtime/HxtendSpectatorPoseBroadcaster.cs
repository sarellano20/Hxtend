using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorPoseBroadcaster : MonoBehaviour
    {
        [Header("Network")]
        [SerializeField] private string remoteAddress = "127.0.0.1";
        [SerializeField] private int remotePort = 54545;
        [SerializeField] private bool allowBroadcast = true;

        [Header("Pose")]
        [SerializeField] private string sessionId = "hxtend-xreal";
        [SerializeField] private bool persistAcrossSceneLoads = true;
        [SerializeField, Range(1f, 90f)] private float sendRate = 30f;
        [SerializeField] private Camera cameraToSend;
        [SerializeField] private bool sendCameraPose = true;
        [SerializeField] private bool sendSpatialAnchors = true;
        [SerializeField] private bool sendPoseInAnchorSpace = true;
        [SerializeField] private string originAnchorNameContains = "Spectator";

        private readonly List<HxtendSpectatorObjectDto> objectBuffer = new List<HxtendSpectatorObjectDto>(64);
        private readonly List<HxtendSpectatorObjectDto> anchorBuffer = new List<HxtendSpectatorObjectDto>(16);
        private readonly HxtendSpectatorPoseMessage message = new HxtendSpectatorPoseMessage();

        private UdpClient client;
        private IPEndPoint endpoint;
        private float nextSendTime;

        public string RemoteAddress
        {
            get { return remoteAddress; }
            set
            {
                remoteAddress = value;
                RebuildEndpoint();
            }
        }

        public int RemotePort
        {
            get { return remotePort; }
            set
            {
                remotePort = value;
                RebuildEndpoint();
            }
        }

        public void ConfigureSession(string address, int port, string nextSessionId)
        {
            if (!string.IsNullOrWhiteSpace(address))
                remoteAddress = address;

            if (port > 0)
                remotePort = port;

            if (!string.IsNullOrWhiteSpace(nextSessionId))
                sessionId = nextSessionId;

            RebuildEndpoint();
        }

        private void OnEnable()
        {
            if (persistAcrossSceneLoads)
                DontDestroyOnLoad(gameObject);

            client = new UdpClient();
            client.EnableBroadcast = allowBroadcast;
            RebuildEndpoint();

            if (cameraToSend == null)
                cameraToSend = Camera.main;
        }

        private void OnDisable()
        {
            if (client != null)
            {
                client.Close();
                client = null;
            }
        }

        private void Update()
        {
            if (client == null || endpoint == null || Time.unscaledTime < nextSendTime)
                return;

            nextSendTime = Time.unscaledTime + 1f / Mathf.Max(1f, sendRate);
            SendSnapshot();
        }

        private void RebuildEndpoint()
        {
            IPAddress address;
            if (!IPAddress.TryParse(remoteAddress, out address))
                return;

            endpoint = new IPEndPoint(address, Mathf.Clamp(remotePort, 1, 65535));
        }

        private void SendSnapshot()
        {
            objectBuffer.Clear();
            ARAnchor originAnchor = sendPoseInAnchorSpace ? FindOriginAnchor() : null;
            Transform origin = originAnchor != null ? originAnchor.transform : null;
            HxtendSpectatorSyncedObject[] syncedObjects = FindObjectsOfType<HxtendSpectatorSyncedObject>(true);

            for (int i = 0; i < syncedObjects.Length; i++)
            {
                HxtendSpectatorSyncedObject synced = syncedObjects[i];
                if (synced == null)
                    continue;

                if (!synced.gameObject.activeInHierarchy && !synced.SyncWhenInactive)
                    continue;

                objectBuffer.Add(synced.Capture(origin));
            }

            anchorBuffer.Clear();
            if (sendSpatialAnchors)
                CaptureAnchors(anchorBuffer, origin);

            message.sessionId = sessionId;
            message.timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            message.anchorSpace = origin != null;
            message.originAnchorId = originAnchor != null ? originAnchor.trackableId.ToString() : string.Empty;
            message.originAnchorName = originAnchor != null ? originAnchor.name : string.Empty;
            message.camera = sendCameraPose && cameraToSend != null && origin != null
                ? HxtendSpectatorPoseDto.FromPose(
                    origin.InverseTransformPoint(cameraToSend.transform.position),
                    Quaternion.Inverse(origin.rotation) * cameraToSend.transform.rotation,
                    cameraToSend.transform.lossyScale)
                : sendCameraPose && cameraToSend != null
                ? HxtendSpectatorPoseDto.FromTransform(cameraToSend.transform)
                : null;
            message.objects = objectBuffer.ToArray();
            message.anchors = anchorBuffer.ToArray();

            string json = JsonUtility.ToJson(message);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            client.Send(bytes, bytes.Length, endpoint);
        }

        private ARAnchor FindOriginAnchor()
        {
            ARAnchor[] anchors = FindObjectsOfType<ARAnchor>(true);
            ARAnchor fallback = null;

            for (int i = 0; i < anchors.Length; i++)
            {
                ARAnchor anchor = anchors[i];
                if (anchor == null || !anchor.gameObject.activeInHierarchy)
                    continue;

                if (fallback == null)
                    fallback = anchor;

                if (!string.IsNullOrEmpty(originAnchorNameContains) &&
                    anchor.name.IndexOf(originAnchorNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return anchor;
            }

            return fallback;
        }

        private static void CaptureAnchors(List<HxtendSpectatorObjectDto> anchors, Transform relativeTo)
        {
            ARAnchor[] arAnchors = FindObjectsOfType<ARAnchor>(true);

            for (int i = 0; i < arAnchors.Length; i++)
            {
                ARAnchor anchor = arAnchors[i];
                if (anchor == null)
                    continue;

                HxtendSpectatorPoseDto pose = relativeTo == null
                    ? HxtendSpectatorPoseDto.FromTransform(anchor.transform)
                    : HxtendSpectatorPoseDto.FromPose(
                        relativeTo.InverseTransformPoint(anchor.transform.position),
                        Quaternion.Inverse(relativeTo.rotation) * anchor.transform.rotation,
                        anchor.transform.lossyScale);

                anchors.Add(new HxtendSpectatorObjectDto
                {
                    id = anchor.trackableId.ToString(),
                    sceneName = anchor.gameObject.scene.name,
                    name = anchor.name,
                    prefabId = "xreal-anchor",
                    active = anchor.gameObject.activeInHierarchy,
                    pose = pose
                });
            }
        }
    }
}
