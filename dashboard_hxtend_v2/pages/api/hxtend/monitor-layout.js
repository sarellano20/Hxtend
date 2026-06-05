import fs from "fs";
import path from "path";
import { buildHttpUrl, getRequestHost } from "../../../utils/network";

const FILE_PATH = path.join(process.cwd(), "data", "monitor-layout.json");

const MONITOR_SOURCE_PORTS = {
  "monitor-1": 8001,
  "monitor-2": 8002,
  "monitor-3": 8003,
};

const DEFAULT_MONITOR_LAYOUT = [
  {
    id: "monitor-1",
    title: "Main Monitor",
    locked: false,
    slot: 0,
    sourcePort: 8001,
    unityUrl: "",
    feedUrl: `/api/hxtend/feed?port=8001`,
  },
  {
    id: "monitor-2",
    title: "Second Monitor",
    locked: false,
    slot: 1,
    sourcePort: 8002,
    unityUrl: "",
    feedUrl: `/api/hxtend/feed?port=8002`,
  },
  {
    id: "monitor-3",
    title: "Third Monitor",
    locked: true,
    slot: 2,
    sourcePort: 8003,
    unityUrl: "",
    feedUrl: `/api/hxtend/feed?port=8003`,
  },
];

function setNoCache(res) {
  res.setHeader("Cache-Control", "no-cache, no-store, must-revalidate");
  res.setHeader("Pragma", "no-cache");
  res.setHeader("Expires", "0");
}

function ensureDataDir() {
  const dir = path.dirname(FILE_PATH);
  if (!fs.existsSync(dir)) {
    fs.mkdirSync(dir, { recursive: true });
  }
}

function buildMonitorItem(item, index, feedHost = "localhost") {
  const id =
    item?.id || DEFAULT_MONITOR_LAYOUT[index]?.id || `monitor-${index + 1}`;

  const fallback =
    DEFAULT_MONITOR_LAYOUT.find((x) => x.id === id) || DEFAULT_MONITOR_LAYOUT[index];

  const sourcePort =
    MONITOR_SOURCE_PORTS[id] || fallback?.sourcePort || 8001 + index;

  return {
    id,
    title: item?.title || fallback?.title || `Monitor ${index + 1}`,
    locked:
      typeof item?.locked === "boolean" ? item.locked : !!fallback?.locked,
    slot: index,
    sourcePort,
    unityUrl: buildHttpUrl(feedHost, sourcePort, "/feed"),
    feedUrl: `/api/hxtend/feed?port=${sourcePort}`,
  };
}

function normalizeLayout(layout, feedHost = "localhost") {
  if (!Array.isArray(layout) || layout.length !== 3) {
    return DEFAULT_MONITOR_LAYOUT.map((item, index) => buildMonitorItem(item, index, feedHost));
  }

  const ids = layout.map((item) => item?.id).filter(Boolean);
  const uniqueIds = new Set(ids);

  if (uniqueIds.size !== 3) {
    return DEFAULT_MONITOR_LAYOUT.map((item, index) => buildMonitorItem(item, index, feedHost));
  }

  const safe = [...layout];
  const thirdIndex = safe.findIndex((item) => item?.id === "monitor-3");

  if (thirdIndex !== -1 && thirdIndex !== 2) {
    const [third] = safe.splice(thirdIndex, 1);
    safe.push(third);
  }

  return safe.map((item, index) => buildMonitorItem(item, index, feedHost));
}

function readLayoutFromFile(feedHost = "localhost") {
  try {
    ensureDataDir();

    if (!fs.existsSync(FILE_PATH)) {
      fs.writeFileSync(
        FILE_PATH,
        JSON.stringify(DEFAULT_MONITOR_LAYOUT, null, 2),
        "utf8"
      );
      return DEFAULT_MONITOR_LAYOUT.map((item, index) => buildMonitorItem(item, index, feedHost));
    }

    const raw = fs.readFileSync(FILE_PATH, "utf8");
    const parsed = JSON.parse(raw);
    return normalizeLayout(parsed, feedHost);
  } catch (error) {
    console.error("readLayoutFromFile error:", error);
    return DEFAULT_MONITOR_LAYOUT.map((item, index) => buildMonitorItem(item, index, feedHost));
  }
}

function writeLayoutToFile(layout) {
  try {
    ensureDataDir();
    fs.writeFileSync(FILE_PATH, JSON.stringify(layout, null, 2), "utf8");
    return true;
  } catch (error) {
    console.error("writeLayoutToFile error:", error);
    return false;
  }
}

export default function handler(req, res) {
  setNoCache(res);
  const feedHost = getRequestHost(req);

  if (req.method === "GET") {
    const layout = readLayoutFromFile(feedHost);

    return res.status(200).json({
      ok: true,
      layout,
      timestamp: Date.now(),
    });
  }

  if (req.method === "POST") {
    try {
      const { layout } = req.body || {};
      const normalized = normalizeLayout(layout, feedHost);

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
