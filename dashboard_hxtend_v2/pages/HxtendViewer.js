import * as React from "react";
import Head from "next/head";
import {
  Box,
  Chip,
  IconButton,
  Stack,
  Tooltip,
  Typography,
} from "@mui/material";
import FullscreenRoundedIcon from "@mui/icons-material/FullscreenRounded";
import RefreshRoundedIcon from "@mui/icons-material/RefreshRounded";
import VideocamRoundedIcon from "@mui/icons-material/VideocamRounded";
import { getCameraStreamHost } from "../utils/stream-hosts";

const MAX_MONITORS = 10;
const RTSP_MONITOR_START_INDEX = 3;
const RTSP_MONITOR_END_INDEX = MAX_MONITORS;
const LAYOUT_POLL_MS = 2000;
const PROCEDURES_POLL_MS = 8000;
const DASHBOARD_STREAM_HOST = getCameraStreamHost();
function getRelayProfile(activeMonitorCount) {
  if (activeMonitorCount >= 8) {
    return { width: 640, fps: 18, quality: 8 };
  }

  if (activeMonitorCount >= 5) {
    return { width: 854, fps: 20, quality: 7 };
  }

  if (activeMonitorCount >= 3) {
    return { width: 960, fps: 24, quality: 6 };
  }

  return { width: 960, fps: 25, quality: 6 };
}

function getMonitorNumber(id) {
  const match = String(id || "").match(/monitor-(\d+)/i);
  return match ? Number(match[1]) : 0;
}

function normalizeRtspUrl(value) {
  const url = String(value || "").trim();
  if (!url || url === "rtsp://" || !/^rtsp:\/\//i.test(url)) return "";
  return url;
}

function isRtspMonitor(monitorId) {
  const monitorNumber = getMonitorNumber(monitorId);
  return monitorNumber >= RTSP_MONITOR_START_INDEX && monitorNumber <= RTSP_MONITOR_END_INDEX;
}

function isMjpegMonitor(monitorId) {
  const monitorNumber = getMonitorNumber(monitorId);
  return monitorNumber >= RTSP_MONITOR_START_INDEX && monitorNumber <= RTSP_MONITOR_END_INDEX;
}

function buildMonitorFeedUrl(monitorId) {
  const monitorNumber = getMonitorNumber(monitorId);
  if (monitorNumber !== 1 && monitorNumber !== 2) return "";
  return `http://${DASHBOARD_STREAM_HOST}:${8000 + monitorNumber}/feed`;
}

function hasMonitorSource(monitor) {
  return Boolean(buildMonitorFeedUrl(monitor?.id)) ||
    (isRtspMonitor(monitor?.id) &&
      Boolean(normalizeRtspUrl(monitor?.rtspUrl || monitor?.streamUrl)));
}

function buildRelayUrl(monitor, activeMonitorCount) {
  const monitorId = String(monitor?.id || "").trim();
  const monitorNumber = getMonitorNumber(monitorId);
  const rtspUrl = normalizeRtspUrl(monitor?.rtspUrl || monitor?.streamUrl);

  if (
    !/^monitor-(?:[3-9]|10)$/i.test(monitorId) ||
    monitorNumber < 1 ||
    monitorNumber > MAX_MONITORS ||
    !rtspUrl
  ) {
    return "";
  }

  const relayProfile = getRelayProfile(activeMonitorCount);
  const params = new URLSearchParams({
    monitorId,
    width: String(relayProfile.width),
    fps: String(relayProfile.fps),
    quality: String(relayProfile.quality),
    format: "mjpeg",
    transport: "tcp",
    url: rtspUrl,
  });

  return `/api/hxtend/rtsp-relay?${params.toString()}`;
}

function buildMonitorStreamUrl(monitor, activeMonitorCount) {
  const directFeedUrl = buildMonitorFeedUrl(monitor?.id);
  if (directFeedUrl) return directFeedUrl;

  if (isMjpegMonitor(monitor?.id) && /^https?:\/\//i.test(String(monitor?.feedUrl || "")))
    return String(monitor.feedUrl).trim();

  return buildRelayUrl(monitor, activeMonitorCount);
}

function withRetryToken(url, retry) {
  if (!url || !retry) return url;
  const separator = url.includes("?") ? "&" : "?";
  return `${url}${separator}retry=${encodeURIComponent(retry)}`;
}

function normalizeTitle(monitor, procedures) {
  const monitorId = String(monitor?.id || "").trim();
  const title = String(
    monitor?.title || procedures?.[monitorId] || ""
  ).trim();
  return title || `Monitor ${getMonitorNumber(monitorId)}`;
}

function monitorSignature(monitors) {
  return monitors
    .map((monitor) => `${monitor.id}:${monitor.title}:${monitor.feedUrl || ""}:${monitor.rtspUrl || ""}`)
    .join("|");
}

function mergeConfiguredMonitors(layout, procedures) {
  const configuredMonitors = (Array.isArray(layout) ? layout : [])
    .filter((monitor) => monitor?.enabled !== false)
    .slice(0, MAX_MONITORS);
  const activeMonitorCount = configuredMonitors.filter(hasMonitorSource).length;
  const monitors = configuredMonitors
    .map((monitor) => {
      const rtspUrl = normalizeRtspUrl(monitor?.rtspUrl || monitor?.streamUrl);
      return {
        ...monitor,
        id: String(monitor?.id || "").trim(),
      title: normalizeTitle(monitor, procedures),
      rtspUrl,
        feedUrl: buildMonitorFeedUrl(monitor?.id) ||
          (isMjpegMonitor(monitor?.id) ? String(monitor?.feedUrl || "").trim() : ""),
        relayUrl: buildMonitorStreamUrl({ ...monitor, rtspUrl }, activeMonitorCount),
      };
    })
    .filter((monitor) => monitor.relayUrl)
    .sort((first, second) => getMonitorNumber(first.id) - getMonitorNumber(second.id));

  return monitors;
}

function MonitorTile({ monitor }) {
  const [retry, setRetry] = React.useState(0);
  const retryTimerRef = React.useRef(null);
  const [streamState, setStreamState] = React.useState("connecting");
  const streamUrl = withRetryToken(monitor.relayUrl, retry);

  React.useEffect(() => {
    setRetry(0);
    setStreamState("connecting");
  }, [monitor.relayUrl]);

  React.useEffect(() => () => {
    if (retryTimerRef.current) window.clearTimeout(retryTimerRef.current);
  }, []);

  const scheduleRetry = React.useCallback(() => {
    if (retryTimerRef.current) return;

    setStreamState("reconnecting");
    retryTimerRef.current = window.setTimeout(() => {
      retryTimerRef.current = null;
      setRetry((value) => value + 1);
      setStreamState("connecting");
    }, 1800);
  }, []);

  return (
    <Box
      component="article"
      sx={{
        position: "relative",
        overflow: "hidden",
        minWidth: 0,
        aspectRatio: "16 / 9",
        border: "1px solid rgba(103,232,249,0.3)",
        borderRadius: "10px",
        background: "#02070d",
        boxShadow: "0 14px 32px rgba(0,0,0,0.28)",
      }}
    >
      <Box
        component="img"
        key={streamUrl}
        src={streamUrl}
        alt={monitor.title}
        onLoad={() => setStreamState("live")}
        onError={scheduleRetry}
        sx={{
          width: "100%",
          height: "100%",
          display: "block",
          objectFit: "contain",
          background: "#000",
          opacity: streamState === "live" ? 1 : 0.42,
          transition: "opacity 160ms ease",
        }}
      />

      <Stack
        direction="row"
        alignItems="center"
        spacing={0.9}
        sx={{
          position: "absolute",
          top: 10,
          left: 10,
          right: 10,
          minWidth: 0,
          px: 1,
          py: 0.65,
          border: "1px solid rgba(165,243,252,0.28)",
          borderRadius: "7px",
          background: "rgba(2, 13, 24, 0.78)",
          backdropFilter: "blur(8px)",
        }}
      >
        <Chip
          size="small"
          label={getMonitorNumber(monitor.id)}
          sx={{
            height: 23,
            color: "#cffafe",
            background: "rgba(34,211,238,0.2)",
            fontWeight: 900,
          }}
        />
        <Typography
          noWrap
          sx={{
            minWidth: 0,
            overflow: "hidden",
            textOverflow: "ellipsis",
            color: "#f0fdff",
            fontSize: { xs: 12, sm: 14 },
            fontWeight: 800,
          }}
        >
          {monitor.title}
        </Typography>
        <Typography
          sx={{
            marginLeft: "auto",
            flexShrink: 0,
            color: streamState === "live" ? "#86efac" : "#bae6fd",
            fontSize: 10,
            fontWeight: 800,
            textTransform: "uppercase",
            letterSpacing: 0.5,
          }}
        >
          {streamState === "live" ? "Live" : "Connecting"}
        </Typography>
      </Stack>
    </Box>
  );
}

export default function HxtendViewer() {
  const [monitors, setMonitors] = React.useState([]);
  const [loading, setLoading] = React.useState(true);
  const [refreshing, setRefreshing] = React.useState(false);
  const [error, setError] = React.useState("");
  const [updatedAt, setUpdatedAt] = React.useState(null);
  const signatureRef = React.useRef("");
  const requestRef = React.useRef(null);
  const lastProceduresRef = React.useRef({});
  const lastProceduresAtRef = React.useRef(0);

  const loadViewerState = React.useCallback(async ({ manual = false } = {}) => {
    if (requestRef.current) requestRef.current.abort();

    const controller = new AbortController();
    requestRef.current = controller;
    if (manual) setRefreshing(true);

    try {
      const now = Date.now();
      const requests = [
        fetch("/api/hxtend/monitor-layout", {
          cache: "no-store",
          signal: controller.signal,
          headers: { "Cache-Control": "no-cache" },
        }),
      ];

      if (now - lastProceduresAtRef.current >= PROCEDURES_POLL_MS) {
        requests.push(
          fetch("/api/hxtend/monitor-procedures", {
            cache: "no-store",
            signal: controller.signal,
            headers: { "Cache-Control": "no-cache" },
          })
        );
      }

      const responses = await Promise.all(requests);
      const layoutResponse = responses[0];
      const layoutData = await layoutResponse.json();
      if (!layoutResponse.ok || !layoutData?.ok) {
        throw new Error(layoutData?.message || "Could not load monitor layout");
      }

      if (responses[1]) {
        const procedureResponse = responses[1];
        if (procedureResponse.ok) {
          const procedureData = await procedureResponse.json();
          if (procedureData?.ok && procedureData?.procedures) {
            lastProceduresRef.current = procedureData.procedures;
            lastProceduresAtRef.current = now;
          }
        }
      }

      const nextMonitors = mergeConfiguredMonitors(
        layoutData.layout,
        lastProceduresRef.current
      );
      const nextSignature = monitorSignature(nextMonitors);

      if (nextSignature !== signatureRef.current) {
        signatureRef.current = nextSignature;
        setMonitors(nextMonitors);
      }
      setUpdatedAt(layoutData.timestamp || now);
      setError("");
    } catch (loadError) {
      if (loadError?.name !== "AbortError") {
        setError(loadError?.message || "Viewer connection unavailable");
      }
    } finally {
      if (requestRef.current === controller) requestRef.current = null;
      setLoading(false);
      if (manual) setRefreshing(false);
    }
  }, []);

  React.useEffect(() => {
    loadViewerState();
    const interval = window.setInterval(() => loadViewerState(), LAYOUT_POLL_MS);
    return () => {
      window.clearInterval(interval);
      requestRef.current?.abort();
    };
  }, [loadViewerState]);

  const requestFullscreen = React.useCallback(async () => {
    try {
      await document.documentElement.requestFullscreen?.();
    } catch {
      // Fullscreen can be denied by the browser without affecting playback.
    }
  }, []);

  const gridColumns =
    monitors.length <= 1
      ? "minmax(0, 1fr)"
      : monitors.length === 2
      ? "repeat(2, minmax(0, 1fr))"
      : "repeat(auto-fit, minmax(min(100%, 380px), 1fr))";

  return (
    <Box
      component="main"
      sx={{
        minHeight: "100vh",
        background: "#020711",
        color: "#f8fafc",
        px: { xs: 1, sm: 1.5, md: 2.2 },
        py: { xs: 1, sm: 1.4 },
      }}
    >
      <Head>
        <title>Hxtend Viewer</title>
        <meta
          name="description"
          content="Live HXTEND monitor viewer synchronized with the dashboard"
        />
      </Head>

      <Stack
        direction="row"
        alignItems="center"
        justifyContent="space-between"
        spacing={1.2}
        sx={{ minHeight: 46, mb: 1.2 }}
      >
        <Stack direction="row" alignItems="center" spacing={1.1} sx={{ minWidth: 0 }}>
          <VideocamRoundedIcon sx={{ color: "#67e8f9", fontSize: 26 }} />
          <Typography
            noWrap
            sx={{
              minWidth: 0,
              color: "#ecfeff",
              fontSize: { xs: 16, sm: 20 },
              fontWeight: 900,
              letterSpacing: 1,
            }}
          >
            HXTEND VIEWER
          </Typography>
          <Chip
            key={`active-monitors-${monitors.length}`}
            size="small"
            label={`${monitors.length} active`}
            sx={{
              display: { xs: "none", sm: "inline-flex" },
              color: "#bbf7d0",
              background: "rgba(34,197,94,0.14)",
              border: "1px solid rgba(134,239,172,0.24)",
              fontWeight: 800,
            }}
          />
        </Stack>

        <Stack direction="row" alignItems="center" spacing={0.4}>
          <Typography
            sx={{
              display: { xs: "none", md: "block" },
              color: error ? "#fda4af" : "#94a3b8",
              fontSize: 12,
              fontWeight: 700,
            }}
          >
            {error || (updatedAt ? "Dashboard synchronized" : "Connecting")}
          </Typography>
          <Tooltip title="Refresh monitors">
            <span>
              <IconButton
                aria-label="Refresh monitors"
                onClick={() => loadViewerState({ manual: true })}
                disabled={loading || refreshing}
                sx={{ color: "#a5f3fc" }}
              >
                <RefreshRoundedIcon
                  sx={{
                    animation: refreshing ? "hxtend-viewer-spin 800ms linear infinite" : "none",
                    "@keyframes hxtend-viewer-spin": {
                      from: { transform: "rotate(0deg)" },
                      to: { transform: "rotate(360deg)" },
                    },
                  }}
                />
              </IconButton>
            </span>
          </Tooltip>
          <Tooltip title="Full screen">
            <IconButton
              aria-label="Full screen"
              onClick={requestFullscreen}
              sx={{ color: "#a5f3fc" }}
            >
              <FullscreenRoundedIcon />
            </IconButton>
          </Tooltip>
        </Stack>
      </Stack>

      {loading && monitors.length === 0 ? (
        <Box
          sx={{
            minHeight: "calc(100vh - 76px)",
            display: "grid",
            placeItems: "center",
            border: "1px solid rgba(103,232,249,0.18)",
            borderRadius: "10px",
            color: "#bae6fd",
          }}
        >
          <Typography sx={{ fontWeight: 800 }}>Loading active monitors...</Typography>
        </Box>
      ) : monitors.length === 0 ? (
        <Box
          sx={{
            minHeight: "calc(100vh - 76px)",
            display: "grid",
            placeItems: "center",
            border: "1px solid rgba(103,232,249,0.18)",
            borderRadius: "10px",
            color: "#bae6fd",
            textAlign: "center",
            px: 2,
          }}
        >
          <Stack spacing={0.7} alignItems="center">
            <VideocamRoundedIcon sx={{ fontSize: 34, color: "#67e8f9" }} />
            <Typography sx={{ fontWeight: 900 }}>No active monitor streams</Typography>
            <Typography sx={{ color: "#7891a8", fontSize: 13 }}>
              Monitors 1 and 2 use direct feeds; monitors 3 to 10 use RTSP streams configured in the dashboard.
            </Typography>
          </Stack>
        </Box>
      ) : (
        <Box
          sx={{
            display: "grid",
            gridTemplateColumns: gridColumns,
            gap: { xs: 1, sm: 1.4 },
            alignItems: "start",
          }}
        >
          {monitors.map((monitor) => (
            <MonitorTile key={monitor.id} monitor={monitor} />
          ))}
        </Box>
      )}
    </Box>
  );
}
