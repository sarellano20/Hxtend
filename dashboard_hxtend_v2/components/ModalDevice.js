import React from "react";
import mobileStyles from "./MobileDashboard.module.css";
import AccessTime from "@mui/icons-material/AccessTime";
import BatteryFull from "@mui/icons-material/BatteryFull";
import Close from "@mui/icons-material/Close";
import ContentCopy from "@mui/icons-material/ContentCopy";
import DashboardCustomize from "@mui/icons-material/DashboardCustomize";
import Devices from "@mui/icons-material/Devices";
import Bolt from "@mui/icons-material/Bolt";
import CenterFocusStrong from "@mui/icons-material/CenterFocusStrong";
import CloseFullscreen from "@mui/icons-material/CloseFullscreen";
import FiberManualRecord from "@mui/icons-material/FiberManualRecord";
import KeyboardArrowDown from "@mui/icons-material/KeyboardArrowDown";
import KeyboardArrowLeft from "@mui/icons-material/KeyboardArrowLeft";
import KeyboardArrowRight from "@mui/icons-material/KeyboardArrowRight";
import KeyboardArrowUp from "@mui/icons-material/KeyboardArrowUp";
import OpenInFull from "@mui/icons-material/OpenInFull";
import OpenInNew from "@mui/icons-material/OpenInNew";
import PowerSettingsNew from "@mui/icons-material/PowerSettingsNew";
import RestartAlt from "@mui/icons-material/RestartAlt";
import Settings from "@mui/icons-material/Settings";
import Smartphone from "@mui/icons-material/Smartphone";
import StopCircle from "@mui/icons-material/StopCircle";
import Tune from "@mui/icons-material/Tune";
import Videocam from "@mui/icons-material/Videocam";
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
import { ButtonModal } from "./ButtonModal";
import { QRCodeSVG } from "qrcode.react";
import toast from "react-hot-toast";
import { buildBrowserHttpUrl } from "../utils/network";

const SCENE_CONTROL_URL = "/api/hxtend/scene-control";

const MONITOR_IDS = Array.from({ length: 10 }, (_, index) => index + 1);
const SIZE_COMMANDS = [43, 50, 60, 70, 80, 90, 120, 150];
const RUNTIME_SCENE_COMMANDS = new Set([
  "scale_grow",
  "scale_shrink",
  "layout_1",
  "layout_2",
  "move_left",
  "move_right",
  "move_up",
  "move_down",
  "move_forward",
  "move_backward",
  "dashboard_move_monitor",
  "dashboard_set_monitor_size",
  "dashboard_reset_monitor",
  "dashboard_reset_monitors",
  "reset_all",
  "recenter_objects",
  "swap_monitors",
  "show_aitrol",
  "close_aitrol",
  "stop_follow_me_all_monitors",
]);

const SHOW_XREAL_DEVICE_COMMANDS = true;

function getSceneCommandKey(command) {
  return [
    command?.action || "",
    command?.target || "",
    command?.payload?.targetMonitorId || "",
  ].join(":");
}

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
      md: isXreal ? 980 : 760,
    },
    maxWidth: isXreal ? "980px" : "760px",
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
    background: "#ffffff",
    border: "1px solid rgba(148,163,184,0.18)",
    borderRadius: {
      xs: "18px",
      sm: "20px",
    },
    boxShadow: "0 28px 80px rgba(15,23,42,0.24)",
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
  const [commandLoading, setCommandLoading] = React.useState("");
  const [commandMessage, setCommandMessage] = React.useState("");
  const [commandError, setCommandError] = React.useState("");

  const xrealDevices = Array.isArray(data.xrealDevices) ? data.xrealDevices : [];
  const normalizeIdentity = React.useCallback((value) =>
    String(value || "")
      .trim()
      .toLowerCase()
      .replace(/^unity-xreal-/, "")
      .replace(/^xreal-/, ""), []);
  const getXrealDeviceId = React.useCallback((device, fallbackIndex = 0) => {
    if (!device || typeof device !== "object") return `xreal-${fallbackIndex + 1}`;

    return String(
      device.deviceId ||
        device.serialNumber ||
        device.macAddress ||
        device.udid ||
        device.socketId ||
        device.id ||
        `xreal-${fallbackIndex + 1}`
    ).trim();
  }, []);
  const getXrealDeviceName = React.useCallback((device, fallbackIndex = 0) => {
    return String(
      device?.deviceName ||
        device?.name ||
        `HXTEND Glasses ${fallbackIndex + 1}`
    ).trim();
  }, []);
  const connectedXrealDevices = React.useMemo(
    () => {
      const unique = [];

      xrealDevices.forEach((device) => {
        if (!device || typeof device !== "object") return;

        const keys = [
          device.socketId,
          device.deviceId,
          device.id,
          device.serialNumber,
          device.macAddress,
          device.udid,
        ].map(normalizeIdentity).filter(Boolean);
        const name = getXrealDeviceName(device).toLowerCase();
        const matchIndex = unique.findIndex((entry) =>
          keys.some((key) => entry.keys.includes(key)) ||
          (name && name === entry.name)
        );

        if (matchIndex >= 0) {
          unique[matchIndex] = {
            device: { ...unique[matchIndex].device, ...device },
            keys: [...new Set([...unique[matchIndex].keys, ...keys])],
            name: name || unique[matchIndex].name,
          };
        } else if (!!device?.connected || Number(device?.status) === 1) {
          unique.push({ device, keys, name });
        }
      });

      return unique
        .map((entry) => entry.device)
        .filter((device) => !!device?.connected || Number(device?.status) === 1);
    },
    [getXrealDeviceName, normalizeIdentity, xrealDevices]
  );
  const [selectedXrealDeviceId, setSelectedXrealDeviceId] = React.useState("");
  const selectedXrealDevice = React.useMemo(
    () =>
      connectedXrealDevices.find(
        (device, index) =>
          getXrealDeviceId(device, index) === selectedXrealDeviceId
      ) || connectedXrealDevices[0] || null,
    [connectedXrealDevices, getXrealDeviceId, selectedXrealDeviceId]
  );
  const monitorLabels = data.monitorLabels || {};
  const getMonitorLabel = React.useCallback(
    (monitor) => {
      const monitorId = `monitor-${monitor}`;
      return monitorLabels[monitorId] || `M${monitor}`;
    },
    [monitorLabels]
  );
  const initialCountRef = React.useRef(0);
  const connectedDetectedRef = React.useRef(false);

  React.useEffect(() => {
    if (!isXreal) return;

    const selectedStillConnected = connectedXrealDevices.some(
      (device, index) =>
        getXrealDeviceId(device, index) === selectedXrealDeviceId
    );
    if (!selectedStillConnected) {
      setSelectedXrealDeviceId(
        connectedXrealDevices.length > 0
          ? getXrealDeviceId(connectedXrealDevices[0], 0)
          : ""
      );
    }
  }, [
    connectedXrealDevices,
    getXrealDeviceId,
    isXreal,
    selectedXrealDeviceId,
  ]);

  // The dashboard opens the modal from a specific device card. Seed the
  // target from that card so pressing a command never falls back to the first
  // connected Beam Pro when several devices are online.
  React.useEffect(() => {
    if (!isXreal || !data.openModal) return;

    const requestedId = String(data.id || "").trim();
    if (requestedId) {
      const requestedIndex = connectedXrealDevices.findIndex(
        (device, index) => getXrealDeviceId(device, index) === requestedId
      );
      if (requestedIndex >= 0) {
        setSelectedXrealDeviceId(
          getXrealDeviceId(connectedXrealDevices[requestedIndex], requestedIndex)
        );
        return;
      }
    }

    if (connectedXrealDevices.length > 0) {
      setSelectedXrealDeviceId(getXrealDeviceId(connectedXrealDevices[0], 0));
    }
  }, [
    connectedXrealDevices,
    data.id,
    data.openModal,
    getXrealDeviceId,
    isXreal,
  ]);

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

  const xrealCommandGroups = React.useMemo(
    () => [
      {
        title: "XREAL Device",
        columns: { xs: "1fr 1fr", sm: "repeat(4, 1fr)" },
        commands: [
          { label: "Stream", action: "stream_toggle", target: "scene", icon: Videocam, primary: true },
          { label: "Record", action: "record_start", target: "xreal", icon: FiberManualRecord },
          { label: "Stop Record", action: "record_stop", target: "xreal", icon: StopCircle },
        ],
      },
      {
        title: "Scene Reset",
        columns: { xs: "1fr 1fr", sm: "repeat(4, 1fr)" },
        commands: [
          ...MONITOR_IDS.map((monitor) => ({
            label: `Show ${getMonitorLabel(monitor)}`,
            action: `monitor_${monitor}`,
            target: "scene",
            icon: Devices,
          })),
          { label: "Reset Front", action: "dashboard_reset_monitors", target: "scene", icon: RestartAlt, primary: true },
          { label: "Settings", action: "settings", target: "scene", icon: Settings },
        ],
      },
      {
        title: "Layout + Follow",
        columns: { xs: "1fr 1fr", sm: "repeat(4, 1fr)" },
        commands: [
          { label: "Layout 1", action: "layout_1", target: "layout", icon: DashboardCustomize },
          { label: "Layout 2", action: "layout_2", target: "layout", icon: DashboardCustomize },
          ...MONITOR_IDS.map((monitor) => ({
            label: `Follow ${getMonitorLabel(monitor)}`,
            action: "follow_me",
            target: `monitor-${monitor}`,
            icon: CenterFocusStrong,
            primary: monitor <= 2,
          })),
          { label: "Follow Both", action: "follow_me_all_monitors", target: "both", icon: CenterFocusStrong, primary: true },
          { label: "Stop Follow", action: "stop_follow_me_all_monitors", target: "both", icon: StopCircle, danger: true },
        ],
      },
      ...MONITOR_IDS.map((monitor) => ({
        title: `${getMonitorLabel(monitor)} Controls`,
        columns: { xs: "repeat(3, 1fr)", sm: "repeat(6, 1fr)" },
        commands: [
          { label: "Left", action: "move_left", target: `monitor-${monitor}`, icon: KeyboardArrowLeft },
          { label: "Right", action: "move_right", target: `monitor-${monitor}`, icon: KeyboardArrowRight },
          { label: "Up", action: "move_up", target: `monitor-${monitor}`, icon: KeyboardArrowUp },
          { label: "Down", action: "move_down", target: `monitor-${monitor}`, icon: KeyboardArrowDown },
          { label: "Closer", action: "move_forward", target: `monitor-${monitor}`, icon: OpenInFull, primary: true },
          { label: "Farther", action: "move_backward", target: `monitor-${monitor}`, icon: CloseFullscreen },
          { label: "Bigger", action: "scale_grow", target: `monitor-${monitor}`, icon: OpenInFull, primary: true },
          { label: "Smaller", action: "scale_shrink", target: `monitor-${monitor}`, icon: CloseFullscreen },
          { label: `Reset ${getMonitorLabel(monitor)}`, action: "dashboard_reset_monitor", target: `monitor-${monitor}`, icon: RestartAlt },
        ],
      })),
      ...MONITOR_IDS.map((monitor) => ({
        title: `${getMonitorLabel(monitor)} Size`,
        columns: { xs: "repeat(4, 1fr)", sm: "repeat(8, 1fr)" },
        commands: SIZE_COMMANDS.map((size) => ({
          label: `${size}"`,
          action: "dashboard_set_monitor_size",
          target: `monitor-${monitor}`,
          payload: { inches: size },
          icon: OpenInFull,
          primary: size === 43,
        })),
      })),
      {
        title: "Swap",
        columns: { xs: "repeat(2, 1fr)", sm: "repeat(4, 1fr)" },
        commands: MONITOR_IDS.flatMap((firstMonitor, firstIndex) =>
          MONITOR_IDS.slice(firstIndex + 1).map((secondMonitor) => ({
            label: `${getMonitorLabel(firstMonitor)} <> ${getMonitorLabel(secondMonitor)}`,
            action: "swap_monitors",
            target: `monitor-${firstMonitor}`,
            payload: {
              firstMonitor,
              secondMonitor,
              targetMonitorId: `monitor-${secondMonitor}`,
            },
            icon: DashboardCustomize,
          }))
        ),
      },
      {
        title: "Panels",
        columns: { xs: "1fr 1fr", sm: "repeat(4, 1fr)" },
        commands: [
          { label: "Show Aitrol", action: "show_aitrol", target: "scene", icon: OpenInFull, primary: true },
          { label: "Close Aitrol", action: "close_aitrol", target: "scene", icon: CloseFullscreen },
          { label: "Show Control", action: "show_control_panel", target: "scene", icon: OpenInFull, primary: true },
          { label: "Hide Control", action: "hide_control_panel", target: "scene", icon: CloseFullscreen },
          { label: "Voice Cmds", action: "show_voice_commands", target: "scene", icon: OpenInFull, primary: true },
          { label: "Hide Cmds", action: "close_voice_commands", target: "scene", icon: CloseFullscreen },
        ],
      },
      {
        title: "Processor",
        columns: { xs: "1fr 1fr", sm: "repeat(4, 1fr)" },
        commands: [
          { label: "Power On", action: "processor_power_on", target: "processor", icon: PowerSettingsNew, primary: true },
          { label: "Power Off", action: "processor_power_off", target: "processor", icon: PowerSettingsNew, danger: true },
          { label: "Flash", action: "processor_flash", target: "processor", icon: Bolt, primary: true },
          { label: "+ Flash", action: "processor_more_flash", target: "processor", icon: Bolt, primary: true },
          { label: "- Flash", action: "processor_less_flash", target: "processor", icon: Bolt },
          { label: "White Bal.", action: "processor_white_balance", target: "processor", icon: Tune },
          { label: "Frame", action: "processor_border_type", target: "processor", icon: DashboardCustomize },
          { label: "Zoom", action: "processor_zoom", target: "processor", icon: OpenInFull },
        ],
      },
      {
        title: "Reset",
        columns: { xs: "1fr", sm: "1fr 1fr" },
        commands: [
          { label: "Reset Front", action: "dashboard_reset_monitors", target: "scene", icon: RestartAlt, primary: true },
          { label: "Stop All", action: "stop", target: "xreal", icon: StopCircle, danger: true },
        ],
      },
    ],
    [getMonitorLabel]
  );

  const waitForSceneControlAck = React.useCallback(async (seq, timeoutMs = 9500) => {
    const ackSeq = Number(seq || 0);
    if (!ackSeq) return false;

    const deadline = Date.now() + timeoutMs;
    while (Date.now() < deadline) {
      try {
        const response = await fetch(
          `${SCENE_CONTROL_URL}?ackSeq=${encodeURIComponent(ackSeq)}`,
          { cache: "no-store" }
        );
        const data = await response.json();
        if (data?.acknowledged) return true;
      } catch {
        // The next short poll keeps transient dashboard disconnects harmless.
      }

      await new Promise((resolve) => window.setTimeout(resolve, 220));
    }

    return false;
  }, []);

  const sendSceneCommand = React.useCallback(async (command) => {
    const key = getSceneCommandKey(command);
    setCommandLoading(key);
    setCommandMessage("");
    setCommandError("");

    const selectedDeviceId = getXrealDeviceId(selectedXrealDevice, 0);
    const selectedDeviceName = getXrealDeviceName(selectedXrealDevice, 0);
    const selectedSocketId = String(
      selectedXrealDevice?.socketId || selectedDeviceId || ""
    ).trim();
    const scopedPayload = {
      ...(command.payload || {}),
      deviceId: selectedDeviceId,
      deviceName: selectedDeviceName,
      socketId: selectedSocketId,
      ...(String(command.action || "").startsWith("stream_")
        ? { streamButton: "streambtn", source: "xreal_modal_stream" }
        : {}),
    };

    try {
      const res = await fetch(SCENE_CONTROL_URL, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          action: command.action,
          target: command.target,
          deviceId: selectedDeviceId,
          targetDeviceId: selectedDeviceId,
          socketId: selectedSocketId,
          deviceName: selectedDeviceName,
          channel: RUNTIME_SCENE_COMMANDS.has(command.action) ? "runtime" : undefined,
          payload: scopedPayload,
          priority:
            command.target === "xreal" ||
            command.target === "scene" ||
            String(command.target || "").startsWith("monitor-"),
        }),
      });
      const json = await res.json();

      if (!res.ok || !json?.ok) {
        throw new Error(json?.error || "Command failed");
      }

      if (
        ["swap_monitors", "stream_toggle", "stream_start", "stream_stop"].includes(
          command.action
        ) &&
        json?.command?.seq
      ) {
        const acknowledged = await waitForSceneControlAck(json.command.seq);
        if (!acknowledged) {
          throw new Error(
            command.action.startsWith("stream_")
              ? "The selected Beam Pro did not acknowledge the stream button."
              : "The selected Beam Pro did not acknowledge the swap."
          );
        }
      }

      setCommandMessage(`${command.label} sent`);
      setTimeout(() => {
        setCommandMessage("");
      }, 1400);
    } catch (error) {
      console.error("XREAL device command error:", error);
      setCommandError(error.message || "Unable to send command");
    } finally {
      setCommandLoading("");
    }
  }, [
    getXrealDeviceId,
    getXrealDeviceName,
    selectedXrealDevice,
    waitForSceneControlAck,
  ]);

  const renderCommandButton = (command) => {
    const Icon = command.icon;
    const busy = commandLoading === getSceneCommandKey(command);

    return (
      <Button
        key={`${command.action}:${command.target}:${command.label}`}
        variant={command.primary ? "contained" : "outlined"}
        startIcon={Icon ? <Icon sx={{ fontSize: 17 }} /> : null}
        disabled={!!commandLoading || !selectedXrealDevice}
        onClick={() => sendSceneCommand(command)}
        sx={{
          minHeight: 36,
          borderRadius: "12px",
          textTransform: "none",
          fontWeight: 900,
          fontSize: { xs: "0.76rem", sm: "0.8rem" },
          px: { xs: 0.75, sm: 1 },
          py: 0.65,
          color: command.primary ? "#fff" : command.danger ? "#b91c1c" : "#1d4ed8",
          background: command.primary
            ? command.danger
              ? "#dc2626"
              : "#1f7ed6"
            : "#ffffff",
          borderColor: command.danger
            ? "rgba(220,38,38,0.28)"
            : "rgba(31,126,214,0.24)",
          "&:hover": {
            background: command.primary
              ? command.danger
                ? "#b91c1c"
                : "#1d6fc7"
              : command.danger
              ? "#fee2e2"
              : "#eff6ff",
          },
          "& .MuiButton-startIcon": {
            mr: 0.5,
          },
        }}
      >
        {busy ? "..." : command.label}
      </Button>
    );
  };

  const renderXrealCommandPanel = () => (
    <Card
      sx={{
        mt: 2,
        borderRadius: "20px",
        boxShadow: "0 18px 42px rgba(15,23,42,0.08)",
        border: "1px solid rgba(31,126,214,0.14)",
        background: "#f8fbff",
      }}
    >
      <CardContent sx={{ p: { xs: 1.6, sm: 2.2 } }}>
        <Stack spacing={1.4}>
          <Stack
            direction={{ xs: "column", sm: "row" }}
            justifyContent="space-between"
            alignItems={{ xs: "flex-start", sm: "center" }}
            spacing={1}
          >
            <Box>
              <Typography sx={{ color: "#0f172a", fontWeight: 950, fontSize: "1rem" }}>
                Glasses Commands
              </Typography>
              <Typography sx={{ color: "#64748b", fontSize: "0.88rem", lineHeight: 1.45 }}>
                Commands are sent only to the selected Beam Pro.
              </Typography>
            </Box>

            {commandMessage ? (
              <Chip
                label={commandMessage}
                size="small"
                sx={{
                  background: "rgba(34,197,94,0.12)",
                  color: "#15803d",
                  fontWeight: 900,
                }}
              />
            ) : commandError ? (
              <Chip
                label={commandError}
                size="small"
                sx={{
                  background: "rgba(239,68,68,0.12)",
                  color: "#b91c1c",
                  fontWeight: 900,
                }}
              />
            ) : null}
          </Stack>

          <Box
            sx={{
              p: 1.1,
              borderRadius: "14px",
              background: "#eef6ff",
              border: "1px solid rgba(31,126,214,0.16)",
            }}
          >
            <Typography
              sx={{
                color: "#1e3a8a",
                fontSize: "0.72rem",
                fontWeight: 950,
                letterSpacing: "0.04em",
                textTransform: "uppercase",
                mb: 0.8,
              }}
            >
              Target device
            </Typography>
            <Box
              sx={{
                display: "flex",
                flexWrap: "wrap",
                gap: 0.75,
              }}
            >
              {connectedXrealDevices.length > 0 ? (
                connectedXrealDevices.map((device, index) => {
                  const deviceId = getXrealDeviceId(device, index);
                  const selected = deviceId === getXrealDeviceId(
                    selectedXrealDevice,
                    connectedXrealDevices.indexOf(selectedXrealDevice)
                  );
                  return (
                    <Button
                      key={deviceId}
                      size="small"
                      variant={selected ? "contained" : "outlined"}
                      onClick={() => setSelectedXrealDeviceId(deviceId)}
                      sx={{
                        borderRadius: "10px",
                        textTransform: "none",
                        fontWeight: 900,
                        color: selected ? "#fff" : "#1d4ed8",
                        background: selected ? "#1f7ed6" : "#fff",
                        borderColor: "rgba(31,126,214,0.28)",
                        "&:hover": {
                          background: selected ? "#1d6fc7" : "#f8fbff",
                        },
                      }}
                    >
                      {getXrealDeviceName(device, index)}
                    </Button>
                  );
                })
              ) : (
                <Typography sx={{ color: "#64748b", fontSize: "0.82rem" }}>
                  No connected Beam Pro
                </Typography>
              )}
            </Box>
            <Typography sx={{ color: "#475569", fontSize: "0.82rem", mt: 0.8 }}>
              {selectedXrealDevice
                ? `Active: ${getXrealDeviceName(selectedXrealDevice, 0)}`
                : "Connect a Beam Pro to enable commands."}
            </Typography>
          </Box>

          {xrealCommandGroups.map((group) => (
            <Box
              key={group.title}
              sx={{
                p: 1.2,
                borderRadius: "16px",
                background: "#ffffff",
                border: "1px solid rgba(148,163,184,0.16)",
              }}
            >
              <Typography
                sx={{
                  color: "#334155",
                  fontWeight: 950,
                  fontSize: "0.76rem",
                  letterSpacing: "0.04em",
                  textTransform: "uppercase",
                  mb: 0.9,
                }}
              >
                {group.title}
              </Typography>

              <Box
                sx={{
                  display: "grid",
                  gridTemplateColumns: group.columns,
                  gap: 0.75,
                }}
              >
                {group.commands.map(renderCommandButton)}
              </Box>
            </Box>
          ))}
        </Stack>
      </CardContent>
    </Card>
  );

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
    const deviceId = getXrealDeviceId(device, index);
    const deviceName = getXrealDeviceName(device, index);
    const selected = deviceId === selectedXrealDeviceId;
    const battery = Number(device.battery ?? 0);
    const connectedSeconds = Number(device.connectedSeconds ?? 0);

    return (
      <Card
        key={deviceId}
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

              <Button
                variant={selected ? "contained" : "outlined"}
                size="small"
                disabled={!connected}
                onClick={() => setSelectedXrealDeviceId(deviceId)}
                sx={{
                  alignSelf: { xs: "stretch", sm: "flex-start" },
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 900,
                  color: selected ? "#fff" : "#1d4ed8",
                  background: selected ? "#1f7ed6" : "#fff",
                  borderColor: "rgba(31,126,214,0.28)",
                  "&:hover": {
                    background: selected ? "#1d6fc7" : "#eff6ff",
                  },
                }}
              >
                {selected ? "Selected for commands" : "Control this device"}
              </Button>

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
    const connectedDevices = connectedXrealDevices;

    if (connectedDevices.length === 0) {
      return (
        <Stack spacing={2} sx={{ mt: 1 }}>
          <Card
            sx={{
              mt: 1,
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
                    background: "#eef6ff",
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
          {SHOW_XREAL_DEVICE_COMMANDS ? renderXrealCommandPanel() : null}
        </Stack>
      );
    }

    return (
      <Stack spacing={2} sx={{ mt: 1 }}>
        {connectedDevices.map((device, index) =>
          renderSingleXrealCard(device, index)
        )}
        {SHOW_XREAL_DEVICE_COMMANDS ? renderXrealCommandPanel() : null}
      </Stack>
    );
  };

  const renderOtherDevicesSection = () => {
    const qrValue = qrInfo?.mobileStreamUrl || buildBrowserHttpUrl(3000, "/mobile-stream");
    const hxtendViewerUrl = buildBrowserHttpUrl(3000, "/HxtendViewer");
    const qrSize = isMobile ? 212 : isTablet ? 238 : 260;

    const copyLink = async () => {
      try {
        await navigator.clipboard.writeText(qrValue);
        toast.success("Link copied");
      } catch {
        toast.error("Could not copy link");
      }
    };

    return (
      <Grid item xs={12}>
        <Stack spacing={2.2}>
          <Box
            sx={{
              p: { xs: 1.5, sm: 2.2 },
              borderRadius: "22px",
              background: "#f8fbff",
              border: "1px solid rgba(31,126,214,0.16)",
              boxShadow: "0 20px 48px rgba(15,23,42,0.08)",
            }}
          >
            <Stack
              direction={{ xs: "column", md: "row" }}
              spacing={{ xs: 2.2, md: 3 }}
              alignItems="center"
            >
              <Box
                sx={{
                  display: "flex",
                  p: { xs: 1.2, sm: 1.5 },
                  borderRadius: "20px",
                  background: "#fff",
                  border: "1px solid #dbeafe",
                  boxShadow: "0 14px 32px rgba(15,23,42,0.08)",
                  flexShrink: 0,
                }}
              >
                <QRCodeSVG value={qrValue} size={qrSize} />
              </Box>

              <Stack spacing={1.5} sx={{ width: "100%", minWidth: 0 }}>
                <Stack direction="row" spacing={1} alignItems="center">
                  <Box
                    sx={{
                      width: 42,
                      height: 42,
                      borderRadius: "12px",
                      background: "#1f7ed6",
                      color: "#fff",
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      flexShrink: 0,
                    }}
                  >
                      <Smartphone />
                  </Box>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography
                      sx={{
                        color: "#0f172a",
                        fontWeight: 900,
                        fontSize: { xs: "1.05rem", sm: "1.25rem" },
                        lineHeight: 1.2,
                      }}
                    >
                      Mobile viewer
                    </Typography>
                    <Typography
                      sx={{
                        color: "#64748b",
                        fontSize: { xs: "0.88rem", sm: "0.95rem" },
                        lineHeight: 1.55,
                      }}
                    >
                      Scan the QR code from a phone, tablet, or computer on the same network.
                    </Typography>
                  </Box>
                </Stack>

                <Box
                  sx={{
                    p: 1.4,
                    borderRadius: "16px",
                    background: "#ffffff",
                    border: "1px solid rgba(31,126,214,0.14)",
                    color: "#334155",
                    lineHeight: 1.55,
                  }}
                >
                  <Typography sx={{ fontWeight: 900, color: "#0f172a", mb: 0.4 }}>
                    Ready for monitor streaming
                  </Typography>
                  <Typography sx={{ color: "#64748b", fontSize: { xs: "0.9rem", sm: "0.95rem" } }}>
                    After pairing, the device can open Monitor 1, Monitor 2, or both streams in fullscreen.
                  </Typography>
                </Box>

                <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
                  <Button
                    variant="contained"
                    startIcon={<ContentCopy />}
                    onClick={copyLink}
                    sx={{
                      borderRadius: "12px",
                      textTransform: "none",
                      fontWeight: 900,
                      background: "#1f7ed6",
                    }}
                  >
                    Copy pairing link
                  </Button>
                  <Button
                    variant="outlined"
                    startIcon={<OpenInNew />}
                    onClick={() => {
                      window.open(qrValue, "_blank")?.focus();
                    }}
                    sx={{
                      borderRadius: "12px",
                      textTransform: "none",
                      fontWeight: 900,
                      borderColor: "rgba(31,126,214,0.35)",
                      color: "#1d4ed8",
                    }}
                  >
                    Open viewer
                  </Button>
                  <Button
                    variant="outlined"
                    startIcon={<Videocam />}
                    onClick={() => {
                      window.open(hxtendViewerUrl, "_blank")?.focus();
                    }}
                    sx={{
                      borderRadius: "12px",
                      textTransform: "none",
                      fontWeight: 900,
                      borderColor: "rgba(13,148,136,0.35)",
                      color: "#0f766e",
                    }}
                  >
                    Hxtend Viewer
                  </Button>
                </Stack>
              </Stack>
            </Stack>
          </Box>

          <Card
            sx={{
              borderRadius: "18px",
              boxShadow: "0 10px 30px rgba(0,0,0,0.05)",
              border: "1px solid #e2e8f0",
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
      <Box className={data.mobileDashboard ? mobileStyles.deviceSheet : undefined} sx={style}>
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
