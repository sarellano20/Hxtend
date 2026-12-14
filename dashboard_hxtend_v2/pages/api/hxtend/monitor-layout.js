import fs from "fs";
import path from "path";
import crypto from "crypto";
import { buildHttpUrl, isLocalHost } from "../../../utils/network";
import { getCameraStreamHost } from "../../../utils/stream-hosts";

const FILE_PATH = path.join(process.cwd(), "data", "monitor-layout.json");
const SOURCE_STATUS_FILE_PATH = path.join(process.cwd(), "data", "monitor-source-status.json");
const SOURCE_STATUS_MAX_AGE_MS = 12000;
const DEFAULT_STREAM_HOST = getCameraStreamHost();
const DEFAULT_DASHBOARD_HOST =
  process.env.HXTEND_DASHBOARD_HOST ||
  process.env.NEXT_PUBLIC_HXTEND_DASHBOARD_HOST ||
  "192.168.8.237";
const DEFAULT_RELAY_FPS = String(process.env.HXTEND_RTSP_RELAY_FPS || "24");
const MAX_DASHBOARD_MONITORS = 10;
const HTTP_FEED_MONITOR_END_INDEX = 2;
const RTSP_MONITOR_START_INDEX = 3;
const RTSP_MONITOR_END_INDEX = MAX_DASHBOARD_MONITORS;
const MJPEG_MONITOR_START_INDEX = RTSP_MONITOR_START_INDEX;
const MJPEG_MONITOR_END_INDEX = MAX_DASHBOARD_MONITORS;
const DASHBOARD_RTSP_SERVER_PORT = 8554;

const DEFAULT_MONITOR_LAYOUT = Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => {
  const id = `monitor-${index + 1}`;
  return {
    id,
    title: "",
    locked: false,
    slot: index,
    sourcePort: 0,
    unityUrl: "",
    rtspUrl: "",
    feedUrl: "",
  };
});

function getMonitorNumber(monitorId) {
  const match = String(monitorId || "").match(/monitor-(\d+)/i);
  return match ? Number(match[1]) : 0;
}

function isHttpFeedMonitor(monitorId) {
  const number = getMonitorNumber(monitorId);
  return number >= 1 && number <= HTTP_FEED_MONITOR_END_INDEX;
}

function buildMonitorFeedUrl(monitorId) {
  const number = getMonitorNumber(monitorId);
  return isHttpFeedMonitor(monitorId)
    ? buildHttpUrl(DEFAULT_STREAM_HOST, 8000 + number, "/feed")
    : "";
}

function isMjpegMonitor(monitorId) {
  const number = getMonitorNumber(monitorId);
  return number >= MJPEG_MONITOR_START_INDEX && number <= MJPEG_MONITOR_END_INDEX;
}

function buildMonitorMjpegRelayUrl(dashboardBaseUrl, monitorId, rtspUrl) {
  if (!dashboardBaseUrl || !isMjpegMonitor(monitorId) || !rtspUrl)
    return "";

  const extraMonitor = getMonitorNumber(monitorId) >= 6;
  const params = new URLSearchParams({
    monitorId,
    width: extraMonitor ? "640" : "854",
    fps: extraMonitor ? "20" : "24",
    quality: extraMonitor ? "8" : "7",
    format: "mjpeg",
    transport: "tcp",
    url: `rtsp://127.0.0.1:${DASHBOARD_RTSP_SERVER_PORT}/${String(monitorId).toLowerCase()}`,
  });

  return `${dashboardBaseUrl.replace(/\/+$/, "")}/api/hxtend/rtsp-relay?${params.toString()}`;
}

function normalizeMonitorTitleInput(monitorId, title) {
  const monitorNumber = getMonitorNumber(monitorId);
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

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^https?:\/\//i.test(trimmed)) return "";
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
}

function setNoCache(res) {
  res.setHeader("Cache-Control", "no-cache, no-store, must-revalidate");
  res.setHeader("Pragma", "no-cache");
  res.setHeader("Expires", "0");
}

function getUnityFeedHost() {
  // The camera feed server is independent of the dashboard host. Deriving
  // this from the incoming request incorrectly pointed glasses at the PC
  // running the dashboard instead of the configured Wi-Fi stream server.
  return DEFAULT_STREAM_HOST;
}

function getRequestHostWithPort(req) {
  const fallbackPort = process.env.PORT || "3000";
  const rawHost =
    req?.headers?.["x-forwarded-host"] ||
    req?.headers?.host ||
    `${DEFAULT_DASHBOARD_HOST}:${fallbackPort}`;
  const host = String(rawHost).split(",")[0].trim();

  if (!host) return `${DEFAULT_DASHBOARD_HOST}:${fallbackPort}`;
  if (host.includes(":") || host.startsWith("[")) return host;

  return `${host}:${fallbackPort}`;
}

function getExternallyReachableHostWithPort(req) {
  const fallbackPort = process.env.PORT || "3000";
  const hostWithPort = getRequestHostWithPort(req);

  try {
    const parsed = new URL(`http://${hostWithPort}`);
    if (isLocalHost(parsed.hostname)) {
      return `${DEFAULT_DASHBOARD_HOST}:${parsed.port || fallbackPort}`;
    }
  } catch {
    const hostOnly = String(hostWithPort).split(":")[0];
    if (isLocalHost(hostOnly)) {
      return `${DEFAULT_DASHBOARD_HOST}:${fallbackPort}`;
    }
  }

  return hostWithPort;
}

function getDashboardBaseUrl(req) {
  const protoHeader = req?.headers?.["x-forwarded-proto"];
  const protocol = String(protoHeader || "http").split(",")[0].trim() || "http";
  return `${protocol.replace(/:$/, "")}://${getExternallyReachableHostWithPort(req)}`;
}

function buildRtspRelayUrl(dashboardBaseUrl, monitorId, rtspUrl) {
  if (!dashboardBaseUrl || !monitorId || !rtspUrl) return "";

  const version = crypto
    .createHash("sha1")
    .update(`${monitorId}:${rtspUrl}`)
    .digest("hex")
    .slice(0, 12);

  const params = new URLSearchParams({
    monitorId,
    width: "960",
    fps: DEFAULT_RELAY_FPS,
    quality: "6",
    format: "mp4",
    bitrate: "2M",
    v: version,
  });

  params.set("url", rtspUrl);

  // Keep unityUrl backward-compatible for the Beam/browser preview. The
  // XREAL runtime uses item.rtspUrl and jc_api builds the dedicated RTSP
  // output separately, so this compatibility URL is not used by the glasses.
  return `${dashboardBaseUrl.replace(/\/+$/, "")}/api/hxtend/rtsp-relay.mp4?${params.toString()}`;
}

function ensureDataDir() {
  const dir = path.dirname(FILE_PATH);
  if (!fs.existsSync(dir)) {
    fs.mkdirSync(dir, { recursive: true });
  }
}

function readSourceStatusMap() {
  try {
    const status = JSON.parse(fs.readFileSync(SOURCE_STATUS_FILE_PATH, "utf8"));
    if (!Number.isFinite(Number(status?.updatedAt)) ||
        Date.now() - Number(status.updatedAt) > SOURCE_STATUS_MAX_AGE_MS)
      return {};

    return status.streams && typeof status.streams === "object" ? status.streams : {};
  } catch {
    return {};
  }
}

function buildMonitorItem(
  item,
  index,
  feedHost = DEFAULT_STREAM_HOST,
  dashboardBaseUrl = "",
  sourceStatusMap = {}
) {
  const id =
    item?.id || DEFAULT_MONITOR_LAYOUT[index]?.id || `monitor-${index + 1}`;

  const fallback =
    DEFAULT_MONITOR_LAYOUT.find((x) => x.id === id) || DEFAULT_MONITOR_LAYOUT[index];

  const feedUrl = buildMonitorFeedUrl(id);
  const monitorNumber = getMonitorNumber(id);
  const rtspUrl = monitorNumber >= RTSP_MONITOR_START_INDEX && monitorNumber <= RTSP_MONITOR_END_INDEX
    ? normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || item?.unityUrl || "")
    : "";
  const mjpegRelayUrl = buildMonitorMjpegRelayUrl(dashboardBaseUrl, id, rtspUrl);
  const runtimeFeedUrl = feedUrl || mjpegRelayUrl;
  const unityUrl = runtimeFeedUrl || buildRtspRelayUrl(dashboardBaseUrl, id, rtspUrl);
  const sourceStatus = monitorNumber >= 1 && monitorNumber <= HTTP_FEED_MONITOR_END_INDEX
    ? sourceStatusMap[`monitor-${monitorNumber}`] === true ? 1 : -1
    : 0;

  return {
    id,
    title: normalizeMonitorTitleInput(id, item?.title),
    locked:
      typeof item?.locked === "boolean" ? item.locked : !!fallback?.locked,
    slot: index,
    sourcePort: 0,
    unityUrl,
    rtspUrl,
    feedUrl: runtimeFeedUrl,
    enabled: Boolean(feedUrl || rtspUrl),
    sourceStatus,
  };
}

function normalizeLayout(layout, feedHost = DEFAULT_STREAM_HOST, dashboardBaseUrl = "") {
  const sourceStatusMap = readSourceStatusMap();
  const incoming = Array.isArray(layout) ? layout : [];
  const byId = new Map(
    incoming
      .filter((item) => /^monitor-(?:[1-9]|10)$/.test(String(item?.id || "")))
      .map((item) => [item.id, item])
  );

  return DEFAULT_MONITOR_LAYOUT.map((fallback, index) =>
    buildMonitorItem(byId.get(fallback.id) || fallback, index, feedHost, dashboardBaseUrl, sourceStatusMap)
  );
}

function readLayoutFromFile(feedHost = DEFAULT_STREAM_HOST, dashboardBaseUrl = "") {
  try {
    ensureDataDir();

    if (!fs.existsSync(FILE_PATH)) {
      fs.writeFileSync(
        FILE_PATH,
        JSON.stringify(DEFAULT_MONITOR_LAYOUT, null, 2),
        "utf8"
      );
      return normalizeLayout(DEFAULT_MONITOR_LAYOUT, feedHost, dashboardBaseUrl);
    }

    const raw = fs.readFileSync(FILE_PATH, "utf8");
    const parsed = JSON.parse(raw);
    return normalizeLayout(parsed, feedHost, dashboardBaseUrl);
  } catch (error) {
    console.error("readLayoutFromFile error:", error);
    return normalizeLayout(DEFAULT_MONITOR_LAYOUT, feedHost, dashboardBaseUrl);
  }
}

function writeLayoutToFile(layout) {
  try {
    ensureDataDir();
    const persistentLayout = layout.map((item) => {
      const savedItem = { ...item };
      delete savedItem.sourceStatus;
      return savedItem;
    });
    fs.writeFileSync(FILE_PATH, JSON.stringify(persistentLayout, null, 2), "utf8");
    return true;
  } catch (error) {
    console.error("writeLayoutToFile error:", error);
    return false;
  }
}

export default function handler(req, res) {
  setNoCache(res);
  const feedHost = getUnityFeedHost();
  const dashboardBaseUrl = getDashboardBaseUrl(req);

  if (req.method === "GET") {
    const layout = readLayoutFromFile(feedHost, dashboardBaseUrl);

    return res.status(200).json({
      ok: true,
      layout,
      timestamp: Date.now(),
    });
  }

  if (req.method === "POST") {
    try {
      const { layout } = req.body || {};
      const normalized = normalizeLayout(layout, feedHost, dashboardBaseUrl);

      const saved = writeLayoutToFile(normalized);

      if (!saved) {
        return res.status(500).json({
          ok: false,
          error: "Could not save monitor layout",
        });
      }

      return res.status(200).json({
        ok: true,
        message: "Monitor layout saved",
        layout: normalized,
        timestamp: Date.now(),
      });
    } catch (error) {
      console.error("monitor-layout POST error:", error);
      return res.status(500).json({
        ok: false,
        error: "Internal server error",
      });
    }
  }

  return res.status(405).json({
    ok: false,
    error: "Method not allowed",
  });
}
