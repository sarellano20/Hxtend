export function getBrowserHost(fallback = "localhost") {
  if (typeof window !== "undefined" && window.location?.hostname) {
    return window.location.hostname;
  }

  return fallback;
}

export function getRequestHost(req, fallback = "localhost") {
  const host = req?.headers?.["x-forwarded-host"] || req?.headers?.host || fallback;
  return String(host).split(",")[0].trim().replace(/:\d+$/, "") || fallback;
}

export function buildHttpUrl(host, port, path = "") {
  const safePath = path.startsWith("/") ? path : `/${path}`;
  return `http://${host}:${port}${safePath}`;
}

export function buildBrowserHttpUrl(port, path = "") {
  return buildHttpUrl(getBrowserHost(), port, path);
}

export function isLocalHost(host) {
  const normalized = String(host || "").toLowerCase().trim();
  return (
    normalized === "localhost" ||
    normalized === "127.0.0.1" ||
    normalized === "::1" ||
    normalized === "0.0.0.0"
  );
}
