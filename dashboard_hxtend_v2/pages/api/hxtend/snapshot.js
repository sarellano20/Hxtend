import http from "http";
import https from "https";
import { spawn } from "child_process";
import { buildHttpUrl } from "../../../utils/network";
import { getCameraStreamHost } from "../../../utils/stream-hosts";

export const config = {
  api: {
    bodyParser: false,
    responseLimit: false,
    externalResolver: true,
  },
};

const DEFAULT_STREAM_HOST = getCameraStreamHost();
const MIN_RTSP_MONITOR = 3;
const MAX_RTSP_MONITOR = 5;
const SNAPSHOT_CACHE_TTL_MS = 750;
const snapshotInFlight = new Map();
const snapshotCache = new Map();

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^https?:\/\//i.test(trimmed)) {
    // A Teradek/Vidiu root URL serves its web dashboard. Its video source is
    // the RTSP stream at the device's standard RTSP endpoint.
    try {
      const webUrl = new URL(trimmed);
      const isRootPath = !webUrl.pathname || webUrl.pathname === "/";
      const isDefaultHttpPort = !webUrl.port || webUrl.port === "80" || webUrl.port === "443";
      if (isRootPath && isDefaultHttpPort && webUrl.hostname) {
        return `rtsp://${webUrl.hostname}:554/stream`;
      }
    } catch {
      return "";
    }

    return "";
  }
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
}

function getMonitorNumber(monitorId) {
  const match = String(monitorId || "").match(/monitor-(\d+)/i);
  return match ? Number(match[1]) : 0;
}

function clampNumber(value, fallback, min, max) {
  const parsed = Number(value);
  if (!Number.isFinite(parsed)) return fallback;
  return Math.min(max, Math.max(min, parsed));
}

function resolveFfmpegPath() {
  return process.env.HXTEND_FFMPEG_PATH || process.env.FFMPEG_PATH || "ffmpeg";
}

function findJpegFrame(buffer) {
  const start = buffer.indexOf(Buffer.from([0xff, 0xd8]));
  if (start < 0) return null;

  const end = buffer.indexOf(Buffer.from([0xff, 0xd9]), start + 2);
  if (end < 0) return null;

  return buffer.subarray(start, end + 2);
}

function captureHttpSnapshot(feedUrl) {
  return new Promise((resolve, reject) => {
    let finished = false;
    let received = Buffer.alloc(0);
    const maxBytes = clampNumber(process.env.HXTEND_SNAPSHOT_MAX_BYTES, 4 * 1024 * 1024, 256 * 1024, 12 * 1024 * 1024);
    const timeoutMs = clampNumber(process.env.HXTEND_SNAPSHOT_TIMEOUT_MS, 9000, 800, 15000);
    const client = feedUrl.startsWith("https://") ? https : http;
    let request = null;
    let timer = null;

    const done = (error, frame) => {
      if (finished) return;
      finished = true;
      if (timer) clearTimeout(timer);

      try {
        request?.destroy();
      } catch {
        // Connection may already be closed.
      }

      if (error) reject(error);
      else resolve(frame);
    };

    request = client.get(feedUrl, {
      headers: {
        Accept: "image/jpeg,multipart/x-mixed-replace,*/*",
        "Cache-Control": "no-cache",
      },
      timeout: timeoutMs,
    }, (response) => {
      if (response.statusCode && response.statusCode >= 400) {
        done(new Error(`Snapshot source returned ${response.statusCode}`));
        return;
      }

      response.on("data", (chunk) => {
        if (finished) return;

        received = Buffer.concat([received, chunk]);
        if (received.length > maxBytes) {
          received = received.subarray(received.length - maxBytes);
        }

        const frame = findJpegFrame(received);
        if (frame) done(null, frame);
      });

      response.on("end", () => {
        const frame = findJpegFrame(received);
        if (frame) done(null, frame);
        else done(new Error("No JPEG frame found in source stream"));
      });
    });

    timer = setTimeout(() => {
      done(new Error("Snapshot source timed out"));
    }, timeoutMs);

    request.on("timeout", () => done(new Error("Snapshot source timed out")));
    request.on("error", (error) => done(error));
  });
}

function captureRtspSnapshot(rtspUrl, req) {
  return new Promise((resolve, reject) => {
    const transport = /^(udp|tcp)$/i.test(process.env.HXTEND_RTSP_TRANSPORT || "")
      ? process.env.HXTEND_RTSP_TRANSPORT.toLowerCase()
      : "tcp";
    const width = clampNumber(req.query?.width || process.env.HXTEND_SNAPSHOT_WIDTH, 640, 320, 1280);
    const quality = clampNumber(req.query?.quality || process.env.HXTEND_SNAPSHOT_QUALITY, 6, 2, 12);
    const timeoutMs = clampNumber(process.env.HXTEND_SNAPSHOT_TIMEOUT_MS, 9000, 800, 15000);

    const args = [
      "-hide_banner",
      "-loglevel",
      "warning",
      "-nostdin",
      "-rtsp_transport",
      transport,
      // Keep the snapshot probe compatible with the FFmpeg 8 build used by
      // the dashboard; -rw_timeout is rejected before input is opened.
      "-timeout",
      "5000000",
      "-fflags",
      "nobuffer",
      "-flags",
      "low_delay",
      "-analyzeduration",
      "0",
      "-probesize",
      "32768",
      "-i",
      rtspUrl,
      "-an",
      "-sn",
      "-dn",
      "-frames:v",
      "1",
      "-vf",
      `scale=${width}:-2:flags=fast_bilinear`,
      "-q:v",
      String(quality),
      "-f",
      "image2pipe",
      "-vcodec",
      "mjpeg",
      "pipe:1",
    ];

    const ffmpeg = spawn(resolveFfmpegPath(), args, {
      stdio: ["ignore", "pipe", "pipe"],
      windowsHide: true,
    });

    let finished = false;
    let stdout = Buffer.alloc(0);
    let stderr = "";

    const done = (error, frame) => {
      if (finished) return;
      finished = true;
      clearTimeout(timer);

      try {
        if (!ffmpeg.killed) ffmpeg.kill("SIGTERM");
      } catch {
        // Best effort cleanup.
      }

      if (error) reject(error);
      else resolve(frame);
    };

    const timer = setTimeout(() => done(new Error("RTSP snapshot timed out")), timeoutMs);

    ffmpeg.stdout.on("data", (chunk) => {
      if (finished) return;
      stdout = Buffer.concat([stdout, chunk]);
      const frame = findJpegFrame(stdout);
      if (frame) done(null, frame);
    });

    ffmpeg.stderr.on("data", (chunk) => {
      stderr += chunk.toString();
      if (stderr.length > 3000) stderr = stderr.slice(-3000);
    });

    ffmpeg.on("error", (error) => done(error));
    ffmpeg.on("close", () => {
      if (finished) return;
      const frame = findJpegFrame(stdout);
      if (frame) done(null, frame);
      else done(new Error(stderr.trim() || "RTSP snapshot did not produce a frame"));
    });
  });
}

function sendJpeg(res, frame) {
  res.writeHead(200, {
    "Content-Type": "image/jpeg",
    "Content-Length": frame.length,
    "Cache-Control": "no-cache, no-store, must-revalidate",
    Pragma: "no-cache",
    Expires: "0",
  });
  res.end(frame);
}

function captureSnapshotOnce(key, capture) {
  const now = Date.now();
  const cached = snapshotCache.get(key);
  if (cached && now - cached.createdAt <= SNAPSHOT_CACHE_TTL_MS) {
    return Promise.resolve(cached.frame);
  }

  const inFlight = snapshotInFlight.get(key);
  if (inFlight) return inFlight;

  const promise = Promise.resolve()
    .then(capture)
    .then((frame) => {
      snapshotCache.set(key, { createdAt: Date.now(), frame });
      return frame;
    })
    .finally(() => {
      if (snapshotInFlight.get(key) === promise) snapshotInFlight.delete(key);
    });

  snapshotInFlight.set(key, promise);
  return promise;
}

export default async function handler(req, res) {
  if (req.method !== "GET") {
    return res.status(405).json({ ok: false, error: "Method not allowed" });
  }

  try {
    const rtspUrl = normalizeRtspUrl(req.query?.url);
    if (rtspUrl) {
      const monitorNumber = getMonitorNumber(req.query?.monitorId);
      if (monitorNumber && (monitorNumber < MIN_RTSP_MONITOR || monitorNumber > MAX_RTSP_MONITOR)) {
        return res.status(400).json({ ok: false, error: `RTSP snapshots are only available for monitors ${MIN_RTSP_MONITOR} to ${MAX_RTSP_MONITOR}` });
      }

      const width = req.query?.width || process.env.HXTEND_SNAPSHOT_WIDTH || "640";
      const quality = req.query?.quality || process.env.HXTEND_SNAPSHOT_QUALITY || "6";
      const frame = await captureSnapshotOnce(
        `rtsp:${rtspUrl}|${width}|${quality}`,
        () => captureRtspSnapshot(rtspUrl, req)
      );
      return sendJpeg(res, frame);
    }

    const port = Number(req.query?.port || 0);
    if (!port || Number.isNaN(port)) {
      return res.status(400).json({ ok: false, error: "Missing snapshot source" });
    }

    const host = String(req.query?.host || DEFAULT_STREAM_HOST).trim() || DEFAULT_STREAM_HOST;
    const feedUrl = buildHttpUrl(host, port, "/feed");
    const frame = await captureSnapshotOnce(
      `http:${feedUrl}`,
      () => captureHttpSnapshot(feedUrl)
    );
    return sendJpeg(res, frame);
  } catch (error) {
    const detail = error?.message || String(error);
    console.warn("snapshot warning:", detail);
    return res.status(502).json({
      ok: false,
      error: "Could not capture preview frame",
      details: detail,
    });
  }
}
