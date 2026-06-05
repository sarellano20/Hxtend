using UnityEngine;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorSyncedObject : MonoBehaviour
    {
        [SerializeField] private string syncId;
        [SerializeField] private string prefabId;
        [SerializeField] private Transform poseSource;
        [SerializeField] private bool syncWhenInactive = true;

        public string SyncId
        {
            get
            {
                if (string.IsNullOrWhiteSpace(syncId))
                    syncId = BuildStableId(transform);

                return syncId;
            }
        }

        public string PrefabId
        {
            get { return prefabId; }
        }

        public bool SyncWhenInactive
        {
            get { return syncWhenInactive; }
        }

        public HxtendSpectatorObjectDto Capture(Transform relativeTo = null)
        {
            Transform source = poseSource != null ? poseSource : transform;
            HxtendSpectatorPoseDto pose = relativeTo == null
                ? HxtendSpectatorPoseDto.FromTransform(source)
                : HxtendSpectatorPoseDto.FromPose(
                    relativeTo.InverseTransformPoint(source.position),
                    Quaternion.Inverse(relativeTo.rotation) * source.rotation,
                    source.lossyScale);

            return new HxtendSpectatorObjectDto
            {
                id = SyncId,
                sceneName = gameObject.scene.name,
                name = gameObject.name,
                prefabId = prefabId,
                active = gameObject.activeInHierarchy,
                pose = pose
            };
        }

        private static string BuildStableId(Transform current)
        {
            string path = current.name;
            Transform parent = current.parent;

            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return current.gameObject.scene.name + ":" + path;
        }
    }
}
