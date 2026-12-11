const express = require("express");
const cors = require("cors");
const http = require("http");
const { Server } = require("socket.io");

const app = express();

app.use(cors({
  origin: "*",
  methods: ["GET", "POST", "OPTIONS"],
}));

app.use(express.json());

app.use((req, res, next) => {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "GET,POST,OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Origin, X-Requested-With, Content-Type, Accept");
  if (req.method === "OPTIONS") {
    return res.sendStatus(200);
  }
  next();
});

const server = http.createServer(app);

const io = new Server(server, {
  cors: {
    origin: "*",
    methods: ["GET", "POST"],
    credentials: false,
  },
  transports: ["polling", "websocket"],
});

// ===== MULTIPLES DISPOSITIVOS =====
let xrealDevices = {};

function normalizeXrealIdentity(value) {
  return String(value || "")
    .trim()
    .toLowerCase()
    .replace(/^unity-xreal-/, "")
    .replace(/^xreal-/, "");
}

function xrealIdentityCandidates(data = {}) {
  return [
    data.socketId,
    data.deviceId,
    data.id,
    data.serialNumber,
    data.macAddress,
    data.udid,
  ]
    .map(normalizeXrealIdentity)
    .filter(Boolean);
}

function hasStableXrealIdentity(data = {}) {
  const explicitIdentity = [
    data.deviceId,
    data.serialNumber,
    data.macAddress,
    data.udid,
  ].some((value) => normalizeXrealIdentity(value));
  const socketId = String(data.socketId || "").trim().toLowerCase();

  // Unity profiles use unity-xreal-* as a stable alias. HTTP ids are
  // generated for anonymous callers and must not prevent same-device merge.
  return explicitIdentity || socketId.startsWith("unity-xreal-");
}

function isStableXrealSocketId(value) {
  return String(value || "").trim().toLowerCase().startsWith("unity-xreal-");
}

function sameXrealDevice(first, second) {
  const firstIds = xrealIdentityCandidates(first);
  const secondIds = xrealIdentityCandidates(second);
  if (firstIds.some((id) => secondIds.includes(id))) return true;

  const firstName = normalizeXrealIdentity(first?.deviceName || first?.name);
  const secondName = normalizeXrealIdentity(second?.deviceName || second?.name);
  if (!firstName || firstName !== secondName) return false;

  // The connection reporter and the Unity heartbeat can publish the same
  // Beam through different transport identities. The configured dashboard
  // name is the user-facing identity, so one name must render as one card.
  // Separate Beam Pros should be given separate profile names.
  return true;
}

function uniqueXrealDevices() {
  const unique = [];
  Object.values(xrealDevices).forEach((device) => {
    const matchIndex = unique.findIndex((entry) => sameXrealDevice(entry, device));
    const previous = matchIndex >= 0 ? unique[matchIndex] : null;
    const connected =
      typeof device?.connected === "boolean"
        ? device.connected
        : typeof previous?.connected === "boolean"
        ? previous.connected
        : false;
    const merged = {
      ...(previous || {}),
      ...device,
      monitorLayout: device.monitorLayout || previous?.monitorLayout || null,
      connected,
      status: connected ? 1 : 0,
    };
    if (matchIndex >= 0) unique[matchIndex] = merged;
    else unique.push(merged);
  });
  return unique;
}

function emitXrealDevices() {
  const devices = uniqueXrealDevices();

  io.emit("xreal_status_changed", {
    status: "ok",
    data: devices,
  });
}

function updateXrealDevice(socketId, data = {}) {
  const matchingSocketIds = Object.keys(xrealDevices).filter(
    (candidate) =>
      candidate !== socketId &&
      sameXrealDevice(xrealDevices[candidate], data)
  );
  const stableMatch = matchingSocketIds.find(
    (candidate) =>
      isStableXrealSocketId(candidate) ||
      hasStableXrealIdentity(xrealDevices[candidate])
  );
  const canonicalSocketId =
    stableMatch && !hasStableXrealIdentity(data) ? stableMatch : socketId;
  const current = matchingSocketIds.reduce(
    (merged, candidate) => ({ ...merged, ...(xrealDevices[candidate] || {}) }),
    { ...(xrealDevices[canonicalSocketId] || {}), ...(xrealDevices[socketId] || {}) }
  );

  // Collapse every alias found in this update, not only the first one. This
  // repairs duplicates left by older reporters while preserving separate
  // Beam Pros when their stable identities differ.
  matchingSocketIds.forEach((candidate) => {
    if (candidate !== canonicalSocketId) delete xrealDevices[candidate];
  });
  if (canonicalSocketId !== socketId) delete xrealDevices[socketId];

  xrealDevices[canonicalSocketId] = {
    socketId: canonicalSocketId,
    deviceId: data.deviceId || current.deviceId || "",
    connected: true,
    deviceName: data.deviceName || current.deviceName || "HXTEND Glasses",
    battery: Number(data.battery ?? current.battery ?? 0),
    connectedSeconds: Number(data.connectedSeconds ?? current.connectedSeconds ?? 0),
    lastSeen: Date.now(),
    status: 1,
    devicetype: "holo",
    id: canonicalSocketId,
    name: data.deviceName || current.deviceName || "HXTEND Glasses",
    monitorLayout: data.monitorLayout || current.monitorLayout || null,
  };

  console.log("Updated xrealDevices:", uniqueXrealDevices());
  emitXrealDevices();
}

function cleanDisconnectedDevices() {
  const now = Date.now();
  let changed = false;

  Object.keys(xrealDevices).forEach((socketId) => {
    const device = xrealDevices[socketId];
    if (device.lastSeen && now - device.lastSeen > 10000 && device.connected !== false) {
      xrealDevices[socketId] = {
        ...device,
        connected: false,
        status: 0,
      };
      changed = true;
    }
  });

  if (changed) {
    emitXrealDevices();
  }
}

io.on("connection", (socket) => {
  console.log("Socket client connected:", socket.id);

  socket.on("disconnect", (reason) => {
    console.log("Socket disconnected:", socket.id, reason);

    if (xrealDevices[socket.id]) {
      xrealDevices[socket.id] = {
        ...xrealDevices[socket.id],
        connected: false,
        status: 0,
        lastSeen: Date.now(),
      };
      emitXrealDevices();
    }
  });
});

app.get("/", (req, res) => {
  res.send("Realtime XREAL server is running");
});

app.get("/xreal/status", (req, res) => {
  cleanDisconnectedDevices();

  const devices = uniqueXrealDevices();

  console.log("GET /xreal/status ->", devices);

  res.json({
    status: "ok",
    data: devices,
  });
});

app.post("/xreal/connect", (req, res) => {
  console.log("POST /xreal/connect ->", req.body);

  const socketId = req.body.socketId || `http-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
  updateXrealDevice(socketId, req.body || {});

  res.json({
    status: "ok",
    data: uniqueXrealDevices(),
  });
});

app.post("/xreal/status-update", (req, res) => {
  console.log("POST /xreal/status-update ->", req.body);

  const socketId = req.body.socketId;
  if (!socketId) {
    return res.status(400).json({
      status: "error",
      message: "socketId is required",
    });
  }

  updateXrealDevice(socketId, req.body || {});

  res.json({
    status: "ok",
    data: uniqueXrealDevices(),
  });
});

app.post("/xreal/disconnect", (req, res) => {
  console.log("POST /xreal/disconnect ->", req.body);

  const socketId = req.body.socketId;
  if (socketId && xrealDevices[socketId]) {
    xrealDevices[socketId] = {
      ...xrealDevices[socketId],
      connected: false,
      status: 0,
      lastSeen: Date.now(),
    };
  }

  emitXrealDevices();

  res.json({
    status: "ok",
    data: uniqueXrealDevices(),
  });
});

const PORT = Number(process.env.HXTEND_REALTIME_PORT || process.env.NEXT_PUBLIC_HXTEND_REALTIME_PORT || 8000);

server.listen(PORT, "0.0.0.0", () => {
  console.log(`Realtime server running on http://0.0.0.0:${PORT}`);
});

setInterval(cleanDisconnectedDevices, 2000);
