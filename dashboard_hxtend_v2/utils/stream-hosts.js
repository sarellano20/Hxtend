const DEFAULT_CAMERA_STREAM_HOST = "192.168.8.237";
const DEFAULT_DASHBOARD_HOST = "192.168.8.237";

function getHostname(value) {
  const text = String(value || "").trim();
  if (!text) return "";

  try {
    const url = new URL(/^[a-z]+:\/\//i.test(text) ? text : `http://${text}`);
    return url.hostname.replace(/^\[|\]$/g, "").toLowerCase();
  } catch (_) {
    return text.toLowerCase().replace(/:\d+$/, "");
  }
}

export function getCameraStreamHost() {
  const configuredDashboardHost =
    process.env.HXTEND_DASHBOARD_HOST ||
    process.env.NEXT_PUBLIC_HXTEND_DASHBOARD_HOST ||
    DEFAULT_DASHBOARD_HOST;
  const explicitCameraHost =
    process.env.HXTEND_CAMERA_STREAM_HOST ||
    process.env.NEXT_PUBLIC_HXTEND_CAMERA_STREAM_HOST;
  if (
    explicitCameraHost &&
    getHostname(explicitCameraHost) !== getHostname(configuredDashboardHost)
  ) {
    return getHostname(explicitCameraHost);
  }

  const configuredStreamHost =
    process.env.HXTEND_STREAM_HOST || process.env.NEXT_PUBLIC_HXTEND_STREAM_HOST;
  if (!configuredStreamHost) return DEFAULT_CAMERA_STREAM_HOST;

  // The Ubuntu host serves both the dashboard and monitor feeds by default.
  if (getHostname(configuredStreamHost) === getHostname(configuredDashboardHost))
    return DEFAULT_CAMERA_STREAM_HOST;

  return getHostname(configuredStreamHost);
}
