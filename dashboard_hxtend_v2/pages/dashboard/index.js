import * as React from "react";
import { useRouter } from "next/router";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import {
  Box,
  Button,
  Card,
  CardActionArea,
  CardContent,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControl,
  InputLabel,
  MenuItem,
  Select,
  Stack,
  Typography,
  useMediaQuery,
} from "@mui/material";
import { Add, Lock, Visibility } from "@mui/icons-material";
import Image from "next/image";
import { Toaster } from "react-hot-toast";
import { io } from "socket.io-client";

import { ModalDevice } from "../../components/ModalDevice";
import { DashboardContainer } from "../../components/DashboardContainer";
import { AddAddom } from "../../components/AddAddom";
import { ModalAdminMonitor } from "../../components/ModalAdminMonitor";
import XrealStreamPreviewModal from "../../components/XrealStreamPreviewModal";
import { buildBrowserHttpUrl } from "../../utils/network";
import { Parameters } from "../../api/Parameters";

const XREAL_STATUS_URL = "/api/xreal/status";
const USER_DASHBOARD_CONFIG_URL = "/api/user/dashboard-config";
const MONITOR_LAYOUT_API_URL = "/api/hxtend/monitor-layout";
const MONITOR_PROCEDURES_API_URL = "/api/hxtend/monitor-procedures";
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

const PREVIEW_PORT_BY_ID = {
  "monitor-1": 8001,
  "monitor-2": 8002,
  "monitor-3": 8003,
  "monitor-4": 8004,
  "monitor-5": 8005,
  "monitor-6": 8006,
};

const MONITOR_FEED_HOST = "192.168.8.221";
const PROCEDURE_OPTIONS = [
  "Colonoscopy",
  "Endoscopy",
  "Fluoroscopy",
  "OFI",
  "Echoendoscopy",
];

function getDefaultPlan() {
  return PLAN_DEFINITIONS.basic;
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

function normalizeProcessorEntry(monitorId, entry) {
  const defaultPort = PREVIEW_PORT_BY_ID[monitorId] || 8001;

  if (typeof entry === "string") {
    return {
      type: entry,
      port: defaultPort,
    };
  }

  if (typeof entry === "number") {
    return {
      type: "",
      port: entry,
    };
  }

  if (entry && typeof entry === "object") {
    return {
      ...entry,
      type: typeof entry.type === "string" ? entry.type : "",
      port: normalizePort(
        entry.port ??
          entry.sourcePort ??
          entry.feedPort ??
          entry.previewPort,
        defaultPort
      ),
    };
  }

  return {
    type: "",
    port: defaultPort,
  };
}

function sanitizeProcessorsByPlan(processors = {}, planId) {
  const allowed = new Set(getAllowedMonitorIdsByPlan(planId));
  const result = {};

  Object.entries(processors || {}).forEach(([monitorId, value]) => {
    if (!allowed.has(monitorId)) return;
    result[monitorId] = normalizeProcessorEntry(monitorId, value);
  });

  getAllowedMonitorIdsByPlan(planId).forEach((monitorId) => {
    if (!result[monitorId]) {
      result[monitorId] = normalizeProcessorEntry(monitorId, null);
    }
  });

  return result;
}

function normalizePlan(rawPlan) {
  const requestedId =
    rawPlan?.id ||
    (typeof window !== "undefined" && localStorage.getItem("session.planId")) ||
    "basic";

  return PLAN_DEFINITIONS[requestedId] || PLAN_DEFINITIONS.basic;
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

function normalizeDashboardConfig(rawConfig) {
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

function getMonitorPort(processorsByMonitorId, monitorId) {
  return normalizeProcessorEntry(
    monitorId,
    processorsByMonitorId?.[monitorId]
  ).port;
}

function getMonitorProcessorType(processorsByMonitorId, monitorId) {
  return normalizeProcessorEntry(
    monitorId,
    processorsByMonitorId?.[monitorId]
  ).type;
}

function getMonitorScreenIndex(monitorId) {
  const match = String(monitorId || "").match(/monitor-(\d+)/);
  if (!match) return -1;
  return Number(match[1]) - 1;
}

function buildConfigSignature(config) {
  const normalized = normalizeDashboardConfig(config);

  const layoutSignature = normalized.monitorLayout
    .map((item) => `${item.id}:${item.title}:${item.locked}`)
    .join("|");

  const processorSignature = Object.keys(normalized.processorsByMonitorId)
    .sort()
    .map((monitorId) => {
      const entry = normalizeProcessorEntry(
        monitorId,
        normalized.processorsByMonitorId[monitorId]
      );
      return `${monitorId}:${entry.type}:${entry.port}`;
    })
    .join("|");

  return `${normalized.plan.id}__${layoutSignature}__${processorSignature}`;
}

function buildMonitorPreviewFeedUrl(monitorId) {
  const fixedPort = PREVIEW_PORT_BY_ID[monitorId];
  if (monitorId === "monitor-1" || monitorId === "monitor-2") {
    return `http://${MONITOR_FEED_HOST}:${fixedPort}/feed`;
  }

  return buildBrowserHttpUrl(fixedPort, "/feed");
}

function canPreviewMonitorFeed(monitorId, locked) {
  return !locked && !!PREVIEW_PORT_BY_ID[monitorId];
}

function reorderIds(list, fromId, toId) {
  const current = [...list];
  const fromIndex = current.findIndex((id) => id === fromId);
  const toIndex = current.findIndex((id) => id === toId);

  if (fromIndex === -1 || toIndex === -1) return current;

  const [removed] = current.splice(fromIndex, 1);
  current.splice(toIndex, 0, removed);

  return current;
}

const DEFAULT_DASHBOARD_CONFIG = normalizeDashboardConfig({
  plan: getDefaultPlan(),
  monitorLayout: createMonitorLayoutForPlan("basic"),
  processorsByMonitorId: {},
  updatedAt: null,
});

const mdTheme = createTheme({
  palette: {
    mode: "light",
    primary: {
      main: "#2563eb",
    },
    secondary: {
      main: "#0f172a",
    },
    background: {
      default: "#edf4ff",
    },
  },
  typography: {
    fontFamily:
      'Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
    h4: {
      fontWeight: 800,
      letterSpacing: "-0.02em",
    },
    h5: {
      fontWeight: 700,
      letterSpacing: "-0.01em",
    },
    h6: {
      fontWeight: 700,
    },
    body1: {
      color: "#64748b",
    },
    body2: {
      color: "#64748b",
    },
  },
  shape: {
    borderRadius: 20,
  },
});

function SectionHeader({ title, subtitle, action = null }) {
  return (
    <Stack
      direction={{ xs: "column", md: "row" }}
      justifyContent="space-between"
      alignItems={{ xs: "flex-start", md: "center" }}
      spacing={1.5}
      sx={{ mb: { xs: 2.2, md: 3 } }}
    >
      <Stack spacing={0.8}>
        <Typography
          variant="h5"
          sx={{
            color: "#0f172a",
            fontWeight: 800,
            fontSize: { xs: "1.2rem", sm: "1.35rem", md: "1.5rem" },
          }}
        >
          {title}
        </Typography>
        {subtitle && (
          <Typography
            variant="body1"
            sx={{
              color: "#64748b",
              lineHeight: 1.7,
              fontSize: { xs: "0.92rem", md: "1rem" },
            }}
          >
            {subtitle}
          </Typography>
        )}
      </Stack>

      {action ? (
        <Box sx={{ width: { xs: "100%", md: "auto" } }}>{action}</Box>
      ) : null}
    </Stack>
  );
}

const MonitorCard = React.memo(function MonitorCard({
  title,
  connected,
  feedUrl,
  previewPort,
  processorType,
  onClick,
  isDragging = false,
  isDragOver = false,
  locked = false,
  disabled = false,
  visualSlot = 0,
  planName = "Basic Plan",
  isSwapping = false,
}) {
  const [imgFailed, setImgFailed] = React.useState(false);
  const [hasEverLoaded, setHasEverLoaded] = React.useState(false);
  const [retryTick, setRetryTick] = React.useState(0);

  React.useEffect(() => {
    setImgFailed(false);
    setHasEverLoaded(false);
    setRetryTick(0);
  }, [feedUrl]);

  React.useEffect(() => {
    if (locked || hasEverLoaded || !feedUrl) return undefined;

    const retryTimer = setInterval(() => {
      setImgFailed(false);
      setRetryTick((value) => value + 1);
    }, 2500);

    return () => clearInterval(retryTimer);
  }, [feedUrl, hasEverLoaded, locked]);

  const streamReady = hasEverLoaded && !imgFailed;

  return (
    <Card
      sx={{
        width: { xs: "100%", sm: 320 },
        minWidth: { xs: "100%", sm: 320 },
        maxWidth: { xs: "100%", sm: 360 },
        height: { xs: 250, sm: 270 },
        borderRadius: "24px",
        background: locked
          ? "linear-gradient(180deg, rgba(248,250,252,0.98) 0%, rgba(226,232,240,0.96) 100%)"
          : "linear-gradient(180deg, rgba(255,255,255,0.98) 0%, rgba(241,245,249,0.96) 100%)",
        border: locked
          ? "1px solid rgba(251,191,36,0.28)"
          : isDragOver
          ? "2px solid rgba(37,99,235,0.55)"
          : isSwapping
          ? "2px solid rgba(34,197,94,0.45)"
          : "1px solid rgba(148,163,184,0.16)",
        boxShadow: locked
          ? "0 18px 40px rgba(15,23,42,0.10)"
          : isSwapping
          ? "0 0 0 6px rgba(34,197,94,0.10), 0 20px 46px rgba(15,23,42,0.10)"
          : isDragOver
          ? "0 0 0 6px rgba(37,99,235,0.10), 0 18px 40px rgba(15,23,42,0.08)"
          : "0 18px 40px rgba(15,23,42,0.08)",
        transition: "all 0.22s ease",
        overflow: "hidden",
        flexShrink: 0,
        opacity: isDragging ? 0.72 : 1,
        transform: isDragging
          ? "scale(0.985)"
          : isSwapping
          ? "translateY(-2px)"
          : "translateY(0)",
        cursor: locked ? "pointer" : streamReady ? "inherit" : "not-allowed",
        "&:hover": {
          transform: isDragging ? "scale(0.985)" : "translateY(-2px)",
          boxShadow: locked
            ? "0 24px 50px rgba(15,23,42,0.14)"
            : "0 24px 50px rgba(15,23,42,0.12)",
        },
      }}
      onClick={!streamReady && !locked ? undefined : onClick}
    >
      <CardActionArea
        disabled={!streamReady && !locked}
        sx={{ height: "100%", borderRadius: "24px" }}
      >
        <CardContent sx={{ height: "100%", p: { xs: 1.5, sm: 2 } }}>
          <Stack height="100%" spacing={1.5}>
            <Stack
              direction="row"
              justifyContent="space-between"
              alignItems="center"
              width="100%"
            >
              <Chip
                icon={locked ? <Lock sx={{ fontSize: 16 }} /> : undefined}
                label={
                  locked
                    ? "Premium"
                    : streamReady
                    ? "Streaming"
                    : connected
                    ? title
                    : "Disconnected"
                }
                size="small"
                sx={{
                  background: locked
                    ? "rgba(245,158,11,0.12)"
                    : streamReady
                    ? "rgba(37,99,235,0.10)"
                    : "rgba(148,163,184,0.12)",
                  color: locked ? "#b45309" : streamReady ? "#2563eb" : "#64748b",
                  fontWeight: 700,
                  maxWidth: "70%",
                }}
              />

              <Box
                sx={{
                  width: 10,
                  height: 10,
                  borderRadius: "50%",
                  backgroundColor: locked
                    ? "#f59e0b"
                    : streamReady
                    ? "#22c55e"
                    : "#94a3b8",
                  boxShadow:
                    streamReady && !locked
                      ? "0 0 16px rgba(34,197,94,0.55)"
                      : locked
                      ? "0 0 14px rgba(245,158,11,0.35)"
                      : "none",
                  flexShrink: 0,
                }}
              />
            </Stack>

            <Box
              sx={{
                flexGrow: 1,
                borderRadius: "18px",
                overflow: "hidden",
                background: locked ? "#111827" : "#0b0b0b",
                border: locked
                  ? "1px solid rgba(245,158,11,0.20)"
                  : "1px solid rgba(37,99,235,0.10)",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                minHeight: { xs: 135, sm: 150 },
                position: "relative",
              }}
            >
              {locked ? (
                <Stack spacing={1.2} alignItems="center" sx={{ px: 2 }}>
                  <Box
                    sx={{
                      width: 62,
                      height: 62,
                      borderRadius: "50%",
                      background: "rgba(245,158,11,0.15)",
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      border: "1px solid rgba(245,158,11,0.25)",
                    }}
                  >
                    <Lock sx={{ color: "#fbbf24", fontSize: 30 }} />
                  </Box>

                  <Typography
                    variant="body2"
                    sx={{
                      color: "#f8fafc",
                      textAlign: "center",
                      fontWeight: 700,
                    }}
                  >
                    Upgrade required
                  </Typography>

                  <Typography
                    variant="caption"
                    sx={{
                      color: "#cbd5e1",
                      textAlign: "center",
                      lineHeight: 1.6,
                    }}
                  >
                    Unlock this monitor by upgrading your plan from Profile.
                  </Typography>
                </Stack>
              ) : feedUrl && !imgFailed ? (
                <>
                  <img
                    key={`${feedUrl}-${retryTick}`}
                    src={feedUrl}
                    alt={title}
                    style={{
                      width: "100%",
                      height: "100%",
                      objectFit: "contain",
                      display: "block",
                      opacity: streamReady ? 1 : 0,
                      background: "#000",
                    }}
                    onLoad={() => {
                      setImgFailed(false);
                      setHasEverLoaded(true);
                    }}
                    onError={() => setImgFailed(true)}
                  />

                  {!streamReady && (
                    <Stack
                      spacing={0.8}
                      alignItems="center"
                      sx={{
                        position: "absolute",
                        inset: 0,
                        justifyContent: "center",
                        px: 2.5,
                        background: "#0b0b0b",
                      }}
                    >
                      <Typography
                        variant="overline"
                        sx={{
                          color: "#94a3b8",
                          textAlign: "center",
                          fontWeight: 900,
                          letterSpacing: "0.08em",
                        }}
                      >
                        {title}
                      </Typography>
                      <Typography
                        variant="caption"
                        sx={{
                          color: "#64748b",
                          textAlign: "center",
                          lineHeight: 1.5,
                        }}
                      >
                        Preparing live preview
                      </Typography>
                    </Stack>
                  )}

                  {isSwapping && (
                    <Box
                      sx={{
                        position: "absolute",
                        inset: 0,
                        background:
                          "linear-gradient(90deg, rgba(255,255,255,0) 0%, rgba(255,255,255,0.10) 50%, rgba(255,255,255,0) 100%)",
                        animation: "dashboardSwapShine 420ms ease",
                        pointerEvents: "none",
                        "@keyframes dashboardSwapShine": {
                          "0%": {
                            transform: "translateX(-100%)",
                            opacity: 0,
                          },
                          "30%": {
                            opacity: 1,
                          },
                          "100%": {
                            transform: "translateX(100%)",
                            opacity: 0,
                          },
                        },
                      }}
                    />
                  )}
                </>
              ) : (
                <Stack spacing={0.8} alignItems="center" sx={{ px: 2.5 }}>
                  <Typography
                    variant="overline"
                    sx={{
                      color: "#94a3b8",
                      textAlign: "center",
                      fontWeight: 900,
                      letterSpacing: "0.08em",
                    }}
                  >
                    {connected ? title : "Disconnected"}
                  </Typography>
                  <Typography
                    variant="caption"
                    sx={{
                      color: "#64748b",
                      textAlign: "center",
                      lineHeight: 1.5,
                    }}
                  >
                    {connected
                      ? "Preparing live preview"
                      : "Connect a video source to enable this monitor."}
                  </Typography>
                </Stack>
              )}
            </Box>

            <Stack spacing={0.2} alignItems="center">
              <Typography
                variant="h6"
                sx={{
                  color: "#0f172a",
                  fontWeight: 700,
                  textAlign: "center",
                  fontSize: { xs: "1rem", sm: "1.1rem" },
                }}
              >
                {title}
              </Typography>

              <Typography
                variant="body2"
                sx={{
                  color: "#64748b",
                  textAlign: "center",
                  fontSize: { xs: "0.84rem", sm: "0.875rem" },
                }}
              >
                {locked
                  ? `${planName} does not include this monitor`
                  : streamReady
                  ? `Position ${visualSlot + 1} • Stream ${previewPort}`
                  : ""}
              </Typography>
            </Stack>
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
});

function DeviceCard({ item, type = "phone", onClick }) {
  const isHolo = type === "holo";
  const isConnected = Number(item.status) === 1;

  return (
    <Card
      sx={{
        width: { xs: "100%", sm: 220 },
        minWidth: { xs: "100%", sm: 220 },
        maxWidth: { xs: "100%", sm: 240 },
        height: { xs: 205, sm: 215 },
        borderRadius: "24px",
        background: "rgba(255,255,255,0.95)",
        border: "1px solid rgba(148,163,184,0.16)",
        boxShadow: "0 18px 40px rgba(15,23,42,0.08)",
        transition: "all 0.25s ease",
        flexShrink: 0,
        "&:hover": {
          transform: "translateY(-4px)",
          boxShadow: "0 24px 50px rgba(15,23,42,0.12)",
        },
      }}
      onClick={onClick}
    >
      <CardActionArea sx={{ height: "100%", borderRadius: "24px" }}>
        <CardContent sx={{ height: "100%", p: { xs: 2, sm: 2.5 } }}>
          <Stack height="100%" justifyContent="space-between">
            <Stack
              direction="row"
              justifyContent="space-between"
              alignItems="center"
            >
              {isHolo ? (
                <Chip
                  label={isConnected ? "Connected" : "Disconnected"}
                  size="small"
                  sx={{
                    background: isConnected
                      ? "rgba(34,197,94,0.12)"
                      : "rgba(148,163,184,0.15)",
                    color: isConnected ? "#16a34a" : "#64748b",
                    fontWeight: 700,
                  }}
                />
              ) : (
                <Chip
                  label={isConnected ? "Connected" : "Disconnected"}
                  size="small"
                  sx={{
                    background: isConnected
                      ? "rgba(34,197,94,0.12)"
                      : "rgba(148,163,184,0.15)",
                    color: isConnected ? "#16a34a" : "#64748b",
                    fontWeight: 700,
                  }}
                />
              )}

              {isHolo ? (
                <Image
                  src={Number(item.battery) === 1 ? "/full.svg" : "/low.svg"}
                  alt="battery"
                  width={22}
                  height={28}
                />
              ) : (
                <Box
                  sx={{
                    width: 32,
                    height: 32,
                    borderRadius: "50%",
                    background: "rgba(37,99,235,0.10)",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                  }}
                >
                  <Image src="/phone.svg" alt="phone" width={16} height={16} />
                </Box>
              )}
            </Stack>

            <Stack alignItems="center" spacing={{ xs: 1.5, sm: 2 }}>
              <Box
                sx={{
                  width: { xs: 82, sm: 96 },
                  height: { xs: 82, sm: 96 },
                  borderRadius: "24px",
                  background:
                    "linear-gradient(135deg, rgba(37,99,235,0.10) 0%, rgba(15,23,42,0.05) 100%)",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  border: "1px solid rgba(37,99,235,0.10)",
                }}
              >
                <Image
                  src={isHolo ? "/xreal.png" : "/phone.svg"}
                  alt={item.name}
                  width={72}
                  height={72}
                />
              </Box>

              <Stack spacing={0.4} alignItems="center">
                <Typography
                  variant="h6"
                  sx={{
                    color: "#0f172a",
                    fontWeight: 700,
                    textAlign: "center",
                    fontSize: { xs: "0.98rem", sm: "1rem" },
                    wordBreak: "break-word",
                  }}
                >
                  {item.name}
                </Typography>
                <Typography
                  variant="body2"
                  sx={{
                    color: "#64748b",
                    textAlign: "center",
                    fontSize: { xs: "0.82rem", sm: "0.875rem" },
                  }}
                >
                  {isHolo
                    ? "Holographic visualization device"
                    : "External connected device"}
                </Typography>
              </Stack>
            </Stack>
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}

function AddDeviceCard({ onClick }) {
  return (
    <Card
      sx={{
        width: { xs: "100%", sm: 92 },
        minWidth: { xs: "100%", sm: 92 },
        maxWidth: { xs: "100%", sm: 92 },
        height: { xs: 92, sm: 215 },
        borderRadius: "24px",
        background:
          "linear-gradient(180deg, rgba(255,255,255,0.85) 0%, rgba(241,245,249,0.9) 100%)",
        border: "1px dashed rgba(37,99,235,0.35)",
        boxShadow: "0 18px 40px rgba(15,23,42,0.05)",
        transition: "all 0.25s ease",
        flexShrink: 0,
        "&:hover": {
          transform: "translateY(-4px)",
          background: "rgba(255,255,255,0.98)",
        },
      }}
      onClick={onClick}
    >
      <CardActionArea sx={{ height: "100%", borderRadius: "24px" }}>
        <CardContent
          sx={{
            height: "100%",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
          }}
        >
          <Add sx={{ fontSize: 34, color: "#2563eb" }} />
        </CardContent>
      </CardActionArea>
    </Card>
  );
}

function getSessionUser() {
  if (typeof window === "undefined") return null;

  try {
    const sessionUser = localStorage.getItem("session.user");
    if (sessionUser) return JSON.parse(sessionUser);

    const id = localStorage.getItem("session.id");
    const name = localStorage.getItem("session.name");
    const email = localStorage.getItem("session.email");
    const ruc = localStorage.getItem("session.ruc");
    const role = localStorage.getItem("session.role");

    if (!id || !name || !email) return null;

    return {
      id,
      name,
      email,
      ruc: ruc || "",
      role: role || "user",
    };
  } catch (error) {
    console.log("getSessionUser error:", error);
    return null;
  }
}

function areUsersEqual(a, b) {
  if (a === b) return true;
  if (!a || !b) return false;

  return (
    String(a.id || "") === String(b.id || "") &&
    String(a.name || "") === String(b.name || "") &&
    String(a.email || "") === String(b.email || "") &&
    String(a.ruc || "") === String(b.ruc || "") &&
    String(a.role || "") === String(b.role || "")
  );
}

function DashboardContent() {
  const router = useRouter();
  useMediaQuery("(max-width:600px)");
  useMediaQuery("(max-width:1024px)");

  const [openModal, setOpenModal] = React.useState(false);
  const [openModalEdit, setopenModalEdit] = React.useState(false);
  const [device, setDevice] = React.useState("");
  const [width, setWidth] = React.useState("");
  const [height, setHeight] = React.useState("");
  const [otherDevices, setOtherDevices] = React.useState([]);
  const [idDevice, setIdDevice] = React.useState("");
  const [nameDevice, setNameDevice] = React.useState("");
  const [openModalAdminMonitor, setOpenModalAdminMonitor] =
    React.useState(false);
  const [holo, setHolo] = React.useState([]);

  const [mappings, setMappings] = React.useState([]);
  const [processorsByMonitorId, setProcessorsByMonitorId] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.processorsByMonitorId
  );
  const [monitorProcedures, setMonitorProcedures] = React.useState({
    "monitor-1": "",
    "monitor-2": "",
  });
  const [procedureDrafts, setProcedureDrafts] = React.useState({
    "monitor-1": "",
    "monitor-2": "",
  });
  const [procedureModalOpen, setProcedureModalOpen] = React.useState(false);
  const [pendingProcedureMonitorId, setPendingProcedureMonitorId] =
    React.useState("");

  const [xrealDevices, setXrealDevices] = React.useState([]);
  const [currentUser, setCurrentUser] = React.useState(null);
  const [authChecked, setAuthChecked] = React.useState(false);

  const [plan, setPlan] = React.useState(getDefaultPlan());
  const [monitorLayout, setMonitorLayout] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.monitorLayout
  );
  const [visualMonitorOrder, setVisualMonitorOrder] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.monitorLayout.map((item) => item.id)
  );
  const [draggedMonitorId, setDraggedMonitorId] = React.useState(null);
  const [dragOverMonitorId, setDragOverMonitorId] = React.useState(null);
  const [justSwappedMonitorIds, setJustSwappedMonitorIds] = React.useState([]);

  const [configReady, setConfigReady] = React.useState(false);
  const [lastServerUpdatedAt, setLastServerUpdatedAt] = React.useState(null);

  const [xrealPreviewOpen, setXrealPreviewOpen] = React.useState(false);
  const [xrealPreviewDevice, setXrealPreviewDevice] = React.useState("");

  const prevConnectedRef = React.useRef([]);
  const initializedRef = React.useRef(false);
  const saveTimerRef = React.useRef(null);
  const unityLayoutSaveTimerRef = React.useRef(null);
  const swapFxTimerRef = React.useRef(null);
  const localConfigSignatureRef = React.useRef("");
  const cardRefs = React.useRef({});
  const flipRectsRef = React.useRef({});

  const currentUserId = currentUser?.id || null;

  const isScreenConnected = React.useCallback((mapping) => {
    return (
      !!mapping &&
      Number(mapping.device) !== -1 &&
      Number(mapping.waiting_reconnection) === 0
    );
  }, []);

  const getUserLocalConfigKey = React.useCallback((userId) => {
    return `dashboard.user.config.${userId}`;
  }, []);

  const applyDashboardConfig = React.useCallback((config) => {
    const normalized = normalizeDashboardConfig(config);
    localConfigSignatureRef.current = buildConfigSignature(normalized);

    setPlan((prev) => (prev.id === normalized.plan.id ? prev : normalized.plan));

    setMonitorLayout((prev) => {
      const prevStr = JSON.stringify(prev);
      const nextStr = JSON.stringify(normalized.monitorLayout);
      return prevStr === nextStr ? prev : normalized.monitorLayout;
    });

    setProcessorsByMonitorId((prev) => {
      const prevStr = JSON.stringify(prev);
      const nextStr = JSON.stringify(normalized.processorsByMonitorId || {});
      return prevStr === nextStr ? prev : normalized.processorsByMonitorId || {};
    });

    setLastServerUpdatedAt((prev) =>
      prev === normalized.updatedAt ? prev : normalized.updatedAt || null
    );

    if (typeof window !== "undefined") {
      localStorage.setItem("session.planId", normalized.plan.id);
      localStorage.setItem("session.planName", normalized.plan.name);
      localStorage.setItem(
        "session.planMonitors",
        String(normalized.plan.monitors)
      );
    }
  }, []);

  const loadSession = React.useCallback(() => {
    const session = getSessionUser();

    if (!session) {
      setCurrentUser((prev) => (prev === null ? prev : null));
      setAuthChecked(true);

      if (router.pathname !== "/login") {
        router.replace("/login");
      }
      return;
    }

    setCurrentUser((prev) => (areUsersEqual(prev, session) ? prev : session));
    setAuthChecked(true);
  }, [router]);

  const fetchUserDashboardConfig = React.useCallback(
    async (userId, { silent = false } = {}) => {
      if (!userId) return null;

      try {
        const response = await fetch(
          `${USER_DASHBOARD_CONFIG_URL}?userId=${encodeURIComponent(userId)}`,
          {
            cache: "no-store",
            headers: {
              "Cache-Control": "no-cache",
            },
          }
        );

        if (!response.ok) {
          throw new Error(`dashboard-config request failed: ${response.status}`);
        }

        const data = await response.json();

        if (!data?.ok) {
          throw new Error(data?.message || "Invalid dashboard config response");
        }

        const remoteConfig = normalizeDashboardConfig(data.config);
        const remoteSignature = buildConfigSignature(remoteConfig);
        const remoteStamp = remoteConfig.updatedAt
          ? new Date(remoteConfig.updatedAt).getTime()
          : 0;
        const localStamp = lastServerUpdatedAt
          ? new Date(lastServerUpdatedAt).getTime()
          : 0;

        if (
          !silent ||
          (remoteSignature !== localConfigSignatureRef.current &&
            remoteStamp >= localStamp)
        ) {
          applyDashboardConfig(remoteConfig);
        }

        if (typeof window !== "undefined") {
          localStorage.setItem(
            getUserLocalConfigKey(userId),
            JSON.stringify(remoteConfig)
          );
        }

        return remoteConfig;
      } catch (error) {
        console.log("fetchUserDashboardConfig error:", error);
        return null;
      }
    },
    [applyDashboardConfig, getUserLocalConfigKey, lastServerUpdatedAt]
  );

  const saveUserDashboardConfig = React.useCallback(async (userId, config) => {
    if (!userId) return null;

    try {
      const response = await fetch(USER_DASHBOARD_CONFIG_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          userId,
          config,
        }),
      });

      const result = await response.json();

      if (!response.ok || !result?.ok) {
        throw new Error(result?.message || "Could not save dashboard config");
      }

      return result.config;
    } catch (error) {
      console.log("saveUserDashboardConfig error:", error);
      return null;
    }
  }, []);

  const saveUnityMonitorLayout = React.useCallback(async (orderedItems) => {
    try {
      const unityLayoutPayload = orderedItems.slice(0, 3).map((item, index) => ({
        id: item.id,
        title: item.title,
        locked: !!item.locked,
        slot: index,
      }));

      const response = await fetch(MONITOR_LAYOUT_API_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          layout: unityLayoutPayload,
        }),
      });

      const result = await response.json();

      if (!response.ok || !result?.ok) {
        throw new Error(result?.error || "Could not save Unity monitor layout");
      }

      return result;
    } catch (error) {
      console.log("saveUnityMonitorLayout error:", error);
      return null;
    }
  }, []);

  const fetchMonitorProcedures = React.useCallback(async () => {
    try {
      const response = await fetch(MONITOR_PROCEDURES_API_URL, {
        cache: "no-store",
        headers: { "Cache-Control": "no-cache" },
      });
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Invalid monitor procedures response");
      }

      const next = {
        "monitor-1": data.procedures?.["monitor-1"] || "",
        "monitor-2": data.procedures?.["monitor-2"] || "",
      };

      setMonitorProcedures(next);
      setProcedureDrafts(next);
      return next;
    } catch (error) {
      console.log("fetchMonitorProcedures error:", error);
      return null;
    }
  }, []);

  const saveMonitorProcedures = React.useCallback(async (
    overrideProcedures = null,
    { closeModal = true } = {}
  ) => {
    const sourceProcedures = overrideProcedures || procedureDrafts;
    const payload = {
      "monitor-1": sourceProcedures["monitor-1"] || "",
      "monitor-2": sourceProcedures["monitor-2"] || "",
    };

    try {
      const response = await fetch(MONITOR_PROCEDURES_API_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({ procedures: payload }),
      });
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Could not save monitor procedures");
      }

      const next = {
        "monitor-1": data.procedures?.["monitor-1"] || "",
        "monitor-2": data.procedures?.["monitor-2"] || "",
      };
      setMonitorProcedures(next);
      setProcedureDrafts(next);
      if (closeModal) {
        setProcedureModalOpen(false);
        setPendingProcedureMonitorId("");
      }
    } catch (error) {
      console.log("saveMonitorProcedures error:", error);
    }
  }, [procedureDrafts]);

  const scheduleSaveDashboardConfig = React.useCallback(
    (userId, nextConfig) => {
      if (!userId) return;

      if (saveTimerRef.current) {
        clearTimeout(saveTimerRef.current);
      }

      saveTimerRef.current = setTimeout(async () => {
        const savedConfig = await saveUserDashboardConfig(userId, nextConfig);

        if (savedConfig?.updatedAt) {
          const normalizedSaved = normalizeDashboardConfig(savedConfig);
          applyDashboardConfig(normalizedSaved);

          if (typeof window !== "undefined") {
            localStorage.setItem(
              getUserLocalConfigKey(userId),
              JSON.stringify(normalizedSaved)
            );
          }
        }
      }, 250);
    },
    [applyDashboardConfig, getUserLocalConfigKey, saveUserDashboardConfig]
  );

  const scheduleSaveUnityLayout = React.useCallback(
    (orderedItems) => {
      if (unityLayoutSaveTimerRef.current) {
        clearTimeout(unityLayoutSaveTimerRef.current);
      }

      unityLayoutSaveTimerRef.current = setTimeout(() => {
        saveUnityMonitorLayout(orderedItems);
      }, 180);
    },
    [saveUnityMonitorLayout]
  );

  const updateDashboardConfig = React.useCallback(
    (partial) => {
      if (!currentUserId) return;

      const nextConfig = normalizeDashboardConfig({
        plan: partial.plan !== undefined ? partial.plan : plan,
        monitorLayout:
          partial.monitorLayout !== undefined
            ? partial.monitorLayout
            : monitorLayout,
        processorsByMonitorId:
          partial.processorsByMonitorId !== undefined
            ? partial.processorsByMonitorId
            : processorsByMonitorId,
        updatedAt: new Date().toISOString(),
      });

      applyDashboardConfig(nextConfig);

      if (typeof window !== "undefined") {
        localStorage.setItem(
          getUserLocalConfigKey(currentUserId),
          JSON.stringify(nextConfig)
        );
      }

      scheduleSaveDashboardConfig(currentUserId, nextConfig);
    },
    [
      currentUserId,
      plan,
      monitorLayout,
      processorsByMonitorId,
      applyDashboardConfig,
      getUserLocalConfigKey,
      scheduleSaveDashboardConfig,
    ]
  );

  const moveMonitor = React.useCallback(
    (draggedId, targetId) => {
      if (!draggedId || !targetId || draggedId === targetId) return;

      const draggedMonitor = monitorLayout.find((item) => item.id === draggedId);
      const targetMonitor = monitorLayout.find((item) => item.id === targetId);

      if (!draggedMonitor || !targetMonitor) return;
      if (draggedMonitor.locked || targetMonitor.locked) return;

      Object.entries(cardRefs.current || {}).forEach(([id, node]) => {
        if (node) {
          flipRectsRef.current[id] = node.getBoundingClientRect();
        }
      });

      const nextVisualOrder = reorderIds(
        visualMonitorOrder,
        draggedId,
        targetId
      );
      setVisualMonitorOrder(nextVisualOrder);

      const byId = new Map(monitorLayout.map((item) => [item.id, item]));
      const orderedItems = nextVisualOrder.map((id) => byId.get(id)).filter(Boolean);

      scheduleSaveUnityLayout(orderedItems);

      const draggedProcessor = normalizeProcessorEntry(
        draggedId,
        processorsByMonitorId[draggedId]
      );

      const targetProcessor = normalizeProcessorEntry(
        targetId,
        processorsByMonitorId[targetId]
      );

      const nextProcessors = {
        ...processorsByMonitorId,
        [draggedId]: {
          ...targetProcessor,
        },
        [targetId]: {
          ...draggedProcessor,
        },
      };

      setJustSwappedMonitorIds([draggedId, targetId]);

      updateDashboardConfig({
        processorsByMonitorId: nextProcessors,
      });

      if (swapFxTimerRef.current) {
        clearTimeout(swapFxTimerRef.current);
      }

      swapFxTimerRef.current = setTimeout(() => {
        setJustSwappedMonitorIds([]);
      }, 450);
    },
    [
      monitorLayout,
      visualMonitorOrder,
      processorsByMonitorId,
      updateDashboardConfig,
      scheduleSaveUnityLayout,
    ]
  );

  const handleCloseModalAdminMonitor = () => {
    setOpenModalAdminMonitor(false);
  };

  const handleClickOpenModal = (deviceType) => {
    setOpenModal(true);
    setDevice(deviceType);
  };

  const handleCloseModalEdit = () => {
    setopenModalEdit(false);
    setDevice("");
  };

  const handleCloseModal = () => {
    setOpenModal(false);
    setDevice("");
  };

  const handleOpenModalEdit = (deviceType) => {
    setopenModalEdit(true);
    setDevice(deviceType);
  };

  const handleOpenXrealPreview = React.useCallback((deviceIndex = "") => {
    setXrealPreviewDevice(
      deviceIndex !== undefined && deviceIndex !== null ? String(deviceIndex) : ""
    );
    setXrealPreviewOpen(true);
  }, []);

  const get_camera_devices = async () => {
    try {
      const status = await navigator.permissions.query({ name: "camera" });
      status.onchange = () => {
        navigator.mediaDevices.enumerateDevices().then((devices) => {
          console.log(devices);
        });
      };
    } catch (error) {
      console.log(error);
    }
  };

  const getOtherDevices = React.useCallback(async () => {
    try {
      const response = await fetch("/api/devices", {
        cache: "no-store",
      });

      if (!response.ok) {
        throw new Error(`devices request failed: ${response.status}`);
      }

      const data = await response.json();

      const holoDevices = data.filter((item) => item.devicetype === "holo");
      const otherdevices = data.filter((item) => item.devicetype !== "holo");

      setHolo(holoDevices);
      setOtherDevices(otherdevices);
    } catch (error) {
      console.log("getOtherDevices error:", error);
    }
  }, []);

  const loadInitialXrealStatus = React.useCallback(async () => {
    try {
      const res = await fetch(XREAL_STATUS_URL, {
        cache: "no-store",
      });
      const respjson = await res.json();

      if (respjson?.status === "ok" && Array.isArray(respjson?.data)) {
        setXrealDevices(respjson.data);
      }
    } catch (error) {
      console.log("Initial XREAL status error:", error);
    }
  }, []);

  React.useEffect(() => {
    if (typeof window === "undefined") return undefined;

    loadInitialXrealStatus();

    const socket = io(Parameters.socketUrl || Parameters.url, {
      transports: ["websocket", "polling"],
      reconnection: true,
      reconnectionAttempts: Infinity,
      reconnectionDelay: 750,
    });

    socket.on("xreal_status_changed", (payload) => {
      if (payload?.status === "ok" && Array.isArray(payload?.data)) {
        setXrealDevices(payload.data);
      }
    });

    const interval = window.setInterval(loadInitialXrealStatus, 2500);

    return () => {
      window.clearInterval(interval);
      socket.disconnect();
    };
  }, [loadInitialXrealStatus]);

  React.useEffect(() => {
    if (typeof window === "undefined") return;

    loadSession();

    const handleStorageChange = () => {
      loadSession();
    };

    window.addEventListener("storage", handleStorageChange);

    return () => {
      window.removeEventListener("storage", handleStorageChange);
    };
  }, [loadSession]);

  React.useEffect(() => {
    if (!authChecked || !currentUserId) return;

    setConfigReady(false);

    const loadInitialConfig = async () => {
      let localFallback = null;

      try {
        const localRaw = localStorage.getItem(
          getUserLocalConfigKey(currentUserId)
        );

        if (localRaw) {
          localFallback = normalizeDashboardConfig(JSON.parse(localRaw));
          applyDashboardConfig(localFallback);
        }
      } catch (error) {
        console.log("local user config parse error:", error);
      }

      const remoteConfig = await fetchUserDashboardConfig(currentUserId);

      if (!remoteConfig && localFallback) {
        applyDashboardConfig(localFallback);
      }

      if (!remoteConfig && !localFallback) {
        applyDashboardConfig(DEFAULT_DASHBOARD_CONFIG);
      }

      setConfigReady(true);
    };

    loadInitialConfig();
  }, [
    authChecked,
    currentUserId,
    getUserLocalConfigKey,
    applyDashboardConfig,
    fetchUserDashboardConfig,
  ]);

  React.useEffect(() => {
    const nextIds = monitorLayout.map((item) => item.id);
    const currentIds = visualMonitorOrder;

    const sameLength = nextIds.length === currentIds.length;
    const sameSet =
      sameLength && nextIds.every((id) => currentIds.includes(id));

    if (!sameSet) {
      setVisualMonitorOrder(nextIds);
      return;
    }

    const normalized = currentIds.filter((id) => nextIds.includes(id));
    nextIds.forEach((id) => {
      if (!normalized.includes(id)) {
        normalized.push(id);
      }
    });

    const changed = JSON.stringify(normalized) !== JSON.stringify(currentIds);
    if (changed) {
      setVisualMonitorOrder(normalized);
    }
  }, [monitorLayout, visualMonitorOrder]);

  React.useEffect(() => {
    const previousRects = flipRectsRef.current;
    const ids = Object.keys(cardRefs.current || {});

    ids.forEach((id) => {
      const node = cardRefs.current[id];
      const prevRect = previousRects[id];

      if (!node || !prevRect) return;

      const nextRect = node.getBoundingClientRect();
      const deltaX = prevRect.left - nextRect.left;
      const deltaY = prevRect.top - nextRect.top;

      if (deltaX || deltaY) {
        node.style.transition = "none";
        node.style.transform = `translate(${deltaX}px, ${deltaY}px)`;

        requestAnimationFrame(() => {
          node.style.transition =
            "transform 260ms cubic-bezier(0.22, 1, 0.36, 1)";
          node.style.transform = "translate(0px, 0px)";
        });
      }
    });

    flipRectsRef.current = {};
  }, [visualMonitorOrder]);

  React.useEffect(() => {
    if (!authChecked || !configReady) return;

    get_camera_devices();
    setWidth(window.innerWidth);
    setHeight(window.innerHeight);

    const onResize = () => {
      setWidth(window.innerWidth);
      setHeight(window.innerHeight);
    };

    window.addEventListener("resize", onResize);

    getOtherDevices();
    loadInitialXrealStatus();
    fetchMonitorProcedures();

    return () => {
      window.removeEventListener("resize", onResize);
    };
  }, [authChecked, configReady, getOtherDevices, loadInitialXrealStatus, fetchMonitorProcedures]);

  React.useEffect(() => {
    if (!authChecked || !configReady) return;

    const interval = setInterval(() => {
      getOtherDevices();
      fetchMonitorProcedures();
    }, 4000);

    return () => clearInterval(interval);
  }, [authChecked, configReady, getOtherDevices, fetchMonitorProcedures]);

  React.useEffect(() => {
    if (!openModal) {
      getOtherDevices();
    }
  }, [openModal, getOtherDevices]);

  React.useEffect(() => {
    if (!openModalEdit) {
      getOtherDevices();
    }
  }, [openModalEdit, getOtherDevices]);

  React.useEffect(() => {
    if (!authChecked || !configReady) return;

    const interval = setInterval(() => {
      loadInitialXrealStatus();
    }, 4000);

    return () => clearInterval(interval);
  }, [authChecked, configReady, loadInitialXrealStatus]);

  React.useEffect(() => {
    if (!authChecked || !currentUserId || !configReady) return;

    const interval = setInterval(() => {
      fetchUserDashboardConfig(currentUserId, { silent: true });
    }, 4000);

    return () => clearInterval(interval);
  }, [authChecked, currentUserId, configReady, fetchUserDashboardConfig]);

  React.useEffect(() => {
    if (!authChecked || !configReady) return;

    let interval;

    const fetchMappings = async () => {
      try {
        const response = await fetch("/api/hxtend/mappings", {
          cache: "no-store",
        });

        if (!response.ok) {
          throw new Error(`Mappings request failed: ${response.status}`);
        }

        const data = await response.json();
        if (!Array.isArray(data)) return;

        setMappings((prev) => {
          const prevStr = JSON.stringify(prev);
          const nextStr = JSON.stringify(data);
          return prevStr === nextStr ? prev : data;
        });

        const currentConnected = monitorLayout.map((item) => {
          if (item.locked) return false;

          const screenIndex = getMonitorScreenIndex(item.id);
          if (screenIndex < 0) return false;

          return isScreenConnected(data[screenIndex]);
        });

        const prevConnected = prevConnectedRef.current;

        if (!initializedRef.current) {
          initializedRef.current = true;
          prevConnectedRef.current = currentConnected;
          return;
        }

        prevConnectedRef.current = currentConnected;
      } catch (error) {
        console.error("Mappings proxy error:", error);
      }
    };

    fetchMappings();
    interval = setInterval(fetchMappings, 2500);

    return () => clearInterval(interval);
  }, [
    authChecked,
    configReady,
    isScreenConnected,
    processorsByMonitorId,
    monitorLayout,
  ]);

  React.useEffect(() => {
    return () => {
      if (saveTimerRef.current) clearTimeout(saveTimerRef.current);
      if (unityLayoutSaveTimerRef.current)
        clearTimeout(unityLayoutSaveTimerRef.current);
      if (swapFxTimerRef.current) clearTimeout(swapFxTimerRef.current);
    };
  }, []);

  const xrealCards = React.useMemo(() => {
    const dbHolo = Array.isArray(holo) ? holo : [];
    const liveXreal = Array.isArray(xrealDevices) ? xrealDevices : [];

    const merged = [...liveXreal];

    dbHolo.forEach((dbItem) => {
      const exists = merged.some(
        (item) =>
          String(item.name || "").trim().toLowerCase() ===
          String(dbItem.name || "").trim().toLowerCase()
      );

      if (!exists) {
        merged.push(dbItem);
      }
    });

    return merged;
  }, [holo, xrealDevices]);

  const connectedXrealCards = React.useMemo(() => {
    return xrealCards.filter((item) => Number(item.status) === 1);
  }, [xrealCards]);

  const hasConnectedXreal = connectedXrealCards.length > 0;

  const visibleMonitorLayout = React.useMemo(() => {
    const byId = new Map(monitorLayout.map((item) => [item.id, item]));
    return visualMonitorOrder.map((id) => byId.get(id)).filter(Boolean);
  }, [monitorLayout, visualMonitorOrder]);

  if (!authChecked || !currentUser || !configReady) {
    return (
      <ThemeProvider theme={mdTheme}>
        <Box
          sx={{
            minHeight: "100vh",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            background:
              "linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
            px: 2,
            textAlign: "center",
          }}
        >
          <Typography variant="h6" sx={{ color: "#0f172a", fontWeight: 700 }}>
            Loading dashboard...
          </Typography>
        </Box>
      </ThemeProvider>
    );
  }

  return (
    <ThemeProvider theme={mdTheme}>
      <Box sx={{ display: "flex", minHeight: "100vh" }}>
        <DashboardContainer />

        <Box
          component="main"
          sx={{
            flexGrow: 1,
            minHeight: "100vh",
            overflow: "auto",
            width: "100%",
            pt: { xs: "88px", sm: "100px", md: "108px" },
            px: { xs: 1.25, sm: 2, md: 2.5 },
            pb: { xs: 2, md: 3 },
            background:
              "radial-gradient(circle at top left, rgba(37,99,235,0.10), transparent 24%), radial-gradient(circle at bottom right, rgba(14,165,233,0.10), transparent 20%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
          }}
        >
          <Toaster position="bottom-center" />

          <Box sx={{ px: 0, pb: 2 }}>
            <Card
              elevation={0}
              sx={{
                mb: { xs: 2.5, md: 4 },
                borderRadius: { xs: "22px", md: "28px" },
                background:
                  "linear-gradient(135deg, rgba(37,99,235,0.96) 0%, rgba(29,78,216,0.92) 50%, rgba(15,23,42,0.96) 100%)",
                color: "#fff",
                border: "1px solid rgba(255,255,255,0.12)",
                boxShadow: "0 30px 70px rgba(15,23,42,0.16)",
                overflow: "hidden",
                position: "relative",
              }}
            >
              <Box
                sx={{
                  position: "absolute",
                  inset: 0,
                  background:
                    "radial-gradient(circle at 15% 25%, rgba(255,255,255,0.18), transparent 20%), radial-gradient(circle at 85% 30%, rgba(255,255,255,0.10), transparent 18%), radial-gradient(circle at 50% 100%, rgba(14,165,233,0.18), transparent 24%)",
                  pointerEvents: "none",
                }}
              />
              <CardContent
                sx={{
                  p: { xs: 2.2, sm: 3, md: 4 },
                  position: "relative",
                  zIndex: 1,
                }}
              >
                <Stack spacing={1.2}>
                  <Typography
                    variant="h4"
                    sx={{
                      color: "#fff",
                      fontSize: {
                        xs: "1.45rem",
                        sm: "1.8rem",
                        md: "2.35rem",
                      },
                      lineHeight: 1.15,
                    }}
                  >
                    Welcome, {currentUser?.name || "User"}
                  </Typography>

                  <Typography
                    variant="body1"
                    sx={{
                      color: "rgba(255,255,255,0.82)",
                      maxWidth: 720,
                      lineHeight: 1.8,
                      fontSize: { xs: "0.92rem", sm: "1rem" },
                    }}
                  >
                    Centralized control panel for monitor streaming, holographic
                    devices, and connected external equipment.
                  </Typography>

                  <Chip
                    label={`${plan.name} • ${plan.monitors} monitors`}
                    sx={{
                      mt: 1,
                      alignSelf: "flex-start",
                      color: "#fff",
                      fontWeight: 700,
                      background: "rgba(255,255,255,0.12)",
                      border: "1px solid rgba(255,255,255,0.12)",
                    }}
                  />
                </Stack>
              </CardContent>
            </Card>

            <Stack spacing={{ xs: 2.5, md: 4.5 }}>
              <Card
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    title="Monitors"
                    subtitle={`Your current ${plan.name} includes ${plan.monitors} monitor${
                      plan.monitors > 1 ? "s" : ""
                    }. Locked cards can be unlocked by changing the plan in Profile.`}
                  />

                  <Stack
                    direction={{ xs: "column", sm: "row" }}
                    spacing={2}
                    sx={{
                      overflowX: { xs: "visible", sm: "auto" },
                      pb: 1,
                    }}
                  >
                    {visibleMonitorLayout.map((assignment, visualIndex) => {
                      const locked = assignment.locked;
                      const screenIndex = getMonitorScreenIndex(assignment.id);
                      const mapping = screenIndex >= 0 ? mappings[screenIndex] : null;
                      const connected =
                        canPreviewMonitorFeed(assignment.id, locked) ||
                        (!locked && isScreenConnected(mapping));

                      const previewPort = PREVIEW_PORT_BY_ID[assignment.id];
                      const feedUrl = buildMonitorPreviewFeedUrl(assignment.id);
                      const processorType = getMonitorProcessorType(
                        processorsByMonitorId,
                        assignment.id
                      );

                      const dragId = assignment.id;
                      const canDrag = !locked && connected;

                      return (
                        <Box
                          ref={(node) => {
                            if (node) {
                              cardRefs.current[assignment.id] = node;
                            } else {
                              delete cardRefs.current[assignment.id];
                            }
                          }}
                          key={assignment.id}
                          draggable={canDrag}
                          onDragStart={() => {
                            if (!canDrag) return;
                            setDraggedMonitorId(assignment.id);
                          }}
                          onDragEnd={() => {
                            setDraggedMonitorId(null);
                            setDragOverMonitorId(null);
                          }}
                          onDragOver={(e) => {
                            if (!canDrag) return;
                            e.preventDefault();
                            if (dragOverMonitorId !== dragId) {
                              setDragOverMonitorId(dragId);
                            }
                          }}
                          onDragEnter={(e) => {
                            if (!canDrag) return;
                            e.preventDefault();
                            if (dragOverMonitorId !== dragId) {
                              setDragOverMonitorId(dragId);
                            }
                          }}
                          onDragLeave={() => {
                            if (dragOverMonitorId === dragId) {
                              setDragOverMonitorId(null);
                            }
                          }}
                          onDrop={(e) => {
                            if (!canDrag) return;
                            e.preventDefault();
                            moveMonitor(draggedMonitorId, assignment.id);
                            setDraggedMonitorId(null);
                            setDragOverMonitorId(null);
                          }}
                          sx={{
                            cursor: locked
                              ? "pointer"
                              : connected
                              ? "grab"
                              : "not-allowed",
                            width: { xs: "100%", sm: "auto" },
                            willChange: "transform",
                            "&:active": {
                              cursor: locked ? "pointer" : "grabbing",
                            },
                          }}
                        >
                          <MonitorCard
                            title={monitorProcedures[assignment.id] || assignment.title}
                            connected={connected}
                            feedUrl={feedUrl}
                            previewPort={previewPort}
                            processorType={processorType}
                            locked={locked}
                            disabled={!connected}
                            visualSlot={visualIndex}
                            isDragging={draggedMonitorId === assignment.id}
                            isDragOver={dragOverMonitorId === dragId}
                            isSwapping={justSwappedMonitorIds.includes(assignment.id)}
                            planName={plan.name}
                            onClick={() => {
                              if (locked) {
                                router.push("/profile");
                                return;
                              }

                              if (!connected) return;

                              setPendingProcedureMonitorId(assignment.id);
                              setProcedureDrafts((prev) => ({
                                ...prev,
                                [assignment.id]:
                                  monitorProcedures[assignment.id] ||
                                  prev[assignment.id] ||
                                  "",
                              }));
                              setProcedureModalOpen(true);
                            }}
                          />
                        </Box>
                      );
                    })}
                  </Stack>
                </CardContent>
              </Card>

              <Card
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    title="Xreal Devices"
                    subtitle="Manage connected holographic visualization devices and review their current status."
                    action={
                      hasConnectedXreal ? (
                        <Button
                          variant="contained"
                          startIcon={<Visibility />}
                          onClick={() => handleOpenXrealPreview("")}
                          sx={{
                            borderRadius: "14px",
                            px: 2,
                            py: 1,
                            textTransform: "none",
                            fontWeight: 700,
                            background:
                              "linear-gradient(135deg, #2563eb 0%, #1d4ed8 100%)",
                            boxShadow: "0 14px 30px rgba(37,99,235,0.18)",
                            width: { xs: "100%", md: "auto" },
                          }}
                        >
                          View POV Stream
                        </Button>
                      ) : null
                    }
                  />

                  <Stack
                    direction={{ xs: "column", sm: "row" }}
                    spacing={2}
                    sx={{
                      overflowX: { xs: "visible", sm: "auto" },
                      pb: 1,
                    }}
                  >
                    {xrealCards.map((item, i) => {
                      const isConnected = Number(item.status) === 1;

                      return (
                        <Stack
                          key={item.id || item.socketId || i}
                          spacing={1}
                          sx={{ width: { xs: "100%", sm: "auto" } }}
                        >
                          <DeviceCard
                            item={item}
                            type="holo"
                            onClick={() => {
                              setNameDevice(item.name || item.deviceName || "");
                              setIdDevice(item.id || item.socketId || "");
                              handleOpenModalEdit("xreal");
                            }}
                          />

                          {isConnected ? (
                            <Button
                              variant="outlined"
                              startIcon={<Visibility />}
                              onClick={() => handleOpenXrealPreview("")}
                              sx={{
                                borderRadius: "14px",
                                textTransform: "none",
                                fontWeight: 700,
                                borderColor: "rgba(37,99,235,0.22)",
                                color: "#2563eb",
                                background: "rgba(255,255,255,0.8)",
                              }}
                            >
                              View POV Stream
                            </Button>
                          ) : null}
                        </Stack>
                      );
                    })}

                    <AddDeviceCard
                      onClick={() => {
                        handleClickOpenModal("xreal");
                      }}
                    />
                  </Stack>
                </CardContent>
              </Card>

              <Card
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    title="Other Devices"
                    subtitle="Connected auxiliary devices available for configuration and management."
                  />

                  <Stack
                    direction={{ xs: "column", sm: "row" }}
                    spacing={2}
                    sx={{
                      overflowX: { xs: "visible", sm: "auto" },
                      pb: 1,
                    }}
                  >
                    {otherDevices.map((item, i) => (
                      <DeviceCard
                        key={item.id || i}
                        item={item}
                        type="phone"
                        onClick={() => {
                          setNameDevice(item.name);
                          setIdDevice(item.id);
                          handleOpenModalEdit("phone");
                        }}
                      />
                    ))}

                    {otherDevices.length === 0 ? (
                      <Box sx={{ width: { xs: "100%", sm: "auto" } }}>
                        <AddAddom
                          onClick={() => {
                            handleClickOpenModal("phone");
                          }}
                        />
                      </Box>
                    ) : (
                      <AddDeviceCard
                        onClick={() => {
                          handleClickOpenModal("phone");
                        }}
                      />
                    )}
                  </Stack>
                </CardContent>
              </Card>
            </Stack>
          </Box>
        </Box>
      </Box>

      <ModalDevice
        title="Add Device"
        openModal={openModal}
        width={width}
        device={device}
        height={height}
        handleCloseModal={handleCloseModal}
        xrealDevices={xrealDevices}
      />

      <ModalDevice
        title="Edit Device"
        openModal={openModalEdit}
        width={width}
        height={height}
        handleCloseModal={handleCloseModalEdit}
        edit={true}
        device={device}
        id={idDevice}
        nameDevice={nameDevice}
        xrealDevices={xrealDevices}
      />

      <ModalAdminMonitor
        title="Add Monitor"
        openModal={openModalAdminMonitor}
        width={width}
        height={height}
        handleCloseModal={handleCloseModalAdminMonitor}
      />

      <XrealStreamPreviewModal
        open={xrealPreviewOpen}
        onClose={() => {
          setXrealPreviewOpen(false);
          setXrealPreviewDevice("");
        }}
        initialDevice={xrealPreviewDevice}
      />

      <Dialog
        open={procedureModalOpen}
        onClose={() => {
          setProcedureModalOpen(false);
          setPendingProcedureMonitorId("");
        }}
        maxWidth="sm"
        fullWidth
        PaperProps={{
          sx: {
            borderRadius: "28px",
            background:
              "linear-gradient(180deg, rgba(255,255,255,0.98), rgba(241,245,249,0.98))",
            border: "1px solid rgba(37,99,235,0.14)",
            boxShadow: "0 30px 80px rgba(15,23,42,0.22)",
          },
        }}
      >
        <DialogTitle
          sx={{
            color: "#0f172a",
            fontWeight: 900,
            pb: 1,
          }}
        >
          Procedure setup
        </DialogTitle>
        <DialogContent>
          <Typography sx={{ color: "#64748b", mb: 2.5, lineHeight: 1.7 }}>
            Select the procedure for the active monitor. This title will update
            the dashboard and the HxtendXR monitor in real time.
          </Typography>
          <Stack spacing={2}>
            <FormControl fullWidth>
              <InputLabel id="procedure-type-label">
                {pendingProcedureMonitorId === "monitor-2"
                  ? "Monitor 2 procedure"
                  : "Monitor 1 procedure"}
              </InputLabel>
              <Select
                labelId="procedure-type-label"
                value={procedureDrafts[pendingProcedureMonitorId || "monitor-1"] || ""}
                label={
                  pendingProcedureMonitorId === "monitor-2"
                    ? "Monitor 2 procedure"
                    : "Monitor 1 procedure"
                }
                onChange={(event) => {
                  const monitorId = pendingProcedureMonitorId || "monitor-1";
                  const nextProcedure = event.target.value;
                  const nextProcedures = {
                    ...procedureDrafts,
                    [monitorId]: nextProcedure,
                  };

                  setProcedureDrafts(nextProcedures);
                  setMonitorProcedures((prev) => ({
                    ...prev,
                    [monitorId]: nextProcedure,
                  }));

                  saveMonitorProcedures(nextProcedures);
                }}
                sx={{ borderRadius: "16px" }}
              >
                {PROCEDURE_OPTIONS.map((option) => (
                  <MenuItem key={option} value={option}>
                    {option}
                  </MenuItem>
                ))}
              </Select>
            </FormControl>
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 3 }}>
          <Button
            onClick={() => {
              setProcedureModalOpen(false);
              setPendingProcedureMonitorId("");
            }}
            sx={{ borderRadius: "14px", textTransform: "none", fontWeight: 700 }}
          >
            Later
          </Button>
          <Button
            variant="contained"
            onClick={() => saveMonitorProcedures()}
            disabled={
              !procedureDrafts[pendingProcedureMonitorId || "monitor-1"]
            }
            sx={{
              borderRadius: "14px",
              textTransform: "none",
              fontWeight: 800,
              px: 2.4,
            }}
          >
            Save procedures
          </Button>
        </DialogActions>
      </Dialog>
    </ThemeProvider>
  );
}

export default function Dashboard() {
  return <DashboardContent />;
}
