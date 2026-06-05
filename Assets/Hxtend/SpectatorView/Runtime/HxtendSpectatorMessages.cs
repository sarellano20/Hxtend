using System;
using UnityEngine;

namespace Hxtend.SpectatorView
{
    [Serializable]
    public sealed class HxtendSpectatorPoseMessage
    {
        public string type = "hxtend.spectator.pose.v1";
        public string sessionId;
        public double timestamp;
        public bool anchorSpace;
        public string originAnchorId;
        public string originAnchorName;
        public HxtendSpectatorPoseDto camera;
        public HxtendSpectatorObjectDto[] objects;
        public HxtendSpectatorObjectDto[] anchors;
    }

    [Serializable]
    public sealed class HxtendSpectatorPoseDto
    {
        public float px;
        public float py;
        public float pz;
        public float rx;
        public float ry;
        public float rz;
        public float rw = 1f;
        public float sx = 1f;
        public float sy = 1f;
        public float sz = 1f;

        public static HxtendSpectatorPoseDto FromTransform(Transform source)
        {
            return FromPose(source.position, source.rotation, source.lossyScale);
        }

        public static HxtendSpectatorPoseDto FromPose(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            return new HxtendSpectatorPoseDto
            {
                px = position.x,
                py = position.y,
                pz = position.z,
                rx = rotation.x,
                ry = rotation.y,
                rz = rotation.z,
                rw = rotation.w,
                sx = scale.x,
                sy = scale.y,
                sz = scale.z
            };
        }

        public Vector3 Position
        {
            get { return new Vector3(px, py, pz); }
        }

        public Quaternion Rotation
        {
            get { return new Quaternion(rx, ry, rz, rw); }
        }

        public Vector3 Scale
        {
            get { return new Vector3(sx, sy, sz); }
        }
    }

    [Serializable]
    public sealed class HxtendSpectatorObjectDto
    {
        public string id;
        public string sceneName;
        public string name;
        public string prefabId;
        public bool active = true;
        public HxtendSpectatorPoseDto pose;
    }
}
