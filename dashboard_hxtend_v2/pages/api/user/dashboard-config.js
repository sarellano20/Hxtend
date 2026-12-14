import fs from "fs";
import path from "path";
import { getCameraStreamHost } from "../../../utils/stream-hosts";

const DATA_DIR = path.join(process.cwd(), "data");
const DATA_FILE = path.join(DATA_DIR, "user-dashboard-config.json");
const MAX_DASHBOARD_MONITORS = 10;
const DASHBOARD_STREAM_HOST = getCameraStreamHost();

const PLAN_DEFINITIONS = {
  basic: {
    id: "basic",
    name: "Basic Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
  pro4: {
    id: "pro4",
    name: "Pro Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
  ultra6: {
    id: "ultra6",
    name: "Ultra Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
};

const DEFAULT_XR_LAYOUT_DISTANCE = 2.58;
const ALLOWED_XR_LAYOUT_PRESETS = new Set([
  "side-by-side",
  "stacked",
  "primary-left",
  "primary-right",
  "top-focus",
  "bottom-focus",
]);
const RUNTIME_XR_LAYOUT_PRESET = /^layout-(?:[1-9]|10)-[a-d]$/i;
const DEFAULT_XR_LAYOUT = {
  preset: "side-by-side",
  monitors: [
    {
      id: "monitor-1",
      x: -0.46,
      y: 0.03,
      z: DEFAULT_XR_LAYOUT_DISTANCE,
      inches: 43,
    },
    {
      id: "monitor-2",
      x: 0.46,
      y: 0.03,
      z: DEFAULT_XR_LAYOUT_DISTANCE,
      inches: 43,
    },
  ],
};

const XR_LAYOUT_PRESET_MONITORS = {
  "side-by-side": DEFAULT_XR_LAYOUT.monitors,
  stacked: [
    { id: "monitor-1", x: 0, y: 0.36, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
    { id: "monitor-2", x: 0, y: -0.27, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
  ],
  "primary-left": [
    { id: "monitor-1", x: -0.38, y: 0.05, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 55 },
    { id: "monitor-2", x: 0.48, y: 0.05, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
  ],
  "primary-right": [
    { id: "monitor-1", x: -0.48, y: 0.05, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
    { id: "monitor-2", x: 0.38, y: 0.05, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 55 },
  ],
  "top-focus": [
    { id: "monitor-1", x: 0, y: 0.34, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 55 },
    { id: "monitor-2", x: 0, y: -0.28, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
  ],
  "bottom-focus": [
    { id: "monitor-1", x: 0, y: 0.34, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 43 },
    { id: "monitor-2", x: 0, y: -0.28, z: DEFAULT_XR_LAYOUT_DISTANCE, inches: 55 },
  ],
};

function isAllowedXrLayoutPreset(value) {
  return ALLOWED_XR_LAYOUT_PRESETS.has(value) || RUNTIME_XR_LAYOUT_PRESET.test(value);
}

function runtimeArcLayoutMonitors(count) {
  const spacing = 1.48;
  const centerY = 0.18;
  const centerZ = 2.64;
  const center = (count - 1) / 2;

  return Array.from({ length: count }, (_, index) => {
    const slot = index - center;
    const distance = Math.abs(slot);
    return {
      id: `monitor-${index + 1}`,
      x: Number((slot * spacing).toFixed(3)),
      y: Number(centerY.toFixed(3)),
      z: Number((centerZ + distance * 0.16 + slot * slot * 0.015).toFixed(3)),
      inches: 43,
    };
  });
}

function ensureDataFile() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }

  if (!fs.existsSync(DATA_FILE)) {
    fs.writeFileSync(DATA_FILE, JSON.stringify({}, null, 2), "utf8");
  }
}

function readStore() {
  ensureDataFile();

  try {
    const raw = fs.readFileSync(DATA_FILE, "utf8");
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === "object" ? parsed : {};
  } catch (error) {
    console.log("readStore error:", error);
    return {};
  }
}

function writeStore(store) {
  ensureDataFile();
  fs.writeFileSync(DATA_FILE, JSON.stringify(store, null, 2), "utf8");
}

function normalizePlan(rawPlan) {
  const id = rawPlan?.id || "basic";
  return PLAN_DEFINITIONS[id] || PLAN_DEFINITIONS.basic;
}

function createMonitorLayoutForPlan(planId) {
  return Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => ({
    id: `monitor-${index + 1}`,
    title: "",
    locked: false,
    rtspUrl: "",
    feedUrl:
      index < 2 ? `http://${DASHBOARD_STREAM_HOST}:${8001 + index}/feed` : "",
  }));
}

function getAllowedMonitorIdsByPlan(planId) {
  return Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => `monitor-${index + 1}`);
}

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^https?:\/\//i.test(trimmed)) return "";
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
}

function normalizeMonitorFeedUrl(monitorId) {
  const match = String(monitorId || "").match(/monitor-(\d+)/i);
  const monitorNumber = match ? Number(match[1]) : 0;
  return monitorNumber === 1 || monitorNumber === 2
    ? `http://${DASHBOARD_STREAM_HOST}:${8000 + monitorNumber}/feed`
    : "";
}

function normalizePort(value, fallback) {
  if (typeof value === "number" && Number.isFinite(value)) return value;
  if (typeof value === "string" && /^\d+$/.test(value)) return Number(value);
  return fallback;
}

function sanitizeProcessorsByPlan(processors = {}, planId) {
  const allowed = new Set(getAllowedMonitorIdsByPlan(planId));
  const result = {};

  Object.entries(processors || {}).forEach(([monitorId, processor]) => {
    if (!allowed.has(monitorId)) return;

    const fallbackPort = 0;

    if (typeof processor === "number" || typeof processor === "string") {
      result[monitorId] = {
        port: fallbackPort,
      };
      return;
    }

    if (processor && typeof processor === "object") {
      result[monitorId] = {
        ...processor,
        port: fallbackPort,
      };
      return;
    }

    result[monitorId] = {
      port: fallbackPort,
    };
  });

  getAllowedMonitorIdsByPlan(planId).forEach((monitorId) => {
    if (!result[monitorId]) {
      result[monitorId] = { port: 0 };
    }
  });

  return result;
}

function normalizeMonitorLayout(rawLayout, planId) {
  const defaultLayout = createMonitorLayoutForPlan(planId);
  const defaultsById = new Map(defaultLayout.map((item) => [item.id, item]));

  if (!Array.isArray(rawLayout)) {
    return defaultLayout;
  }

  const cleaned = rawLayout
    .map((item) => {
      const base = defaultsById.get(item?.id);
      if (!base) return null;

      return {
        id: base.id,
        title: typeof item?.title === "string" ? item.title.trim() : "",
        locked: base.locked,
        rtspUrl: /^monitor-(?:[3-9]|10)$/.test(base.id)
          ? normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || item?.unityUrl || "")
          : "",
        feedUrl: /^monitor-[1-2]$/.test(base.id)
          ? normalizeMonitorFeedUrl(base.id)
          : "",
      };
    })
    .filter(Boolean);

  const seen = new Set();
  const unique = cleaned.filter((item) => {
    if (seen.has(item.id)) return false;
    seen.add(item.id);
    return true;
  });

  defaultLayout.forEach((item) => {
    if (!unique.find((x) => x.id === item.id)) {
      unique.push(item);
    }
  });

  return unique.slice(0, defaultLayout.length);
}

function clampNumber(value, fallback, min, max) {
  const numberValue =
    typeof value === "number"
      ? value
      : typeof value === "string" && value.trim() !== ""
      ? Number(value)
      : NaN;

  if (!Number.isFinite(numberValue)) return fallback;
  return Math.min(max, Math.max(min, numberValue));
}

function normalizeXrLayout(rawLayout = {}) {
  const rawPreset =
    typeof rawLayout?.preset === "string" ? rawLayout.preset.trim() : "";
  const preset = isAllowedXrLayoutPreset(rawPreset)
    ? rawPreset
    : DEFAULT_XR_LAYOUT.preset;
  const runtimeMatch = rawPreset.match(RUNTIME_XR_LAYOUT_PRESET);
  const defaults = runtimeMatch
    ? runtimeArcLayoutMonitors(Number(runtimeMatch[1]))
    : XR_LAYOUT_PRESET_MONITORS[preset] || DEFAULT_XR_LAYOUT.monitors;
  const rawMonitors = Array.isArray(rawLayout?.monitors)
    ? rawLayout.monitors
    : [];
  const byId = new Map(rawMonitors.map((item) => [item?.id, item]));

  return {
    preset,
    monitors: defaults.map((fallback) => {
      const item = byId.get(fallback.id) || {};
      return {
        id: fallback.id,
        x: clampNumber(item.x, fallback.x, -6.8, 6.8),
        y: clampNumber(item.y, fallback.y, -0.8, 1.0),
        z: clampNumber(item.z, fallback.z || DEFAULT_XR_LAYOUT_DISTANCE, 1.8, 4.6),
        inches: Math.round(clampNumber(item.inches, fallback.inches, 43, 120)),
      };
    }),
  };
}

function normalizeDeviceLayoutKey(value) {
  return String(value || "")
    .trim()
    .toLowerCase()
    .replace(/^unity-xreal-/, "")
    .replace(/^xreal-/, "");
}

function normalizeXrLayoutsByDevice(rawLayouts) {
  if (!rawLayouts || typeof rawLayouts !== "object" || Array.isArray(rawLayouts)) {
    return {};
  }

  return Object.entries(rawLayouts).reduce((result, [rawDeviceId, rawLayout]) => {
    const deviceKey = normalizeDeviceLayoutKey(rawDeviceId);
    if (!deviceKey) return result;
    result[deviceKey] = normalizeXrLayout(rawLayout);
    return result;
  }, {});
}

function normalizeDashboardConfig(rawConfig = {}) {
  const plan = normalizePlan(rawConfig?.plan);

  return {
    plan,
    monitorLayout: normalizeMonitorLayout(rawConfig?.monitorLayout, plan.id),
    processorsByMonitorId: sanitizeProcessorsByPlan(
      rawConfig?.processorsByMonitorId &&
        typeof rawConfig.processorsByMonitorId === "object"
        ? rawConfig.processorsByMonitorId
        : {},
      plan.id
    ),
    xrLayout: normalizeXrLayout(rawConfig?.xrLayout),
    xrLayoutsByDevice: normalizeXrLayoutsByDevice(rawConfig?.xrLayoutsByDevice),
    updatedAt: rawConfig?.updatedAt || null,
  };
}

function getDefaultConfig() {
  return normalizeDashboardConfig({
    plan: PLAN_DEFINITIONS.basic,
    monitorLayout: createMonitorLayoutForPlan("basic"),
    processorsByMonitorId: {},
    xrLayout: DEFAULT_XR_LAYOUT,
    xrLayoutsByDevice: {},
    updatedAt: null,
  });
}

export default function handler(req, res) {
  if (req.method === "GET") {
    try {
      const userId = String(req.query.userId || "").trim();

      if (!userId) {
        return res.status(400).json({
          ok: false,
          message: "userId is required",
        });
      }

      const store = readStore();
      const savedConfig = store[userId];
      const config = savedConfig
        ? normalizeDashboardConfig(savedConfig)
        : getDefaultConfig();

      return res.status(200).json({
        ok: true,
        config,
      });
    } catch (error) {
      console.log("dashboard-config GET error:", error);
      return res.status(500).json({
        ok: false,
        message: "Internal server error",
      });
    }
  }

  if (req.method === "POST") {
    try {
      const { userId, config } = req.body || {};
      const safeUserId = String(userId || "").trim();

      if (!safeUserId) {
        return res.status(400).json({
          ok: false,
          message: "userId is required",
        });
      }

      if (!config || typeof config !== "object") {
        return res.status(400).json({
          ok: false,
          message: "config is required",
        });
      }

      const store = readStore();
      const previousConfig = store[safeUserId] || {};
      const normalizedConfig = normalizeDashboardConfig({
        ...previousConfig,
        ...config,
        xrLayoutsByDevice:
          Object.prototype.hasOwnProperty.call(config, "xrLayoutsByDevice")
            ? config.xrLayoutsByDevice
            : previousConfig.xrLayoutsByDevice,
        updatedAt: new Date().toISOString(),
      });

      store[safeUserId] = normalizedConfig;
      writeStore(store);

      return res.status(200).json({
        ok: true,
        config: normalizedConfig,
      });
    } catch (error) {
      console.log("dashboard-config POST error:", error);
      return res.status(500).json({
        ok: false,
        message: "Internal server error",
      });
    }
  }

  return res.status(405).json({
    ok: false,
    message: "Method not allowed",
  });
}
