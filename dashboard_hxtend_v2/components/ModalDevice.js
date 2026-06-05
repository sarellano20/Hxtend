import React from "react";
import {
  Close,
  HelpOutline,
  BatteryFull,
  AccessTime,
  Devices,
} from "@mui/icons-material";
import {
  Box,
  Button,
  CircularProgress,
  Grid,
  Modal,
  Typography,
  Card,
  CardContent,
  Divider,
  Chip,
  useMediaQuery,
} from "@mui/material";
import { Stack } from "@mui/system";
import Image from "next/image";
import { ButtonModal, ButtonStepp } from "./ButtonModal";
import { QRCodeSVG } from "qrcode.react";
import toast from "react-hot-toast";
import { buildBrowserHttpUrl } from "../utils/network";

export const ModalDevice = (data) => {
  const normalizedDevice = String(data.device || "").toLowerCase().trim();

  const isXreal =
    normalizedDevice === "xreal" ||
    normalizedDevice === "hxtend" ||
    normalizedDevice === "glasses" ||
    normalizedDevice === "xreal devices";

  const isMobile = useMediaQuery("(max-width:600px)");
  const isTablet = useMediaQuery("(max-width:900px)");

  const style = {
    position: "absolute",
    top: "50%",
    left: "50%",
    transform: "translate(-50%, -50%)",
    width: {
      xs: "calc(100vw - 20px)",
      sm: "calc(100vw - 40px)",
      md: 760,
    },
    maxWidth: "760px",
    minHeight: {
      xs: "auto",
      md: 680,
    },
    maxHeight: {
      xs: "90vh",
      sm: "88vh",
      md: "85vh",
    },
    overflowY: "auto",
    background: "white",
    borderRadius: {
      xs: "18px",
      sm: "20px",
    },
    boxShadow: 24,
    p: {
      xs: 2,
      sm: 3,
      md: 4,
    },
    outline: "none",
  };

  const [title, setTitle] = React.useState(data.title || "Add Device");
  const [loading, setLoading] = React.useState(false);
  const [qrInfo, setQrInfo] = React.useState(null);

  const xrealDevices = Array.isArray(data.xrealDevices) ? data.xrealDevices : [];
  const initialCountRef = React.useRef(0);
  const connectedDetectedRef = React.useRef(false);

  const formatConnectedTime = (seconds) => {
    const total = Number(seconds || 0);
    const h = Math.floor(total / 3600);
    const m = Math.floor((total % 3600) / 60);
    const s = total % 60;

    return `${String(h).padStart(2, "0")}:${String(m).padStart(
      2,
      "0"
    )}:${String(s).padStart(2, "0")}`;
  };

  React.useEffect(() => {
    if (data.edit) {
      setTitle("Connected device");
      return;
    }

    if (isXreal) {
      setTitle("Add XREAL Device");
    } else {
      setTitle(data.title || "Add Device");
    }
  }, [data.edit, data.device, data.title, isXreal]);

  React.useEffect(() => {
    if (!data.openModal || isXreal || data.edit) return;

    connectedDetectedRef.current = false;

    const loadInitialCount = async () => {
      try {
        const res = await fetch("/api/devices", { cache: "no-store" });
        const list = await res.json();
        initialCountRef.current = Array.isArray(list)
          ? list.filter((item) => item.devicetype !== "holo" && Number(item.status) === 1).length
          : 0;
      } catch (error) {
        console.log("initial devices count error:", error);
        initialCountRef.current = 0;
      }
    };

    loadInitialCount();
  }, [data.openModal, isXreal, data.edit]);

  React.useEffect(() => {
    if (!data.openModal || isXreal || data.edit) return;

    const interval = setInterval(async () => {
      try {
        const res = await fetch("/api/devices", { cache: "no-store" });
        const list = await res.json();
        const count = Array.isArray(list)
          ? list.filter((item) => item.devicetype !== "holo" && Number(item.status) === 1).length
          : 0;

        if (!connectedDetectedRef.current && count > initialCountRef.current) {
          connectedDetectedRef.current = true;
          setLoading(true);

          setTimeout(() => {
            setLoading(false);
            toast.success("Device connected successfully");
            data.handleCloseModal();
          }, 700);
        }
      } catch (error) {
        console.log("modal polling devices error:", error);
      }
    }, 1000);

    return () => clearInterval(interval);
  }, [data.openModal, isXreal, data.edit, data]);

  React.useEffect(() => {
    if (!data.openModal || isXreal || data.edit) return;

    let alive = true;

    const loadNetworkInfo = async () => {
      try {
        const res = await fetch("/api/network-info?port=3000&path=/mobile-stream", {
          cache: "no-store",
        });
        const json = await res.json();
        if (alive && res.ok && json?.mobileStreamUrl) {
          setQrInfo(json);
        }
      } catch (error) {
        console.log("network info error:", error);
      }
    };

    loadNetworkInfo();

    return () => {
      alive = false;
    };
  }, [data.openModal, isXreal, data.edit]);

  const renderSingleXrealCard = (device, index) => {
    const connected = !!device.connected || Number(device.status) === 1;
    const deviceName =
      device.name || device.deviceName || `HXTEND Glasses ${index + 1}`;
    const battery = Number(device.battery ?? 0);
    const connectedSeconds = Number(device.connectedSeconds ?? 0);

    return (
      <Card
        key={device.id || device.socketId || index}
        sx={{
          mt: 2,
          borderRadius: "18px",
          boxShadow: "0 10px 30px rgba(0,0,0,0.08)",
          border: "1px solid #eaeaea",
          overflow: "hidden",
        }}
      >
        <CardContent sx={{ p: { xs: 2, sm: 3 } }}>
          <Stack
            direction={{ xs: "column", sm: "row" }}
            spacing={{ xs: 2, sm: 3 }}
            alignItems={{ xs: "center", sm: "center" }}
          >
            <Box
              sx={{
                width: { xs: 90, sm: 110 },
                height: { xs: 90, sm: 110 },
                borderRadius: "18px",
                background: "linear-gradient(135deg, #f5f7ff 0%, #eef3ff 100%)",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                border: "1px solid #dfe7ff",
                flexShrink: 0,
              }}
            >
              <Image src="/xreal.png" width={isMobile ? 64 : 80} height={isMobile ? 64 : 80} alt="xreal" />
            </Box>

            <Stack spacing={1} sx={{ flex: 1, width: "100%" }}>
              <Stack
                direction={{ xs: "column", sm: "row" }}
                justifyContent="space-between"
                alignItems={{ xs: "flex-start", sm: "center" }}
                spacing={1}
              >
                <Typography
                  variant="h5"
                  sx={{
                    color: "#111",
                    fontWeight: 700,
                    fontSize: { xs: "1.1rem", sm: "1.5rem" },
                    wordBreak: "break-word",
                  }}
                >
                  {deviceName}
                </Typography>

                <Chip
                  label={connected ? "Connected" : "Disconnected"}
                  size="small"
                  sx={{
                    background: connected
                      ? "rgba(34,197,94,0.12)"
                      : "rgba(148,163,184,0.15)",
                    color: connected ? "#16a34a" : "#64748b",
                    fontWeight: 700,
                  }}
                />
              </Stack>

              <Typography
                variant="body1"
                sx={{
                  color: "#666",
                  fontSize: { xs: "0.92rem", sm: "1rem" },
                }}
              >
                {connected
                  ? "The glasses are connected automatically and available in the dashboard."
                  : "The device is currently disconnected."}
              </Typography>

              <Divider sx={{ my: 1 }} />

              <Grid container spacing={2}>
                <Grid item xs={12} sm={6} md={4}>
                  <Stack direction="row" spacing={1} alignItems="center">
                    <Devices sx={{ color: "#4f46e5" }} />
                    <Box>
                      <Typography sx={{ fontSize: 13, color: "#777" }}>
                        Device name
                      </Typography>
                      <Typography
                        sx={{
                          fontWeight: 700,
                          color: "#111",
                          wordBreak: "break-word",
                        }}
                      >
                        {deviceName}
                      </Typography>
                    </Box>
                  </Stack>
                </Grid>

                <Grid item xs={12} sm={6} md={4}>
                  <Stack direction="row" spacing={1} alignItems="center">
                    <BatteryFull sx={{ color: "#16a34a" }} />
                    <Box>
                      <Typography sx={{ fontSize: 13, color: "#777" }}>
                        Battery
                      </Typography>
                      <Typography sx={{ fontWeight: 700, color: "#111" }}>
                        {battery}%
                      </Typography>
                    </Box>
                  </Stack>
                </Grid>

                <Grid item xs={12} sm={12} md={4}>
                  <Stack direction="row" spacing={1} alignItems="center">
                    <AccessTime sx={{ color: "#f59e0b" }} />
                    <Box>
                      <Typography sx={{ fontSize: 13, color: "#777" }}>
                        Connected time
                      </Typography>
                      <Typography sx={{ fontWeight: 700, color: "#111" }}>
                        {formatConnectedTime(connectedSeconds)}
                      </Typography>
                    </Box>
                  </Stack>
                </Grid>
              </Grid>
            </Stack>
          </Stack>
        </CardContent>
      </Card>
    );
  };

  const renderXrealSection = () => {
    const connectedDevices = xrealDevices.filter(
      (device) => !!device.connected || Number(device.status) === 1
    );

    if (connectedDevices.length === 0) {
      return (
        <Card
          sx={{
            mt: 2,
            borderRadius: "18px",
            boxShadow: "0 10px 30px rgba(0,0,0,0.08)",
            border: "1px solid #eaeaea",
            overflow: "hidden",
          }}
        >
          <CardContent sx={{ p: { xs: 2, sm: 3 } }}>
            <Stack
              direction={{ xs: "column", sm: "row" }}
              spacing={{ xs: 2, sm: 3 }}
              alignItems={{ xs: "center", sm: "center" }}
              textAlign={{ xs: "center", sm: "left" }}
            >
              <Box
                sx={{
                  width: { xs: 90, sm: 110 },
                  height: { xs: 90, sm: 110 },
                  borderRadius: "18px",
                  background: "linear-gradient(135deg, #f5f7ff 0%, #eef3ff 100%)",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  border: "1px solid #dfe7ff",
                  flexShrink: 0,
                }}
              >
                <Image src="/xreal.png" width={isMobile ? 64 : 80} height={isMobile ? 64 : 80} alt="xreal" />
              </Box>

              <Stack spacing={1} sx={{ flex: 1, width: "100%" }}>
                <Typography
                  variant="h5"
                  sx={{
                    color: "#111",
                    fontWeight: 700,
                    fontSize: { xs: "1.1rem", sm: "1.5rem" },
                  }}
                >
                  XREAL devices
                </Typography>

                <Typography
                  variant="body1"
                  sx={{
                    color: "#666",
                    fontSize: { xs: "0.92rem", sm: "1rem" },
                  }}
                >
                  Waiting for automatic connection with HXTEND glasses...
                </Typography>

                <Box sx={{ py: 2 }}>
                  <CircularProgress size={28} />
                </Box>
              </Stack>
            </Stack>
          </CardContent>
        </Card>
      );
    }

    return (
      <Stack spacing={2} sx={{ mt: 1 }}>
        {connectedDevices.map((device, index) =>
          renderSingleXrealCard(device, index)
        )}
      </Stack>
    );
  };

  const renderOtherDevicesSection = () => {
    const qrValue = qrInfo?.mobileStreamUrl || buildBrowserHttpUrl(3000, "/mobile-stream");
    const qrHost = qrInfo?.host || "";

    return (
      <Grid item xs={12}>
        <Stack spacing={2}>
          <Stack
            direction={{ xs: "column", sm: "row" }}
            justifyContent="center"
            alignItems="center"
            spacing={{ xs: 1.2, sm: 2 }}
            sx={{ mt: 1 }}
          >
            <Image
              src="/devices.svg"
              width={isMobile ? 84 : 120}
              height={isMobile ? 84 : 120}
              alt="device"
            />
            <Image
              src="/link.svg"
              width={isMobile ? 38 : 50}
              height={isMobile ? 38 : 50}
              alt="link"
            />
            <Image
              src="/pc.svg"
              width={isMobile ? 84 : 120}
              height={isMobile ? 84 : 120}
              alt="pc"
            />
          </Stack>

          <Grid container spacing={2} alignItems="center">
            <Grid item xs={12} md={6}>
              <Typography
                component="p"
                color="black"
                sx={{
                  fontWeight: 700,
                  fontSize: { xs: "0.98rem", sm: "1rem" },
                }}
              >
                Follow these steps to connect a device:
              </Typography>

              <Typography
                component="p"
                color="black"
                sx={{
                  mt: 1.2,
                  mb: 1,
                  display: "flex",
                  alignItems: "center",
                  gap: 1,
                  fontSize: { xs: "0.92rem", sm: "1rem" },
                }}
              >
                <ButtonStepp
                  onClick={() => {}}
                  icon={() => (
                    <p style={{ width: 20, fontWeight: "bold", fontSize: 20, margin: 0 }}>
                      1
                    </p>
                  )}
                />
                Scan the QR code.
              </Typography>

              <Typography
                component="p"
                color="black"
                sx={{
                  mt: 1,
                  mb: 1,
                  display: "flex",
                  alignItems: "center",
                  gap: 1,
                  fontSize: { xs: "0.92rem", sm: "1rem" },
                }}
              >
                <ButtonStepp
                  onClick={() => {}}
                  icon={() => (
                    <p style={{ width: 20, fontWeight: "bold", fontSize: 20, margin: 0 }}>
                      2
                    </p>
                  )}
                />
                Enter your name on the phone or tablet.
              </Typography>

              <Typography
                component="p"
                color="black"
                sx={{
                  mt: 1,
                  mb: 1,
                  display: "flex",
                  alignItems: "center",
                  gap: 1,
                  fontSize: { xs: "0.92rem", sm: "1rem" },
                }}
              >
                <ButtonStepp
                  onClick={() => {}}
                  icon={() => (
                    <p style={{ width: 20, fontWeight: "bold", fontSize: 20, margin: 0 }}>
                      3
                    </p>
                  )}
                />
                Open Monitor 1 or Monitor 2 from the mobile viewer.
              </Typography>
            </Grid>

            <Grid item xs={12} md={6} textAlign="center">
              <Box
                sx={{
                  display: "inline-flex",
                  p: 1.5,
                  borderRadius: "18px",
                  background: "#fff",
                  border: "1px solid #e5e7eb",
                  boxShadow: "0 8px 25px rgba(0,0,0,0.05)",
                }}
              >
                <QRCodeSVG value={qrValue} size={isMobile ? 180 : isTablet ? 210 : 230} />
              </Box>

              <Typography
                component="p"
                color="black"
                sx={{
                  mt: 1.5,
                  fontSize: { xs: "0.92rem", sm: "1rem" },
                }}
              >
                Scan this QR code from a phone or tablet on the same network.
              </Typography>

              <Chip
                label={qrHost ? `LAN host: ${qrHost}` : "Detecting LAN host..."}
                size="small"
                sx={{
                  mt: 1,
                  background: "rgba(14,165,233,0.12)",
                  color: "#0369a1",
                  fontWeight: 700,
                }}
              />

              <Typography
                component="p"
                color="text.secondary"
                sx={{
                  mt: 1,
                  fontSize: 13,
                  wordBreak: "break-all",
                  px: { xs: 1, sm: 2 },
                }}
              >
                {qrValue}
              </Typography>

              <Typography
                component="p"
                color="text.secondary"
                sx={{
                  mt: 1,
                  fontSize: 12.5,
                  px: { xs: 1, sm: 2 },
                }}
              >
                If the page does not open, connect the device to the same Wi-Fi or
                wired network as this dashboard and scan again.
              </Typography>

              <Button
                onClick={() => {
                  window.open("https://mdconsgroup.com/", "_blank")?.focus();
                }}
                sx={{
                  mt: 1,
                  textTransform: "none",
                  textAlign: "center",
                }}
              >
                <HelpOutline sx={{ mr: 1 }} />
                Having problems connecting your device?
              </Button>
            </Grid>
          </Grid>

          <Card
            sx={{
              mt: 2,
              borderRadius: "18px",
              boxShadow: "0 10px 30px rgba(0,0,0,0.05)",
              border: "1px solid #eaeaea",
            }}
          >
            <CardContent sx={{ p: { xs: 2, sm: 2.5 } }}>
              <Stack
                direction={{ xs: "column", sm: "row" }}
                spacing={2}
                alignItems={{ xs: "flex-start", sm: "center" }}
              >
                <CircularProgress size={24} />
                <Typography
                  sx={{
                    color: "#444",
                    fontWeight: 600,
                    fontSize: { xs: "0.92rem", sm: "1rem" },
                  }}
                >
                  Waiting for a mobile device or computer to scan the QR code...
                </Typography>
              </Stack>
            </CardContent>
          </Card>
        </Stack>
      </Grid>
    );
  };

  const body = () => {
    if (isXreal) {
      return (
        <Grid item xs={12}>
          {renderXrealSection()}
        </Grid>
      );
    }

    return renderOtherDevicesSection();
  };

  return (
    <Modal
      open={data.openModal}
      onClose={data.handleCloseModal}
      aria-labelledby="modal-modal-title"
      aria-describedby="modal-modal-description"
    >
      <Box sx={style}>
        <Grid container spacing={0}>
          <Grid item xs={12}>
            <Stack
              direction="row"
              alignItems="center"
              justifyContent="space-between"
              sx={{ mb: 1 }}
            >
              <Box sx={{ width: 40 }} />

              <Typography
                component="h1"
                color="#000"
                variant="h5"
                sx={{
                  textAlign: "center",
                  fontWeight: 700,
                  fontSize: { xs: "1.1rem", sm: "1.4rem" },
                  px: 1,
                }}
              >
                {title}
              </Typography>

              <ButtonModal
                onClick={data.handleCloseModal}
                icon={() => <Close fontSize="small" />}
              />
            </Stack>
          </Grid>

          {loading ? (
            <Grid item xs={12} sx={{ py: { xs: 6, sm: 10 }, textAlign: "center" }}>
              <CircularProgress />
            </Grid>
          ) : (
            body()
          )}
        </Grid>
      </Box>
    </Modal>
  );
};
