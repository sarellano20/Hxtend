const path = require("path");
const fs = require("fs");
const { spawn } = require("child_process");

const isWindows = process.platform === "win32";
const nextCli = path.join(__dirname, "..", "node_modules", "next", "dist", "bin", "next");
const peerCli = path.join(__dirname, "..", "node_modules", "peer", "dist", "bin", "peerjs.js");
const mediamtxCli = path.join(
  __dirname,
  "..",
  "..",
  "tools",
  "mediamtx",
  "mediamtx.exe"
);
const mediamtxConfig = path.join(
  __dirname,
  "..",
  "..",
  "tools",
  "mediamtx",
  "mediamtx-hxtend.yml"
);
const rtspPublisherScript = path.join(__dirname, "start-rtsp-publishers.js");
const host = process.env.HOST || "0.0.0.0";
const port = process.env.PORT || "3000";
const dashboardHost =
  process.env.HXTEND_DASHBOARD_HOST ||
  process.env.NEXT_PUBLIC_HXTEND_DASHBOARD_HOST ||
  "192.168.8.237";

function normalizedHost(value) {
  const text = String(value || "").trim();
  if (!text) return "";
  try {
    return new URL(/^[a-z]+:\/\//i.test(text) ? text : `http://${text}`).hostname.toLowerCase();
  } catch (_) {
    return text.toLowerCase().replace(/:\d+$/, "");
  }
}

const legacyStreamHost =
  process.env.HXTEND_CAMERA_STREAM_HOST ||
  process.env.HXTEND_STREAM_HOST ||
  process.env.NEXT_PUBLIC_HXTEND_CAMERA_STREAM_HOST ||
  process.env.NEXT_PUBLIC_HXTEND_STREAM_HOST;
const cameraStreamHost =
  (legacyStreamHost && normalizedHost(legacyStreamHost) !== normalizedHost(dashboardHost)
    ? legacyStreamHost
    : "192.168.8.237");

const sharedEnv = {
  ...process.env,
  HOST: host,
  PORT: port,
  HXTEND_CAMERA_STREAM_HOST: cameraStreamHost,
  HXTEND_STREAM_HOST: cameraStreamHost,
  NEXT_PUBLIC_HXTEND_STREAM_HOST: cameraStreamHost,
  HXTEND_DASHBOARD_HOST: dashboardHost,
  HTTPS: "0",
  NEXT_PUBLIC_DASHBOARD_PROTOCOL: "http",
};

const processes = [
  ...(isWindows && fs.existsSync(mediamtxCli) && fs.existsSync(mediamtxConfig)
    ? [
        {
          name: "rtsp-server",
          command: mediamtxCli,
          args: [mediamtxConfig],
        },
        {
          name: "rtsp-publishers",
          command: process.execPath,
          args: [rtspPublisherScript],
        },
      ]
    : []),
  {
    name: "dashboard",
    command: process.execPath,
    args: [nextCli, "dev", "-H", host, "-p", port],
  },
  {
    name: "realtime",
    command: process.execPath,
    args: ["realtime-server/server.js"],
  },
  {
    name: "peer",
    command: process.execPath,
    args: [peerCli, "--port", "9001", "--key", "peerjs", "--path", "/"],
  },
];

let shuttingDown = false;
const services = new Map();

function stopChildTree(child) {
  if (!child || child.killed || !child.pid) return;

  if (isWindows) {
    // child.kill() only terminates the direct Node child on Windows. The
    // realtime/peer descendants could otherwise survive and retain 8000/9001
    // after the .cmd window closes.
    spawn("taskkill", ["/PID", String(child.pid), "/T", "/F"], {
      stdio: "ignore",
      windowsHide: true,
    });
    return;
  }

  try {
    child.kill("SIGTERM");
  } catch (_) {
    // The process may already have exited.
  }
}

function stopAll(code = 0) {
  if (shuttingDown) return;
  shuttingDown = true;

  for (const service of services.values()) {
    if (service.restartTimer) clearTimeout(service.restartTimer);
    const child = service.child;
    stopChildTree(child);
  }

  setTimeout(() => process.exit(code), 180);
}

function launch(item) {
  if (shuttingDown) return;

  const service = services.get(item.name) || { restartDelay: 1000, child: null, restartTimer: null };
  const child = spawn(item.command, item.args, {
    env: sharedEnv,
    stdio: "inherit",
    // Invoke the local CLIs through Node directly. This avoids Windows
    // .cmd shims (and the spawn EINVAL they cause with shell:false).
    shell: false,
  });

  service.child = child;
  service.restartTimer = null;
  services.set(item.name, service);

  child.on("error", (error) => {
    console.error(`[${item.name}] failed to start: ${error.message}`);
    scheduleRestart(item, service);
  });

  child.on("exit", (code) => {
    if (shuttingDown) return;

    if (code && code !== 0) {
      console.error(`[${item.name}] exited with code ${code}; restarting service.`);
    }

    scheduleRestart(item, service);
  });
}

function scheduleRestart(item, service) {
  if (shuttingDown || service.restartTimer) return;

  const delay = service.restartDelay;
  service.restartDelay = Math.min(15000, Math.round(service.restartDelay * 1.7));
  service.restartTimer = setTimeout(() => {
    service.restartTimer = null;
    launch(item);
  }, delay);
  console.error(`[${item.name}] retrying in ${delay}ms.`);
}

for (const item of processes) launch(item);

process.on("SIGINT", () => stopAll(0));
process.on("SIGTERM", () => stopAll(0));
