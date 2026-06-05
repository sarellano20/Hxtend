using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class HxtendAudioImportOptimizer
{
    private static readonly string[] PromptAudioPaths =
    {
        "Assets/Hxtend/Audio/welcome_to_hxtend.aiff",
        "Assets/Hxtend/Audio/select_your_profile.aiff",
        "Assets/Hxtend/Audio/welcome_doctor.aiff",
        "Assets/Hxtend/Audio/connect_processor.aiff"
    };

    static HxtendAudioImportOptimizer()
    {
        EditorApplication.delayCall += OptimizePromptAudio;
    }

    private static void OptimizePromptAudio()
    {
        for (int i = 0; i < PromptAudioPaths.Length; i++)
            Optimize(PromptAudioPaths[i]);
    }

    private static void Optimize(string assetPath)
    {
        AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null)
            return;

        bool changed = false;

        if (importer.loadInBackground)
        {
            importer.loadInBackground = false;
            changed = true;
        }

        if (!importer.forceToMono)
        {
            importer.forceToMono = true;
            changed = true;
        }

        AudioImporterSampleSettings defaultSettings = importer.defaultSampleSettings;
        changed |= ApplyPromptSettings(ref defaultSettings);
        importer.defaultSampleSettings = defaultSettings;

        AudioImporterSampleSettings androidSettings = importer.GetOverrideSampleSettings("Android");
        changed |= ApplyPromptSettings(ref androidSettings);
        importer.SetOverrideSampleSettings("Android", androidSettings);

        if (changed)
            importer.SaveAndReimport();
    }

    private static bool ApplyPromptSettings(ref AudioImporterSampleSettings settings)
    {
        bool changed = false;

        if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            changed = true;
        }

        if (!settings.preloadAudioData)
        {
            settings.preloadAudioData = true;
            changed = true;
        }

        if (settings.compressionFormat != AudioCompressionFormat.ADPCM)
        {
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
            changed = true;
        }

        if (settings.quality < 0.98f)
        {
            settings.quality = 1f;
            changed = true;
        }

        return changed;
    }
}
