using UnityEngine;

public static class HxtendStreamSurfaceUtility
{
    private static readonly Vector3 StreamCenterLocalPosition = new Vector3(0f, -0.015f, -0.205f);

    public static GameObject CreateOrConfigureStreamSurface(Transform parent, string name, string url, float width, float height)
    {
        if (parent == null)
            return null;

        string anchorName = name + "_NativeStreamAnchor";
        if (string.IsNullOrWhiteSpace(url))
        {
            Transform emptyAnchor = parent.Find(anchorName);
            if (emptyAnchor != null)
                emptyAnchor.gameObject.SetActive(false);

            return null;
        }

        Transform existing = parent.Find(anchorName);
        GameObject anchor = existing != null ? existing.gameObject : new GameObject(anchorName);
        anchor.SetActive(true);
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = StreamCenterLocalPosition;
        anchor.transform.localRotation = Quaternion.identity;
        anchor.transform.localScale = Vector3.one;

        Transform surfaceTransform = anchor.transform.Find("NativeStreamSurface");
        GameObject surface = surfaceTransform != null ? surfaceTransform.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
        surface.name = "NativeStreamSurface";
        surface.transform.SetParent(anchor.transform, false);
        surface.transform.localPosition = Vector3.zero;
        surface.transform.localRotation = Quaternion.identity;
        surface.transform.localScale = new Vector3(width, height, 0.006f);

        Collider collider = surface.GetComponent<Collider>();
        if (collider != null)
            Object.Destroy(collider);

        Renderer renderer = surface.GetComponent<Renderer>();
        if (renderer != null && renderer.sharedMaterial == null)
            renderer.sharedMaterial = CreateBlackMaterial();

        HxtendWebRtcJpegStreamView oldWebRtcView = surface.GetComponent<HxtendWebRtcJpegStreamView>();
        if (oldWebRtcView != null)
        {
            oldWebRtcView.enabled = false;
            Object.Destroy(oldWebRtcView);
        }

        HxtendBeamMjpegStreamView streamView = surface.GetComponent<HxtendBeamMjpegStreamView>();
        if (streamView == null)
            streamView = surface.AddComponent<HxtendBeamMjpegStreamView>();

        streamView.Configure(url, renderer);
        return anchor;
    }

    public static bool ReplaceLegacyMonitorFeed(GameObject monitorRoot, float width, float height)
    {
        if (monitorRoot == null || monitorRoot.name.ToLowerInvariant().Contains("aitrol"))
            return false;

        bool replaced = false;
        string replacementUrl = null;
        HxtendDeferredWebViewLoader[] loaders = monitorRoot.GetComponentsInChildren<HxtendDeferredWebViewLoader>(true);
        for (int i = 0; i < loaders.Length; i++)
        {
            HxtendDeferredWebViewLoader loader = loaders[i];
            if (loader == null || !loader.StretchFeedToViewport)
                continue;

            string url = string.IsNullOrWhiteSpace(loader.InitialUrl) ? GuessFeedUrl(monitorRoot.name) : loader.InitialUrl;
            replacementUrl = url;
            loader.enabled = false;

            Object.Destroy(loader.gameObject);
            replaced = true;
        }

        if (replaced)
        {
            CreateOrConfigureStreamSurface(monitorRoot.transform, monitorRoot.name, replacementUrl ?? GuessFeedUrl(monitorRoot.name), width, height);
        }
        else
        {
            string url = GuessFeedUrl(monitorRoot.name);
            CreateOrConfigureStreamSurface(monitorRoot.transform, monitorRoot.name, url, width, height);
            replaced = true;
        }

        return replaced;
    }

    private static string GuessFeedUrl(string objectName)
    {
        bool isMonitorTwo = !string.IsNullOrWhiteSpace(objectName) &&
                            (objectName.Contains("Two") || objectName.Contains("_2") || objectName.Contains(" 2"));
        string fallback = isMonitorTwo ? "http://192.168.8.221:8002/feed" : "http://192.168.8.221:8001/feed";
        return HxtendQrPairingClient.GetStoredFeedUrl(isMonitorTwo ? 2 : 1, fallback);
    }

    private static Material CreateBlackMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
                        Shader.Find("Unlit/Color") ??
                        Shader.Find("Standard");
        Material material = new Material(shader)
        {
            name = "HxtendNativeStreamWaitingMaterial",
            color = Color.black
        };

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.black);

        return material;
    }
}
