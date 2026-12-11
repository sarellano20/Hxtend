import { buildHttpUrl, getRealtimePort, getRequestHost } from "../../../utils/network";

const HXTEND_SERVER_HOST = process.env.HXTEND_SERVER_HOST || "192.168.8.237";

function normalizeIdentity(value) {
  return String(value || "")
    .trim()
    .toLowerCase()
    .replace(/^unity-xreal-/, "")
    .replace(/^xreal-/, "");
}

function getName(device) {
  return String(device?.deviceName || device?.name || "HXTEND Glasses").trim();
}

function normalizeDisplayName(device) {
  return getName(device).replace(/\s+/g, " ").toLowerCase();
}

function getConnectionState(device) {
  if (!device || typeof device !== "object") return null;

  for (const key of ["connected", "isConnected", "online", "isOnline"]) {
    if (typeof device[key] === "boolean") return device[key];
  }

  const rawState = device.connectionState ?? device.state ?? device.status;
  if (rawState === undefined || rawState === null || rawState === "") return null;
  if (typeof rawState === "number") return rawState === 1;

  const state = String(rawState).trim().toLowerCase();
  if (/^\d+$/.test(state)) return Number(state) === 1;
  if (["connected", "online", "ready", "active"].includes(state)) return true;
  if (["disconnected", "offline", "not_connected", "inactive"].includes(state)) {
    return false;
  }

  return null;
}

function hardKeys(device) {
  return [
    device?.socketId,
    device?.deviceId,
    device?.id,
    device?.serialNumber,
    device?.macAddress,
    device?.udid,
  ]
    .map(normalizeIdentity)
    .filter(Boolean);
}

function hasStableIdentity(device) {
  const explicitIdentity = [
    device?.deviceId,
    device?.serialNumber,
    device?.macAddress,
    device?.udid,
  ].some((value) => normalizeIdentity(value));
  const socketId = String(device?.socketId || "").trim().toLowerCase();
  return explicitIdentity || socketId.startsWith("unity-xreal-");
}

function sameDevice(first, second) {
  const firstKeys = hardKeys(first);
  const secondKeys = hardKeys(second);
  if (firstKeys.some((key) => secondKeys.includes(key))) return true;

  const firstName = normalizeDisplayName(first);
  const secondName = normalizeDisplayName(second);
  if (!firstName || firstName !== secondName) return false;

  // The XREAL status service can publish the same Beam once through its
  // connection reporter and once through the Unity status heartbeat. Those
  // records occasionally receive different transport ids, but share the
  // configured dashboard name. Treat that name as the final alias so one
  // physical Beam never renders as two cards.
  return true;
}

function dedupeDevices(devices) {
  const unique = [];
  (Array.isArray(devices) ? devices : []).forEach((device) => {
    const matchIndex = unique.findIndex((entry) => sameDevice(entry, device));
    const previous = matchIndex >= 0 ? unique[matchIndex] : null;
    const connected =
      getConnectionState(device) ?? getConnectionState(previous) ?? false;
    const merged = {
      ...(previous || {}),
      ...device,
      monitorLayout: device?.monitorLayout || previous?.monitorLayout || null,
      connected,
      status: connected ? 1 : 0,
    };
    if (matchIndex >= 0) unique[matchIndex] = merged;
    else unique.push(merged);
  });
  return unique;
}

export default async function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Content-Type", "application/json");

  try {
    const response = await fetch(buildHttpUrl(getRequestHost(req), getRealtimePort(), "/xreal/status"), {
      method: "GET",
    });

    const text = await response.text();

    if (response.ok) {
      try {
        const parsed = JSON.parse(text);
        if (Array.isArray(parsed?.data)) {
          parsed.data = dedupeDevices(parsed.data).filter(
            (device) => !!device?.connected || Number(device?.status) === 1
          );
          return res.status(200).json(parsed);
        }
      } catch {
        // If the realtime server returns unexpected text, preserve the original response.
      }

      return res.status(200).send(text);
    }
  } catch (error) {
    // Fall through to the XREAL gate fallback below.
  }

  try {
    const gateResponse = await fetch(`http://${HXTEND_SERVER_HOST}:8765/status`, {
      method: "GET",
      cache: "no-store",
    });
    const gate = await gateResponse.json();
    const connected = !!gate.connected;

    return res.status(200).json({
      status: "ok",
      data: [
        {
          socketId: `xreal-gate-${HXTEND_SERVER_HOST}`,
          id: `xreal-gate-${HXTEND_SERVER_HOST}`,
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
    // Device discovery is an optional live source. Keep the dashboard
    // consumable while the realtime service or gateway reconnects.
    return res.status(200).json({
      status: "ok",
      data: [],
      degraded: true,
    });
  }
}
