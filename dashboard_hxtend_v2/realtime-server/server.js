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

function emitXrealDevices() {
  const devices = Object.values(xrealDevices);

  io.emit("xreal_status_changed", {
    status: "ok",
    data: devices,
  });
}

function updateXrealDevice(socketId, data = {}) {
  const current = xrealDevices[socketId] || {};

  xrealDevices[socketId] = {
    socketId,
    connected: true,
    deviceName: data.deviceName || current.deviceName || "HXTEND Glasses",
    battery: Number(data.battery ?? current.battery ?? 0),
    connectedSeconds: Number(data.connectedSeconds ?? current.connectedSeconds ?? 0),
    lastSeen: Date.now(),
    status: 1,
    devicetype: "holo",
    id: socketId,
    name: data.deviceName || current.deviceName || "HXTEND Glasses",
  };

  console.log("Updated xrealDevices:", xrealDevices);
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

  const devices = Object.values(xrealDevices);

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
    data: Object.values(xrealDevices),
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
    data: Object.values(xrealDevices),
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
    data: Object.values(xrealDevices),
  });
});

const PORT = 8000;

server.listen(PORT, "0.0.0.0", () => {
  console.log(`Realtime server running on http://0.0.0.0:${PORT}`);
});

setInterval(cleanDisconnectedDevices, 2000);
