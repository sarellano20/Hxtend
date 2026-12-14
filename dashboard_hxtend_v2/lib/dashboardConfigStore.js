import fs from "fs";
import path from "path";
import { getCameraStreamHost } from "../utils/stream-hosts";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "user-dashboard-config.json");
const MAX_DASHBOARD_MONITORS = 10;
const DASHBOARD_STREAM_HOST = getCameraStreamHost();

const DEFAULT_MONITOR_LAYOUT = Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => ({
  id: `monitor-${index + 1}`,
  title: "",
  locked: false,
  rtspUrl: "",
  feedUrl: index < 2 ? `http://${DASHBOARD_STREAM_HOST}:${8001 + index}/feed` : "",
}));

function normalizeMonitorTitleInput(monitorId, title) {
  const match = String(monitorId || "").match(/monitor-(\d+)/i);
  const monitorNumber = match ? Number(match[1]) : 0;
  const cleanTitle = String(title || "").trim();
  const lower = cleanTitle.toLowerCase();

  if (
    monitorNumber > 0 &&
    (lower === `m${monitorNumber}` ||
      lower === `monitor ${monitorNumber}` ||
      lower === `monitor-${monitorNumber}`)
  ) {
    return "";
  }

  return cleanTitle;
}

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
  if (!Array.isArray(rawLayout)) {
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
        title: normalizeMonitorTitleInput(base.id, item?.title),
        locked: base.locked,
        rtspUrl: /^monitor-(?:[3-9]|10)$/.test(base.id)
          ? normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || item?.unityUrl || "")
          : "",
        feedUrl: /^monitor-[1-2]$/.test(base.id)
          ? DEFAULT_MONITOR_LAYOUT.find((defaultItem) => defaultItem.id === base.id)?.feedUrl || ""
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

  DEFAULT_MONITOR_LAYOUT.forEach((item) => {
    if (!unique.find((x) => x.id === item.id)) {
      unique.push(item);
    }
  });

  return unique.slice(0, DEFAULT_MONITOR_LAYOUT.length);
}

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^https?:\/\//i.test(trimmed)) return "";
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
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
