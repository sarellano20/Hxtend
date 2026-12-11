using UnityEngine;

// Put this component on a scene object before building the glasses app. The
// values are read by the pairing client, heartbeat reporter and dashboard
// command bridge, so every Beam Pro can have a stable editable identity.
[DisallowMultipleComponent]
public sealed class HxtendXrealDeviceProfile : MonoBehaviour
{
    [Header("Dashboard identity")]
    [Tooltip("Name shown on the dashboard XREAL device card and command modal.")]
    [SerializeField] private string deviceName = "HXTEND Glasses";

    [Tooltip("Optional stable id. Leave blank to use the hardware id of this device.")]
    [SerializeField] private string deviceId = "";

    public string DeviceName => string.IsNullOrWhiteSpace(deviceName)
        ? "HXTEND Glasses"
        : deviceName.Trim();

    public string DeviceId => deviceId == null ? string.Empty : deviceId.Trim();

    public static HxtendXrealDeviceProfile FindConfigured()
    {
        return FindObjectOfType<HxtendXrealDeviceProfile>(true);
    }

    public static string ResolveDeviceName(string fallback)
    {
        HxtendXrealDeviceProfile profile = FindConfigured();
        return profile != null && !string.IsNullOrWhiteSpace(profile.DeviceName)
            ? profile.DeviceName
            : string.IsNullOrWhiteSpace(fallback) ? "HXTEND Glasses" : fallback.Trim();
    }

    public static string ResolveDeviceId(string fallback)
    {
        HxtendXrealDeviceProfile profile = FindConfigured();
        return profile != null && !string.IsNullOrWhiteSpace(profile.DeviceId)
            ? profile.DeviceId
            : string.IsNullOrWhiteSpace(fallback) ? SystemInfo.deviceUniqueIdentifier : fallback.Trim();
    }

    public static string ResolveSocketId(string fallback)
    {
        string id = ResolveDeviceId(fallback);
        string socketId = id.StartsWith("unity-xreal-", System.StringComparison.OrdinalIgnoreCase)
            ? id
            : "unity-xreal-" + id;
        string instanceToken = ResolveInstanceToken();

        // DeviceId is the shared dashboard identity. Append a per-device token
        // to the socket identity so same-ID glasses can receive the same action
        // independently.
        if (string.IsNullOrWhiteSpace(instanceToken) ||
            string.Equals(id, instanceToken, System.StringComparison.OrdinalIgnoreCase))
            return socketId;

        string suffix = "-" + instanceToken;
        return socketId.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase)
            ? socketId
            : socketId + suffix;
    }

    private static string ResolveInstanceToken()
    {
        const string preferenceKey = "HxtendXrealDeviceProfile.InstanceToken";
        string hardwareId = SystemInfo.deviceUniqueIdentifier;
        if (!string.IsNullOrWhiteSpace(hardwareId))
            return hardwareId.Trim();

        string token = PlayerPrefs.GetString(preferenceKey, string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            token = System.Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(preferenceKey, token);
            PlayerPrefs.Save();
        }

        return token;
    }

}
