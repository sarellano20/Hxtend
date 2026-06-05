import { buildHttpUrl, getRequestHost } from "../../../utils/network";

export default async function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Content-Type", "application/json");

  try {
    const response = await fetch(buildHttpUrl(getRequestHost(req), 8000, "/xreal/status"), {
      method: "GET",
    });

    const text = await response.text();

    if (response.ok) {
      return res.status(200).send(text);
    }
  } catch (error) {
    // Fall through to the XREAL gate fallback below.
  }

  try {
    const gateResponse = await fetch("http://192.168.8.221:8765/status", {
      method: "GET",
      cache: "no-store",
    });
    const gate = await gateResponse.json();
    const connected = !!gate.connected;

    return res.status(200).json({
      status: "ok",
      data: [
        {
          socketId: "xreal-gate-192.168.8.221",
          id: "xreal-gate-192.168.8.221",
          name: gate.name || "HXTEND XREAL Ultra 2",
          deviceName: gate.name || "HXTEND XREAL Ultra 2",
          devicetype: "holo",
          connected,
          status: connected ? 1 : 0,
          battery: 0,
          connectedSeconds: 0,
          lastSeen: connected ? Date.now() : null,
        },
      ],
    });
  } catch (error) {
    return res.status(500).json({
      status: "error",
      message: error.message,
    });
  }
}
