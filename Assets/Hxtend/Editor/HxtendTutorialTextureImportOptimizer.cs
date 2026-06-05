using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class HxtendTutorialTextureImportOptimizer
{
    private const string TutorialTextureRoot = "Assets/Resources/HxtendTutorial/";

    static HxtendTutorialTextureImportOptimizer()
    {
        EditorApplication.delayCall += OptimizeTutorialTextures;
    }

    private static void OptimizeTutorialTextures()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TutorialTextureRoot });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            OptimizeTexture(path);
        }
    }

    private static void OptimizeTexture(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        bool changed = false;

        if (importer.textureType != TextureImporterType.Default)
        {
            importer.textureType = TextureImporterType.Default;
            changed = true;
        }

        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            changed = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }

        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }

        if (importer.maxTextureSize < 2048)
        {
            importer.maxTextureSize = 2048;
            changed = true;
        }

        TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
        changed |= ApplyPlatformSettings(ref android, "Android", 2048);
        importer.SetPlatformTextureSettings(android);

        TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings("Standalone");
        changed |= ApplyPlatformSettings(ref standalone, "Standalone", 2048);
        importer.SetPlatformTextureSettings(standalone);

        if (changed)
            importer.SaveAndReimport();
    }

    private static bool ApplyPlatformSettings(ref TextureImporterPlatformSettings settings, string platformName, int maxSize)
    {
        bool changed = false;

        if (settings.name != platformName)
        {
            settings.name = platformName;
            changed = true;
        }

        if (!settings.overridden)
        {
            settings.overridden = true;
            changed = true;
        }

        if (settings.maxTextureSize < maxSize)
        {
            settings.maxTextureSize = maxSize;
            changed = true;
        }

        if (settings.format != TextureImporterFormat.RGBA32)
        {
            settings.format = TextureImporterFormat.RGBA32;
            changed = true;
        }

        if (settings.textureCompression != TextureImporterCompression.Uncompressed)
        {
            settings.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }

        if (settings.compressionQuality != 100)
        {
            settings.compressionQuality = 100;
            changed = true;
        }

        return changed;
    }
}
