import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "user-dashboard-config.json");

const DEFAULT_MONITOR_LAYOUT = [
  {
    id: "monitor-1",
    title: "Main Monitor",
    locked: false,
  },
  {
    id: "monitor-2",
    title: "Second Monitor",
    locked: false,
  },
  {
    id: "monitor-3",
    title: "Third Monitor",
    locked: true,
  },
];

export const DEFAULT_DASHBOARD_CONFIG = {
  monitorLayout: DEFAULT_MONITOR_LAYOUT,
  processorsByMonitorId: {},
  updatedAt: null,
};

function ensureStoreFile() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }

  if (!fs.existsSync(FILE_PATH)) {
    fs.writeFileSync(FILE_PATH, JSON.stringify({}, null, 2), "utf8");
  }
}

export function readStore() {
  ensureStoreFile();

  try {
    const raw = fs.readFileSync(FILE_PATH, "utf8");
    return JSON.parse(raw || "{}");
  } catch (error) {
    console.log("readStore error:", error);
    return {};
  }
}

export function writeStore(data) {
  ensureStoreFile();
  fs.writeFileSync(FILE_PATH, JSON.stringify(data, null, 2), "utf8");
}

export function normalizeMonitorLayout(rawLayout) {
  if (!Array.isArray(rawLayout) || rawLayout.length !== 3) {
    return DEFAULT_MONITOR_LAYOUT;
  }

  const defaultsById = new Map(
    DEFAULT_MONITOR_LAYOUT.map((item) => [item.id, item])
  );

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

  DEFAULT_MONITOR_LAYOUT.forEach((item) => {
    if (!unique.find((x) => x.id === item.id)) {
      unique.push(item);
    }
  });

  const thirdIndex = unique.findIndex((item) => item.id === "monitor-3");
  if (thirdIndex !== -1 && thirdIndex !== 2) {
    const [third] = unique.splice(thirdIndex, 1);
    unique.push(third);
  }

  return unique.slice(0, 3);
}

export function normalizeDashboardConfig(rawConfig) {
  return {
    monitorLayout: normalizeMonitorLayout(rawConfig?.monitorLayout),
    processorsByMonitorId:
      rawConfig?.processorsByMonitorId &&
      typeof rawConfig.processorsByMonitorId === "object"
        ? rawConfig.processorsByMonitorId
        : {},
    updatedAt: rawConfig?.updatedAt || null,
  };
}

export function getUserDashboardConfig(userId) {
  const store = readStore();

  if (!store[userId]) {
    return {
      ...DEFAULT_DASHBOARD_CONFIG,
      updatedAt: new Date().toISOString(),
    };
  }

  return normalizeDashboardConfig(store[userId]);
}

export function saveUserDashboardConfig(userId, config) {
  const store = readStore();

  const finalConfig = normalizeDashboardConfig({
    ...config,
    updatedAt: new Date().toISOString(),
  });

  store[userId] = finalConfig;
  writeStore(store);

  return finalConfig;
}