import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const DATA_FILE = path.join(DATA_DIR, "user-dashboard-config.json");

const PLAN_DEFINITIONS = {
  basic: {
    id: "basic",
    name: "Basic Plan",
    monitors: 2,
  },
  pro4: {
    id: "pro4",
    name: "Pro 4 Monitors",
    monitors: 4,
  },
  ultra6: {
    id: "ultra6",
    name: "Ultra 6 Monitors",
    monitors: 6,
  },
};

const DEFAULT_PORTS = {
  "monitor-1": 8001,
  "monitor-2": 8002,
  "monitor-3": 8003,
  "monitor-4": 8004,
  "monitor-5": 8005,
  "monitor-6": 8006,
};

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
  if (planId === "pro4") {
    return [
      { id: "monitor-1", title: "Main Monitor", locked: false },
      { id: "monitor-2", title: "Second Monitor", locked: false },
      { id: "monitor-3", title: "Third Monitor", locked: false },
      { id: "monitor-4", title: "Fourth Monitor", locked: false },
    ];
  }

  if (planId === "ultra6") {
    return [
      { id: "monitor-1", title: "Main Monitor", locked: false },
      { id: "monitor-2", title: "Second Monitor", locked: false },
      { id: "monitor-3", title: "Third Monitor", locked: false },
      { id: "monitor-4", title: "Fourth Monitor", locked: false },
      { id: "monitor-5", title: "Fifth Monitor", locked: false },
      { id: "monitor-6", title: "Sixth Monitor", locked: false },
    ];
  }

  return [
    { id: "monitor-1", title: "Main Monitor", locked: false },
    { id: "monitor-2", title: "Second Monitor", locked: false },
    { id: "monitor-3", title: "Third Monitor", locked: true },
  ];
}

function getAllowedMonitorIdsByPlan(planId) {
  if (planId === "pro4") {
    return ["monitor-1", "monitor-2", "monitor-3", "monitor-4"];
  }

  if (planId === "ultra6") {
    return [
      "monitor-1",
      "monitor-2",
      "monitor-3",
      "monitor-4",
      "monitor-5",
      "monitor-6",
    ];
  }

  return ["monitor-1", "monitor-2", "monitor-3"];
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

    const fallbackPort = DEFAULT_PORTS[monitorId] || 8001;

    if (typeof processor === "number" || typeof processor === "string") {
      result[monitorId] = {
        port: normalizePort(processor, fallbackPort),
      };
      return;
    }

    if (processor && typeof processor === "object") {
      result[monitorId] = {
        ...processor,
        port: normalizePort(
          processor.port ??
            processor.sourcePort ??
            processor.feedPort ??
            processor.previewPort,
          fallbackPort
        ),
      };
      return;
    }

    result[monitorId] = {
      port: fallbackPort,
    };
  });

  getAllowedMonitorIdsByPlan(planId).forEach((monitorId) => {
    if (!result[monitorId]) {
      result[monitorId] = { port: DEFAULT_PORTS[monitorId] || 8001 };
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
        title: item?.title || base.title,
        locked: base.locked,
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
    updatedAt: rawConfig?.updatedAt || null,
  };
}

function getDefaultConfig() {
  return normalizeDashboardConfig({
    plan: PLAN_DEFINITIONS.basic,
    monitorLayout: createMonitorLayoutForPlan("basic"),
    processorsByMonitorId: {},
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

      const normalizedConfig = normalizeDashboardConfig({
        ...config,
        updatedAt: new Date().toISOString(),
      });

      const store = readStore();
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