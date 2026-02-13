using System.Collections.Generic;
using UnityEngine;

public class AudioCueResetter : MonoBehaviour
{
    [Header("AudioCueManager")]
    [Tooltip("Si lo dejas vacío, usa AudioCueManager.Instance.")]
    public AudioCueManager audioCues;

    [Header("Cue IDs to reset")]
    [Tooltip("IDs exactos de los cues que quieres rearmar (ej: profile, welcome, voice_cmd_1).")]
    public List<string> cueIds = new List<string> { "profile" };

    // ✅ Conecta ESTA función al OnClick() del botón: ResetAudio()
    public void ResetAudio()
    {
        var mgr = audioCues != null ? audioCues : AudioCueManager.Instance;
        if (mgr == null)
        {
            Debug.LogWarning("[AudioCueResetter] No se encontró AudioCueManager.");
            return;
        }

        if (cueIds == null || cueIds.Count == 0)
        {
            Debug.LogWarning("[AudioCueResetter] No hay IDs en cueIds.");
            return;
        }

        for (int i = 0; i < cueIds.Count; i++)
        {
            var id = cueIds[i];
            if (string.IsNullOrWhiteSpace(id)) continue;

            mgr.ResetCue(id.Trim());
        }
    }

    // Opcional: útil si quieres agregar IDs desde código
    public void AddCueId(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();

        if (cueIds == null) cueIds = new List<string>();
        if (!cueIds.Contains(id)) cueIds.Add(id);
    }

    // Opcional: limpiar la lista desde código
    public void ClearCueIds()
    {
        if (cueIds != null) cueIds.Clear();
    }
}
