import * as React from "react";
import {
  Box,
  Button,
  Card,
  CardActionArea,
  CardContent,
  Chip,
  CircularProgress,
  Stack,
  TextField,
  Typography,
} from "@mui/material";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import ArrowBack from "@mui/icons-material/ArrowBack";
import OpenInFull from "@mui/icons-material/OpenInFull";
import Person from "@mui/icons-material/Person";
import Tv from "@mui/icons-material/Tv";
import WifiTethering from "@mui/icons-material/WifiTethering";
import { useRouter } from "next/router";
import toast, { Toaster } from "react-hot-toast";
import { getCameraStreamHost } from "../utils/stream-hosts";

const MONITOR_FEED_HOST = getCameraStreamHost();

function buildMonitorFeedUrl(port) {
  return `http://${MONITOR_FEED_HOST}:${port}/feed`;
}

function withStreamRefreshToken(url, token) {
  return url || "";
}

function detectDeviceType() {
  if (typeof navigator === "undefined") return "phone";
  const ua = navigator.userAgent || "";
  if (/ipad|tablet/i.test(ua)) return "tablet";
  if (/macintosh/i.test(ua) && navigator.maxTouchPoints > 1) return "tablet";
  if (/mobile|android|iphone/i.test(ua)) return "phone";
  return "computer";
}

function getStableDeviceId() {
  if (typeof window === "undefined") return "";
  const key = "hxtend.mobileDeviceId";
  const existing = window.localStorage.getItem(key);
  if (existing) return existing;

  const id = `mobile-${Date.now()}-${Math.random().toString(16).slice(2)}`;
  window.localStorage.setItem(key, id);
  return id;
}

const theme = createTheme({
  palette: {
    mode: "dark",
    primary: { main: "#2563eb" },
    background: {
      default: "#020617",
      paper: "rgba(15, 23, 42, 0.92)",
    },
  },
  shape: {
    borderRadius: 22,
  },
});

function StreamOptionCard({ title, subtitle, onClick }) {
  return (
    <Card
      sx={{
        width: "100%",
        borderRadius: "22px",
        background: "#071126",
        border: "1px solid rgba(59,130,246,0.18)",
        boxShadow: "0 20px 50px rgba(0,0,0,0.35)",
      }}
    >
      <CardActionArea onClick={onClick} sx={{ borderRadius: "22px" }}>
        <CardContent sx={{ p: 3 }}>
          <Stack spacing={1.4}>
            <Stack direction="row" alignItems="center" spacing={1.2}>
              <Box
                sx={{
                  width: 46,
                  height: 46,
                  borderRadius: "14px",
                  background: "#0b2f63",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                }}
              >
                <Tv sx={{ color: "#93c5fd" }} />
              </Box>

              <Box>
                <Typography variant="h6" sx={{ color: "#fff" }}>
                  {title}
                </Typography>
                <Typography variant="body2" sx={{ color: "#94a3b8" }}>
                  {subtitle}
                </Typography>
              </Box>
            </Stack>

            <Chip
              label="Open stream"
              sx={{
                alignSelf: "flex-start",
                background: "rgba(37,99,235,0.14)",
                color: "#93c5fd",
                fontWeight: 700,
              }}
            />
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}

export default function MobileStreamPage() {
  const router = useRouter();

  const [selectedStream, setSelectedStream] = React.useState(null);
  const [streamReady, setStreamReady] = React.useState(false);
  const [registering, setRegistering] = React.useState(false);
  const [registered, setRegistered] = React.useState(false);
  const [deviceId, setDeviceId] = React.useState(null);
  const [deviceName, setDeviceName] = React.useState("");
  const [refreshTick, setRefreshTick] = React.useState(0);

  const registeredRef = React.useRef(false);
  const disconnectedRef = React.useRef(false);

  const feedUrl = React.useMemo(() => {
    if (selectedStream === 0) return buildMonitorFeedUrl(8001);
    if (selectedStream === 1) return buildMonitorFeedUrl(8002);
    return "";
  }, [selectedStream]);

  const feedUrls = React.useMemo(
    () => [buildMonitorFeedUrl(8001), buildMonitorFeedUrl(8002)],
    []
  );

  const registerDevice = React.useCallback(async (event) => {
    event?.preventDefault?.();
    if (!router.isReady || registeredRef.current) return;

    const cleanName = deviceName.trim();
    if (!cleanName) {
      toast.error("Enter a device name");
      return;
    }

    registeredRef.current = true;
    setRegistering(true);

    try {
      const id = getStableDeviceId();
      const res = await fetch("/api/add-device", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          id,
          name: cleanName,
          devicetype: detectDeviceType(),
          streamUrl: window.location.href,
        }),
      });
      const json = await res.json();

      if (!res.ok) {
        throw new Error(`add-device failed: ${res.status}`);
      }

      setDeviceId(json?.data?.id || id);
      setRegistered(true);
      toast.success("Device connected");

      console.log("device connected:", json);
    } catch (error) {
      console.log("Register device error:", error);
      registeredRef.current = false;
      toast.error("Could not register the connected device");
    } finally {
      setRegistering(false);
    }
  }, [deviceName, router.isReady]);

  const disconnectCurrentDevice = React.useCallback(() => {
    if (!deviceId || disconnectedRef.current) return;
    disconnectedRef.current = true;

    const body = JSON.stringify({ id: deviceId });

    try {
      if (navigator.sendBeacon) {
        const blob = new Blob([body], { type: "application/json" });
        navigator.sendBeacon("/api/disconnect-device", blob);
      } else {
        fetch("/api/disconnect-device", {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
          },
          body,
          keepalive: true,
        }).catch(() => {});
      }
    } catch (error) {
      console.log("disconnect device error:", error);
    }
  }, [deviceId]);

  React.useEffect(() => {
    if (typeof window === "undefined") return;
    const savedName = window.localStorage.getItem("hxtend.mobileDeviceName") || "";
    setDeviceName(savedName);
  }, []);

  React.useEffect(() => {
    if (!registered || !deviceId) return undefined;

    const heartbeat = async () => {
      try {
        await fetch("/api/update-device", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            id: deviceId,
            name: deviceName.trim(),
            status: 1,
            devicetype: detectDeviceType(),
            streamUrl: window.location.href,
          }),
          keepalive: true,
        });
      } catch (error) {
        console.log("heartbeat device error:", error);
      }
    };

    heartbeat();
    const interval = setInterval(heartbeat, 4000);

    return () => clearInterval(interval);
  }, [deviceId, deviceName, registered]);

  React.useEffect(() => {
    if (!registered || typeof window === "undefined") return;
    window.localStorage.setItem("hxtend.mobileDeviceName", deviceName.trim());
  }, [deviceName, registered]);

  React.useEffect(() => {
    if (!registered || selectedStream === null) return undefined;
    const interval = setInterval(() => {
      setRefreshTick(Date.now());
    }, 9000);

    return () => clearInterval(interval);
  }, [registered, selectedStream]);

  React.useEffect(() => {
    const handlePageHide = () => disconnectCurrentDevice();
    const handleBeforeUnload = () => disconnectCurrentDevice();

    window.addEventListener("pagehide", handlePageHide);
    window.addEventListener("beforeunload", handleBeforeUnload);

    return () => {
      window.removeEventListener("pagehide", handlePageHide);
      window.removeEventListener("beforeunload", handleBeforeUnload);
      disconnectCurrentDevice();
    };
  }, [disconnectCurrentDevice]);

  const handleImageLoad = () => setStreamReady(true);
  const handleImageError = () => setStreamReady(false);

  const goFullscreen = async () => {
    const el = document.documentElement;
    try {
      if (el.requestFullscreen) {
        await el.requestFullscreen();
      }
    } catch (e) {
      console.log("Fullscreen not available:", e);
    }
  };

  return (
    <ThemeProvider theme={theme}>
      <Toaster position="bottom-center" />

      <Box
        sx={{
          minHeight: "100vh",
          background: "#020817",
          px: 2,
          py: 3,
        }}
      >
        <Box sx={{ maxWidth: 720, mx: "auto" }}>
          <Stack spacing={2.2}>
            <Card
              sx={{
                borderRadius: "28px",
                overflow: "hidden",
                background: "#1f7ed6",
              }}
            >
              <CardContent sx={{ p: 3 }}>
                <Stack spacing={1.3}>
                  <Typography variant="h5" sx={{ color: "#fff" }}>
                    Mobile Stream Viewer
                  </Typography>

                  <Typography
                    variant="body1"
                    sx={{ color: "rgba(255,255,255,0.86)", lineHeight: 1.7 }}
                  >
                    Connect this device to the HxtendXR dashboard and view the
                    monitor streams from the same network.
                  </Typography>
                </Stack>
              </CardContent>
            </Card>

            {!registered ? (
              <Card
                sx={{
                  borderRadius: "28px",
                  background: "rgba(15,23,42,0.86)",
                  border: "1px solid rgba(59,130,246,0.18)",
                }}
              >
                <CardContent sx={{ p: 3 }}>
                  <Box component="form" onSubmit={registerDevice}>
                    <Stack spacing={2.2}>
                      <Stack direction="row" alignItems="center" spacing={1.4}>
                        <Box
                          sx={{
                            width: 50,
                            height: 50,
                            borderRadius: "16px",
                            background: "#0b2f63",
                            display: "flex",
                            alignItems: "center",
                            justifyContent: "center",
                          }}
                        >
                          <WifiTethering sx={{ color: "#93c5fd" }} />
                        </Box>
                        <Box>
                          <Typography variant="h6" sx={{ color: "#fff", fontWeight: 800 }}>
                            Join dashboard
                          </Typography>
                          <Typography variant="body2" sx={{ color: "#94a3b8" }}>
                            Use the same Wi-Fi or LAN as the HxtendXR dashboard.
                          </Typography>
                        </Box>
                      </Stack>

                      <TextField
                        autoFocus
                        fullWidth
                        label="Device name"
                        placeholder="Example: OR Tablet"
                        value={deviceName}
                        onChange={(event) => setDeviceName(event.target.value)}
                        InputProps={{
                          startAdornment: <Person sx={{ color: "#64748b", mr: 1 }} />,
                        }}
                        sx={{
                          "& .MuiOutlinedInput-root": {
                            color: "#e2e8f0",
                            borderRadius: "18px",
                            background: "rgba(2,6,23,0.62)",
                          },
                          "& .MuiInputLabel-root": { color: "#94a3b8" },
                          "& fieldset": { borderColor: "rgba(148,163,184,0.24)" },
                        }}
                      />

                      <Button
                        type="submit"
                        variant="contained"
                        size="large"
                        disabled={registering}
                        sx={{
                          borderRadius: "16px",
                          py: 1.3,
                          textTransform: "none",
                          fontWeight: 800,
                        }}
                      >
                        {registering ? "Connecting..." : "Connect device"}
                      </Button>
                    </Stack>
                  </Box>
                </CardContent>
              </Card>
            ) : selectedStream === null ? (
              <Card
                sx={{
                  borderRadius: "28px",
                  background: "rgba(15,23,42,0.82)",
                }}
              >
                <CardContent sx={{ p: 3 }}>
                  <Stack spacing={2.2}>
                    <Box>
                      <Typography
                        variant="h6"
                        sx={{ color: "#fff", mb: 0.5, fontWeight: 800 }}
                      >
                        Select a stream
                      </Typography>
                      <Typography variant="body2" sx={{ color: "#94a3b8" }}>
                        Choose which monitor stream you want to view.
                      </Typography>
                    </Box>

                    <StreamOptionCard
                      title="Monitor 1"
                      subtitle="Open the first live monitor feed."
                      onClick={() => {
                        setSelectedStream(0);
                        setStreamReady(false);
                        setRefreshTick(Date.now());
                      }}
                    />

                    <StreamOptionCard
                      title="Monitor 2"
                      subtitle="Open the second live monitor feed."
                      onClick={() => {
                        setSelectedStream(1);
                        setStreamReady(false);
                        setRefreshTick(Date.now());
                      }}
                    />

                    <StreamOptionCard
                      title="Both monitors"
                      subtitle="View both live feeds side by side."
                      onClick={() => {
                        setSelectedStream("both");
                        setStreamReady(false);
                        setRefreshTick(Date.now());
                      }}
                    />
                  </Stack>
                </CardContent>
              </Card>
            ) : (
              <Card
                sx={{
                  borderRadius: "28px",
                  background: "rgba(15,23,42,0.82)",
                  overflow: "hidden",
                }}
              >
                <CardContent sx={{ p: 2 }}>
                  <Stack spacing={2}>
                    <Stack
                      direction="row"
                      justifyContent="space-between"
                      alignItems="center"
                      flexWrap="wrap"
                      gap={1}
                    >
                      <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                        <Chip
                          label={
                            selectedStream === "both"
                              ? "Viewing Both Monitors"
                              : `Viewing Monitor ${selectedStream + 1}`
                          }
                          sx={{
                            background: "rgba(37,99,235,0.16)",
                            color: "#93c5fd",
                            fontWeight: 700,
                          }}
                        />
                        <Chip
                          label={streamReady ? "Live" : "Waiting connection"}
                          sx={{
                            background: streamReady
                              ? "rgba(34,197,94,0.16)"
                              : "rgba(251,191,36,0.16)",
                            color: streamReady ? "#86efac" : "#fde68a",
                            fontWeight: 700,
                          }}
                        />
                      </Stack>

                      <Stack direction="row" spacing={1}>
                        <Button
                          variant="outlined"
                          startIcon={<ArrowBack />}
                          onClick={() => {
                            setSelectedStream(null);
                            setStreamReady(false);
                          }}
                          sx={{
                            borderColor: "rgba(148,163,184,0.26)",
                            color: "#cbd5e1",
                          }}
                        >
                          Change
                        </Button>

                        <Button
                          variant="contained"
                          startIcon={<OpenInFull />}
                          onClick={goFullscreen}
                        >
                          Fullscreen
                        </Button>
                      </Stack>
                    </Stack>

                    <Box
                      sx={{
                        position: "relative",
                        width: "100%",
                        minHeight: "70vh",
                        borderRadius: "22px",
                        overflow: "hidden",
                        background: "#000",
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                      }}
                    >
                      {selectedStream === "both" ? (
                        <Box
                          sx={{
                            width: "100%",
                            height: "100%",
                            minHeight: "70vh",
                            display: "grid",
                            gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr" },
                            gap: 1,
                            p: 1,
                            background: "#000",
                          }}
                        >
                          {feedUrls.map((url, index) => (
                            <Box
                              key={url}
                              sx={{
                                position: "relative",
                                minHeight: { xs: "34vh", sm: "70vh" },
                                borderRadius: "16px",
                                overflow: "hidden",
                                background: "#000",
                                border: "1px solid rgba(148,163,184,0.18)",
                              }}
                            >
                              <img
                                src={withStreamRefreshToken(url, `${refreshTick}-${index}`)}
                                alt={`Monitor ${index + 1}`}
                                onLoad={handleImageLoad}
                                onError={handleImageError}
                                style={{
                                  width: "100%",
                                  height: "100%",
                                  minHeight: "inherit",
                                  objectFit: "contain",
                                  display: "block",
                                  background: "#000",
                                }}
                              />
                              <Chip
                                label={`Monitor ${index + 1}`}
                                sx={{
                                  position: "absolute",
                                  top: 10,
                                  left: 10,
                                  background: "rgba(2,6,23,0.68)",
                                  color: "#fff",
                                  fontWeight: 800,
                                }}
                              />
                            </Box>
                          ))}
                        </Box>
                      ) : feedUrl ? (
                        <img
                          src={withStreamRefreshToken(feedUrl, refreshTick)}
                          alt={`Monitor ${selectedStream + 1}`}
                          onLoad={handleImageLoad}
                          onError={handleImageError}
                          style={{
                            width: "100%",
                            height: "100%",
                            minHeight: "70vh",
                            objectFit: "contain",
                            display: "block",
                            background: "#000",
                          }}
                        />
                      ) : null}

                      {(!streamReady || registering) && (
                        <Box
                          sx={{
                            position: "absolute",
                            inset: 0,
                            background: "rgba(2,6,23,0.60)",
                            display: "flex",
                            alignItems: "center",
                            justifyContent: "center",
                            px: 3,
                          }}
                        >
                          <Stack spacing={2} alignItems="center">
                            <CircularProgress />
                            <Typography
                              variant="h6"
                              sx={{ color: "#fff", textAlign: "center" }}
                            >
                              {registering
                                ? "Connecting device..."
                                : "Waiting for connection..."}
                            </Typography>
                          </Stack>
                        </Box>
                      )}

                      <Box
                        sx={{
                          position: "absolute",
                          top: 12,
                          left: 12,
                          right: 12,
                          display: "flex",
                          justifyContent: "space-between",
                          gap: 1,
                          flexWrap: "wrap",
                          pointerEvents: "none",
                        }}
                      >
                        <Chip
                          label={deviceName.trim() || "Connected Device"}
                          sx={{
                            background: "rgba(2,6,23,0.62)",
                            color: "#fff",
                          }}
                        />

                        <Chip
                          label={streamReady ? "Live Stream" : "Standby"}
                          sx={{
                            background: "rgba(2,6,23,0.62)",
                            color: streamReady ? "#86efac" : "#fde68a",
                          }}
                        />
                      </Box>
                    </Box>
                  </Stack>
                </CardContent>
              </Card>
            )}
          </Stack>
        </Box>
      </Box>
    </ThemeProvider>
  );
}
