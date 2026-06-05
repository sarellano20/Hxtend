using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

public static class HxtendAppBrandingConfigurator
{
    private const string IconLargePath = "Assets/Logos/Fondo phono-02.png";
    private const string IconSmallPath = "Assets/Logos/Fondo phono-03.png";
    private const string SplashLogoPath = "Assets/Hxtend/logo hxtend white.png";

    [MenuItem("Hxtend/Branding/Apply App Icon And Splash")]
    public static void ApplyAppIconAndSplash()
    {
        Texture2D iconLarge = LoadRequired<Texture2D>(IconLargePath);
        Texture2D iconSmall = LoadRequired<Texture2D>(IconSmallPath);
        Sprite splashLogo = LoadRequired<Sprite>(SplashLogoPath);

        PlayerSettings.productName = "HxtendXR";
        ApplyDefaultIcons(iconLarge);
        ApplyAndroidIcons(iconLarge, iconSmall);
        ApplySplashScreen(splashLogo);

        AssetDatabase.SaveAssets();
        Debug.Log("[Hxtend Branding] App icon and Unity splash logo configured.");
    }

    private static void ApplyDefaultIcons(Texture2D icon)
    {
        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Unknown);
        if (sizes == null || sizes.Length == 0)
            return;

        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, Enumerable.Repeat(icon, sizes.Length).ToArray());
    }

    private static void ApplyAndroidIcons(Texture2D iconLarge, Texture2D iconSmall)
    {
        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
        if (sizes != null && sizes.Length > 0)
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, Enumerable.Repeat(iconLarge, sizes.Length).ToArray());

        TryApplyAndroidPlatformIcons(AndroidPlatformIconKind.Legacy, iconLarge, null);
        TryApplyAndroidPlatformIcons(AndroidPlatformIconKind.Round, iconSmall, null);
        TryApplyAndroidPlatformIcons(AndroidPlatformIconKind.Adaptive, iconLarge, iconSmall);
    }

    private static void TryApplyAndroidPlatformIcons(PlatformIconKind kind, Texture2D primary, Texture2D secondary)
    {
        try
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            if (icons == null || icons.Length == 0)
                return;

            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null)
                    continue;

                Texture2D[] textures = secondary != null
                    ? new[] { primary, secondary }
                    : new[] { primary };
                icons[i].SetTextures(textures);
            }

            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("[Hxtend Branding] Android platform icon configuration skipped: " + exception.Message);
        }
    }

    private static void ApplySplashScreen(Sprite logo)
    {
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.02f, 0.025f, 0.03f, 1f);
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
        PlayerSettings.SplashScreen.logos = new[]
        {
            PlayerSettings.SplashScreenLogo.Create(2.0f, logo)
        };
    }

    private static T LoadRequired<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new System.IO.FileNotFoundException("Required branding asset not found: " + path);

        return asset;
    }
}
