const store =
  globalThis.__hxtendDeviceStore ||
  (globalThis.__hxtendDeviceStore = {
    devices: [],
    lastId: 1,
  });

let devices = store.devices;

const STALE_AFTER_MS = 12000;

export function getDevices() {
  return devices;
}

function normalizeDeviceType(devicetype) {
  const value = String(devicetype || "").toLowerCase().trim();
  if (value === "tablet") return "tablet";
  if (value === "desktop" || value === "computer") return "computer";
  if (value === "holo") return "holo";
  return "phone";
}

function normalizeName(name, fallback = "Connected Device") {
  const clean = String(name || "").trim();
  return clean || fallback;
}

export function addDevice({
  id,
  name,
  devicetype,
  userAgent,
  streamUrl,
  host,
} = {}) {
  const requestedId = id ? String(id) : "";
  const existingIndex = requestedId
    ? devices.findIndex((d) => String(d.id) === requestedId)
    : -1;

  if (existingIndex !== -1) {
    devices[existingIndex] = {
      ...devices[existingIndex],
      name: normalizeName(name, devices[existingIndex].name),
      devicetype: normalizeDeviceType(devicetype || devices[existingIndex].devicetype),
      userAgent: userAgent || devices[existingIndex].userAgent || "",
      streamUrl: streamUrl || devices[existingIndex].streamUrl || "",
      host: host || devices[existingIndex].host || "",
      status: 1,
      connected: true,
      lastSeen: Date.now(),
      updatedAt: Date.now(),
    };

    return devices[existingIndex];
  }

  const newDevice = {
    id: requestedId || store.lastId++,
    name: normalizeName(name),
    devicetype: normalizeDeviceType(devicetype),
    status: 1,
    connected: true,
    userAgent: userAgent || "",
    streamUrl: streamUrl || "",
    host: host || "",
    lastSeen: Date.now(),
    createdAt: Date.now(),
    updatedAt: Date.now(),
  };

  devices.push(newDevice);
  store.devices = devices;
  return newDevice;
}

export function disconnectDevice(id) {
  const index = devices.findIndex((d) => String(d.id) === String(id));
  if (index === -1) return null;

  devices[index] = {
    ...devices[index],
    status: 0,
    connected: false,
    updatedAt: Date.now(),
  };

  return devices[index];
}

export function removeDevice(id) {
  const initialLength = devices.length;
  devices = devices.filter((d) => String(d.id) !== String(id));
  store.devices = devices;
  return devices.length !== initialLength;
}

export function getLastDevice() {
  return devices[devices.length - 1] || null;
}

export function updateDevice({ id, name, status, devicetype, streamUrl, host, userAgent }) {
  const index = devices.findIndex((d) => String(d.id) === String(id));
  if (index === -1) return null;

  const connected =
    status === undefined || status === null ? true : Number(status) === 1;

  devices[index] = {
    ...devices[index],
    name: name || devices[index].name,
    devicetype: devicetype
      ? normalizeDeviceType(devicetype)
      : devices[index].devicetype,
    streamUrl: streamUrl || devices[index].streamUrl || "",
    host: host || devices[index].host || "",
    userAgent: userAgent || devices[index].userAgent || "",
    status: connected ? 1 : 0,
    connected,
    lastSeen: connected ? Date.now() : devices[index].lastSeen,
    updatedAt: Date.now(),
  };

  return devices[index];
}

export function markStaleDevices() {
  const now = Date.now();
  devices = devices.map((device) => {
    if (Number(device.status) !== 1) return device;
    if (!device.lastSeen || now - Number(device.lastSeen) <= STALE_AFTER_MS) {
      return device;
    }

    return {
      ...device,
      status: 0,
      connected: false,
      updatedAt: now,
    };
  });

  store.devices = devices;
  return devices;
}
