using UnityEngine;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendSpectatorMirroredObject : MonoBehaviour
    {
        [SerializeField] private string syncId;
        [SerializeField] private string sourceSceneName;
        [SerializeField] private string sourcePath;

        public string SyncId
        {
            get { return syncId; }
        }

        public string SourceSceneName
        {
            get { return sourceSceneName; }
        }

        public string SourcePath
        {
            get { return sourcePath; }
        }

        public void Configure(string id, string sceneName, string path)
        {
            syncId = id;
            sourceSceneName = sceneName;
            sourcePath = path;
        }
    }
}
