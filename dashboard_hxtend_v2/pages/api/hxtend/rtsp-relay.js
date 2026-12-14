import fs from "fs";
import path from "path";
import { spawn } from "child_process";

export const config = {
  api: {
    bodyParser: false,
    responseLimit: false,
    externalResolver: true,
  },
};

const FILE_PATH = path.join(process.cwd(), "data", "monitor-layout.json");
const MIN_RTSP_MONITOR = 3;
const MAX_RTSP_MONITOR = Math.max(
  MIN_RTSP_MONITOR,
  Math.min(10, Number(process.env.HXTEND_RTSP_MAX_MONITORS) || 10)
);
const DEFAULT_STARTUP_TIMEOUT_MS = 8000;
const MAX_RECONNECT_DELAY_MS = 2000;
const DEFAULT_OUTPUT_FORMAT = "mp4";
const MAX_PENDING_VIDEO_BYTES = 256 * 1024;

// Keep one RTSP decoder/encoder per source and fan its output out to all
// viewers. This prevents every Beam/viewer from starting its own FFmpeg.
const relaySessions = new Map();

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";

  if (/^https?:\/\//i.test(trimmed)) {
    try {
      const webUrl = new URL(trimmed);
      const isRootPath = !webUrl.pathname || webUrl.pathname === "/";
      const isDefaultHttpPort =
        !webUrl.port || webUrl.port === "80" || webUrl.port === "443";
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

function readMonitorRtspUrl(monitorId) {
  try {
    const number = getMonitorNumber(monitorId);
    if (number < MIN_RTSP_MONITOR || number > MAX_RTSP_MONITOR) return "";
    if (!fs.existsSync(FILE_PATH)) return "";

    const layout = JSON.parse(fs.readFileSync(FILE_PATH, "utf8"));
    if (!Array.isArray(layout)) return "";

    const item = layout.find(
      (entry) =>
        String(entry?.id || "").toLowerCase() ===
        String(monitorId || "").toLowerCase()
    );

    return normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || "");
  } catch (error) {
    console.error("rtsp-relay readMonitorRtspUrl error:", error);
    return "";
  }
}

function resolveFfmpegPath() {
  const configuredPath = process.env.HXTEND_FFMPEG_PATH || process.env.FFMPEG_PATH;
  if (configuredPath) return configuredPath;

  if (process.platform === "darwin") {
    const macFfmpegPaths = ["/opt/homebrew/bin/ffmpeg", "/usr/local/bin/ffmpeg"];
    const installedPath = macFfmpegPaths.find((candidate) => fs.existsSync(candidate));
    if (installedPath) return installedPath;
  }

  return "ffmpeg";
}

function clampNumber(value, fallback, min, max) {
  const parsed = Number(value);
  if (!Number.isFinite(parsed)) return fallback;
  return Math.min(max, Math.max(min, parsed));
}

function normalizeRtspTransport(value) {
  const normalized = String(value || "").trim().toLowerCase();
  return /^(tcp|udp|udp_multicast|http|https)$/i.test(normalized)
    ? normalized
    : "";
}

function resolveRtspTransports(req) {
  const requested = normalizeRtspTransport(req.query?.transport);
  const preferred = normalizeRtspTransport(process.env.HXTEND_RTSP_TRANSPORT);
  const fallbacks = String(
    process.env.HXTEND_RTSP_TRANSPORT_FALLBACKS || "tcp"
  )
    .split(",")
    .map(normalizeRtspTransport)
    .filter(Boolean);

  // TCP is deterministic for a routed Teradek network. UDP remains available
  // through ?transport=udp or HXTEND_RTSP_TRANSPORT_FALLBACKS=udp,tcp.
  return Array.from(
    new Set([requested, preferred, ...fallbacks, "tcp"].filter(Boolean))
  );
}

function resolveHardwareAccelerationModes(req) {
  const requestedOutput = normalizeOutputFormat(
    req.query?.format ||
      req.query?.output ||
      process.env.HXTEND_RTSP_OUTPUT_FORMAT ||
      DEFAULT_OUTPUT_FORMAT
  );
  const requested = String(
    req.query?.hwaccel || process.env.HXTEND_RTSP_HWACCEL || ""
  )
    .trim()
    .toLowerCase();

  if (requested === "off" || requested === "none" || requested === "software") {
    return [""];
  }

  if (requested === "cuda" || requested === "nvenc") {
    if (requestedOutput === "mjpeg") {
      // MJPEG still needs a CPU JPEG encoder, but CUDA decode/scale is useful.
      // Do not try the old cuda-upload mode here: it is a video-output path
      // and caused an unnecessary failed reconnect before software fallback.
      return ["cuda", ""];
    }

    // Some RTSP cameras advertise full-range yuvj420p. FFmpeg/NVDEC can
    // expose those frames in a way that scale_cuda rejects. Try the fully
    // GPU-resident path first, then upload CPU-decoded frames to CUDA before
    // scaling/encoding. Both paths keep the final H.264 encode on NVENC.
    return ["cuda", "cuda-upload", ""];
  }

  if (requested) return [requested];

  // Windows/NVIDIA is the primary path. Software remains a compatibility
  // fallback so a missing driver never makes the dashboard unavailable.
  if (process.platform === "win32") {
    return requestedOutput === "mjpeg"
      ? ["cuda", ""]
      : ["cuda", "cuda-upload", ""];
  }
  if (process.platform === "darwin") return ["videotoolbox", ""];
  return [""];
}

function normalizeOutputFormat(value) {
  const normalized = String(value || "")
    .trim()
    .toLowerCase();

  if (["mjpeg", "multipart", "jpeg"].includes(normalized)) return "mjpeg";
  // "h264" was the old Unity-facing name for an H.264 MPEG-TS response.
  // Keep it as a compatibility alias for the Android-safe fragmented MP4
  // response; MPEG-TS remains available explicitly as mpegts/ts.
  if (["h264", "mp4", "fmp4", "fragmented-mp4", "fragmented_mp4"].includes(normalized)) {
    return "mp4";
  }
  if (["mpegts", "mpeg-ts", "ts"].includes(normalized)) return "h264";
  return DEFAULT_OUTPUT_FORMAT;
}

function resolveOutputFormat(req) {
  return normalizeOutputFormat(
    req.query?.format ||
      req.query?.output ||
      process.env.HXTEND_RTSP_OUTPUT_FORMAT ||
      DEFAULT_OUTPUT_FORMAT
  );
}

function normalizeBitrate(value, fallback = "8M") {
  const normalized = String(value || "").trim().toUpperCase();
  return /^\d+(?:\.\d+)?[KMG]?$/.test(normalized) ? normalized : fallback;
}

function getStreamOptions(req) {
  return {
    fps: clampNumber(
      req.query?.fps || process.env.HXTEND_RTSP_RELAY_FPS,
      24,
      12,
      60
    ),
    width: clampNumber(
      req.query?.width || process.env.HXTEND_RTSP_RELAY_WIDTH,
      854,
      640,
      1920
    ),
    quality: clampNumber(
      req.query?.quality || process.env.HXTEND_RTSP_RELAY_QUALITY,
      4,
      2,
      12
    ),
    bitrate: normalizeBitrate(
      req.query?.bitrate || process.env.HXTEND_RTSP_RELAY_BITRATE,
      "2M"
    ),
  };
}

function createFfmpegArgs(
  rtspUrl,
  options,
  transport,
  hardwareAcceleration = "",
  outputFormat = DEFAULT_OUTPUT_FORMAT
) {
  const args = ["-hide_banner", "-loglevel", "error", "-nostdin"];
  const isVideoOutput = outputFormat === "h264" || outputFormat === "mp4";
  const useCuda =
    (hardwareAcceleration === "cuda" || hardwareAcceleration === "cuda-upload") &&
    isVideoOutput;
  const useCudaDecode = hardwareAcceleration === "cuda";

  if (transport) args.push("-rtsp_transport", transport);
  if (useCudaDecode) {
    args.push(
      "-hwaccel",
      "cuda",
      "-hwaccel_output_format",
      "cuda",
      "-hwaccel_device",
      String(process.env.HXTEND_RTSP_GPU || "0")
    );
  }

  args.push(
    // FFmpeg exposes the RTSP socket timeout as -timeout. Keeping the input
    // queue and reorder window at zero is important for live glass display.
    "-timeout",
    "5000000",
    "-fflags",
    "nobuffer+discardcorrupt",
    "-flags",
    "low_delay",
    "-avioflags",
    "direct",
    "-analyzeduration",
    "0",
    "-probesize",
    "32768",
    "-max_delay",
    "0",
    "-rtbufsize",
    "64k",
    "-reorder_queue_size",
    "0",
    "-use_wallclock_as_timestamps",
    "1",
    "-i",
    rtspUrl,
    "-map",
    "0:v:0",
    "-an",
    "-sn",
    "-dn"
  );

  if (isVideoOutput) {
    const keyframeInterval = Math.max(1, Math.round(options.fps * 0.5));
    args.push(
      "-vf",
      useCudaDecode
        ? `scale_cuda=w=${options.width}:h=-2:format=nv12`
        : useCuda
          ? `format=nv12,hwupload_cuda,scale_cuda=w=${options.width}:h=-2:format=nv12`
          : `scale=w=${options.width}:h=-2:flags=fast_bilinear`,
      "-r",
      String(options.fps),
      "-fps_mode",
      "cfr",
      "-c:v",
      useCuda ? "h264_nvenc" : "libx264",
      "-preset",
      useCuda ? "p1" : "ultrafast",
      "-tune",
      useCuda ? "ull" : "zerolatency",
      "-profile:v",
      "main",
      "-g",
      String(keyframeInterval),
      "-keyint_min",
      String(keyframeInterval),
      "-bf",
      "0",
      "-refs",
      "1",
      "-rc-lookahead",
      "0",
      "-b:v",
      options.bitrate,
      "-maxrate",
      options.bitrate,
      "-bufsize",
      "1M"
    );

    if (useCuda) {
      args.push(
        "-rc",
        "cbr",
        "-zerolatency",
        "1",
        "-delay",
        "0",
        "-surfaces",
        "4",
        "-gpu",
        String(process.env.HXTEND_RTSP_GPU || "0"),
        "-forced-idr",
        "1",
        "-b_ref_mode",
        "disabled"
      );
    }

    if (outputFormat === "h264") {
      args.push(
        "-flush_packets",
        "1",
        "-muxdelay",
        "0",
        "-muxpreload",
        "0",
        "-mpegts_flags",
        "+resend_headers+initial_discontinuity",
        "-f",
        "mpegts",
        "pipe:1"
      );
    } else {
      // Unity/Android can progressively open fragmented MP4 over HTTP. The
      // empty initialization movie is emitted first and each IDR starts a
      // fresh fragment, so a new viewer never needs a seekable file.
      args.push(
        "-flush_packets",
        "1",
        "-movflags",
        "+empty_moov+default_base_moof+frag_keyframe+separate_moof+omit_tfhd_offset",
        "-f",
        "mp4",
        "pipe:1"
      );
    }
  } else {
    args.push(
      "-vf",
      useCudaDecode
        ? `fps=${options.fps},scale_cuda=w=${options.width}:h=-2:format=nv12,hwdownload,format=nv12`
        : `fps=${options.fps},scale=${options.width}:-2:flags=fast_bilinear`,
      "-threads",
      "1",
      "-q:v",
      String(options.quality),
      "-flush_packets",
      "1",
      "-f",
      "mpjpeg",
      "-boundary_tag",
      "ffmpeg",
      "pipe:1"
    );
  }

  return args;
}

const JPEG_START = Buffer.from([0xff, 0xd8]);
const JPEG_END = Buffer.from([0xff, 0xd9]);
const MULTIPART_FRAME_PREFIX = Buffer.from(
  "--ffmpeg\r\nContent-Type: image/jpeg\r\nContent-Length: "
);
const MULTIPART_FRAME_SUFFIX = Buffer.from("\r\n");

function createMultipartFrame(jpeg) {
  const length = Buffer.from(String(jpeg.length), "ascii");
  return Buffer.concat([
    MULTIPART_FRAME_PREFIX,
    length,
    Buffer.from("\r\n\r\n"),
    jpeg,
    MULTIPART_FRAME_SUFFIX,
  ]);
}

// FFmpeg's mpjpeg muxer can split a single JPEG over many stdout chunks.
// Reframing here lets every viewer receive complete parts and allows the
// per-viewer writer below to replace stale frames before they enter a socket.
class JpegFrameSplitter {
  constructor(onFrame) {
    this.onFrame = onFrame;
    this.buffer = Buffer.alloc(256 * 1024);
    this.length = 0;
    this.maxBufferLength = 16 * 1024 * 1024;
  }

  append(chunk) {
    if (!chunk || chunk.length === 0) return;

    // A pathological read must never make the parser write past its bounded
    // buffer. Keep the tail because it is the only part that can contain the
    // beginning of the next JPEG.
    if (chunk.length > this.maxBufferLength) {
      chunk = chunk.subarray(chunk.length - this.maxBufferLength);
    }

    if (this.length + chunk.length > this.maxBufferLength) {
      this.retainCurrentFrame();
      if (this.length + chunk.length > this.maxBufferLength) {
        this.length = 0;
      }
    }

    this.ensureCapacity(this.length + chunk.length);
    if (this.length + chunk.length > this.buffer.length) {
      this.length = 0;
      this.ensureCapacity(chunk.length);
    }

    chunk.copy(this.buffer, this.length);
    this.length += chunk.length;
    this.extractFrames();
  }

  indexOfMarker(marker, start) {
    return this.buffer.subarray(0, this.length).indexOf(marker, Math.max(0, start));
  }

  extractFrames() {
    while (this.length > 0) {
      const start = this.indexOfMarker(JPEG_START, 0);
      if (start < 0) {
        this.retainPossibleMarker();
        return;
      }

      if (start > 0) {
        this.removeFromStart(start);
        continue;
      }

      const end = this.indexOfMarker(JPEG_END, JPEG_START.length);
      if (end < 0) {
        if (this.length > this.maxBufferLength) this.retainCurrentFrame();
        return;
      }

      const frame = Buffer.from(this.buffer.subarray(0, end + JPEG_END.length));
      this.removeFromStart(end + JPEG_END.length);
      this.onFrame?.(frame);
    }
  }

  ensureCapacity(required) {
    if (required <= this.buffer.length) return;

    let nextLength = this.buffer.length;
    while (nextLength < required && nextLength < this.maxBufferLength) {
      nextLength *= 2;
    }

    if (nextLength < required) return;

    if (nextLength > this.buffer.length) {
      const next = Buffer.alloc(nextLength);
      this.buffer.copy(next, 0, 0, this.length);
      this.buffer = next;
    }
  }

  removeFromStart(count) {
    if (count <= 0) return;
    if (count >= this.length) {
      this.length = 0;
      return;
    }

    this.buffer.copy(this.buffer, 0, count, this.length);
    this.length -= count;
  }

  retainPossibleMarker() {
    const keep = this.length > 0 && this.buffer[this.length - 1] === 0xff ? 1 : 0;
    if (keep) this.buffer[0] = 0xff;
    this.length = keep;
  }

  retainCurrentFrame() {
    const start = this.indexOfMarker(JPEG_START, 0);
    if (start > 0) this.removeFromStart(start);
    else if (start < 0) this.retainPossibleMarker();
  }
}

// The MP4 muxer writes an initialization movie followed by moof/mdat pairs.
// Keep complete fragments so a viewer can join a running session without
// receiving half of an old fragment (which would make MediaPlayer reject it).
class Fmp4FragmentSplitter {
  constructor(onFragment) {
    this.onFragment = onFragment;
    this.buffer = Buffer.alloc(0);
    this.initializationBoxes = [];
    this.currentFragment = null;
    this.maxBoxSize = 64 * 1024 * 1024;
  }

  append(chunk) {
    if (!chunk || chunk.length === 0) return;
    this.buffer = this.buffer.length
      ? Buffer.concat([this.buffer, chunk])
      : Buffer.from(chunk);

    while (true) {
      const box = this.readBox();
      if (!box) return;

      if (box.type === "moof") {
        this.currentFragment = [box.data];
        continue;
      }

      if (this.currentFragment) {
        this.currentFragment.push(box.data);
        if (box.type === "mdat") {
          this.onFragment?.(
            this.initializationBoxes.length
              ? Buffer.concat(this.initializationBoxes)
              : null,
            Buffer.concat(this.currentFragment)
          );
          this.currentFragment = null;
        }
        continue;
      }

      // fMP4 starts with ftyp/moov. Preserve both exactly as FFmpeg emitted
      // them; this is the initialization segment required by new viewers.
      this.initializationBoxes.push(box.data);
    }
  }

  readBox() {
    if (this.buffer.length < 8) return null;

    let size = this.buffer.readUInt32BE(0);
    let headerSize = 8;
    if (size === 1) {
      if (this.buffer.length < 16) return null;
      const high = this.buffer.readUInt32BE(8);
      const low = this.buffer.readUInt32BE(12);
      size = high * 0x100000000 + low;
      headerSize = 16;
    } else if (size === 0) {
      return null;
    }

    if (!Number.isSafeInteger(size) || size < headerSize || size > this.maxBoxSize) {
      // A broken encoder attempt must not grow this buffer forever. Drop one
      // byte and rescan for the next plausible box header.
      this.buffer = this.buffer.subarray(1);
      return this.readBox();
    }

    if (this.buffer.length < size) return null;

    const data = Buffer.from(this.buffer.subarray(0, size));
    this.buffer = this.buffer.subarray(size);
    return {
      type: data.toString("ascii", 4, 8),
      data,
    };
  }
}

function sendJsonError(res, status, error, details = undefined) {
  if (res.headersSent) return;
  res.status(status).json({
    ok: false,
    error,
    ...(details ? { details } : {}),
  });
}

function summarizeFfmpegError(value) {
  return String(value || "")
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean)
    .slice(-4)
    .join(" | ");
}

function createSessionKey(
  monitorId,
  rtspUrl,
  options,
  transports,
  accelerationModes,
  outputFormat
) {
  return JSON.stringify({
    rtspUrl,
    ...options,
    transports,
    accelerationModes,
    outputFormat,
  });
}

class RtspRelaySession {
  constructor({
    key,
    monitorId,
    rtspUrl,
    options,
    transports,
    accelerationModes,
    outputFormat,
  }) {
    this.key = key;
    this.monitorId = monitorId;
    this.rtspUrl = rtspUrl;
    this.options = options;
    this.transports = transports;
    this.accelerationModes = accelerationModes;
    this.outputFormat = outputFormat;
    this.attempts = transports.flatMap((transport) =>
      accelerationModes.map((hardwareAcceleration) => ({
        transport,
        hardwareAcceleration,
      }))
    );
    this.clients = new Set();
    this.ffmpeg = null;
    this.startupTimer = null;
    this.reconnectTimer = null;
    this.attemptIndex = 0;
    this.preferredAttemptIndex = 0;
    this.reconnectDelayMs = 250;
    this.lastFailureLogAt = 0;
    this.lastFailure = "";
    this.closed = false;
    this.frameSplitter = null;
    this.fmp4Splitter = null;
    this.latestMultipartFrame = null;
    this.latestFrameAt = 0;
    this.latestFmp4Init = null;
    this.latestFmp4Fragment = null;
    this.latestFmp4FragmentAt = 0;
  }

  attach(req, res) {
    if (this.closed) return;

    const client = {
      req,
      res,
      pendingChunks: [],
      pendingBytes: 0,
      mp4Initialized: false,
    };
    this.clients.add(client);
    const isH264 = this.outputFormat === "h264";
    const isFmp4 = this.outputFormat === "mp4";
    const isVideo = isH264 || isFmp4;
    res.writeHead(200, {
      "Content-Type": isH264
        ? "video/mp2t"
        : isFmp4
          ? "video/mp4"
          : "multipart/x-mixed-replace; boundary=ffmpeg",
      "Cache-Control": "no-cache, no-store, must-revalidate",
      Pragma: "no-cache",
      Expires: "0",
      Connection: "keep-alive",
      "Keep-Alive": "timeout=120",
      "X-Accel-Buffering": "no",
      "Content-Encoding": "identity",
      "X-Hxtend-RTSP-Transport": "shared",
      "X-Hxtend-RTSP-Codec": isVideo ? "h264" : "mjpeg",
      "X-Hxtend-RTSP-Container": isFmp4 ? "fragmented-mp4" : isH264 ? "mpegts" : "multipart-jpeg",
      "X-Hxtend-RTSP-Acceleration": isVideo ? "cuda/nvenc-preferred" : "cpu-jpeg",
      "X-Hxtend-RTSP-Latency": isFmp4
        ? "low-latency-fmp4"
        : isH264
          ? "low-latency-mpegts"
          : "latest-frame",
    });
    res.flushHeaders?.();

    if (res.socket) {
      res.socket.setNoDelay?.(true);
      res.socket.setKeepAlive?.(true, 30000);
      res.socket.setTimeout?.(0);
    }

    const detach = () => this.detach(client);
    req.on("aborted", detach);
    res.on("close", detach);
    res.on("error", detach);

    // MJPEG viewers can safely receive one complete JPEG immediately. fMP4
    // viewers can also join an existing encoder using its init + last fragment.
    if (
      !isH264 &&
      !isFmp4 &&
      this.latestMultipartFrame &&
      Date.now() - this.latestFrameAt <= 500
    ) {
      this.queueClientFrame(client, this.latestMultipartFrame);
    }

    if (
      isFmp4 &&
      this.latestFmp4Init &&
      this.latestFmp4Fragment &&
      Date.now() - this.latestFmp4FragmentAt <= 2000
    ) {
      this.queueClientChunk(client, this.latestFmp4Init);
      client.mp4Initialized = true;
      this.queueClientChunk(client, this.latestFmp4Fragment);
    }

    this.ensureStarted();
  }

  detach(client) {
    if (!this.clients.delete(client)) return;
    client.detached = true;
    client.pendingFrame = null;
    client.pendingChunks = null;
    client.pendingBytes = 0;
    if (this.clients.size === 0) this.dispose();
  }

  broadcastFrame(jpeg) {
    if (this.closed || !jpeg || jpeg.length === 0) return;
    const multipartFrame = createMultipartFrame(jpeg);
    this.latestMultipartFrame = multipartFrame;
    this.latestFrameAt = Date.now();
    for (const client of Array.from(this.clients)) {
      this.queueClientFrame(client, multipartFrame);
    }
  }

  broadcastH264Chunk(chunk) {
    if (this.closed || !chunk || chunk.length === 0) return;
    for (const client of Array.from(this.clients)) {
      // Never drop arbitrary bytes from a continuous H.264 stream. Dropping
      // one TS/MP4 chunk corrupts the decoder; a client that cannot keep up is
      // disconnected once its bounded queue is full and can reconnect cleanly.
      this.queueClientChunk(client, chunk);
    }
  }

  broadcastFmp4Fragment(initialization, fragment) {
    if (this.closed || !fragment || fragment.length === 0) return;
    if (initialization?.length) this.latestFmp4Init = initialization;
    this.latestFmp4Fragment = fragment;
    this.latestFmp4FragmentAt = Date.now();

    for (const client of Array.from(this.clients)) {
      if (!client.mp4Initialized && this.latestFmp4Init) {
        this.queueClientChunk(client, this.latestFmp4Init);
        client.mp4Initialized = true;
      }
      this.queueClientChunk(client, fragment);
    }
  }

  queueClientFrame(client, frame) {
    if (
      !client ||
      client.detached ||
      client.res.writableEnded ||
      client.res.destroyed
    ) {
      if (client) this.detach(client);
      return;
    }

    // A slow visor gets at most one queued frame. Replacing it prevents
    // network backpressure from becoming visible delay in the glasses.
    client.pendingFrame = frame;
    this.flushClientFrame(client);
  }

  flushClientFrame(client) {
    if (
      !client ||
      client.detached ||
      client.waitingDrain ||
      client.res.writableEnded ||
      client.res.destroyed
    ) {
      return;
    }

    const frame = client.pendingFrame;
    client.pendingFrame = null;
    if (!frame) return;

    try {
      const canContinue = client.res.write(frame);
      if (!canContinue) {
        client.waitingDrain = true;
        client.res.once("drain", () => {
          client.waitingDrain = false;
          this.flushClientFrame(client);
        });
      } else if (client.pendingFrame) {
        this.flushClientFrame(client);
      }
    } catch {
      this.detach(client);
    }
  }

  queueClientChunk(client, chunk) {
    if (
      !client ||
      client.detached ||
      client.res.writableEnded ||
      client.res.destroyed
    ) {
      if (client) this.detach(client);
      return;
    }

    if (!client.pendingChunks) client.pendingChunks = [];
    const pendingBytes = Number(client.pendingBytes || 0) + chunk.length;
    if (pendingBytes > MAX_PENDING_VIDEO_BYTES) {
      this.detach(client);
      return;
    }

    client.pendingChunks.push(chunk);
    client.pendingBytes = pendingBytes;
    this.flushClientChunks(client);
  }

  flushClientChunks(client) {
    if (
      !client ||
      client.detached ||
      client.waitingDrain ||
      client.res.writableEnded ||
      client.res.destroyed
    ) {
      return;
    }

    while (client.pendingChunks?.length) {
      const chunk = client.pendingChunks.shift();
      client.pendingBytes = Math.max(0, Number(client.pendingBytes || 0) - chunk.length);
      try {
        const canContinue = client.res.write(chunk);
        if (!canContinue) {
          client.waitingDrain = true;
          client.res.once("drain", () => {
            client.waitingDrain = false;
            this.flushClientChunks(client);
          });
          return;
        }
      } catch {
        this.detach(client);
        return;
      }
    }
  }

  ensureStarted() {
    if (this.closed || this.clients.size === 0 || this.ffmpeg || this.reconnectTimer) {
      return;
    }

    const attempt = this.attempts[this.attemptIndex] || this.attempts[0];
    if (!attempt) return;

    let child;
    try {
      child = spawn(
        resolveFfmpegPath(),
        createFfmpegArgs(
          this.rtspUrl,
          this.options,
          attempt.transport,
          attempt.hardwareAcceleration,
          this.outputFormat
        ),
        {
          stdio: ["ignore", "pipe", "pipe"],
          windowsHide: true,
        }
      );
    } catch (error) {
      this.lastFailure = error.message;
      this.scheduleReconnect();
      return;
    }

    this.ffmpeg = child;
    let started = false;
    let stderr = "";
    const currentAttemptIndex = this.attemptIndex;

    const markStarted = () => {
      if (started) return;
      started = true;
      this.preferredAttemptIndex = currentAttemptIndex;
      this.reconnectDelayMs = 250;
      if (this.startupTimer) clearTimeout(this.startupTimer);
      this.startupTimer = null;
    };

    // Start each FFmpeg attempt with clean parsers. A new fMP4 attempt needs a
    // new initialization segment; old fragments must never cross reconnects.
    this.frameSplitter = null;
    this.fmp4Splitter = null;
    if (this.outputFormat === "mjpeg") {
      this.frameSplitter = new JpegFrameSplitter((frame) => {
        markStarted();
        this.broadcastFrame(frame);
      });
    } else if (this.outputFormat === "mp4") {
      this.latestFmp4Init = null;
      this.latestFmp4Fragment = null;
      this.latestFmp4FragmentAt = 0;
      for (const client of this.clients) client.mp4Initialized = false;
      this.fmp4Splitter = new Fmp4FragmentSplitter((initialization, fragment) => {
        markStarted();
        this.broadcastFmp4Fragment(initialization, fragment);
      });
    }

    this.startupTimer = setTimeout(() => {
      if (this.ffmpeg !== child || started) return;
      this.lastFailure = stderr || "FFmpeg did not produce a frame in time";
      try {
        child.kill("SIGTERM");
      } catch {
        // The close handler will schedule the next attempt.
      }
    }, DEFAULT_STARTUP_TIMEOUT_MS);

    child.stdout.on("data", (chunk) => {
      if (this.closed || this.ffmpeg !== child || !chunk?.length) return;
      if (this.outputFormat === "h264") {
        markStarted();
        this.broadcastH264Chunk(chunk);
      } else if (this.outputFormat === "mp4") {
        this.fmp4Splitter?.append(chunk);
      } else {
        this.frameSplitter?.append(chunk);
      }
    });

    child.stderr.on("data", (chunk) => {
      stderr += chunk.toString();
      if (stderr.length > 6000) stderr = stderr.slice(-6000);
    });

    child.on("error", (error) => {
      if (this.ffmpeg !== child) return;
      this.lastFailure = error.message;
    });

    child.on("close", (code) => {
      if (this.ffmpeg !== child) return;
      this.ffmpeg = null;
      if (this.startupTimer) clearTimeout(this.startupTimer);
      this.startupTimer = null;

      if (this.closed || this.clients.size === 0) return;

      if (!started) {
        this.lastFailure = stderr || this.lastFailure || `FFmpeg exited with code ${code}`;
        this.attemptIndex = (currentAttemptIndex + 1) % this.attempts.length;
        if (this.attemptIndex === 0) {
          this.logFailure(code);
          this.reconnectDelayMs = Math.min(
            MAX_RECONNECT_DELAY_MS,
            Math.max(350, this.reconnectDelayMs * 1.6)
          );
        }
      } else {
        // Once a transport works, reconnect with that exact mode first.
        this.attemptIndex = this.preferredAttemptIndex;
        this.reconnectDelayMs = Math.min(
          MAX_RECONNECT_DELAY_MS,
          Math.max(250, this.reconnectDelayMs * 1.35)
        );
      }

      this.scheduleReconnect();
    });
  }

  scheduleReconnect() {
    if (this.closed || this.clients.size === 0 || this.reconnectTimer) return;

    const delay = Math.max(200, Math.min(MAX_RECONNECT_DELAY_MS, this.reconnectDelayMs));
    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      this.ensureStarted();
    }, delay);
  }

  logFailure(code) {
    const now = Date.now();
    if (now - this.lastFailureLogAt < 8000) return;
    this.lastFailureLogAt = now;
    console.warn("rtsp-relay source unavailable; retrying with backoff", {
      monitorId: this.monitorId,
      code,
      transport: this.transports.join(","),
      error: summarizeFfmpegError(this.lastFailure),
    });
  }

  dispose() {
    if (this.closed) return;
    this.closed = true;
    if (this.startupTimer) clearTimeout(this.startupTimer);
    if (this.reconnectTimer) clearTimeout(this.reconnectTimer);
    this.startupTimer = null;
    this.reconnectTimer = null;

    const child = this.ffmpeg;
    this.ffmpeg = null;
    if (child && !child.killed) {
      try {
        child.kill("SIGTERM");
      } catch {
        // The process may already be closed.
      }
    }

    if (relaySessions.get(this.key) === this) relaySessions.delete(this.key);
    this.latestMultipartFrame = null;
    this.latestFrameAt = 0;
    this.latestFmp4Init = null;
    this.latestFmp4Fragment = null;
    this.latestFmp4FragmentAt = 0;
    this.frameSplitter = null;
    this.fmp4Splitter = null;
  }
}

export default function handler(req, res) {
  if (req.method !== "GET") {
    return sendJsonError(res, 405, "Method not allowed");
  }

  const monitorId = String(req.query?.monitorId || "").trim();
  const monitorNumber = getMonitorNumber(monitorId);
  if (monitorNumber < MIN_RTSP_MONITOR || monitorNumber > MAX_RTSP_MONITOR) {
    return sendJsonError(
      res,
      400,
      `RTSP relay is only available for monitors ${MIN_RTSP_MONITOR} to ${MAX_RTSP_MONITOR}`
    );
  }

  const rtspUrl = normalizeRtspUrl(req.query?.url) || readMonitorRtspUrl(monitorId);
  if (!rtspUrl) {
    return sendJsonError(res, 404, "No RTSP URL configured for this monitor");
  }

  const options = getStreamOptions(req);
  const transports = resolveRtspTransports(req);
  const accelerationModes = resolveHardwareAccelerationModes(req);
  const outputFormat = resolveOutputFormat(req);
  const key = createSessionKey(
    monitorId,
    rtspUrl,
    options,
    transports,
    accelerationModes,
    outputFormat
  );

  let session = relaySessions.get(key);
  if (!session || session.closed) {
    session = new RtspRelaySession({
      key,
      monitorId,
      rtspUrl,
      options,
      transports,
      accelerationModes,
      outputFormat,
    });
    relaySessions.set(key, session);
  }

  session.attach(req, res);
}
