const fs = require("fs");
const os = require("os");
const path = require("path");
const { spawn } = require("child_process");

const projectRoot = path.join(__dirname, "..", "..");
const layoutPath = path.join(__dirname, "..", "data", "monitor-layout.json");
const sourceStatusPath = path.join(__dirname, "..", "data", "monitor-source-status.json");
const maxMonitors = Math.max(
  3,
  Math.min(10, Number(process.env.HXTEND_RTSP_MAX_MONITORS) || 10)
);
const fps = Math.max(12, Math.min(60, Number(process.env.HXTEND_RTSP_RELAY_FPS) || 24));
const extraFps = Math.max(12, Math.min(30, Number(process.env.HXTEND_RTSP_EXTRA_FPS) || 20));
// Monitors 6-10 use a lower 360p profile so ten active hardware decoders do
// not multiply network and thermal load without a visible gain at XR size.
const width = Math.max(640, Math.min(1920, Number(process.env.HXTEND_RTSP_RELAY_WIDTH) || 854));
const extraWidth = Math.max(640, Math.min(1280, Number(process.env.HXTEND_RTSP_EXTRA_WIDTH) || 640));
const bitrate = String(process.env.HXTEND_RTSP_RELAY_BITRATE || "1.5M").toUpperCase();
const extraBitrate = String(process.env.HXTEND_RTSP_EXTRA_BITRATE || "900k").toUpperCase();
// The first two MJPEG sources keep 25 fps and 960x540 for sharper priority
// screens without sending full 720p frames to the headset.
const httpFeedFps = Math.max(15, Math.min(60, Number(process.env.HXTEND_HTTP_RTSP_FPS) || 25));
const httpFeedWidth = Math.max(640, Math.min(1920, Number(process.env.HXTEND_HTTP_RTSP_WIDTH) || 960));
const httpFeedBitrate = String(process.env.HXTEND_HTTP_RTSP_BITRATE || "1.5M").toUpperCase();
const dashboardHost =
  process.env.HXTEND_DASHBOARD_HOST ||
  process.env.NEXT_PUBLIC_HXTEND_DASHBOARD_HOST ||
  "192.168.8.237";
const configuredStreamHost =
  process.env.HXTEND_CAMERA_STREAM_HOST || process.env.HXTEND_STREAM_HOST || "";
function getHostname(value) {
  try {
    return new URL(/^[a-z]+:\/\//i.test(value) ? value : `http://${value}`)
      .hostname.replace(/^\[|\]$/g, "").toLowerCase();
  } catch (_) {
    return String(value || "").toLowerCase().replace(/:\d+$/, "");
  }
}
const streamHost =
  (configuredStreamHost && getHostname(configuredStreamHost) !== getHostname(dashboardHost)
    ? configuredStreamHost
    : "192.168.8.237");
const gpu = String(process.env.HXTEND_RTSP_GPU || "0");
const rtspPort = Number(process.env.HXTEND_RTSP_SERVER_PORT) || 8554;
const publishTransport = String(
  process.env.HXTEND_RTSP_PUBLISH_TRANSPORT || "tcp"
).toLowerCase();
const bundledFfmpegPath = path.join(
  projectRoot,
  "tools",
  "ffmpeg",
  "bin",
  "ffmpeg.exe"
);
const ffmpegPath =
  process.env.HXTEND_FFMPEG_PATH ||
  (process.platform === "win32" && fs.existsSync(bundledFfmpegPath)
    ? bundledFfmpegPath
    : "ffmpeg");

const states = new Map();
let stopping = false;
const diagnosticLogPath = process.env.HXTEND_RTSP_PUBLISHER_LOG ||
  path.join(os.tmpdir(), "hxtend-rtsp-publishers.log");

function writeDiagnostic(message) {
  try {
    if (fs.existsSync(diagnosticLogPath) && fs.statSync(diagnosticLogPath).size > 256 * 1024)
      fs.writeFileSync(diagnosticLogPath, "", "utf8");
    const safeMessage = String(message).replace(/(?:https?|rtsps?):\/\/[^\s'\"]+/gi, "[stream-url]");
    fs.appendFileSync(diagnosticLogPath, `${new Date().toISOString()} ${safeMessage}${os.EOL}`, "utf8");
  } catch (_) {
    // Diagnostics are best-effort and must never interrupt a stream.
  }
}

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
}

function buildHttpFeedUrl(monitorNumber) {
  try {
    const rawHost = /^https?:\/\//i.test(streamHost) ? streamHost : `http://${streamHost}`;
    const url = new URL(rawHost);
    url.port = String(8000 + monitorNumber);
    url.pathname = "/feed";
    url.search = "";
    url.hash = "";
    return url.toString();
  } catch (_) {
    return `http://${streamHost}:${8000 + monitorNumber}/feed`;
  }
}

function readSources() {
  try {
    const layout = JSON.parse(fs.readFileSync(layoutPath, "utf8"));
    if (!Array.isArray(layout)) return [];

    return layout
      .map((item) => {
        const match = String(item?.id || "").match(/^monitor-(\d+)$/i);
        const monitorNumber = match ? Number(match[1]) : 0;
        return {
          id: String(item?.id || "").toLowerCase(),
          monitorNumber,
          kind: monitorNumber <= 2 ? "mjpeg" : "rtsp",
          url: monitorNumber <= 2
            ? buildHttpFeedUrl(monitorNumber)
            : normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || ""),
          enabled: item?.enabled !== false,
        };
      })
      .filter(
        (item) =>
          item.monitorNumber >= 1 &&
          item.monitorNumber <= maxMonitors &&
          item.enabled &&
          item.url
      );
  } catch (error) {
    console.error(`[rtsp-publishers] Cannot read monitor layout: ${error.message}`);
    return [];
  }
}

function buildFfmpegArgs(source, mode) {
  const useCudaDecode = mode === "cuda" && source.kind === "rtsp";
  const useNvenc = mode !== "software";
  const isExtraMonitor = source.kind === "rtsp" && source.monitorNumber >= 6;
  const outputFps = source.kind === "mjpeg"
    ? httpFeedFps
    : isExtraMonitor ? extraFps : fps;
  const outputWidth = source.kind === "mjpeg"
    ? httpFeedWidth
    : isExtraMonitor ? extraWidth : width;
  const outputBitrate = source.kind === "mjpeg"
    ? httpFeedBitrate
    : isExtraMonitor ? extraBitrate : bitrate;
  const outputBufferSize = getLowLatencyBufferSize(outputBitrate);
  const keyframeInterval = Math.max(1, Math.round(outputFps * 0.5));
  const args = [
    "-hide_banner",
    "-loglevel",
    source.kind === "mjpeg" ? "info" : "warning",
    "-nostdin",
    "-progress",
    "pipe:2",
  ];

  if (source.kind === "rtsp") args.push("-rtsp_transport", "tcp");
  if (useCudaDecode) {
    args.push(
      "-hwaccel",
      "cuda",
      "-hwaccel_output_format",
      "cuda",
      "-hwaccel_device",
      gpu
    );
  }

  const scaledFilter = useCudaDecode
    ? `scale_cuda=w=${outputWidth}:h=-2:format=nv12`
    : mode === "cuda-upload"
      ? `format=nv12,hwupload_cuda,scale_cuda=w=${outputWidth}:h=-2:format=nv12`
      : `scale=w=${outputWidth}:h=-2:flags=fast_bilinear`;
  const videoFilter = source.kind === "mjpeg"
    ? `blackframe=amount=98:threshold=48,${scaledFilter}`
    : scaledFilter;

  args.push(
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
    "-use_wallclock_as_timestamps",
    "1"
  );

  if (source.kind === "mjpeg") {
    args.push("-rw_timeout", "5000000", "-f", "mpjpeg", "-i", source.url);
  } else {
    args.push(
      "-timeout",
      "5000000",
      "-reorder_queue_size",
      "0",
      "-i",
      source.url
    );
  }

  args.push(
    "-map",
    "0:v:0",
    "-an",
    "-sn",
    "-dn",
    "-vf",
    videoFilter,
    "-fps_mode",
    "passthrough",
    "-c:v",
    useNvenc ? "h264_nvenc" : "libx264",
    "-preset",
    useNvenc ? "p1" : "ultrafast",
    "-tune",
    useNvenc ? "ull" : "zerolatency",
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
    outputBitrate,
    "-maxrate",
    outputBitrate,
    "-bufsize",
    outputBufferSize
  );

  if (useNvenc) {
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
      gpu,
      "-forced-idr",
      "1",
      "-b_ref_mode",
      "disabled"
    );
  }

  args.push(
    "-flush_packets",
    "1",
    "-muxdelay",
    "0",
    "-muxpreload",
    "0",
    "-f",
    "rtsp",
    "-rtsp_transport",
    publishTransport === "udp" ? "udp" : "tcp",
    `rtsp://127.0.0.1:${rtspPort}/${source.id}`
  );

  return args;
}

function getLowLatencyBufferSize(bitrate) {
  const match = String(bitrate || "").trim().toUpperCase().match(/^(\d+(?:\.\d+)?)([KMG])?$/);
  if (!match) return "512k";

  const scale = match[2] === "G" ? 1e9 : match[2] === "M" ? 1e6 : match[2] === "K" ? 1e3 : 1;
  const bitsPerSecond = Number(match[1]) * scale;
  // Keep the encoder's VBV window near 125 ms with enough room for modest
  // Wi-Fi jitter, without adding a large fixed buffer to the 900 kbps feeds.
  const bufferKilobits = Math.max(128, Math.min(1000, Math.round(bitsPerSecond / 8000)));
  return `${bufferKilobits}k`;
}

function isSourceInterruption(message) {
  return /connection to .* failed|error opening input|error during demuxing|error opening input file|error number -138|timed? out|i\/o error|end of file|server returned \d{3}/i.test(
    String(message || "")
  );
}

function isHardwarePipelineFailure(message) {
  return /unknown encoder.*h264_nvenc|h264_nvenc.*(?:not found|not supported|failed)|no capable devices found|no cuda capable device|cuda_error|error while opening encoder|hwupload_cuda.*(?:error|failed)|device setup failed/i.test(
    String(message || "")
  );
}

function writeSourceStatus() {
  try {
    fs.mkdirSync(path.dirname(sourceStatusPath), { recursive: true });
    const streams = {};
    for (const monitorNumber of [1, 2]) {
      const state = states.get(`monitor-${monitorNumber}`);
      streams[`monitor-${monitorNumber}`] = Boolean(
        state && state.child && state.signalAvailable && !state.signalInBlack
      );
    }

    const temporaryPath = `${sourceStatusPath}.tmp`;
    fs.writeFileSync(temporaryPath, JSON.stringify({ updatedAt: Date.now(), streams }), "utf8");
    fs.renameSync(temporaryPath, sourceStatusPath);
  } catch (error) {
    writeDiagnostic(`Could not update monitor source status: ${error.message}`);
  }
}

function setSourceSignalState(state, available) {
  if (!state || state.signalAvailable === available)
    return;

  state.signalAvailable = available;
  writeSourceStatus();
}

function scheduleSourceSignalReady(source, state, child) {
  if (source.kind !== "mjpeg" || state.signalCheckTimer || state.signalInBlack)
    return;

  state.signalCheckTimer = setTimeout(() => {
    state.signalCheckTimer = null;
    if (state.child !== child || state.signalInBlack || state.cancelled)
      return;

    setSourceSignalState(state, true);
  }, 1250);
}

function consumeSignalDetection(source, state, child, text) {
  if (source.kind !== "mjpeg")
    return;

  state.signalLogBuffer += text;
  const lines = state.signalLogBuffer.split(/\r\n|\n|\r/);
  state.signalLogBuffer = lines.pop() || "";
  for (const line of lines) {
    // blackframe reports each mostly-black frame immediately. The upstream
    // feeds use a dark animated "Looking for signal" slate, so blackdetect's
    // delayed segment summaries would expose that placeholder during startup.
    const match = line.match(/pblack:\s*(\d+)/i);
    if (match && Number(match[1]) >= 98) {
      state.signalInBlack = true;
      if (state.signalCheckTimer) {
        clearTimeout(state.signalCheckTimer);
        state.signalCheckTimer = null;
      }
      setSourceSignalState(state, false);
    }
  }
}

function clearSourceSignalCheck(state) {
  if (state?.signalCheckTimer) {
    clearTimeout(state.signalCheckTimer);
    state.signalCheckTimer = null;
  }
}

function stopChild(state) {
  const child = state?.child;
  if (!child || child.killed || !child.pid) return;

  if (process.platform === "win32") {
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

function launch(source, state) {
  if (stopping || !source?.url) return;

  // Use the fully GPU-resident NVDEC -> CUDA scale -> NVENC path first. Some
  // cameras make the CPU-upload variant wait forever even though the RTSP
  // stream is healthy (this was especially visible on monitors 4 and 5).
  // Keep it as a fallback, followed by NVENC with CPU decode, so a camera-
  // specific NVDEC issue never turns the stream into a pure CPU encode.
  // Monitor 4's camera exposes a high-rate/full-range H.264 feed that is not
  // reliable with direct NVDEC on this driver. Start that source with the
  // stable CPU-decode -> CUDA-scale -> NVENC path so it never spends its first
  // ten seconds black while waiting for the CUDA fallback. H.264 encoding is
  // still performed by NVENC; the exception is limited to this camera.
  const modes = source.kind === "mjpeg"
    ? ["cuda-upload", "nvenc", "software"]
    : source.monitorNumber === 4
      ? ["cuda-upload", "nvenc", "cuda", "software"]
      : ["cuda", "cuda-upload", "nvenc", "software"];
  const modeIndex = Math.min(state.modeIndex || 0, modes.length - 1);
  const mode = modes[modeIndex];
  const args = buildFfmpegArgs(source, mode);
  let stderr = "";

  let child;
  try {
    child = spawn(ffmpegPath, args, {
      stdio: ["ignore", "ignore", "pipe"],
      windowsHide: true,
    });
  } catch (error) {
    console.error(`[rtsp-publishers] ${source.id} cannot start FFmpeg: ${error.message}`);
    schedule(source, state, 1500);
    return;
  }

  state.child = child;
  state.mode = mode;
  state.ready = false;
  state.signalInBlack = false;
  state.signalLogBuffer = "";
  clearSourceSignalCheck(state);
  setSourceSignalState(state, false);
  writeDiagnostic(`${source.id} starting ${mode}`);
  state.startupTimer = setTimeout(() => {
    if (state.child !== child || state.ready || stopping || state.cancelled) return;

    console.warn(`[rtsp-publishers] ${source.id} ${mode} produced no decoded frame in 10s; switching mode.`);
    writeDiagnostic(`${source.id} ${mode} produced no decoded frame in 10s; switching mode`);
    state.forceModeSwitch = true;
    stopChild(state);
  }, 10000);

  child.stderr.on("data", (chunk) => {
    const text = chunk.toString();
    if (/^frame=\s*[1-9]\d*/m.test(text)) {
      const firstOutputFrame = !state.ready;
      state.ready = true;
      state.consecutiveFailures = 0;
      state.modeIndex = modeIndex;
      if (source.kind === "mjpeg") {
        state.signalInBlack = false;
        scheduleSourceSignalReady(source, state, child);
      } else if (firstOutputFrame) {
        scheduleSourceSignalReady(source, state, child);
      }
    }
    // Handle the detector after progress markers so a black-frame report in
    // the same stderr chunk always wins over the live-video debounce.
    consumeSignalDetection(source, state, child, text);
    const diagnostics = text.split(/\r?\n/).filter((line) =>
      /warning|error|failed|invalid|unknown|could not|unable|not found/i.test(line)
    );
    if (diagnostics.length)
      writeDiagnostic(`${source.id} ${mode}: ${diagnostics.join(" | ").slice(0, 1200)}`);
    stderr += text;
    if (stderr.length > 5000) stderr = stderr.slice(-5000);
  });

  child.on("error", (error) => {
    if (state.child === child) {
      stderr += `\n${error.message}`;
    }
  });

  child.on("exit", (code) => {
    if (state.child !== child) return;
    clearSourceSignalCheck(state);
    state.signalInBlack = false;
    state.signalLogBuffer = "";
    setSourceSignalState(state, false);
    state.child = null;
    if (state.startupTimer) clearTimeout(state.startupTimer);
    state.startupTimer = null;
    if (stopping) return;

    if (state.cancelled) return;

    const detail = stderr
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter(Boolean)
      .slice(-2)
      .join(" | ");
    if (code !== 0 && detail) {
      console.warn(`[rtsp-publishers] ${source.id} ${mode} stopped (${code}): ${detail}`);
    }
    if (code !== 0 || !state.ready)
      writeDiagnostic(`${source.id} ${mode} exited (${code}); ${detail || "no decoded frame"}`);

    const sourceInterrupted = isSourceInterruption(stderr);
    const inputWasReadable = /Input #\d+|Stream #\d+:\d+/i.test(stderr);
    const shouldTryNextMode = modeIndex < modes.length - 1 && !sourceInterrupted &&
      (isHardwarePipelineFailure(stderr) || (state.forceModeSwitch && inputWasReadable));
    // Keep a working GPU encoder across temporary source/network failures.
    // Only move to a fallback encoder when FFmpeg actually rejects the GPU
    // path or a readable source remains stalled during startup.
    state.modeIndex = shouldTryNextMode ? modeIndex + 1 : modeIndex;
    state.forceModeSwitch = false;
    state.consecutiveFailures = code === 0 ? 0 : state.consecutiveFailures + 1;
    const retryDelay = code === 0
      ? 300
      : sourceInterrupted
        ? Math.min(1800, Math.round(250 * Math.pow(1.45, state.consecutiveFailures - 1)))
        : Math.min(10000, Math.round(800 * Math.pow(1.6, state.consecutiveFailures - 1)));
    schedule(source, state, retryDelay);
  });
}

function schedule(source, state, delayMs) {
  if (stopping || state.timer) return;
  state.timer = setTimeout(() => {
    state.timer = null;
    const current = readSources().find((item) => item.id === source.id);
    if (!current || current.url !== state.url) return;
    launch(current, state);
  }, delayMs);
}

function sync() {
  if (stopping) return;

  const sources = readSources();
  const activeIds = new Set(sources.map((source) => source.id));

  for (const [id, state] of states) {
    if (!activeIds.has(id)) {
      state.cancelled = true;
      if (state.timer) clearTimeout(state.timer);
      stopChild(state);
      states.delete(id);
    }
  }

  for (const source of sources) {
    let state = states.get(source.id);
    if (!state) {
      state = {
        url: source.url,
        child: null,
        timer: null,
        startupTimer: null,
        modeIndex: 0,
        mode: "",
        ready: false,
        signalAvailable: false,
        signalInBlack: false,
        signalCheckTimer: null,
        signalLogBuffer: "",
        cancelled: false,
        forceModeSwitch: false,
        consecutiveFailures: 0,
      };
      states.set(source.id, state);
      schedule(source, state, 1500);
      continue;
    }

    if (state.url !== source.url) {
      if (state.timer) clearTimeout(state.timer);
      clearSourceSignalCheck(state);
      state.signalInBlack = false;
      state.signalLogBuffer = "";
      setSourceSignalState(state, false);
      stopChild(state);
      state.timer = null;
      state.url = source.url;
      state.modeIndex = 0;
      state.consecutiveFailures = 0;
      schedule(source, state, 1500);
    }
  }

  writeSourceStatus();
}

function stopAll() {
  if (stopping) return;
  stopping = true;
  for (const state of states.values()) {
    if (state.timer) clearTimeout(state.timer);
    clearSourceSignalCheck(state);
    state.signalInBlack = false;
    setSourceSignalState(state, false);
    stopChild(state);
  }
  writeSourceStatus();
  states.clear();
  process.exit(0);
}

sync();
const syncTimer = setInterval(sync, 5000);
process.on("SIGINT", () => {
  clearInterval(syncTimer);
  stopAll();
});
process.on("SIGTERM", () => {
  clearInterval(syncTimer);
  stopAll();
});

console.log(
  `[rtsp-publishers] RTSP H.264 publisher active on port ${rtspPort}; ` +
    `UDP readers are served by MediaMTX and FFmpeg publishes over ${publishTransport.toUpperCase()}.`
);
