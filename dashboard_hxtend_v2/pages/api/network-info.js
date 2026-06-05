import os from "os";
import { buildHttpUrl, getRequestHost, isLocalHost } from "../../utils/network";

function getLanAddresses() {
  const interfaces = os.networkInterfaces();
  const addresses = [];

  Object.entries(interfaces).forEach(([name, entries]) => {
    (entries || []).forEach((entry) => {
      if (entry.family !== "IPv4" || entry.internal) return;
      addresses.push({
        name,
        address: entry.address,
      });
    });
  });

  return addresses;
}

function pickBestAddress(addresses) {
  const preferred = addresses.find((item) => /^192\.168\./.test(item.address));
  return preferred || addresses[0] || null;
}

export default function handler(req, res) {
  try {
    const requestHost = getRequestHost(req);
    const port = Number(req.query.port || 3000);
    const path = String(req.query.path || "/mobile-stream");
    const addresses = getLanAddresses();
    const preferred = pickBestAddress(addresses);
    const host = isLocalHost(requestHost)
      ? preferred?.address || requestHost
      : requestHost;

    return res.status(200).json({
      status: "ok",
      host,
      port,
      addresses,
      mobileStreamUrl: buildHttpUrl(host, port, path),
      sameNetworkHint:
        "Connect the phone or tablet to the same Wi-Fi/network as this dashboard before opening the QR link.",
    });
  } catch (error) {
    console.error("API /network-info error:", error);

    return res.status(500).json({
      status: "error",
      message: error.message || "Internal server error",
    });
  }
}
