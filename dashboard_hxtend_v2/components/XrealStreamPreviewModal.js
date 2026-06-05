import * as React from "react";
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  Dialog,
  DialogContent,
  DialogTitle,
  Fade,
  IconButton,
  Stack,
  Typography,
  useMediaQuery,
} from "@mui/material";
import { useTheme } from "@mui/material/styles";
import RefreshRoundedIcon from "@mui/icons-material/RefreshRounded";
import VideocamRoundedIcon from "@mui/icons-material/VideocamRounded";
import SensorsRoundedIcon from "@mui/icons-material/SensorsRounded";
import FullscreenRoundedIcon from "@mui/icons-material/FullscreenRounded";
import FullscreenExitRoundedIcon from "@mui/icons-material/FullscreenExitRounded";
import PlayArrowRoundedIcon from "@mui/icons-material/PlayArrowRounded";
import CloseRoundedIcon from "@mui/icons-material/CloseRounded";
import VisibilityRoundedIcon from "@mui/icons-material/VisibilityRounded";
import OpenInFullRoundedIcon from "@mui/icons-material/OpenInFullRounded";
import CloseFullscreenRoundedIcon from "@mui/icons-material/CloseFullscreenRounded";
import DashboardCustomizeRoundedIcon from "@mui/icons-material/DashboardCustomizeRounded";
import WestRoundedIcon from "@mui/icons-material/WestRounded";
import EastRoundedIcon from "@mui/icons-material/EastRounded";
import NorthRoundedIcon from "@mui/icons-material/NorthRounded";
import SouthRoundedIcon from "@mui/icons-material/SouthRounded";
import KeyboardDoubleArrowUpRoundedIcon from "@mui/icons-material/KeyboardDoubleArrowUpRounded";
import KeyboardDoubleArrowDownRoundedIcon from "@mui/icons-material/KeyboardDoubleArrowDownRounded";
import RestartAltRoundedIcon from "@mui/icons-material/RestartAltRounded";

const HEALTH_URL = "/api/xreal-web/health";
const OFFER_URL = "/api/xreal-web/offer";
const SCENE_CONTROL_URL = "/api/hxtend/scene-control";

export default function XrealStreamPreviewModal({ open, onClose }) {
  const theme = useTheme();
  const isMobile = useMediaQuery(theme.breakpoints.down("md"));

  const videoRef = React.useRef(null);
  const containerRef = React.useRef(null);
  const pcRef = React.useRef(null);
  const retryTimerRef = React.useRef(null);
  const mountedRef = React.useRef(false);
  const msgTimerRef = React.useRef(null);
  const streamCommandSentRef = React.useRef(false);

  const [serverStatus, setServerStatus] = React.useState("checking");
  const [streamStatus, setStreamStatus] = React.useState("loading");
  const [statusText, setStatusText] = React.useState("Preparing stream...");
  const [connectionState, setConnectionState] = React.useState("idle");
  const [refreshTick, setRefreshTick] = React.useState(0);
  const [isBrowserFullscreen, setIsBrowserFullscreen] = React.useState(false);
  const [isInternalFullscreen, setIsInternalFullscreen] = React.useState(false);
  const [needsUserStart, setNeedsUserStart] = React.useState(false);
  const [viewerCount, setViewerCount] = React.useState(0);

  const [sceneActionLoading, setSceneActionLoading] = React.useState("");
  const [sceneActionMessage, setSceneActionMessage] = React.useState("");
  const [sceneActionError, setSceneActionError] = React.useState("");

  const isFullscreen = isBrowserFullscreen || isInternalFullscreen;

  const clearRetry = React.useCallback(() => {
    if (retryTimerRef.current) {
      clearTimeout(retryTimerRef.current);
      retryTimerRef.current = null;
    }
  }, []);

  const clearMessageTimer = React.useCallback(() => {
    if (msgTimerRef.current) {
      clearTimeout(msgTimerRef.current);
      msgTimerRef.current = null;
    }
  }, []);

  const cleanupPeer = React.useCallback(() => {
    if (pcRef.current) {
      try {
        pcRef.current.ontrack = null;
        pcRef.current.onconnectionstatechange = null;
        pcRef.current.oniceconnectionstatechange = null;
        pcRef.current.close();
      } catch {}
      pcRef.current = null;
    }

    if (videoRef.current) {
      try {
        videoRef.current.pause();
      } catch {}
      try {
        videoRef.current.srcObject = null;
      } catch {}
    }
  }, []);

  const checkServer = React.useCallback(async () => {
    try {
      const res = await fetch(HEALTH_URL, { cache: "no-store" });
      const data = await res.json();
      const ok = Boolean(data?.ok);

      setServerStatus(ok ? "online" : "offline");
      setViewerCount(Number(data?.peer_connections || 0));
      return ok;
    } catch (error) {
      console.error("Server health error:", error);
      setServerStatus("offline");
      setViewerCount(0);
      return false;
    }
  }, []);

  const scheduleReconnect = React.useCallback(
    (delay = 1800) => {
      if (!mountedRef.current) return;
      clearRetry();

      retryTimerRef.current = setTimeout(() => {
        setRefreshTick(Date.now());
      }, delay);
    },
    [clearRetry]
  );

  const ensureVideoPlayback = React.useCallback(async () => {
    if (!videoRef.current) return;

    try {
      await videoRef.current.play();
      setNeedsUserStart(false);
    } catch (error) {
      console.error("Autoplay blocked:", error);
      setNeedsUserStart(true);
      setStatusText("Tap Start Stream to begin playback");
    }
  }, []);

  const handleManualStart = React.useCallback(async () => {
    if (!videoRef.current) return;

    try {
      await videoRef.current.play();
      setNeedsUserStart(false);
      setStreamStatus("live");
      setStatusText("Live POV stream");
    } catch (error) {
      console.error("Manual play failed:", error);
    }
  }, []);

  const sendStreamCommand = React.useCallback(async (action) => {
    try {
      await fetch(SCENE_CONTROL_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({ action, target: "xreal" }),
      });
    } catch (error) {
      console.error("sendStreamCommand error:", error);
    }
  }, []);

  const startWebRTC = React.useCallback(async () => {
    clearRetry();
    cleanupPeer();
    setNeedsUserStart(false);

    setStreamStatus("loading");
    setStatusText("Detecting incoming XREAL stream...");
    setConnectionState("connecting");
    if (!streamCommandSentRef.current) {
      streamCommandSentRef.current = true;
      sendStreamCommand("stream_start");
    }

    const serverOk = await checkServer();
    if (!serverOk) {
      setStreamStatus("loading");
      setStatusText("Waiting for server connection...");
      scheduleReconnect(2500);
      return;
    }

    try {
      const pc = new RTCPeerConnection({
        iceServers: [{ urls: ["stun:stun.l.google.com:19302"] }],
      });

      pcRef.current = pc;
      pc.addTransceiver("video", { direction: "recvonly" });

      pc.ontrack = async (event) => {
        if (!mountedRef.current) return;

        let stream = null;
        if (event.streams && event.streams[0]) {
          stream = event.streams[0];
        } else {
          stream = new MediaStream([event.track]);
        }

        if (videoRef.current) {
          videoRef.current.srcObject = stream;
          await ensureVideoPlayback();
        }

        setStreamStatus("live");
        setStatusText("Live POV stream");
      };

      pc.onconnectionstatechange = () => {
        if (!mountedRef.current || !pcRef.current) return;

        const state = pc.connectionState;
        setConnectionState(state);

        if (state === "connecting") {
          setStreamStatus("loading");
          setStatusText("Connecting to live stream...");
        }

        if (state === "connected") {
          setStatusText("Live POV stream");
        }

        if (state === "failed" || state === "disconnected" || state === "closed") {
          setStreamStatus("loading");
          setStatusText("Stream interrupted. Reconnecting...");
          cleanupPeer();
          scheduleReconnect(1600);
        }
      };

      pc.oniceconnectionstatechange = () => {
        if (!mountedRef.current || !pcRef.current) return;

        const state = pc.iceConnectionState;
        if (state === "failed" || state === "disconnected" || state === "closed") {
          setStreamStatus("loading");
          setStatusText("Signal lost. Waiting for stream...");
          cleanupPeer();
          scheduleReconnect(1600);
        }
      };

      const offer = await pc.createOffer();
      await pc.setLocalDescription(offer);

      const response = await fetch(OFFER_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          sdp: pc.localDescription.sdp,
          type: pc.localDescription.type,
        }),
      });

      const answer = await response.json();

      if (!response.ok) {
        throw new Error(answer?.error || "Unable to start WebRTC stream");
      }

      await pc.setRemoteDescription(answer);
    } catch (error) {
      console.error("WebRTC modal error:", error);
      setStreamStatus("loading");
      setStatusText("Waiting for XREAL POV stream...");
      cleanupPeer();
      scheduleReconnect(2200);
    }
  }, [
    checkServer,
    cleanupPeer,
    clearRetry,
    scheduleReconnect,
    ensureVideoPlayback,
    sendStreamCommand,
  ]);

  const sendSceneAction = React.useCallback(async (action, target) => {
    setSceneActionLoading(`${action}:${target}`);
    setSceneActionError("");
    setSceneActionMessage("");
    clearMessageTimer();

    try {
      const res = await fetch(SCENE_CONTROL_URL, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({ action, target }),
      });

      const data = await res.json();

      if (!res.ok || !data?.ok) {
        throw new Error(data?.error || "Failed to send scene action");
      }

      const niceLabelMap = {
        "scale_grow:monitor-1": "Grow Monitor 1 sent",
        "scale_shrink:monitor-1": "Shrink Monitor 1 sent",
        "scale_grow:monitor-2": "Grow Monitor 2 sent",
        "scale_shrink:monitor-2": "Shrink Monitor 2 sent",
        "layout_1:layout": "Layout 1 sent",
        "layout_2:layout": "Layout 2 sent",
        "move_left:monitor-1": "Monitor 1 left",
        "move_right:monitor-1": "Monitor 1 right",
        "move_up:monitor-1": "Monitor 1 up",
        "move_down:monitor-1": "Monitor 1 down",
        "move_forward:monitor-1": "Monitor 1 forward",
        "move_backward:monitor-1": "Monitor 1 back",
        "move_left:monitor-2": "Monitor 2 left",
        "move_right:monitor-2": "Monitor 2 right",
        "move_up:monitor-2": "Monitor 2 up",
        "move_down:monitor-2": "Monitor 2 down",
        "move_forward:monitor-2": "Monitor 2 forward",
        "move_backward:monitor-2": "Monitor 2 back",
        "reset_all:scene": "Reset all sent",
      };

      setSceneActionMessage(
        niceLabelMap[`${action}:${target}`] || "Action sent"
      );

      msgTimerRef.current = setTimeout(() => {
        setSceneActionMessage("");
      }, 1400);
    } catch (error) {
      console.error("sendSceneAction error:", error);
      setSceneActionError(error.message || "Unable to send action");
    } finally {
      setSceneActionLoading("");
    }
  }, [clearMessageTimer]);

  const manualRefresh = React.useCallback(() => {
    setStatusText("Refreshing stream...");
    setRefreshTick(Date.now());
  }, []);

  const enterFullscreen = React.useCallback(async () => {
    const target = containerRef.current;
    if (!target) return;

    try {
      if (!isMobile && target.requestFullscreen) {
        await target.requestFullscreen();
        return;
      }

      if (!isMobile && target.webkitRequestFullscreen) {
        target.webkitRequestFullscreen();
        return;
      }

      setIsInternalFullscreen(true);
    } catch (error) {
      console.error("Enter fullscreen error:", error);
      setIsInternalFullscreen(true);
    }
  }, [isMobile]);

  const exitFullscreen = React.useCallback(async () => {
    try {
      if (document.fullscreenElement && document.exitFullscreen) {
        await document.exitFullscreen();
      } else if (document.webkitFullscreenElement && document.webkitExitFullscreen) {
        document.webkitExitFullscreen();
      }
    } catch (error) {
      console.error("Exit fullscreen error:", error);
    } finally {
      setIsInternalFullscreen(false);
    }
  }, []);

  React.useEffect(() => {
    const handleFullscreenChange = () => {
      const active =
        !!document.fullscreenElement || !!document.webkitFullscreenElement;
      setIsBrowserFullscreen(active);
    };

    document.addEventListener("fullscreenchange", handleFullscreenChange);
    document.addEventListener("webkitfullscreenchange", handleFullscreenChange);

    return () => {
      document.removeEventListener("fullscreenchange", handleFullscreenChange);
      document.removeEventListener("webkitfullscreenchange", handleFullscreenChange);
    };
  }, []);

  React.useEffect(() => {
    if (!open) return;

    mountedRef.current = true;
    startWebRTC();

    return () => {
      mountedRef.current = false;
      clearRetry();
      clearMessageTimer();
      cleanupPeer();
      setConnectionState("idle");
      setStreamStatus("loading");
      setStatusText("Preparing stream...");
      setNeedsUserStart(false);
      setIsInternalFullscreen(false);
      setSceneActionLoading("");
      setSceneActionMessage("");
      setSceneActionError("");
      streamCommandSentRef.current = false;
    };
  }, [open, refreshTick, startWebRTC, clearRetry, clearMessageTimer, cleanupPeer]);

  React.useEffect(() => {
    if (!open) return;

    const interval = setInterval(async () => {
      const ok = await checkServer();
      if (!ok) {
        setStreamStatus("loading");
        setStatusText("Waiting for server connection...");
      }
    }, 3000);

    return () => clearInterval(interval);
  }, [open, checkServer]);

  const showLoader = serverStatus !== "online" || streamStatus !== "live";

  const isActionBusy = (action, target) =>
    sceneActionLoading === `${action}:${target}`;

  const actionBtn = {
    minHeight: 38,
    borderRadius: 2.5,
    textTransform: "none",
    fontWeight: 800,
    fontSize: "0.83rem",
    px: 1.2,
    py: 0.8,
  };

  const solidBtn = {
    ...actionBtn,
    background: "linear-gradient(135deg, #2563eb 0%, #1d4ed8 100%)",
  };

  const outlineBtn = {
    ...actionBtn,
    color: "#fff",
    borderColor: "rgba(148,163,184,0.25)",
    background: "rgba(255,255,255,0.02)",
  };

  const ControlSection = ({ title, children }) => (
    <Box
      sx={{
        p: 1.4,
        borderRadius: 3,
        border: "1px solid rgba(148,163,184,0.10)",
        background: "rgba(255,255,255,0.02)",
      }}
    >
      <Typography
        sx={{
          fontWeight: 900,
          fontSize: "0.8rem",
          color: "#cbd5e1",
          letterSpacing: "0.06em",
          textTransform: "uppercase",
          mb: 1,
        }}
      >
        {title}
      </Typography>
      {children}
    </Box>
  );

  return (
    <Dialog
      open={open}
      onClose={onClose}
      fullScreen={isInternalFullscreen}
      fullWidth
      maxWidth="xl"
      PaperProps={{
        sx: {
          width: isInternalFullscreen ? "100%" : { xs: "calc(100vw - 16px)", sm: "100%" },
          maxWidth: isInternalFullscreen ? "100%" : 1320,
          height: isInternalFullscreen ? "100%" : { xs: "auto", md: "92vh" },
          m: isInternalFullscreen ? 0 : { xs: 1, sm: 1.5 },
          borderRadius: isInternalFullscreen ? 0 : { xs: 4, sm: 4 },
          background: "linear-gradient(180deg, #06122a 0%, #020817 100%)",
          color: "#ffffff",
          border: isInternalFullscreen ? "none" : "1px solid rgba(148,163,184,0.14)",
          overflow: "hidden",
          boxShadow: isInternalFullscreen ? "none" : "0 28px 80px rgba(2,6,23,0.45)",
        },
      }}
    >
      <DialogTitle
        sx={{
          px: { xs: 1.5, sm: 2.5 },
          pt: { xs: 1.5, sm: 2 },
          pb: 1.2,
        }}
      >
        <Stack spacing={1.2}>
          <Stack direction="row" spacing={1.25} alignItems="flex-start">
            <Box
              sx={{
                width: 44,
                height: 44,
                borderRadius: 3,
                background: "rgba(37,99,235,0.18)",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                flexShrink: 0,
                boxShadow: "inset 0 0 0 1px rgba(96,165,250,0.12)",
              }}
            >
              <VideocamRoundedIcon sx={{ color: "#60a5fa", fontSize: 26 }} />
            </Box>

            <Box sx={{ minWidth: 0, flex: 1 }}>
              <Stack direction="row" justifyContent="space-between" spacing={1}>
                <Box sx={{ minWidth: 0 }}>
                  <Typography
                    sx={{
                      fontWeight: 900,
                      fontSize: { xs: "1.45rem", sm: "1.65rem" },
                      lineHeight: 1.05,
                      letterSpacing: "-0.03em",
                    }}
                  >
                    XREAL POV Stream
                  </Typography>

                  <Typography
                    sx={{
                      mt: 0.4,
                      color: "#94a3b8",
                      fontSize: "0.93rem",
                      lineHeight: 1.45,
                    }}
                  >
                    Live preview + Unity controls in one view
                  </Typography>
                </Box>

                <IconButton
                  onClick={onClose}
                  sx={{
                    color: "#cbd5e1",
                    background: "rgba(255,255,255,0.04)",
                    border: "1px solid rgba(148,163,184,0.18)",
                    flexShrink: 0,
                    "&:hover": {
                      background: "rgba(255,255,255,0.08)",
                    },
                  }}
                >
                  <CloseRoundedIcon />
                </IconButton>
              </Stack>
            </Box>
          </Stack>

          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
            <Chip
              label={
                serverStatus === "online"
                  ? "Server Connected"
                  : serverStatus === "offline"
                  ? "Server Offline"
                  : "Checking server..."
              }
              sx={{
                height: 32,
                borderRadius: 999,
                px: 0.8,
                fontWeight: 800,
                fontSize: "0.82rem",
                color: "#ecfdf5",
                background:
                  serverStatus === "online"
                    ? "linear-gradient(135deg, rgba(34,197,94,0.92) 0%, rgba(22,163,74,0.92) 100%)"
                    : "rgba(71,85,105,0.55)",
              }}
            />
            <Chip
              label={
                streamStatus === "live"
                  ? "Stream Live"
                  : connectionState === "connecting"
                  ? "Connecting..."
                  : "Waiting Stream"
              }
              sx={{
                height: 32,
                borderRadius: 999,
                px: 0.8,
                fontWeight: 800,
                fontSize: "0.82rem",
                color: streamStatus === "live" ? "#86efac" : "#cbd5e1",
                background:
                  streamStatus === "live"
                    ? "rgba(16,185,129,0.16)"
                    : "rgba(71,85,105,0.30)",
                border:
                  streamStatus === "live"
                    ? "1px solid rgba(16,185,129,0.18)"
                    : "1px solid rgba(148,163,184,0.10)",
              }}
            />
            <Chip
              icon={<VisibilityRoundedIcon sx={{ color: "#93c5fd !important" }} />}
              label={`${viewerCount} viewer${viewerCount === 1 ? "" : "s"}`}
              sx={{
                height: 32,
                borderRadius: 999,
                px: 0.8,
                fontWeight: 800,
                fontSize: "0.82rem",
                color: "#dbeafe",
                background: "rgba(37,99,235,0.14)",
                border: "1px solid rgba(59,130,246,0.14)",
              }}
            />
          </Stack>
        </Stack>
      </DialogTitle>

      <DialogContent
        sx={{
          px: { xs: 1.5, sm: 2.5 },
          pb: { xs: 1.5, sm: 2.2 },
          pt: 0.8,
          height: "100%",
        }}
      >
        <Box
          sx={{
            display: "grid",
            gridTemplateColumns: { xs: "1fr", md: "minmax(0, 1.65fr) minmax(360px, 0.95fr)" },
            gap: 1.5,
            height: { xs: "auto", md: "calc(92vh - 150px)" },
          }}
        >
          <Box
            sx={{
              minHeight: { xs: 300, sm: 400, md: "100%" },
              display: "flex",
              flexDirection: "column",
              gap: 1.2,
            }}
          >
            <Stack direction="row" spacing={1}>
              <Button
                variant="contained"
                startIcon={<RefreshRoundedIcon />}
                onClick={manualRefresh}
                sx={{
                  minHeight: 40,
                  borderRadius: 999,
                  textTransform: "none",
                  fontWeight: 800,
                  fontSize: "0.88rem",
                  px: 1.8,
                  background: "linear-gradient(135deg, #2563eb 0%, #1d4ed8 100%)",
                }}
              >
                Refresh
              </Button>

              {!isFullscreen ? (
                <Button
                  variant="outlined"
                  startIcon={<FullscreenRoundedIcon />}
                  onClick={enterFullscreen}
                  sx={{
                    minHeight: 40,
                    borderRadius: 999,
                    textTransform: "none",
                    fontWeight: 800,
                    fontSize: "0.88rem",
                    px: 1.8,
                    color: "#fff",
                    borderColor: "rgba(148,163,184,0.28)",
                    background: "rgba(255,255,255,0.02)",
                  }}
                >
                  Fullscreen
                </Button>
              ) : (
                <Button
                  variant="outlined"
                  startIcon={<FullscreenExitRoundedIcon />}
                  onClick={exitFullscreen}
                  sx={{
                    minHeight: 40,
                    borderRadius: 999,
                    textTransform: "none",
                    fontWeight: 800,
                    fontSize: "0.88rem",
                    px: 1.8,
                    color: "#fff",
                    borderColor: "rgba(148,163,184,0.28)",
                    background: "rgba(255,255,255,0.02)",
                  }}
                >
                  Exit
                </Button>
              )}
            </Stack>

            <Box
              ref={containerRef}
              sx={{
                flex: 1,
                minHeight: { xs: 280, sm: 360, md: 0 },
                borderRadius: isFullscreen ? 0 : 4,
                overflow: "hidden",
                background:
                  "linear-gradient(180deg, rgba(2,6,23,0.96) 0%, rgba(0,0,0,1) 100%)",
                border: isFullscreen ? "none" : "1px solid rgba(148,163,184,0.12)",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                position: "relative",
                boxShadow: "inset 0 0 0 1px rgba(255,255,255,0.02)",
              }}
            >
              <video
                ref={videoRef}
                autoPlay
                playsInline
                muted
                controls={false}
                style={{
                  width: "100%",
                  height: "100%",
                  objectFit: "contain",
                  background: "#000",
                  display: "block",
                }}
              />

              {needsUserStart && streamStatus === "live" ? (
                <Box
                  sx={{
                    position: "absolute",
                    inset: 0,
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    background: "rgba(2,6,23,0.40)",
                    backdropFilter: "blur(2px)",
                    zIndex: 4,
                  }}
                >
                  <Button
                    variant="contained"
                    startIcon={<PlayArrowRoundedIcon />}
                    onClick={handleManualStart}
                    sx={{
                      borderRadius: 999,
                      px: 3,
                      py: 1.2,
                      textTransform: "none",
                      fontWeight: 900,
                      fontSize: "0.92rem",
                      background: "linear-gradient(135deg, #2563eb 0%, #1d4ed8 100%)",
                    }}
                  >
                    Start Stream
                  </Button>
                </Box>
              ) : null}

              <Fade in={showLoader} unmountOnExit>
                <Box
                  sx={{
                    position: "absolute",
                    inset: 0,
                    background:
                      "radial-gradient(circle at center, rgba(15,23,42,0.68) 0%, rgba(2,6,23,0.96) 100%)",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    zIndex: 3,
                  }}
                >
                  <Stack spacing={2} alignItems="center" sx={{ px: 3 }}>
                    <Box
                      sx={{
                        width: 92,
                        height: 92,
                        borderRadius: "50%",
                        background:
                          "radial-gradient(circle, rgba(37,99,235,0.24) 0%, rgba(37,99,235,0.10) 60%, rgba(37,99,235,0.03) 100%)",
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                        border: "1px solid rgba(96,165,250,0.18)",
                        position: "relative",
                      }}
                    >
                      <CircularProgress
                        size={68}
                        thickness={3.2}
                        sx={{ color: "#60a5fa", position: "absolute" }}
                      />
                      <SensorsRoundedIcon sx={{ color: "#93c5fd", fontSize: 34 }} />
                    </Box>

                    <Typography
                      sx={{
                        fontWeight: 900,
                        fontSize: { xs: "1.25rem", sm: "1.15rem" },
                        textAlign: "center",
                        letterSpacing: "-0.02em",
                      }}
                    >
                      {serverStatus !== "online"
                        ? "Waiting for server"
                        : "Detecting POV stream..."}
                    </Typography>

                    <Typography
                      sx={{
                        color: "#94a3b8",
                        textAlign: "center",
                        maxWidth: 420,
                        lineHeight: 1.65,
                        fontSize: "0.92rem",
                      }}
                    >
                      {serverStatus !== "online"
                        ? "Start the Python WebRTC bridge so the XREAL live preview can connect."
                        : statusText}
                    </Typography>
                  </Stack>
                </Box>
              </Fade>
            </Box>
          </Box>

          {!isFullscreen ? (
            <Box
              sx={{
                display: "flex",
                flexDirection: "column",
                minHeight: { xs: "auto", md: 0 },
                maxHeight: { xs: "none", md: "100%" },
                overflow: "auto",
                pr: { md: 0.2 },
                gap: 1.2,
              }}
            >
              <Box
                sx={{
                  p: 1.4,
                  borderRadius: 4,
                  border: "1px solid rgba(148,163,184,0.12)",
                  background:
                    "linear-gradient(180deg, rgba(15,23,42,0.72) 0%, rgba(2,6,23,0.82) 100%)",
                }}
              >
                <Stack spacing={1.2}>
                  <Stack direction="row" spacing={1.1} alignItems="center">
                    <Box
                      sx={{
                        width: 38,
                        height: 38,
                        borderRadius: 3,
                        background: "rgba(59,130,246,0.14)",
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                        border: "1px solid rgba(96,165,250,0.14)",
                        flexShrink: 0,
                      }}
                    >
                      <DashboardCustomizeRoundedIcon
                        sx={{ color: "#93c5fd", fontSize: 20 }}
                      />
                    </Box>

                    <Box sx={{ minWidth: 0, flex: 1 }}>
                      <Typography
                        sx={{
                          fontWeight: 900,
                          fontSize: "0.98rem",
                          letterSpacing: "-0.02em",
                        }}
                      >
                        Unity Controls
                      </Typography>
                      <Typography
                        sx={{
                          mt: 0.1,
                          color: "#94a3b8",
                          fontSize: "0.84rem",
                          lineHeight: 1.45,
                        }}
                      >
                        Everything visible without scrolling the stream away
                      </Typography>
                    </Box>
                  </Stack>

                  {sceneActionMessage ? (
                    <Alert
                      severity="success"
                      sx={{
                        borderRadius: 3,
                        py: 0,
                        background: "rgba(16,185,129,0.12)",
                        color: "#d1fae5",
                        border: "1px solid rgba(16,185,129,0.16)",
                        "& .MuiAlert-icon": {
                          color: "#34d399",
                        },
                      }}
                    >
                      {sceneActionMessage}
                    </Alert>
                  ) : null}

                  {sceneActionError ? (
                    <Alert
                      severity="error"
                      sx={{
                        borderRadius: 3,
                        py: 0,
                        background: "rgba(239,68,68,0.10)",
                        color: "#fecaca",
                        border: "1px solid rgba(239,68,68,0.14)",
                      }}
                    >
                      {sceneActionError}
                    </Alert>
                  ) : null}

                  <ControlSection title="Scale">
                    <Box
                      sx={{
                        display: "grid",
                        gridTemplateColumns: "1fr 1fr",
                        gap: 0.8,
                      }}
                    >
                      <Button
                        variant="contained"
                        startIcon={<OpenInFullRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("scale_grow", "monitor-1")}
                        sx={solidBtn}
                      >
                        {isActionBusy("scale_grow", "monitor-1") ? "..." : "Grow M1"}
                      </Button>

                      <Button
                        variant="outlined"
                        startIcon={<CloseFullscreenRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("scale_shrink", "monitor-1")}
                        sx={outlineBtn}
                      >
                        {isActionBusy("scale_shrink", "monitor-1") ? "..." : "Shrink M1"}
                      </Button>

                      <Button
                        variant="contained"
                        startIcon={<OpenInFullRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("scale_grow", "monitor-2")}
                        sx={solidBtn}
                      >
                        {isActionBusy("scale_grow", "monitor-2") ? "..." : "Grow M2"}
                      </Button>

                      <Button
                        variant="outlined"
                        startIcon={<CloseFullscreenRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("scale_shrink", "monitor-2")}
                        sx={outlineBtn}
                      >
                        {isActionBusy("scale_shrink", "monitor-2") ? "..." : "Shrink M2"}
                      </Button>
                    </Box>
                  </ControlSection>

                  <ControlSection title="Layout">
                    <Box
                      sx={{
                        display: "grid",
                        gridTemplateColumns: "1fr 1fr",
                        gap: 0.8,
                      }}
                    >
                      <Button
                        variant="contained"
                        startIcon={<DashboardCustomizeRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("layout_1", "layout")}
                        sx={solidBtn}
                      >
                        {isActionBusy("layout_1", "layout") ? "..." : "Layout 1"}
                      </Button>

                      <Button
                        variant="outlined"
                        startIcon={<DashboardCustomizeRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("layout_2", "layout")}
                        sx={outlineBtn}
                      >
                        {isActionBusy("layout_2", "layout") ? "..." : "Layout 2"}
                      </Button>
                    </Box>
                  </ControlSection>

                  <ControlSection title="Move Monitor 1">
                    <Box
                      sx={{
                        display: "grid",
                        gridTemplateColumns: "repeat(3, 1fr)",
                        gap: 0.8,
                      }}
                    >
                      <Button
                        variant="outlined"
                        startIcon={<WestRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_left", "monitor-1")}
                        sx={outlineBtn}
                      >
                        Left
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<NorthRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_up", "monitor-1")}
                        sx={outlineBtn}
                      >
                        Up
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<EastRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_right", "monitor-1")}
                        sx={outlineBtn}
                      >
                        Right
                      </Button>

                      <Button
                        variant="contained"
                        startIcon={<KeyboardDoubleArrowDownRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_backward", "monitor-1")}
                        sx={solidBtn}
                      >
                        Back
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<SouthRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_down", "monitor-1")}
                        sx={outlineBtn}
                      >
                        Down
                      </Button>
                      <Button
                        variant="contained"
                        startIcon={<KeyboardDoubleArrowUpRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_forward", "monitor-1")}
                        sx={solidBtn}
                      >
                        Front
                      </Button>
                    </Box>
                  </ControlSection>

                  <ControlSection title="Move Monitor 2">
                    <Box
                      sx={{
                        display: "grid",
                        gridTemplateColumns: "repeat(3, 1fr)",
                        gap: 0.8,
                      }}
                    >
                      <Button
                        variant="outlined"
                        startIcon={<WestRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_left", "monitor-2")}
                        sx={outlineBtn}
                      >
                        Left
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<NorthRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_up", "monitor-2")}
                        sx={outlineBtn}
                      >
                        Up
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<EastRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_right", "monitor-2")}
                        sx={outlineBtn}
                      >
                        Right
                      </Button>

                      <Button
                        variant="contained"
                        startIcon={<KeyboardDoubleArrowDownRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_backward", "monitor-2")}
                        sx={solidBtn}
                      >
                        Back
                      </Button>
                      <Button
                        variant="outlined"
                        startIcon={<SouthRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_down", "monitor-2")}
                        sx={outlineBtn}
                      >
                        Down
                      </Button>
                      <Button
                        variant="contained"
                        startIcon={<KeyboardDoubleArrowUpRoundedIcon />}
                        disabled={!!sceneActionLoading}
                        onClick={() => sendSceneAction("move_forward", "monitor-2")}
                        sx={solidBtn}
                      >
                        Front
                      </Button>
                    </Box>
                  </ControlSection>

                  <ControlSection title="Reset">
                    <Button
                      variant="contained"
                      color="error"
                      startIcon={<RestartAltRoundedIcon />}
                      disabled={!!sceneActionLoading}
                      onClick={() => sendSceneAction("reset_all", "scene")}
                      sx={{
                        ...actionBtn,
                        width: "100%",
                        background:
                          "linear-gradient(135deg, #dc2626 0%, #b91c1c 100%)",
                      }}
                    >
                      {isActionBusy("reset_all", "scene") ? "Sending..." : "Reset All Objects"}
                    </Button>
                  </ControlSection>

                  <Stack direction="row" justifyContent="flex-end">
                    <Button
                      onClick={onClose}
                      variant="outlined"
                      sx={{
                        minWidth: 110,
                        borderRadius: 999,
                        textTransform: "none",
                        fontWeight: 800,
                        py: 0.9,
                        fontSize: "0.9rem",
                        color: "#fff",
                        borderColor: "rgba(148,163,184,0.28)",
                        background: "rgba(255,255,255,0.02)",
                      }}
                    >
                      Close
                    </Button>
                  </Stack>
                </Stack>
              </Box>
            </Box>
          ) : null}
        </Box>
      </DialogContent>
    </Dialog>
  );
}
