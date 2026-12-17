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
  LinearProgress,
  Stack,
  TextField,
  Typography,
  useMediaQuery,
} from "@mui/material";
import Add from "@mui/icons-material/Add";
import Bolt from "@mui/icons-material/Bolt";
import CastConnected from "@mui/icons-material/CastConnected";
import CheckCircle from "@mui/icons-material/CheckCircle";
import DashboardCustomize from "@mui/icons-material/DashboardCustomize";
import Delete from "@mui/icons-material/Delete";
import InsertDriveFile from "@mui/icons-material/InsertDriveFile";
import Lock from "@mui/icons-material/Lock";
import OpenInFull from "@mui/icons-material/OpenInFull";
import PictureAsPdf from "@mui/icons-material/PictureAsPdf";
import PowerSettingsNew from "@mui/icons-material/PowerSettingsNew";
import RadioButtonUnchecked from "@mui/icons-material/RadioButtonUnchecked";
import Refresh from "@mui/icons-material/Refresh";
import Settings from "@mui/icons-material/Settings";
import Tune from "@mui/icons-material/Tune";
import UploadFile from "@mui/icons-material/UploadFile";
import Image from "next/image";
import toast, { Toaster } from "react-hot-toast";
import { io } from "socket.io-client";
import { getCameraStreamHost } from "../../utils/stream-hosts";

import { ModalDevice } from "../../components/ModalDevice";
import { DashboardContainer } from "../../components/DashboardContainer";
import { MobileDashboardNavigation } from "../../components/MobileDashboardNavigation";
import { MobileDashboardOverview } from "../../components/MobileDashboardOverview";
import mobileStyles from "../../components/MobileDashboard.module.css";
import { AddAddom } from "../../components/AddAddom";
import { ModalAdminMonitor } from "../../components/ModalAdminMonitor";
import { PatientsPanel } from "../../components/PatientsPanel";
import { Parameters } from "../../api/Parameters";

const XREAL_STATUS_URL = "/api/xreal/status";
const USER_DASHBOARD_CONFIG_URL = "/api/user/dashboard-config";
const MONITOR_LAYOUT_API_URL = "/api/hxtend/monitor-layout";
const MONITOR_PROCEDURES_API_URL = "/api/hxtend/monitor-procedures";
const SHARED_FILES_API_URL = "/api/hxtend/shared-files";
const PATIENT_QUESTION_API_URL = "/api/hxtend/patient-question";
const PROCESSOR_CONTROL_URL = "/api/hxtend/processor-control";
const PROCESSOR_NAME = "eyeMAX";
const PROCESSOR_ONLINE_GRACE_MS = 12000;
const MAX_DASHBOARD_MONITORS = 10;
// Monitors 1 and 2 are the direct feeds. Monitors 3-10 accept configurable
// RTSP sources and use the shared low-latency relay.
const HTTP_FEED_MONITOR_END_INDEX = 2;
const RTSP_MONITOR_START_INDEX = 3;
const RTSP_MONITOR_END_INDEX = MAX_DASHBOARD_MONITORS;
const DASHBOARD_STREAM_HOST = getCameraStreamHost();
const DASHBOARD_PREVIEW_SNAPSHOT_INTERVAL_MS = 30000;
const XR_MONITOR_SIZE_OPTIONS = [43, 50, 60, 70, 80, 90, 120, 150];
const PLAN_DEFINITIONS = {
  basic: {
    id: "basic",
    name: "Basic Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
  pro4: {
    id: "pro4",
    name: "Pro Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
  ultra6: {
    id: "ultra6",
    name: "Ultra Plan",
    monitors: MAX_DASHBOARD_MONITORS,
  },
};

const PROCEDURE_OPTIONS = [
  "Colonoscopy",
  "Endoscopy",
  "Fluoroscopy",
  "OFI",
  "Echoendoscopy",
];

function createEmptyMonitorValueMap(defaultValue = "") {
  return Object.fromEntries(
    Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => [
      `monitor-${index + 1}`,
      defaultValue,
    ])
  );
}

function getMonitorNumber(monitorId) {
  const match = String(monitorId || "").match(/monitor-(\d+)/i);
  return match ? Number(match[1]) : 0;
}

function formatMonitorDisplayName(monitorId, title) {
  const monitorNumber = getMonitorNumber(monitorId) || 1;
  const prefix = `M${monitorNumber}`;
  const cleanTitle = String(title || "").trim();

  if (!cleanTitle) return prefix;
  if (
    cleanTitle.toLowerCase() === prefix.toLowerCase() ||
    cleanTitle.toLowerCase() === `monitor ${monitorNumber}` ||
    cleanTitle.toLowerCase() === `monitor-${monitorNumber}`
  ) {
    return prefix;
  }

  return `${prefix} (${cleanTitle})`;
}

function getPatientProtocolId(patient) {
  return String(
    patient?.hc_protocolo ??
      patient?.id_hc_protocolo ??
      patient?.id_protocolo ??
      patient?.protocolo ??
      ""
  ).trim();
}

function getPatientId(patient) {
  return String(
    patient?.id_paciente ?? patient?.cedula ?? patient?.identificacion ?? ""
  ).trim();
}

function getPatientDisplayName(patient) {
  const fullName = [patient?.nombres, patient?.apellidos]
    .map((value) => String(value || "").trim())
    .filter(Boolean)
    .join(" ");

  return fullName || patient?.nombre_completo || patient?.nombre || "el paciente";
}

function getPatientAnswer(payload, depth = 0) {
  if (depth > 4 || payload === null || payload === undefined) return "";
  if (typeof payload === "string") return payload.trim();
  if (Array.isArray(payload)) {
    for (const item of payload) {
      const answer = getPatientAnswer(item, depth + 1);
      if (answer) return answer;
    }
    return "";
  }
  if (typeof payload !== "object") return "";

  for (const key of ["answer", "respuesta", "responseText", "text"]) {
    if (typeof payload[key] === "string" && payload[key].trim()) {
      return payload[key].trim();
    }
  }

  for (const key of ["data", "response", "result", "payload"]) {
    const answer = getPatientAnswer(payload[key], depth + 1);
    if (answer) return answer;
  }

  return "";
}

function normalizePatientRows(rows) {
  const unique = new Map();

  (Array.isArray(rows) ? rows : []).forEach((patient) => {
    if (!patient || typeof patient !== "object") return;
    const protocolId = getPatientProtocolId(patient);
    if (!protocolId) return;

    const previous = unique.get(protocolId);
    unique.set(protocolId, {
      ...(previous || {}),
      ...patient,
      hc_protocolo: patient.hc_protocolo ?? previous?.hc_protocolo ?? protocolId,
    });
  });

  return Array.from(unique.values()).sort((first, second) => {
    const firstTime = String(first?.hora_procedimiento || "");
    const secondTime = String(second?.hora_procedimiento || "");
    return (
      firstTime.localeCompare(secondTime) ||
      getPatientProtocolId(first).localeCompare(getPatientProtocolId(second))
    );
  });
}

const PATIENT_COMMAND_CONCURRENCY = 3;

function normalizeMonitorTitleInput(monitorId, title) {
  const monitorNumber = getMonitorNumber(monitorId) || 1;
  const cleanTitle = String(title || "").trim();
  const lower = cleanTitle.toLowerCase();

  if (
    lower === `m${monitorNumber}` ||
    lower === `monitor ${monitorNumber}` ||
    lower === `monitor-${monitorNumber}`
  ) {
    return "";
  }

  return cleanTitle;
}

function isRtspDashboardMonitor(monitorId) {
  const number = getMonitorNumber(monitorId);
  return number >= RTSP_MONITOR_START_INDEX && number <= RTSP_MONITOR_END_INDEX;
}

function isHttpFeedDashboardMonitor(monitorId) {
  const number = getMonitorNumber(monitorId);
  return number >= 1 && number <= HTTP_FEED_MONITOR_END_INDEX;
}

function buildMonitorFeedUrl(monitorId) {
  const number = getMonitorNumber(monitorId);
  if (!isHttpFeedDashboardMonitor(monitorId)) return "";
  return `http://${DASHBOARD_STREAM_HOST}:${8000 + number}/feed`;
}

function normalizeRtspUrl(value) {
  const trimmed = String(value || "").trim();
  if (!trimmed || trimmed === "rtsp://") return "";
  if (/^https?:\/\//i.test(trimmed)) return "";
  if (/^rtsp:\/\//i.test(trimmed)) return trimmed;
  return `rtsp://${trimmed.replace(/^\/+/, "")}`;
}

function normalizeMonitorFeedUrl(monitorId) {
  if (!isHttpFeedDashboardMonitor(monitorId)) return "";

  // These two slots are fixed hardware inputs. Always normalize them to the
  // canonical endpoint so an old local/server draft cannot reintroduce RTSP
  // or point a monitor at a different port.
  return buildMonitorFeedUrl(monitorId);
}

function hasConfiguredMonitorSource(monitor) {
  if (!monitor || monitor.locked) return false;
  if (isHttpFeedDashboardMonitor(monitor.id)) {
    return Boolean(normalizeMonitorFeedUrl(monitor.id));
  }

  return isRtspDashboardMonitor(monitor.id) &&
    Boolean(normalizeRtspUrl(monitor.rtspUrl || monitor.streamUrl));
}

function readFileAsDataUrl(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result || ""));
    reader.onerror = () => reject(reader.error || new Error("Could not read file"));
    reader.readAsDataURL(file);
  });
}

function loadImageFromDataUrl(dataUrl) {
  return new Promise((resolve, reject) => {
    const image = new window.Image();
    image.onload = () => resolve(image);
    image.onerror = () => reject(new Error("Could not decode image"));
    image.src = dataUrl;
  });
}

async function renderImageFileForShare(file) {
  const dataUrl = await readFileAsDataUrl(file);
  const image = await loadImageFromDataUrl(dataUrl);
  const maxEdge = 1400;
  const ratio = Math.min(1, maxEdge / Math.max(image.naturalWidth || image.width, image.naturalHeight || image.height));
  const width = Math.max(1, Math.round((image.naturalWidth || image.width) * ratio));
  const height = Math.max(1, Math.round((image.naturalHeight || image.height) * ratio));
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext("2d", { alpha: false });
  context.fillStyle = "#050b12";
  context.fillRect(0, 0, width, height);
  context.drawImage(image, 0, 0, width, height);

  return {
    name: file.name || "Image",
    type: "image",
    pages: [
      {
        pageNumber: 1,
        width,
        height,
        dataUrl: canvas.toDataURL("image/jpeg", 0.82),
      },
    ],
  };
}

async function renderPdfFileForShare(file) {
  const pdfjsLib = await import("pdfjs-dist/build/pdf");
  pdfjsLib.GlobalWorkerOptions.workerSrc = "/pdf.worker.min.js";

  const buffer = await file.arrayBuffer();
  const pdf = await pdfjsLib.getDocument({ data: buffer }).promise;
  const maxPages = Math.min(pdf.numPages || 0, 24);
  const pages = [];

  for (let pageNumber = 1; pageNumber <= maxPages; pageNumber += 1) {
    const page = await pdf.getPage(pageNumber);
    const viewport = page.getViewport({ scale: 1.75 });
    const canvas = document.createElement("canvas");
    const width = Math.round(viewport.width);
    const height = Math.round(viewport.height);
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d", { alpha: false });
    context.fillStyle = "#ffffff";
    context.fillRect(0, 0, width, height);
    await page.render({ canvasContext: context, viewport }).promise;
    pages.push({
      pageNumber,
      width,
      height,
      dataUrl: canvas.toDataURL("image/jpeg", 0.88),
    });
  }

  return {
    name: file.name || "PDF",
    type: "pdf",
    pages,
  };
}

async function prepareSharedFiles(files) {
  const selectedFiles = Array.from(files || []);
  const prepared = [];

  for (const file of selectedFiles) {
    if (file.type?.startsWith("image/")) {
      prepared.push(await renderImageFileForShare(file));
    } else if (file.type === "application/pdf" || /\.pdf$/i.test(file.name || "")) {
      prepared.push(await renderPdfFileForShare(file));
    }
  }

  return prepared.filter((item) => item.pages?.length);
}

const XR_LAYOUT_DISTANCE = 2.58;
const XR_LAYOUT_DEFAULT_SIZE = 43;
// Preset A is the canonical camera-facing arc. Raise the other presets a
// little so their upper rows stay clear of the runtime menu bar.
const XR_LAYOUT_NON_ARC_VERTICAL_OFFSET = 0.1;
// Keep every non-arc preset safely outside the imported 43-inch bezel. The
// Unity frame is just over one world unit wide and 0.7 units high at its
// standard scale, so the old 1.02/0.66 steps could make adjacent cards touch.
const XR_LAYOUT_MIN_HORIZONTAL_STEP = 1.2;
const XR_LAYOUT_MIN_VERTICAL_STEP = 0.82;

function toFixedNumber(value) {
  return Number(value.toFixed(2));
}

function monitorLayoutPoint(index, point, fallbackZ, options = {}) {
  const [x, y, z] = point;
  const rotation = clampNumber(options?.rotation, 0, -180, 180);
  const orientation = String(options?.orientation || "").toLowerCase() === "portrait"
    ? "portrait"
    : "landscape";
  return {
    id: `monitor-${index + 1}`,
    x: toFixedNumber(x),
    y: toFixedNumber(y),
    z: toFixedNumber(z ?? fallbackZ),
    inches: XR_LAYOUT_DEFAULT_SIZE,
    rotation,
    orientation,
  };
}

function makeLayoutPreset(count, variant, points, fallbackZ, options = {}) {
  const verticalOffset = variant === "A" ? 0 : XR_LAYOUT_NON_ARC_VERTICAL_OFFSET;
  return {
    id: `layout-${count}-${variant.toLowerCase()}`,
    name: `Layout ${variant}`,
    monitorCount: count,
    variant,
    monitors: points.map((point, index) =>
      monitorLayoutPoint(
        index,
        [point[0], point[1] + verticalOffset, point[2]],
        fallbackZ,
        Array.isArray(options) ? options[index] || {} : options
      )
    ),
  };
}

function lineLayoutPoints(count, spacing, y, z) {
  const start = -((count - 1) * spacing) / 2;
  return Array.from({ length: count }, (_, index) => [start + index * spacing, y, z]);
}

function arcLayoutPoints(count, spacing, y, centerZ, sideDepth) {
  const safeSpacing = Math.max(spacing, XR_LAYOUT_MIN_HORIZONTAL_STEP);
  const start = -((count - 1) * safeSpacing) / 2;
  const center = (count - 1) / 2;
  return Array.from({ length: count }, (_, index) => {
    const offset = Math.abs(index - center);
    return [start + index * safeSpacing, y, centerZ + offset * sideDepth];
  });
}

// Keep the dashboard's canonical preset in the same camera-space U used by
// Unity. Custom drag poses still override these points after the first move.
function runtimeArcLayoutPoints(count) {
  // Keep the dashboard preview in the same camera-space arc as jc_api. A
  // smaller preview spacing made the map look different from the glasses and
  // encouraged a later live sync to pull monitors back together.
  const spacing = 1.48;
  const centerY = 0.18;
  const centerZ = 2.64;
  const depthCurve = 0.16;
  const verticalDrop = 0;
  const center = (count - 1) / 2;

  return Array.from({ length: count }, (_, index) => {
    const slot = index - center;
    const distance = Math.abs(slot);
    return [
      Number((slot * spacing).toFixed(3)),
      Number((centerY - distance * verticalDrop).toFixed(3)),
      Number((centerZ + distance * depthCurve + slot * slot * 0.015).toFixed(3)),
    ];
  });
}

function gridLayoutPoints(columns, rows, xStep, yStep, z, count = columns * rows) {
  const points = [];
  for (let index = 0; index < count; index += 1) {
    const row = Math.floor(index / columns);
    const col = index % columns;
    const usedColumns = Math.min(columns, count - row * columns);
    const xStart = -((usedColumns - 1) * xStep) / 2;
    const yStart = ((rows - 1) * yStep) / 2;
    points.push([xStart + col * xStep, yStart - row * yStep, z]);
  }
  return points;
}

function rowsLayoutPoints(rowCounts, xStep, yStep, z, yCenter = 0.08) {
  const rowTotal = rowCounts.length;
  const safeXStep = Math.max(xStep, XR_LAYOUT_MIN_HORIZONTAL_STEP);
  const safeYStep = Math.max(yStep, XR_LAYOUT_MIN_VERTICAL_STEP);
  const yStart = yCenter + ((rowTotal - 1) * safeYStep) / 2;

  return rowCounts.flatMap((columns, rowIndex) => {
    const xStart = -((columns - 1) * safeXStep) / 2;
    const y = yStart - rowIndex * safeYStep;
    return Array.from({ length: columns }, (_, columnIndex) => [
      xStart + columnIndex * safeXStep,
      y,
      z,
    ]);
  });
}

function curvedRowsLayoutPoints(
  rowCounts,
  xStep,
  yStep,
  z,
  yCenter = 0.08,
  sideDepth = 0.1
) {
  const rowTotal = rowCounts.length;
  const safeXStep = Math.max(xStep, XR_LAYOUT_MIN_HORIZONTAL_STEP);
  const safeYStep = Math.max(yStep, XR_LAYOUT_MIN_VERTICAL_STEP);
  const yStart = yCenter + ((rowTotal - 1) * safeYStep) / 2;

  return rowCounts.flatMap((columns, rowIndex) => {
    const centerColumn = (columns - 1) / 2;
    const xStart = -centerColumn * safeXStep;
    const y = yStart - rowIndex * safeYStep;
    return Array.from({ length: columns }, (_, columnIndex) => {
      const lateralDistance = Math.abs(columnIndex - centerColumn);
      return [
        xStart + columnIndex * safeXStep,
        y,
        z + lateralDistance * sideDepth,
      ];
    });
  });
}

const XR_LAYOUT_PRESET_GROUPS = [
  {
    count: 1,
    presets: [
      makeLayoutPreset(1, "A", runtimeArcLayoutPoints(1), 2.64),
      makeLayoutPreset(1, "B", [[0, 0.04, 2.72]], 2.72),
      makeLayoutPreset(1, "C", [[0, 0.08, 2.86]], 2.86),
      makeLayoutPreset(1, "D", [[0, -0.03, 2.76]], 2.76),
    ],
  },
  {
    count: 2,
    presets: [
      makeLayoutPreset(2, "A", runtimeArcLayoutPoints(2), 2.64),
      makeLayoutPreset(2, "B", arcLayoutPoints(2, 1.08, 0.04, 2.62, 0.08), 2.7),
      makeLayoutPreset(2, "C", rowsLayoutPoints([1, 1], 0.78, 0.66, 3.08), 3.08),
      makeLayoutPreset(2, "D", rowsLayoutPoints([1, 1], 0.78, 0.72, 3.18), 3.18),
    ],
  },
  {
    count: 3,
    presets: [
      makeLayoutPreset(3, "A", runtimeArcLayoutPoints(3), 2.64),
      makeLayoutPreset(3, "B", arcLayoutPoints(3, 1.05, 0.06, 2.82, 0.2), 3.02),
      makeLayoutPreset(3, "C", rowsLayoutPoints([1, 2], 1.05, 0.66, 3.28), 3.28),
        makeLayoutPreset(
        3,
        "D",
        [[-0.64, -0.35, 3.28], [0, 0.50, 3.28], [0.64, -0.35, 3.28]],
        3.28,
        [{}, { orientation: "portrait", rotation: 90 }, {}]
      ),
    ],
  },
  {
    count: 4,
    presets: [
      makeLayoutPreset(4, "A", runtimeArcLayoutPoints(4), 2.64),
      makeLayoutPreset(4, "B", rowsLayoutPoints([2, 2], 1.1, 0.66, 3.55), 3.55),
      makeLayoutPreset(4, "C", curvedRowsLayoutPoints([2, 2], 1.1, 0.66, 3.62, 0.08, 0.1), 3.62),
      makeLayoutPreset(4, "D", [[0, 0.96, 3.8], [-0.72, 0.10, 3.8], [0.72, 0.10, 3.8], [0, -0.76, 3.8]], 3.8),
    ],
  },
  {
    count: 5,
    presets: [
      makeLayoutPreset(5, "A", runtimeArcLayoutPoints(5), 2.64),
      makeLayoutPreset(5, "B", rowsLayoutPoints([3, 2], 1.05, 0.66, 3.86), 3.86),
      makeLayoutPreset(5, "C", rowsLayoutPoints([2, 3], 1.05, 0.66, 3.86), 3.86),
      makeLayoutPreset(5, "D", rowsLayoutPoints([1, 3, 1], 1.05, 0.58, 4.1), 4.1),
    ],
  },
  {
    count: 6,
    presets: [
      makeLayoutPreset(6, "A", runtimeArcLayoutPoints(6), 2.64),
      makeLayoutPreset(6, "B", rowsLayoutPoints([3, 3], 1.06, 0.66, 4.16), 4.16),
      makeLayoutPreset(6, "C", curvedRowsLayoutPoints([3, 3], 1.06, 0.66, 4.18, 0.08, 0.12), 4.18),
      makeLayoutPreset(6, "D", [[-0.70, 0.90, 4.28], [0.70, 0.90, 4.28], [-0.70, 0.00, 4.28], [0.70, 0.00, 4.28], [-0.70, -0.90, 4.28], [0.70, -0.90, 4.28]], 4.28),
    ],
  },
  {
    count: 7,
    presets: [
      makeLayoutPreset(7, "A", runtimeArcLayoutPoints(7), 2.64),
      makeLayoutPreset(7, "B", rowsLayoutPoints([4, 3], 1.02, 0.66, 4.38), 4.38),
      makeLayoutPreset(7, "C", rowsLayoutPoints([1, 2, 4], 1.02, 0.54, 4.5), 4.5),
      makeLayoutPreset(7, "D", rowsLayoutPoints([2, 3, 2], 1.05, 0.58, 4.5), 4.5),
    ],
  },
  {
    count: 8,
    presets: [
      makeLayoutPreset(8, "A", runtimeArcLayoutPoints(8), 2.64),
      makeLayoutPreset(8, "B", rowsLayoutPoints([4, 4], 1.02, 0.66, 4.56), 4.56),
      makeLayoutPreset(8, "C", curvedRowsLayoutPoints([4, 4], 1.02, 0.66, 4.58, 0.08, 0.12), 4.58),
      makeLayoutPreset(8, "D", rowsLayoutPoints([3, 2, 3], 1.05, 0.58, 4.58), 4.58),
    ],
  },
  {
    count: 9,
    presets: [
      makeLayoutPreset(9, "A", curvedRowsLayoutPoints([5, 4], 1.12, 0.84, 3.45, 0.08, 0.12), 3.45),
      makeLayoutPreset(9, "B", rowsLayoutPoints([5, 4], 1.12, 0.82, 3.55), 3.55),
      makeLayoutPreset(9, "C", curvedRowsLayoutPoints([3, 3, 3], 1.08, 0.78, 3.72, 0.08, 0.12), 3.72),
      makeLayoutPreset(9, "D", rowsLayoutPoints([2, 2, 3, 2], 0.96, 0.62, 3.92), 3.92),
    ],
  },
  {
    count: 10,
    presets: [
      makeLayoutPreset(10, "A", curvedRowsLayoutPoints([5, 5], 1.12, 0.84, 3.45, 0.08, 0.12), 3.45),
      makeLayoutPreset(10, "B", rowsLayoutPoints([5, 5], 1.12, 0.82, 3.55), 3.55),
      makeLayoutPreset(10, "C", curvedRowsLayoutPoints([3, 4, 3], 1.08, 0.78, 3.72, 0.08, 0.12), 3.72),
      makeLayoutPreset(10, "D", rowsLayoutPoints([2, 3, 3, 2], 0.96, 0.62, 3.92), 3.92),
    ],
  },
];

const XR_LAYOUT_PRESETS = Object.fromEntries(
  XR_LAYOUT_PRESET_GROUPS.flatMap((group) => group.presets.map((preset) => [preset.id, preset]))
);

const XR_LAYOUT_PRESET_ALIASES = {
  "side-by-side": "layout-2-a",
  stacked: "layout-2-c",
  "primary-left": "layout-2-a",
  "primary-right": "layout-2-a",
  "top-focus": "layout-2-c",
  "bottom-focus": "layout-2-d",
};

const DEFAULT_XR_LAYOUT = XR_LAYOUT_PRESETS["layout-2-a"];

function normalizeXrealIdentity(value) {
  return String(value || "")
    .trim()
    .toLowerCase()
    .replace(/^unity-xreal-/, "")
    .replace(/^xreal-/, "");
}

function getDashboardXrealDeviceId(device) {
  return String(
    device?.deviceId ||
      device?.serialNumber ||
      device?.macAddress ||
      device?.udid ||
      device?.socketId ||
      device?.id ||
      ""
  ).trim();
}

function getXrealDeviceName(device) {
  return String(device?.deviceName || device?.name || "HXTEND Glasses").trim();
}

function normalizeXrealDisplayName(device) {
  return getXrealDeviceName(device).replace(/\s+/g, " ").toLowerCase();
}

function getXrealConnectionState(device) {
  if (!device || typeof device !== "object") return null;

  for (const key of ["connected", "isConnected", "online", "isOnline"]) {
    if (typeof device[key] === "boolean") return device[key];
  }

  const rawState = device.connectionState ?? device.state ?? device.status;
  if (rawState === undefined || rawState === null || rawState === "") {
    return null;
  }

  if (typeof rawState === "number") return rawState === 1;

  const state = String(rawState).trim().toLowerCase();
  if (/^\d+$/.test(state)) return Number(state) === 1;
  if (["connected", "online", "ready", "active"].includes(state)) return true;
  if (["disconnected", "offline", "not_connected", "inactive"].includes(state)) {
    return false;
  }

  return null;
}

function getXrealHardIdentityKeys(device) {
  return [
    device?.socketId,
    device?.deviceId,
    device?.id,
    device?.serialNumber,
    device?.macAddress,
    device?.udid,
  ]
    .map(normalizeXrealIdentity)
    .filter(Boolean)
    .map((value) => `id:${value}`);
}

function hasStableXrealIdentity(device) {
  const explicitIdentity = [
    device?.deviceId,
    device?.serialNumber,
    device?.macAddress,
    device?.udid,
  ].some((value) => normalizeXrealIdentity(value));
  const socketId = String(device?.socketId || "").trim().toLowerCase();
  return explicitIdentity || socketId.startsWith("unity-xreal-");
}

function xrealIdentityMatches(first, second) {
  const firstKeys = getXrealHardIdentityKeys(first);
  const secondKeys = getXrealHardIdentityKeys(second);
  if (firstKeys.some((key) => secondKeys.includes(key))) return true;

  const firstName = normalizeXrealDisplayName(first);
  const secondName = normalizeXrealDisplayName(second);
  if (!firstName || firstName !== secondName) return false;

  // The Unity reporter and the status heartbeat may expose different
  // transport ids for one configured Beam. Its dashboard name is the stable
  // user-facing alias, so collapse the duplicate before rendering cards.
  return true;
}

function isXrealDeviceConnected(device) {
  return getXrealConnectionState(device) === true;
}

function normalizeXrealDeviceList(devices) {
  const unique = [];
  (Array.isArray(devices) ? devices : []).forEach((device) => {
    if (!device || typeof device !== "object") return;

    const matchIndex = unique.findIndex((entry) =>
      xrealIdentityMatches(entry.device, device)
    );
    const previous = matchIndex >= 0 ? unique[matchIndex].device : null;
    const incomingConnection = getXrealConnectionState(device);
    const previousConnection = getXrealConnectionState(previous);
    const connected = incomingConnection ?? previousConnection ?? false;

    const merged = {
      ...(previous || {}),
      ...device,
      monitorLayout: device.monitorLayout || previous?.monitorLayout || null,
      connected,
      status: connected ? 1 : 0,
      deviceName: device.deviceName || previous?.deviceName || "HXTEND Glasses",
      name: device.name || previous?.name || device.deviceName || previous?.deviceName || "HXTEND Glasses",
    };

    // jc_api and the connection reporter can publish different fields for
    // one Beam Pro. Keep the union as one card while retaining the freshest
    // monitor layout and connection state.
    if (matchIndex >= 0) unique[matchIndex] = { device: merged };
    else unique.push({ device: merged });
  });

  return unique.map((entry) => entry.device);
}

function getDashboardXrealSocketId(device) {
  const explicitSocketId = String(device?.socketId || "").trim();
  if (explicitSocketId) return explicitSocketId;

  const deviceId = getDashboardXrealDeviceId(device);
  if (!deviceId) return "";
  return /^unity-xreal-/i.test(deviceId) ? deviceId : `unity-xreal-${deviceId}`;
}

function resolveDashboardXrealCommandIdentity(devices, requestedId, fallbackDevice) {
  const requested = normalizeXrealIdentity(requestedId);
  const candidates = Array.isArray(devices) ? devices : [];
  const matched = requested
    ? candidates.find((device) =>
        [
          device?.deviceId,
          device?.socketId,
          device?.id,
          device?.serialNumber,
          device?.macAddress,
          device?.udid,
        ]
          .map(normalizeXrealIdentity)
          .filter(Boolean)
          .includes(requested)
      )
    : null;
  const fallbackMatches =
    !!fallbackDevice &&
    [
      fallbackDevice?.deviceId,
      fallbackDevice?.socketId,
      fallbackDevice?.id,
      fallbackDevice?.serialNumber,
      fallbackDevice?.macAddress,
      fallbackDevice?.udid,
    ]
      .map(normalizeXrealIdentity)
      .filter(Boolean)
      .includes(requested);
  const device = matched ||
    (requested
      ? fallbackMatches
        ? fallbackDevice
        : null
      : fallbackDevice || candidates.find(isXrealDeviceConnected) || null);
  const deviceId = getDashboardXrealDeviceId(device) || String(requestedId || "").trim();

  return {
    deviceId,
    socketId: getDashboardXrealSocketId(device),
    deviceName: getXrealDeviceName(device),
  };
}

function isUsableRuntimeXrealIdentity(identity) {
  if (!String(identity?.deviceId || "").trim()) return false;

  const values = [identity?.deviceId, identity?.socketId, identity?.deviceName]
    .map((value) => String(value || "").trim().toLowerCase())
    .filter(Boolean);

  if (values.length === 0) return false;

  // The gateway fallback represents the network bridge, not the Unity
  // runtime that consumes scene-control commands. Broadcast in that case so
  // the active editor/runtime bridge can claim the speech command.
  return !values.some((value) => value.includes("xreal-gate") || value.includes("gateway"));
}

function getLayoutMonitorCount(layout) {
  const preset = XR_LAYOUT_PRESETS[layout?.preset];
  if (preset?.monitorCount) return preset.monitorCount;
  const count = Array.isArray(layout?.monitors) ? layout.monitors.length : 0;
  return Math.min(MAX_DASHBOARD_MONITORS, Math.max(1, count || DEFAULT_XR_LAYOUT.monitorCount));
}

function getLayoutPresetCount(preset) {
  const idMatch = String(preset?.id || "").match(/layout-(\d+)-/i);
  const idCount = idMatch ? Number(idMatch[1]) : 0;
  const count = idCount || preset?.monitorCount || preset?.monitors?.length || 1;
  return Math.min(MAX_DASHBOARD_MONITORS, Math.max(1, Number(count) || 1));
}

function getFirstLayoutPresetForCount(count) {
  return (
    XR_LAYOUT_PRESET_GROUPS.find((group) => group.count === Number(count))?.presets?.[0] ||
    DEFAULT_XR_LAYOUT
  );
}

function getDefaultPlan() {
  return PLAN_DEFINITIONS.basic;
}

function createMonitorLayoutForPlan(planId) {
  return Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => ({
    id: `monitor-${index + 1}`,
    title: "",
    locked: false,
    rtspUrl: "",
    feedUrl: buildMonitorFeedUrl(`monitor-${index + 1}`),
  }));
}

function getAllowedMonitorIdsByPlan(planId) {
  return Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => `monitor-${index + 1}`);
}

function getBrowserLocalStorage() {
  if (typeof window === "undefined" || !window.localStorage) return null;

  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

function getLocalStorageItem(key) {
  const storage = getBrowserLocalStorage();
  if (!storage) return null;

  try {
    return storage.getItem(key);
  } catch {
    return null;
  }
}

function setLocalStorageItem(key, value) {
  const storage = getBrowserLocalStorage();
  if (!storage) return;

  try {
    storage.setItem(key, value);
  } catch {}
}

function normalizePort(value, fallback) {
  if (typeof value === "number" && Number.isFinite(value)) return value;
  if (typeof value === "string" && /^\d+$/.test(value)) return Number(value);
  return fallback;
}

function normalizeProcessorEntry(monitorId, entry) {
  const defaultPort = 0;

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
    getLocalStorageItem("session.planId") ||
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
        title: normalizeMonitorTitleInput(base.id, item?.title),
        locked: base.locked,
        rtspUrl: isRtspDashboardMonitor(base.id)
          ? normalizeRtspUrl(item?.rtspUrl || item?.streamUrl || item?.unityUrl || "")
          : "",
        feedUrl: isHttpFeedDashboardMonitor(base.id)
          ? normalizeMonitorFeedUrl(base.id)
          : "",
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

function clampNumber(value, fallback, min, max) {
  const numberValue =
    typeof value === "number"
      ? value
      : typeof value === "string" && value.trim() !== ""
      ? Number(value)
      : NaN;

  if (!Number.isFinite(numberValue)) return fallback;
  return Math.min(max, Math.max(min, numberValue));
}

function normalizeXrLayout(rawLayout = {}, options = {}) {
  const requestedPreset = XR_LAYOUT_PRESET_ALIASES[rawLayout?.preset] || rawLayout?.preset;
  const preset = XR_LAYOUT_PRESETS[requestedPreset]
    ? requestedPreset
    : DEFAULT_XR_LAYOUT.id;
  const presetMonitors = XR_LAYOUT_PRESETS[preset].monitors;
  const rawMonitors = Array.isArray(rawLayout?.monitors)
    ? rawLayout.monitors
    : [];
  const byId = new Map(rawMonitors.map((item) => [item?.id, item]));
  const preserveSparse = options?.preserveSparse === true;
  const sourceMonitors = preserveSparse
    ? rawMonitors
        .map((item) => {
          const fallback = presetMonitors.find((monitor) => monitor.id === item?.id);
          return fallback ? { fallback, item } : null;
        })
        .filter(Boolean)
    : presetMonitors.map((fallback) => ({
        fallback,
        item: byId.get(fallback.id) || {},
      }));

  return {
    preset,
    monitors: sourceMonitors.map(({ fallback, item }) => {
      const title =
        typeof item?.title === "string"
          ? item.title.trim()
          : typeof fallback?.title === "string"
            ? fallback.title.trim()
            : "";
      return {
        id: fallback.id,
        title,
        x: clampNumber(item.x, fallback.x, -6.8, 6.8),
        y: clampNumber(item.y, fallback.y, -0.8, 1.0),
        z: clampNumber(item.z, fallback.z || XR_LAYOUT_DISTANCE, 1.8, 4.6),
        inches: Math.round(clampNumber(item.inches, fallback.inches, 43, 150)),
        rotation: clampNumber(item.rotation, fallback.rotation || 0, -180, 180),
        orientation: String(item.orientation || fallback.orientation || "landscape").toLowerCase() === "portrait"
          ? "portrait"
          : "landscape",
      };
    }),
  };
}

function normalizeXrLayoutsByDevice(rawLayouts) {
  if (!rawLayouts || typeof rawLayouts !== "object" || Array.isArray(rawLayouts)) {
    return {};
  }

  return Object.entries(rawLayouts).reduce((result, [rawDeviceId, rawLayout]) => {
    const deviceKey = normalizeXrealIdentity(rawDeviceId);
    if (!deviceKey) return result;
    result[deviceKey] = normalizeXrLayout(rawLayout);
    return result;
  }, {});
}

function applyMonitorLayoutTitlesToXrLayout(layout, monitorLayout = []) {
  const titlesById = new Map(
    (Array.isArray(monitorLayout) ? monitorLayout : []).map((item) => [
      item?.id,
      typeof item?.title === "string" ? item.title.trim() : "",
    ])
  );

  return {
    ...layout,
    monitors: (layout?.monitors || []).map((monitor) => ({
      ...monitor,
      title: titlesById.get(monitor.id) || monitor.title || "",
    })),
  };
}

function filterXrLayoutForActiveMonitors(layout, activeMonitorIds = []) {
  const normalized = normalizeXrLayout(layout, { preserveSparse: true });
  const activeSet = new Set(
    (Array.isArray(activeMonitorIds) ? activeMonitorIds : [])
      .map((id) => String(id || "").trim())
      .filter(Boolean)
  );

  if (activeSet.size === 0) {
    return {
      ...normalized,
      monitors: [],
    };
  }

  return {
    ...normalized,
    monitors: normalized.monitors.filter((item) => activeSet.has(item.id)),
  };
}

function getActiveMonitorIdsFromDashboardConfig(config) {
  const plan = normalizePlan(config?.plan);
  const monitorLayout = normalizeMonitorLayout(config?.monitorLayout, plan.id);
  const xrCount = getLayoutMonitorCount(normalizeXrLayout(config?.xrLayout));

  return monitorLayout
    .filter((item) => {
      if (!item || item.locked) return false;

      const monitorNumber = getMonitorNumber(item.id);
      if (monitorNumber < 1 || monitorNumber > xrCount) return false;
      return hasConfiguredMonitorSource(item);
    })
    .map((item) => item.id);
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
    xrLayout: normalizeXrLayout(rawConfig?.xrLayout),
    xrLayoutsByDevice: normalizeXrLayoutsByDevice(rawConfig?.xrLayoutsByDevice),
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
    .map((item) => `${item.id}:${item.title}:${item.locked}:${item.feedUrl || ""}:${item.rtspUrl || ""}`)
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

  const xrSignature = (normalized.xrLayout?.monitors || [])
    .map((item) => `${item.id}:${item.x}:${item.y}:${item.z}:${item.inches}`)
    .join("|");

  const deviceLayoutSignature = Object.keys(normalized.xrLayoutsByDevice || {})
    .sort()
    .map((deviceId) => {
      const layout = normalized.xrLayoutsByDevice[deviceId];
      const monitors = (layout?.monitors || [])
        .map((item) => `${item.id}:${item.x}:${item.y}:${item.z}:${item.inches}`)
        .join("|");
      return `${deviceId}:${layout?.preset || ""}:${monitors}`;
    })
    .join("|");

  return `${normalized.plan.id}__${layoutSignature}__${processorSignature}__${normalized.xrLayout?.preset || ""}__${xrSignature}__${deviceLayoutSignature}`;
}

function areXrLayoutsEqual(firstLayout, secondLayout) {
  return JSON.stringify(normalizeXrLayout(firstLayout)) ===
    JSON.stringify(normalizeXrLayout(secondLayout));
}

function buildMonitorPreviewFeedUrl(monitorId, rtspUrl = "", feedUrl = "") {
  const urls = buildMonitorPreviewFeedUrls(monitorId, rtspUrl, feedUrl);
  return urls[0] || "";
}

function buildMonitorRtspSnapshotPreviewUrl(monitorId, rtspUrl) {
  const normalized = normalizeRtspUrl(rtspUrl);
  if (!isRtspDashboardMonitor(monitorId) || !normalized) return "";

  const params = new URLSearchParams({
    monitorId,
    url: normalized,
    width: "640",
    quality: "7",
  });

  return `/api/hxtend/snapshot?${params.toString()}`;
}

function buildMonitorPreviewFeedUrls(monitorId, rtspUrl = "", feedUrl = "") {
  if (isHttpFeedDashboardMonitor(monitorId)) {
    const directFeedUrl = normalizeMonitorFeedUrl(monitorId);
    return directFeedUrl ? [directFeedUrl] : [];
  }

  const rtspPreviewUrl = buildMonitorRtspSnapshotPreviewUrl(monitorId, rtspUrl);
  return rtspPreviewUrl ? [rtspPreviewUrl] : [];
}

function withStreamRefreshToken(url, token) {
  if (!url) return "";
  const separator = url.includes("?") ? "&" : "?";
  return `${url}${separator}_t=${encodeURIComponent(token || Date.now())}`;
}

function canPreviewMonitorFeed(monitorId, locked) {
  return !locked && (isHttpFeedDashboardMonitor(monitorId) || isRtspDashboardMonitor(monitorId));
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
  xrLayout: DEFAULT_XR_LAYOUT,
  xrLayoutsByDevice: {},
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

function SectionHeader({ title, subtitle, action = null, className }) {
  return (
    <Stack
      className={className}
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

function evenlySpacedSlots(count, top = 50, leftStart = 16, leftEnd = 84, rotateStart = 0, rotateEnd = 0) {
  if (count <= 1) return [{ left: 50, top, rotate: 0 }];
  return Array.from({ length: count }, (_, index) => ({
    left: leftStart + ((leftEnd - leftStart) * index) / (count - 1),
    top,
    rotate: rotateStart + ((rotateEnd - rotateStart) * index) / (count - 1),
  }));
}

function gridSlots(rows, columns, count, topStart = 36, topStep = 30, leftStep = 19) {
  const slots = [];
  for (let index = 0; index < count; index += 1) {
    const row = Math.floor(index / columns);
    const col = index % columns;
    const usedColumns = Math.min(columns, count - row * columns);
    const rowWidth = (usedColumns - 1) * leftStep;
    slots.push({
      left: 50 - rowWidth / 2 + col * leftStep,
      top: topStart + row * topStep,
      rotate: 0,
    });
  }
  return slots.slice(0, rows * columns);
}

function splitRowsSlots(topCount, bottomCount, options = {}) {
  const {
    top = 36,
    bottom = 66,
    leftStart = 22,
    leftEnd = 78,
    rotateRange = 0,
    bottomOffset = 0,
  } = options;
  return [
    ...evenlySpacedSlots(topCount, top, leftStart, leftEnd, -rotateRange, rotateRange),
    ...evenlySpacedSlots(
      bottomCount,
      bottom,
      leftStart + bottomOffset,
      leftEnd - bottomOffset,
      -rotateRange,
      rotateRange
    ),
  ];
}

function previewLineSlots(count, top = 53, rotateRange = 0) {
  const spreads = {
    1: [50, 50],
    2: [37, 63],
    3: [28, 72],
    4: [20, 80],
    5: [15, 85],
    6: [12, 88],
    7: [10, 90],
    8: [8, 92],
    9: [7, 93],
    10: [6, 94],
  };
  const [leftStart, leftEnd] = spreads[count] || [16, 84];
  return evenlySpacedSlots(count, top, leftStart, leftEnd, -rotateRange, rotateRange);
}

function previewRowsSlots(rowCounts, options = {}) {
  const {
    topStart = 33,
    rowGap = 36,
    leftStart = 18,
    leftEnd = 82,
    rotateRange = 0,
  } = options;

  return rowCounts.flatMap((columns, rowIndex) => {
    const padding = Math.max(0, (4 - columns) * 5.5);
    return evenlySpacedSlots(
      columns,
      topStart + rowIndex * rowGap,
      leftStart + padding,
      leftEnd - padding,
      -rotateRange,
      rotateRange
    );
  });
}

function getLayoutPreviewScreenWidth(count, variant) {
  if (variant === "A") {
    return {
      1: 22,
      2: 15.5,
      3: 11.2,
      4: 8.6,
      5: 7.1,
      6: 6.2,
      7: 5.5,
      8: 5,
      9: 4.6,
      10: 4.2,
    }[count] || 8;
  }

  if (count <= 1) return 21;
  if (count === 2) return 15.5;
  if (count === 3) return 12.2;
  if (count === 4) return 10.4;
  if (count === 5) return 9.2;
  if (count === 6) return 8.2;
  if (count === 7) return 7.4;
  return 6.7;
}

function getLayoutPreviewSlots(count, variant) {
  const monitorCount = Math.max(1, Math.min(MAX_DASHBOARD_MONITORS, Number(count) || 1));

  if (variant === "A") {
    return previewLineSlots(monitorCount, 56, 0);
  }

  if (variant === "B") {
    if (monitorCount <= 3) {
      return previewLineSlots(monitorCount, 56, monitorCount === 1 ? 0 : 5).map((slot, index) => ({
        ...slot,
        rotate: index === 0 ? -5 : index === monitorCount - 1 ? 5 : 0,
      }));
    }

    const rowMap = {
      4: [2, 2],
      5: [3, 2],
      6: [3, 3],
      7: [4, 3],
      8: [4, 4],
      9: [5, 4],
      10: [5, 5],
    };
    return previewRowsSlots(rowMap[monitorCount] || [monitorCount], {
      topStart: 34,
      rowGap: 36,
      leftStart: 14,
      leftEnd: 86,
    });
  }

  if (variant === "C") {
    const custom = {
      1: [{ left: 50, top: 51, rotate: 0 }],
      2: [{ left: 50, top: 34, rotate: 0 }, { left: 50, top: 72, rotate: 0 }],
      3: previewRowsSlots([1, 2], { topStart: 30, rowGap: 40, leftStart: 17, leftEnd: 83 }),
      4: previewRowsSlots([2, 2], { topStart: 32, rowGap: 39, leftStart: 19, leftEnd: 81 }),
      5: previewRowsSlots([2, 3], { topStart: 32, rowGap: 39, leftStart: 13, leftEnd: 87 }),
      6: previewRowsSlots([3, 3], { topStart: 32, rowGap: 39, leftStart: 13, leftEnd: 87 }),
      7: previewRowsSlots([1, 2, 4], { topStart: 20, rowGap: 29, leftStart: 13, leftEnd: 87 }),
      8: previewRowsSlots([4, 4], { topStart: 32, rowGap: 39, leftStart: 13, leftEnd: 87, rotateRange: 3 }),
      9: previewRowsSlots([5, 4], { topStart: 30, rowGap: 38, leftStart: 9, leftEnd: 91, rotateRange: 2 }),
      10: previewRowsSlots([5, 5], { topStart: 30, rowGap: 38, leftStart: 9, leftEnd: 91, rotateRange: 2 }),
    };
    return custom[monitorCount] || evenlySpacedSlots(monitorCount);
  }

  const custom = {
    1: [{ left: 50, top: 53, rotate: 0, stand: true }],
    2: [{ left: 50, top: 33, rotate: 0 }, { left: 50, top: 72, rotate: 0 }],
      3: [
        { left: 29, top: 63, rotate: 0 },
        { left: 50, top: 38, rotate: 0, portrait: true },
        { left: 71, top: 63, rotate: 0 },
      ],
    4: previewRowsSlots([1, 2, 1], { topStart: 19, rowGap: 31, leftStart: 16, leftEnd: 84 }),
    5: previewRowsSlots([1, 3, 1], { topStart: 18, rowGap: 31, leftStart: 13, leftEnd: 87 }),
    6: [{ left: 34, top: 22, rotate: 0 }, { left: 68, top: 22, rotate: 0 }, { left: 34, top: 50, rotate: 0 }, { left: 68, top: 50, rotate: 0 }, { left: 34, top: 78, rotate: 0 }, { left: 68, top: 78, rotate: 0 }],
    7: previewRowsSlots([2, 3, 2], { topStart: 19, rowGap: 31, leftStart: 12, leftEnd: 88 }),
    8: previewRowsSlots([3, 2, 3], { topStart: 19, rowGap: 31, leftStart: 12, leftEnd: 88 }),
    9: previewRowsSlots([2, 2, 3, 2], { topStart: 12, rowGap: 24, leftStart: 14, leftEnd: 86 }),
    10: previewRowsSlots([2, 3, 3, 2], { topStart: 12, rowGap: 24, leftStart: 14, leftEnd: 86 }),
  };
  return custom[monitorCount] || evenlySpacedSlots(monitorCount);
}

function LayoutPresetTile({ preset, selected, onClick }) {
  const monitorCount = getLayoutPresetCount(preset);
  const variant = String(preset.id || "").split("-").pop().toUpperCase();
  const previewSlots = getLayoutPreviewSlots(monitorCount, variant);
  const screenWidth = getLayoutPreviewScreenWidth(monitorCount, variant);

  return (
    <Button
      onClick={onClick}
      variant="outlined"
      aria-pressed={selected}
      sx={{
        minHeight: { xs: 138, sm: 152 },
        borderRadius: "12px",
        p: { xs: 0.72, sm: 0.86 },
        textTransform: "none",
        display: "flex",
        flexDirection: "column",
        gap: 0.85,
        alignItems: "stretch",
        borderColor: selected ? "#2563eb" : "#d9e4e8",
        background: selected ? "#eff6ff" : "#ffffff",
        boxShadow: selected
          ? "0 12px 24px rgba(37,99,235,0.14)"
          : "0 6px 16px rgba(15,23,42,0.05)",
        "&:hover": {
          background: selected ? "#dbeafe" : "#f8fcfd",
          borderColor: "#2563eb",
          transform: "translateY(-1px)",
        },
        transition: "all 0.16s ease",
      }}
    >
      <Box
        sx={{
          height: { xs: 86, sm: 98 },
          borderRadius: "10px",
          background:
            "radial-gradient(circle at 50% 100%, rgba(191,219,254,0.42), transparent 60%), linear-gradient(180deg, #ffffff, #f8fbff)",
          position: "relative",
          overflow: "hidden",
          border: selected ? "1px solid #93c5fd" : "1px solid #e5edf0",
          boxShadow: "inset 0 1px 0 rgba(255,255,255,0.9)",
        }}
      >
        {previewSlots.map((slot, index) => {
          return (
          <Box
            key={`${preset.id}-${index}`}
            sx={{
              position: "absolute",
              left: `${slot.left}%`,
              top: `${slot.top}%`,
              width: `${slot.portrait ? screenWidth * 0.62 : screenWidth}%`,
              transform: `translate(-50%, -50%) rotate(${slot.rotate || 0}deg)`,
              transformOrigin: "50% 50%",
              aspectRatio: slot.portrait ? "0.74 / 1" : "1.72 / 1",
              borderRadius: "4px",
              background:
                "linear-gradient(145deg, #ffffff 0%, #e5e7e3 62%, #cfd4ce 100%)",
              border: "1px solid rgba(148,163,184,0.72)",
              boxShadow:
                "0 7px 12px rgba(15,23,42,0.14), inset 0 1px 0 rgba(255,255,255,0.92)",
              pointerEvents: "none",
              overflow: "visible",
              p: "3px",
            }}
          >
            <Box
              sx={{
                width: "100%",
                height: slot.portrait ? "84%" : "73%",
                position: "relative",
                zIndex: 1,
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                gap: "3px",
                borderRadius: "2px",
                background:
                  "radial-gradient(circle at 50% 50%, #161616 0%, #060606 68%, #010101 100%)",
                border: "1px solid rgba(15,23,42,0.84)",
                overflow: "hidden",
                "&:after": {
                  content: '""',
                  position: "absolute",
                  inset: 0,
                  background:
                    "linear-gradient(135deg, rgba(255,255,255,0.09), transparent 40%)",
                },
              }}
            >
            </Box>
            <Box
              sx={{
                height: slot.portrait ? "16%" : "27%",
                display: "flex",
                alignItems: "center",
                justifyContent: "space-between",
                gap: "2px",
                px: "2px",
                position: "relative",
                zIndex: 1,
              }}
            >
              <Stack direction="row" spacing="1px" sx={{ alignItems: "center" }}>
                {[0, 1, 2].map((line) => (
                  <Box
                    key={line}
                    sx={{
                      width: "4px",
                      height: "1.5px",
                      borderRadius: "999px",
                      background: "#4aa3dc",
                    }}
                  />
                ))}
              </Stack>
              <Typography
                component="span"
                sx={{
                  color: "#475569",
                  fontFamily: "Georgia, serif",
                  fontSize: "0.22rem",
                  lineHeight: 1,
                  letterSpacing: "0.14em",
                  whiteSpace: "nowrap",
                  display: { xs: "none", sm: "inline" },
                }}
              >
                STERIS
              </Typography>
            </Box>
            <Box
              sx={{
                position: "absolute",
                left: "50%",
                bottom: "-7px",
                transform: "translateX(-50%)",
                width: "15%",
                height: "6px",
                borderRadius: "1px",
                background: "linear-gradient(180deg, #252a2f, #0f172a)",
                boxShadow: "0 2px 3px rgba(15,23,42,0.16)",
                display: slot.portrait ? "none" : "block",
              }}
            />
            <Box
              sx={{
                position: "absolute",
                left: "50%",
                bottom: "-10px",
                transform: "translateX(-50%)",
                width: "34%",
                height: "3px",
                borderRadius: "999px",
                background: "linear-gradient(90deg, #cbd5e1, #111827, #cbd5e1)",
                opacity: 0.8,
                display: slot.portrait ? "none" : "block",
              }}
            />
          </Box>
          );
        })}
      </Box>

      <Typography
        sx={{
          color: selected ? "#1d4ed8" : "#172033",
          fontWeight: 800,
          fontSize: { xs: "0.9rem", sm: "1rem" },
          lineHeight: 1.2,
          textAlign: "center",
        }}
      >
        {preset.name}
      </Typography>
    </Button>
  );
}

function XrMonitorMapPanel({
  layout,
  activeMonitorIds = [],
  selectedMonitorId,
  onSelectMonitor,
  onMoveMonitor,
  onDragStateChange,
}) {
  const mapRef = React.useRef(null);
  const draggingMonitorIdRef = React.useRef(null);
  const pointerStartRef = React.useRef(null);
  const pointerMovedRef = React.useRef(false);
  const normalizedLayout = normalizeXrLayout(layout, { preserveSparse: true });
  const activeIds = (Array.isArray(activeMonitorIds) ? activeMonitorIds : []).filter(Boolean);
  const layoutById = new Map((normalizedLayout.monitors || []).map((monitor) => [monitor.id, monitor]));
  const fallbackLayout = normalizeXrLayout(
    {
      preset: getFirstLayoutPresetForCount(Math.max(1, activeIds.length)).id,
      monitors: normalizedLayout.monitors || [],
    },
    { preserveSparse: true }
  );
  const fallbackById = new Map((fallbackLayout.monitors || []).map((monitor) => [monitor.id, monitor]));
  const monitors = activeIds.map(
    (id) =>
      layoutById.get(id) ||
      fallbackById.get(id) || {
        id,
        x: 0,
        y: 0,
        z: XR_LAYOUT_DISTANCE,
        inches: 43,
        rotation: 0,
        orientation: "landscape",
      }
  );

  const handlePointerMove = (event, monitorId) => {
    event.preventDefault?.();
    if (event.type === "pointerdown") {
      draggingMonitorIdRef.current = monitorId;
      pointerStartRef.current = { x: event.clientX, y: event.clientY };
      pointerMovedRef.current = false;
      event.currentTarget.setPointerCapture?.(event.pointerId);
      return;
    } else if (draggingMonitorIdRef.current !== monitorId) {
      return;
    }

    if (!pointerMovedRef.current) {
      const start = pointerStartRef.current;
      const deltaX = start ? event.clientX - start.x : 0;
      const deltaY = start ? event.clientY - start.y : 0;
      if (deltaX * deltaX + deltaY * deltaY < 16) return;
      pointerMovedRef.current = true;
      onDragStateChange?.(true);
    }

    const rect = mapRef.current?.getBoundingClientRect();
    if (!rect) return;

    const xPercent = (event.clientX - rect.left) / rect.width;
    const yPercent = (event.clientY - rect.top) / rect.height;
    const x = Number(((xPercent - 0.5) * 2.6).toFixed(2));
    const z = Number((1.95 + (1 - yPercent) * 2.15).toFixed(2));
    onMoveMonitor?.(monitorId, { x, z });
  };

  const stopDraggingMonitor = React.useCallback((event) => {
    draggingMonitorIdRef.current = null;
    pointerStartRef.current = null;
    pointerMovedRef.current = false;
    onDragStateChange?.(false);
    try {
      event.currentTarget.releasePointerCapture?.(event.pointerId);
    } catch (_) {
      // Pointer capture is optional and not supported consistently across every viewer.
    }
  }, [onDragStateChange]);

  return (
    <Box
      sx={{
        borderRadius: "12px",
        border: "1px solid rgba(14,165,233,0.24)",
        background:
          "radial-gradient(circle at 50% 100%, rgba(14,165,233,0.24), transparent 48%), #06131d",
        p: 1.2,
        boxShadow: "inset 0 0 0 1px rgba(125,211,252,0.08)",
      }}
    >
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
        <Typography sx={{ color: "#e0f7ff", fontWeight: 950, fontSize: "0.82rem" }}>
          Spatial Monitor
        </Typography>
        <Chip
          size="small"
          label="Live sync"
          sx={{ background: "rgba(14,165,233,0.18)", color: "#bae6fd", fontWeight: 900 }}
        />
      </Stack>

      <Box
        ref={mapRef}
        sx={{
          height: 210,
          borderRadius: "10px",
          position: "relative",
          overflow: "hidden",
          border: "1px solid rgba(56,189,248,0.35)",
          background:
            "linear-gradient(rgba(56,189,248,0.16) 1px, transparent 1px), linear-gradient(90deg, rgba(56,189,248,0.16) 1px, transparent 1px), #04111a",
          backgroundSize: "42px 42px",
          touchAction: "none",
        }}
      >
        <Box
          sx={{
            position: "absolute",
            left: "50%",
            bottom: 18,
            width: 178,
            height: 178,
            transform: "translateX(-50%)",
            clipPath: "polygon(50% 100%, 19% 0%, 81% 0%)",
            background: "linear-gradient(0deg, rgba(20,184,166,0.34), rgba(14,165,233,0.08))",
            border: "1px solid rgba(34,211,238,0.35)",
          }}
        />
        <Box
          sx={{
            position: "absolute",
            left: "50%",
            bottom: 8,
            width: 64,
            height: 28,
            transform: "translateX(-50%)",
            borderRadius: "16px 16px 10px 10px",
            background: "linear-gradient(180deg, rgba(226,249,255,0.96), rgba(124,176,188,0.92))",
            boxShadow: "0 0 24px rgba(34,211,238,0.34)",
            "&:before, &:after": {
              content: '""',
              position: "absolute",
              top: 6,
              width: 24,
              height: 14,
              border: "2px solid rgba(8,47,73,0.88)",
              background: "rgba(5,17,25,0.28)",
            },
            "&:before": {
              left: 6,
              borderRadius: "8px 5px 8px 5px",
            },
            "&:after": {
              right: 6,
              borderRadius: "5px 8px 5px 8px",
            },
          }}
        >
          <Box
            sx={{
              position: "absolute",
              left: "50%",
              top: 13,
              width: 12,
              height: 3,
              transform: "translateX(-50%)",
              background: "rgba(8,47,73,0.9)",
              borderRadius: 999,
            }}
          />
        </Box>

        {monitors.length === 0 ? (
          <Box
            sx={{
              position: "absolute",
              inset: 0,
              display: "grid",
              placeItems: "center",
              color: "#bae6fd",
              fontWeight: 900,
              textAlign: "center",
              px: 2,
            }}
          >
            No active monitors in glasses
          </Box>
        ) : null}

        {monitors.map((monitor) => {
          const x = `${50 + clampNumber(monitor.x, 0, -6.8, 6.8) * 6.8}%`;
          const y = `${80 - ((clampNumber(monitor.z, XR_LAYOUT_DISTANCE, 1.8, 4.6) - 1.8) / 2.8) * 64}%`;
          const selected = selectedMonitorId === monitor.id;
          const number = monitor.id.replace("monitor-", "");
          const portrait =
            String(monitor.orientation || "").toLowerCase() === "portrait" ||
            (Math.abs(Number(monitor.rotation) || 0) % 180) >= 45 &&
              (Math.abs(Number(monitor.rotation) || 0) % 180) <= 135;

          return (
            <Box
              key={monitor.id}
              onPointerDown={(event) => {
                event.preventDefault?.();
                event.currentTarget.setPointerCapture?.(event.pointerId);
                onSelectMonitor?.(monitor.id);
                handlePointerMove(event, monitor.id);
              }}
              onPointerMove={(event) => {
                event.preventDefault?.();
                handlePointerMove(event, monitor.id);
              }}
              onPointerUp={stopDraggingMonitor}
              onPointerCancel={stopDraggingMonitor}
              onLostPointerCapture={stopDraggingMonitor}
              sx={{
                position: "absolute",
                left: x,
                top: y,
                width: portrait ? 34 : 54,
                aspectRatio: portrait ? "0.72 / 1" : "16 / 9",
                transform: "translate(-50%, -50%)",
                borderRadius: "5px",
                background: selected ? "#e0f2fe" : "#0b1b27",
                border: selected ? "2px solid #38bdf8" : "1px solid rgba(125,211,252,0.72)",
                color: selected ? "#0f172a" : "#e0f7ff",
                fontWeight: 950,
                display: "grid",
                placeItems: "center",
                cursor: "grab",
                boxShadow: selected
                  ? "0 0 22px rgba(56,189,248,0.5)"
                  : "0 8px 18px rgba(0,0,0,0.28)",
              }}
            >
              {number}
            </Box>
          );
        })}
      </Box>

    </Box>
  );
}

function ShareFilesPanel({
  patientName,
  onPatientNameChange,
  cases,
  pendingFiles,
  loading,
  preparing,
  status,
  onUpload,
  onSend,
  onRemove,
}) {
  const fileInputRef = React.useRef(null);
  const activeCase = Array.isArray(cases) ? cases[0] : null;
  const readyFiles = Array.isArray(pendingFiles) ? pendingFiles : [];
  const canSend = readyFiles.length > 0 || !!activeCase;
  const statusPalette = {
    success: {
      background: "#ecfdf5",
      border: "#86efac",
      color: "#166534",
    },
    error: {
      background: "#fef2f2",
      border: "#fca5a5",
      color: "#991b1b",
    },
    info: {
      background: "#eff6ff",
      border: "#93c5fd",
      color: "#1e40af",
    },
  };
  const statusStyle = statusPalette[status?.variant] || statusPalette.info;

  return (
    <Box
      sx={{
        borderRadius: "14px",
        border: "1px solid rgba(14,165,233,0.18)",
        background:
          "linear-gradient(135deg, rgba(14,165,233,0.08), rgba(15,23,42,0.02)), #f8fbff",
        p: { xs: 1.2, sm: 1.6 },
      }}
    >
      <Stack spacing={1.7}>
        <SectionHeader
          title="Share files"
          subtitle="Upload patient images or PDF references. They appear in the glasses as lightweight spatial panels on the right side."
          action={
            <Stack
              direction={{ xs: "column", sm: "row" }}
              spacing={1}
              sx={{ width: { xs: "100%", md: "auto" } }}
            >
              <Button
                variant="outlined"
                startIcon={<UploadFile />}
                disabled={loading || preparing || !patientName.trim()}
                onClick={() => fileInputRef.current?.click()}
                sx={{
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 950,
                  borderColor: "rgba(14,165,233,0.42)",
                  color: "#0369a1",
                  background: "#ffffff",
                  width: { xs: "100%", md: "auto" },
                  "&:hover": {
                    borderColor: "#0284c7",
                    background: "#f0f9ff",
                  },
                }}
              >
                {preparing ? "Preparing..." : "Choose file"}
              </Button>

              <Button
                variant="contained"
                disabled={loading || preparing || !canSend}
                onClick={onSend}
                sx={{
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 950,
                  background: canSend ? "#2563eb" : "#cbd5e1",
                  boxShadow: canSend
                    ? "0 12px 24px rgba(37,99,235,0.2)"
                    : "none",
                  width: { xs: "100%", md: "auto" },
                  "&:hover": { background: canSend ? "#1d4ed8" : "#cbd5e1" },
                }}
              >
                {loading ? "Sending..." : "Send to glasses"}
              </Button>
            </Stack>
          }
        />

        <input
          ref={fileInputRef}
          type="file"
          accept="image/*,application/pdf,.pdf"
          multiple
          hidden
          onChange={onUpload}
        />

        <TextField
          label="Patient name"
          value={patientName}
          onChange={(event) => onPatientNameChange(event.target.value)}
          fullWidth
          size="small"
          sx={{
            "& .MuiOutlinedInput-root": {
              borderRadius: "10px",
              background: "#ffffff",
              fontWeight: 800,
            },
          }}
        />

        {status?.message ? (
          <Box
            sx={{
              borderRadius: "12px",
              border: `1px solid ${statusStyle.border}`,
              background: statusStyle.background,
              color: statusStyle.color,
              px: 1.2,
              py: 1,
              fontWeight: 900,
              fontSize: "0.86rem",
              boxShadow: "0 10px 22px rgba(15,23,42,0.04)",
            }}
          >
            {status.message}
          </Box>
        ) : null}

        {preparing || loading ? (
          <Box>
            <LinearProgress
              sx={{
                height: 8,
                borderRadius: 999,
                background: "#dbeafe",
                "& .MuiLinearProgress-bar": {
                  background: "linear-gradient(90deg,#06b6d4,#2563eb)",
                },
              }}
            />
            <Typography
              sx={{
                mt: 0.8,
                color: "#64748b",
                fontWeight: 800,
                fontSize: "0.78rem",
              }}
            >
              {preparing ? "Rendering PDF pages and optimizing images..." : "Syncing with glasses..."}
            </Typography>
          </Box>
        ) : null}

        {readyFiles.length > 0 ? (
          <Box
            sx={{
              borderRadius: "12px",
              border: "1px solid rgba(37,99,235,0.22)",
              background:
                "linear-gradient(135deg, rgba(37,99,235,0.1), rgba(14,165,233,0.06)), #ffffff",
              boxShadow: "0 12px 28px rgba(37,99,235,0.08)",
              p: 1.2,
            }}
          >
            <Typography sx={{ color: "#1e3a8a", fontWeight: 950, mb: 0.8 }}>
              Ready to send
            </Typography>
            <Stack spacing={0.7}>
              {readyFiles.map((file) => {
                const isPdf = file.type === "pdf";
                return (
                  <Stack
                    key={file.id}
                    direction="row"
                    spacing={0.9}
                    alignItems="center"
                    sx={{
                      borderRadius: "10px",
                      border: "1px solid rgba(14,165,233,0.16)",
                      background: "rgba(248,251,255,0.9)",
                      px: 1,
                      py: 0.8,
                    }}
                  >
                    {isPdf ? (
                      <PictureAsPdf sx={{ color: "#ef4444", fontSize: 22 }} />
                    ) : (
                      <InsertDriveFile sx={{ color: "#0ea5e9", fontSize: 22 }} />
                    )}
                    <Box sx={{ minWidth: 0 }}>
                      <Typography
                        sx={{
                          color: "#0f172a",
                          fontWeight: 950,
                          fontSize: "0.84rem",
                          overflow: "hidden",
                          textOverflow: "ellipsis",
                          whiteSpace: "nowrap",
                        }}
                      >
                        {file.name}
                      </Typography>
                      <Typography
                        sx={{ color: "#64748b", fontSize: "0.74rem", fontWeight: 800 }}
                      >
                        {file.pages?.length || 1} page{(file.pages?.length || 1) === 1 ? "" : "s"} prepared
                      </Typography>
                    </Box>
                  </Stack>
                );
              })}
            </Stack>
          </Box>
        ) : null}

        {activeCase ? (
          <Box
            sx={{
              borderRadius: "12px",
              border: "1px solid rgba(15,23,42,0.08)",
              background: "#ffffff",
              boxShadow: "0 12px 28px rgba(15,23,42,0.06)",
              overflow: "hidden",
            }}
          >
            <Stack
              direction={{ xs: "column", sm: "row" }}
              spacing={1}
              justifyContent="space-between"
              alignItems={{ xs: "flex-start", sm: "center" }}
              sx={{
                px: 1.3,
                py: 1,
                background: "#07131d",
                borderBottom: "1px solid rgba(14,165,233,0.25)",
              }}
            >
              <Stack spacing={0.25}>
                <Typography sx={{ color: "#e0f7ff", fontWeight: 950 }}>
                  {activeCase.patientName}
                </Typography>
                <Typography sx={{ color: "#7dd3fc", fontWeight: 800, fontSize: "0.74rem" }}>
                  {(activeCase.files || []).length} reference file{(activeCase.files || []).length === 1 ? "" : "s"}
                </Typography>
              </Stack>

              <Button
                variant="outlined"
                size="small"
                startIcon={<Delete />}
                onClick={() => onRemove(activeCase.id)}
                disabled={loading}
                sx={{
                  borderRadius: "999px",
                  textTransform: "none",
                  fontWeight: 900,
                  color: "#fecaca",
                  borderColor: "rgba(248,113,113,0.45)",
                  "&:hover": {
                    borderColor: "#ef4444",
                    background: "rgba(239,68,68,0.12)",
                  },
                }}
              >
                Remove from glasses
              </Button>
            </Stack>

            <Box
              sx={{
                display: "grid",
                gridTemplateColumns: {
                  xs: "1fr",
                  sm: "repeat(2, minmax(0, 1fr))",
                  xl: "repeat(3, minmax(0, 1fr))",
                },
                gap: 1,
                p: 1.1,
                maxHeight: 320,
                overflowY: "auto",
              }}
            >
              {(activeCase.files || []).map((file) => {
                const firstPage = file.pages?.[0];
                const isPdf = file.type === "pdf";
                return (
                  <Box
                    key={file.id}
                    sx={{
                      borderRadius: "10px",
                      border: "1px solid #dbeafe",
                      background: "#f8fbff",
                      p: 0.8,
                    }}
                  >
                    <Box
                      sx={{
                        height: 112,
                        borderRadius: "8px",
                        overflow: "hidden",
                        background: "#030712",
                        border: "1px solid rgba(14,165,233,0.24)",
                        display: "grid",
                        placeItems: "center",
                      }}
                    >
                      {firstPage?.url ? (
                        <Box
                          component="img"
                          src={firstPage.url}
                          alt={file.name}
                          sx={{
                            width: "100%",
                            height: "100%",
                            objectFit: "contain",
                            display: "block",
                          }}
                        />
                      ) : (
                        <InsertDriveFile sx={{ color: "#7dd3fc" }} />
                      )}
                    </Box>
                    <Stack direction="row" spacing={0.8} alignItems="center" sx={{ mt: 0.8 }}>
                      {isPdf ? (
                        <PictureAsPdf sx={{ color: "#ef4444", fontSize: 19 }} />
                      ) : (
                        <InsertDriveFile sx={{ color: "#0ea5e9", fontSize: 19 }} />
                      )}
                      <Typography
                        sx={{
                          color: "#0f172a",
                          fontWeight: 900,
                          fontSize: "0.78rem",
                          overflow: "hidden",
                          textOverflow: "ellipsis",
                          whiteSpace: "nowrap",
                        }}
                      >
                        {file.name}
                      </Typography>
                    </Stack>
                    <Typography sx={{ color: "#64748b", fontSize: "0.72rem", fontWeight: 800 }}>
                      {file.pages?.length || 1} page{(file.pages?.length || 1) === 1 ? "" : "s"}
                    </Typography>
                  </Box>
                );
              })}
            </Box>
          </Box>
        ) : (
          <Box
            sx={{
              borderRadius: "12px",
              border: "1px dashed rgba(14,165,233,0.32)",
              background: "rgba(255,255,255,0.74)",
              minHeight: 150,
              display: "grid",
              placeItems: "center",
              textAlign: "center",
              px: 2,
            }}
          >
            <Stack spacing={0.7} alignItems="center">
              <UploadFile sx={{ color: "#0ea5e9", fontSize: 34 }} />
              <Typography sx={{ color: "#0f172a", fontWeight: 950 }}>
                No shared files in glasses
              </Typography>
              <Typography sx={{ color: "#64748b", fontWeight: 750, fontSize: "0.82rem" }}>
                Add a patient name, upload images or a PDF, and they will appear in the spatial reference area.
              </Typography>
            </Stack>
          </Box>
        )}
      </Stack>
    </Box>
  );
}

function AvailableMonitorTile({
  monitorId,
  title,
  selected,
  connected,
  feedUrl,
  feedUrls,
  locked,
  processorType,
  visualSlot,
  planName,
  isDragging,
  isDragOver,
  isSwapping,
  onClick,
}) {
  const [imgFailed, setImgFailed] = React.useState(false);
  const [hasEverLoaded, setHasEverLoaded] = React.useState(false);
  const [retryTick, setRetryTick] = React.useState(0);
  const [feedIndex, setFeedIndex] = React.useState(0);
  const monitorNumber = `M${getMonitorNumber(monitorId) || 1}`;
  const displayTitle = formatMonitorDisplayName(monitorId, title);
  const resolvedFeedUrls = React.useMemo(
    () =>
      (Array.isArray(feedUrls) && feedUrls.length > 0 ? feedUrls : [feedUrl])
        .filter(Boolean)
        .filter((url, index, list) => list.indexOf(url) === index),
    [feedUrl, feedUrls]
  );
  const feedUrlsSignature = resolvedFeedUrls.join("|");
  const activeFeedUrl = resolvedFeedUrls[feedIndex] || resolvedFeedUrls[0] || "";

  React.useEffect(() => {
    setImgFailed(false);
    setHasEverLoaded(false);
    setRetryTick(0);
    setFeedIndex(0);
  }, [feedUrlsSignature]);

  React.useEffect(() => {
    if (locked || !activeFeedUrl) return undefined;

    const retryTimer = setInterval(() => {
      setImgFailed(false);
      setRetryTick(Date.now());
    }, DASHBOARD_PREVIEW_SNAPSHOT_INTERVAL_MS);

    return () => clearInterval(retryTimer);
  }, [activeFeedUrl, locked]);

  const previewVisible = Boolean(activeFeedUrl) && !imgFailed && !locked;
  const streamReady = connected && previewVisible;
  const statusLabel = locked
    ? "Locked"
    : streamReady
    ? isHttpFeedDashboardMonitor(monitorId)
      ? "Live feed"
      : "30s preview frame"
    : connected
    ? "Waiting for video"
    : "Disconnected";

  return (
    <Button
      className={mobileStyles.monitorTile}
      data-locked={locked ? "true" : undefined}
      onClick={onClick}
      variant="outlined"
      aria-pressed={selected}
      sx={{
        width: "100%",
        minHeight: { xs: 138, sm: 146 },
        borderRadius: "10px",
        p: 0.9,
        textTransform: "none",
        justifyContent: "stretch",
        borderColor: locked
          ? "rgba(245,158,11,0.32)"
          : selected
          ? "#2563eb"
          : isDragOver
          ? "#14b8a6"
          : "rgba(15,23,42,0.08)",
        background: locked
          ? "#fff7ed"
          : selected
          ? "#eaf3ff"
          : isSwapping
          ? "#ecfdf5"
          : "#dff3ef",
        boxShadow: selected
          ? "0 0 0 3px rgba(37,99,235,0.12), 0 12px 24px rgba(15,23,42,0.08)"
          : "0 8px 18px rgba(15,23,42,0.06)",
        opacity: isDragging ? 0.68 : 1,
        transition: "all 0.18s ease",
        "&:hover": {
          background: locked ? "#fff7ed" : selected ? "#eaf3ff" : "#d7efe9",
          borderColor: locked ? "rgba(245,158,11,0.42)" : "#2563eb",
          transform: "translateY(-1px)",
        },
      }}
    >
      <Stack
        direction="column"
        spacing={0.75}
        alignItems="stretch"
        width="100%"
      >
        <Box
          className={mobileStyles.monitorPreview}
          sx={{
            width: "100%",
            height: { xs: 74, sm: 82 },
            borderRadius: "8px",
            background: locked ? "#fed7aa" : "#0b1220",
            border: "1px solid rgba(255,255,255,0.72)",
            boxShadow: "inset 0 -8px 0 rgba(15,23,42,0.08)",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            color: locked ? "#92400e" : selected ? "#ffffff" : "#0f766e",
            flexShrink: 0,
            overflow: "hidden",
            position: "relative",
          }}
        >
          {locked ? (
            <Lock fontSize="small" />
          ) : activeFeedUrl && !imgFailed ? (
            <>
              <img
                key={`${activeFeedUrl}-${retryTick}`}
                src={withStreamRefreshToken(activeFeedUrl, retryTick)}
                alt={displayTitle}
                style={{
                  width: "100%",
                  height: "100%",
                  objectFit: "contain",
                  display: "block",
                  opacity: 1,
                  background: "#05070a",
                }}
                onLoad={() => {
                  setImgFailed(false);
                  setHasEverLoaded(true);
                }}
                onError={() => {
                  if (feedIndex < resolvedFeedUrls.length - 1) {
                    setFeedIndex((index) => index + 1);
                    setImgFailed(false);
                    setRetryTick((value) => value + 1);
                    return;
                  }

                  setImgFailed(true);
                }}
              />
              {!hasEverLoaded && !streamReady ? (
                <Typography
                  variant="caption"
                  sx={{
                    color: "#cbd5e1",
                    position: "absolute",
                    fontWeight: 800,
                    letterSpacing: 0,
                    background: "rgba(2,6,23,0.58)",
                    px: 1,
                    py: 0.35,
                    borderRadius: "6px",
                  }}
                >
                  Waiting for video
                </Typography>
              ) : null}
            </>
          ) : (
            <Typography
              variant="caption"
              sx={{
                color: selected ? "#ffffff" : "#cbd5e1",
                fontWeight: 800,
                letterSpacing: 0,
              }}
            >
              Waiting for video
            </Typography>
          )}
        </Box>

        <Stack spacing={0.2} sx={{ minWidth: 0, flex: 1 }}>
          <Stack direction="row" spacing={0.55} alignItems="flex-start">
            {selected ? (
              <CheckCircle sx={{ color: "#2563eb", fontSize: 17 }} />
            ) : (
              <RadioButtonUnchecked sx={{ color: "#64748b", fontSize: 17 }} />
            )}
            <Typography
              sx={{
                color: "#0f172a",
                fontWeight: 900,
                fontSize: "0.8rem",
                lineHeight: 1.12,
                whiteSpace: "normal",
                wordBreak: "break-word",
                textAlign: "left",
              }}
            >
              {displayTitle}
            </Typography>
          </Stack>

          <Typography
            sx={{
              color: "#475569",
              fontWeight: 700,
              fontSize: "0.7rem",
              lineHeight: 1.18,
            }}
          >
            {monitorNumber} • Position {visualSlot + 1}
          </Typography>

          <Typography
            sx={{
              color: locked ? "#b45309" : connected ? "#0f766e" : "#64748b",
              fontWeight: 800,
              fontSize: "0.7rem",
              lineHeight: 1.18,
            }}
          >
            {locked
              ? `${planName} required`
              : `${statusLabel}${processorType ? ` • ${processorType}` : ""}`}
          </Typography>
        </Stack>
      </Stack>
    </Button>
  );
}

const MonitorCard = React.memo(function MonitorCard({
  title,
  connected,
  feedUrl,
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
    if (locked || !feedUrl) return undefined;

    const retryTimer = setInterval(() => {
      setImgFailed(false);
      setRetryTick(Date.now());
    }, hasEverLoaded ? 8000 : 3000);

    return () => clearInterval(retryTimer);
  }, [feedUrl, hasEverLoaded, locked]);

  const previewVisible = Boolean(feedUrl) && !imgFailed && !locked;
  const streamReady = previewVisible;

  return (
    <Card
      sx={{
        width: "100%",
        minWidth: 0,
        maxWidth: "100%",
        height: { xs: 236, sm: 248 },
        borderRadius: "24px",
        background: locked ? "#f8fafc" : "#ffffff",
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
                    src={withStreamRefreshToken(feedUrl, retryTick)}
                    alt={title}
                    style={{
                      width: "100%",
                      height: "100%",
                      objectFit: "contain",
                      display: "block",
                      opacity: 1,
                      background: "#000",
                    }}
                    onLoad={() => {
                      setImgFailed(false);
                      setHasEverLoaded(true);
                    }}
                    onError={() => setImgFailed(true)}
                  />

                  {!hasEverLoaded && (
                    <Stack
                      spacing={0.8}
                      alignItems="center"
                      sx={{
                        position: "absolute",
                        inset: 0,
                        justifyContent: "center",
                        px: 2.5,
                        background: "rgba(11,11,11,0.58)",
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
                        background: "rgba(255,255,255,0.10)",
                        animation: "dashboardSwapShine 420ms ease",
                        pointerEvents: "none",
                        "@keyframes dashboardSwapShine": {
                          "0%": {
                            opacity: 0,
                          },
                          "50%": {
                            opacity: 1,
                          },
                          "100%": {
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
                  ? `Position ${visualSlot + 1} • Live preview`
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
      className={mobileStyles.deviceItem}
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
                    background: "rgba(37,99,235,0.08)",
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

function AddDeviceCard({ onClick, label = "Add device" }) {
  return (
    <Card
      className={mobileStyles.addDeviceCard}
      sx={{
        width: { xs: "100%", sm: 92 },
        minWidth: { xs: "100%", sm: 92 },
        maxWidth: { xs: "100%", sm: 92 },
        height: { xs: 92, sm: 215 },
        borderRadius: "24px",
        background: "#ffffff",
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
      <CardActionArea aria-label={label} sx={{ height: "100%", borderRadius: "24px" }}>
        <CardContent
          sx={{
            height: "100%",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
          }}
        >
          <Add className={mobileStyles.addDeviceIcon} sx={{ fontSize: 34, color: "#2563eb" }} />
          <span className={mobileStyles.mobileAddLabel}>{label}</span>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}

const FALLBACK_SESSION_USER = {
  id: "carlos-robles",
  name: "Carlos Robles",
  email: "crobles@hxtend.com",
  ruc: "",
  role: "admin",
  photo: "/carlos-robles-profile.png",
};

function getSessionUser() {
  if (typeof window === "undefined") return null;

  try {
    const sessionUser = getLocalStorageItem("session.user");
    const photo = getLocalStorageItem("session.photo");
    if (sessionUser) {
      const parsed = JSON.parse(sessionUser);
      return {
        ...parsed,
        photo: photo || parsed.photo || parsed.image_url || "",
      };
    }

    const id = getLocalStorageItem("session.id");
    const name = getLocalStorageItem("session.name");
    const email = getLocalStorageItem("session.email");
    const ruc = getLocalStorageItem("session.ruc");
    const role = getLocalStorageItem("session.role");

    if (!id || !name || !email) return FALLBACK_SESSION_USER;

    return {
      id,
      name,
      email,
      ruc: ruc || "",
      role: role || "user",
    };
  } catch (error) {
    console.log("getSessionUser error:", error);
    return FALLBACK_SESSION_USER;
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
  const [mobileSection, setMobileSection] = React.useState("overview");
  const mobileVisible = (...sections) => sections.includes(mobileSection) ? undefined : mobileStyles.mobileHidden;
  React.useEffect(() => {
    if (!router.isReady) return;
    const view = router.query.view;
    setMobileSection(["monitors", "controls", "devices"].includes(view) ? view : "overview");
  }, [router.isReady, router.query.view]);
  const navigateMobileSection = (section) => {
    setMobileSection(section);
    if (section !== mobileSection) {
      const query = { ...router.query };
      if (section === "overview") delete query.view;
      else query.view = section;
      router.push({ pathname: router.pathname, query }, undefined, { shallow: true, scroll: false }).catch(() => {});
    }
    window.scrollTo({ top: 0, behavior: "auto" });
  };
  const isMobileDashboard = useMediaQuery("(max-width:767px)");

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
  const [monitorProcedures, setMonitorProcedures] = React.useState(
    createEmptyMonitorValueMap()
  );
  const [procedureDrafts, setProcedureDrafts] = React.useState(
    createEmptyMonitorValueMap()
  );
  const [rtspDrafts, setRtspDrafts] = React.useState(
    createEmptyMonitorValueMap()
  );
  const [procedureModalOpen, setProcedureModalOpen] = React.useState(false);
  const [pendingProcedureMonitorId, setPendingProcedureMonitorId] =
    React.useState("");
  const [procedureSendState, setProcedureSendState] = React.useState("idle");
  const [streamCommandState, setStreamCommandState] = React.useState("idle");
  const [patients, setPatients] = React.useState([]);
  const [patientsLoading, setPatientsLoading] = React.useState(false);
  const [patientsError, setPatientsError] = React.useState("");
  const [selectedPatientProtocol, setSelectedPatientProtocol] = React.useState("");
  const [patientCommandState, setPatientCommandState] = React.useState({
    status: "idle",
    action: "",
    message: "",
    pendingCount: 0,
    completedCount: 0,
    failedCount: 0,
  });
  const [patientQuestionState, setPatientQuestionState] = React.useState({
    status: "idle",
    question: "",
    patientName: "",
    answer: "",
    audioStatus: "idle",
    error: "",
  });

  const [xrealDevices, setXrealDevices] = React.useState([]);
  const [currentUser, setCurrentUser] = React.useState(FALLBACK_SESSION_USER);
  const [authChecked, setAuthChecked] = React.useState(true);

  const preferredXrealDevice = React.useMemo(() => {
    const devices = normalizeXrealDeviceList(xrealDevices);
    return (
      devices.find(isXrealDeviceConnected) || null
    );
  }, [xrealDevices]);

  const preferredXrealDeviceId = React.useMemo(() => {
    return getDashboardXrealDeviceId(preferredXrealDevice);
  }, [preferredXrealDevice]);

  const [plan, setPlan] = React.useState(getDefaultPlan());
  const [monitorLayout, setMonitorLayout] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.monitorLayout
  );
  const [xrLayout, setXrLayout] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.xrLayout
  );
  const [xrLayoutDraft, setXrLayoutDraft] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.xrLayout
  );
  const [xrLayoutsByDevice, setXrLayoutsByDevice] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.xrLayoutsByDevice
  );
  const [xrLayoutSaveState, setXrLayoutSaveState] = React.useState("idle");
  const [layoutMonitorCount, setLayoutMonitorCount] = React.useState(
    MAX_DASHBOARD_MONITORS
  );
  const [selectedXrMonitorId, setSelectedXrMonitorId] =
    React.useState("monitor-1");
  const [monitorPanelTab, setMonitorPanelTab] = React.useState("layout");
  const [sharedPatientName, setSharedPatientName] = React.useState("");
  const [sharedFileCases, setSharedFileCases] = React.useState([]);
  const [sharedPendingFiles, setSharedPendingFiles] = React.useState([]);
  const [sharedFilesLoading, setSharedFilesLoading] = React.useState(false);
  const [sharedFilesPreparing, setSharedFilesPreparing] = React.useState(false);
  const [sharedFilesStatus, setSharedFilesStatus] = React.useState(null);
  const [processorStatus, setProcessorStatus] = React.useState({
    ok: false,
    online: false,
    heartbeat: false,
    deviceOnline: false,
    powered: false,
    powerState: "",
    name: PROCESSOR_NAME,
    deviceId: "procesadora-01",
    error: "",
    lastOnlineAt: 0,
  });
  const [processorActionLoading, setProcessorActionLoading] = React.useState("");
  const [processorRefreshLoading, setProcessorRefreshLoading] =
    React.useState(false);
  const [processorMessage, setProcessorMessage] = React.useState("");
  const [controlPanelVisible, setControlPanelVisible] = React.useState(false);
  const [controlPanelLoading, setControlPanelLoading] = React.useState(false);
  const [visualMonitorOrder, setVisualMonitorOrder] = React.useState(
    DEFAULT_DASHBOARD_CONFIG.monitorLayout.map((item) => item.id)
  );
  const [draggedMonitorId, setDraggedMonitorId] = React.useState(null);
  const [dragOverMonitorId, setDragOverMonitorId] = React.useState(null);
  const [justSwappedMonitorIds, setJustSwappedMonitorIds] = React.useState([]);
  const [mapSwapFromId, setMapSwapFromId] = React.useState("monitor-1");
  const [mapSwapToId, setMapSwapToId] = React.useState("monitor-2");
  const [mapDragging, setMapDragging] = React.useState(false);
  const [mapDeviceSelection, setMapDeviceSelection] = React.useState("");

  const [configReady, setConfigReady] = React.useState(false);
  const [lastServerUpdatedAt, setLastServerUpdatedAt] = React.useState(null);

  const prevConnectedRef = React.useRef([]);
  const initializedRef = React.useRef(false);
  const saveTimerRef = React.useRef(null);
  const unityLayoutSaveTimerRef = React.useRef(null);
  const xrLayoutPushTimerRef = React.useRef(null);
  const liveXrLayoutPushTimerRef = React.useRef(null);
  const liveXrLayoutPendingRef = React.useRef(null);
  const swapFxTimerRef = React.useRef(null);
  const processorMessageTimerRef = React.useRef(null);
  const processorLastOnlineAtRef = React.useRef(0);
  const patientsLoadedRef = React.useRef(false);
  const patientCommandQueueRef = React.useRef([]);
  const patientCommandActiveRef = React.useRef(0);
  const localConfigSignatureRef = React.useRef("");
  const xrLayoutDraftTouchedRef = React.useRef(false);
  const liveXrealLayoutRef = React.useRef(null);
  const xrLayoutDraftRef = React.useRef(DEFAULT_DASHBOARD_CONFIG.xrLayout);
  const xrLayoutDraftDeviceIdRef = React.useRef("");
  const globalXrLayoutRef = React.useRef(DEFAULT_DASHBOARD_CONFIG.xrLayout);
  const layoutMonitorCountTouchedRef = React.useRef(false);
  const activeMonitorIdsRef = React.useRef([]);
  const cardRefs = React.useRef({});
  const flipRectsRef = React.useRef({});

  const currentUserId = currentUser?.id || null;

  const pumpPatientCommandQueue = React.useCallback(() => {
    while (
      patientCommandActiveRef.current < PATIENT_COMMAND_CONCURRENCY &&
      patientCommandQueueRef.current.length > 0
    ) {
      const queuedCommand = patientCommandQueueRef.current.shift();
      patientCommandActiveRef.current += 1;

      Promise.resolve()
        .then(queuedCommand.task)
        .then(queuedCommand.resolve, queuedCommand.reject)
        .finally(() => {
          patientCommandActiveRef.current -= 1;
          pumpPatientCommandQueue();
        });
    }
  }, []);

  const enqueuePatientCommand = React.useCallback(
    (task) =>
      new Promise((resolve, reject) => {
        patientCommandQueueRef.current.push({ task, resolve, reject });
        pumpPatientCommandQueue();
      }),
    [pumpPatientCommandQueue]
  );

  const fetchPatients = React.useCallback(async () => {
    setPatientsLoading(true);
    setPatientsError("");

    try {
      const response = await fetch("/api/hxtend/patients", {
        method: "GET",
        cache: "no-store",
        headers: { Accept: "application/json", "Cache-Control": "no-cache" },
      });
      const payload = await response.json().catch(() => null);

      if (!response.ok || !payload?.ok) {
        throw new Error(payload?.error || "Unable to load today's patients");
      }

      const nextPatients = normalizePatientRows(payload.data);
      setPatients(nextPatients);
      setSelectedPatientProtocol((current) => {
        if (nextPatients.some((patient) => getPatientProtocolId(patient) === current)) {
          return current;
        }
        return getPatientProtocolId(nextPatients[0]);
      });
      setPatientCommandState({
        status: "idle",
        action: "",
        message: "",
        pendingCount: 0,
        completedCount: 0,
        failedCount: 0,
      });
      patientsLoadedRef.current = true;
    } catch (error) {
      setPatientsError(error?.message || "Unable to load today's patients");
    } finally {
      setPatientsLoading(false);
    }
  }, []);

  const sendPatientCommand = React.useCallback(
    async (evento) => {
      const selectedPatient = patients.find(
        (patient) => getPatientProtocolId(patient) === selectedPatientProtocol
      );
      const idProtocolo = getPatientProtocolId(selectedPatient);

      if (!idProtocolo) {
        setPatientCommandState({
          status: "error",
          action: evento,
          message: "Select a patient before sending a command.",
        });
        return;
      }

      setPatientCommandState((previous) => ({
        ...previous,
        status: "sending",
        action: evento,
        message: "Sending command...",
        pendingCount: Number(previous.pendingCount || 0) + 1,
      }));

      try {
        const payload = await enqueuePatientCommand(async () => {
          const response = await fetch("/api/hxtend/patient-command", {
            method: "POST",
            headers: { "Content-Type": "application/json", Accept: "application/json" },
            body: JSON.stringify({
              evento,
              hc_protocolo: idProtocolo,
              id_protocolo: idProtocolo,
            }),
          });
          const nextPayload = await response.json().catch(() => null);

          if (!response.ok || !nextPayload?.ok) {
            throw new Error(nextPayload?.error || "The command was not accepted");
          }

          return nextPayload;
        });

        const notifiedClients = payload?.clientes_notificados;
        const clientLabel =
          notifiedClients === null || notifiedClients === undefined
            ? ""
            : ` (${notifiedClients} capture client${notifiedClients === 1 ? "" : "s"} notified)`;
        const actionLabel =
          evento === "tomar_foto"
            ? `Photo command accepted${clientLabel}`
            : evento === "tomar_video"
            ? `Video started${clientLabel}`
            : `Video stop command accepted${clientLabel}`;
        setPatientCommandState((previous) => {
          const pendingCount = Math.max(0, Number(previous.pendingCount || 1) - 1);
          return {
            ...previous,
            status: pendingCount > 0 ? "sending" : "success",
            action: evento,
            message: pendingCount > 0 ? `${actionLabel} • ${pendingCount} pending` : actionLabel,
            pendingCount,
            completedCount: Number(previous.completedCount || 0) + 1,
          };
        });
      } catch (error) {
        setPatientCommandState((previous) => {
          const pendingCount = Math.max(0, Number(previous.pendingCount || 1) - 1);
          return {
            ...previous,
            status: pendingCount > 0 ? "sending" : "error",
            action: evento,
            message:
              pendingCount > 0
                ? `${error?.message || "Unable to send the patient command"} • ${pendingCount} pending`
                : error?.message || "Unable to send the patient command",
            pendingCount,
            failedCount: Number(previous.failedCount || 0) + 1,
          };
        });
      }
    },
    [enqueuePatientCommand, patients, selectedPatientProtocol]
  );

  React.useEffect(() => {
    if (monitorPanelTab !== "patients" || patientsLoadedRef.current) return;
    fetchPatients();
  }, [fetchPatients, monitorPanelTab]);

  React.useEffect(() => {
    xrLayoutDraftRef.current = xrLayoutDraft;
  }, [xrLayoutDraft]);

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
    const normalizedPlanCount = Math.min(
      MAX_DASHBOARD_MONITORS,
      Math.max(1, Number(normalized.plan?.monitors) || MAX_DASHBOARD_MONITORS)
    );
    const normalizedXrLayout = normalized.xrLayout || DEFAULT_XR_LAYOUT;
    const effectiveXrLayout =
      !layoutMonitorCountTouchedRef.current &&
      getLayoutMonitorCount(normalizedXrLayout) !== normalizedPlanCount
        ? normalizeXrLayout({
            preset: getFirstLayoutPresetForCount(normalizedPlanCount).id,
          })
        : normalizedXrLayout;

    globalXrLayoutRef.current = effectiveXrLayout;

    setPlan((prev) => (prev.id === normalized.plan.id ? prev : normalized.plan));
    if (!layoutMonitorCountTouchedRef.current) {
      setLayoutMonitorCount(normalizedPlanCount);
    }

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

    setXrLayout((prev) => {
      const prevStr = JSON.stringify(prev);
      const nextStr = JSON.stringify(effectiveXrLayout);
      return prevStr === nextStr ? prev : effectiveXrLayout;
    });

    setXrLayoutsByDevice((prev) => {
      const next = normalized.xrLayoutsByDevice || {};
      return JSON.stringify(prev) === JSON.stringify(next) ? prev : next;
    });

    setLastServerUpdatedAt((prev) =>
      prev === normalized.updatedAt ? prev : normalized.updatedAt || null
    );

    if (typeof window !== "undefined") {
      setLocalStorageItem("session.planId", normalized.plan.id);
      setLocalStorageItem("session.planName", normalized.plan.name);
      setLocalStorageItem(
        "session.planMonitors",
        String(normalized.plan.monitors)
      );
    }
  }, []);

  const loadSession = React.useCallback(() => {
    try {
      const session = getSessionUser() || FALLBACK_SESSION_USER;

      setCurrentUser((prev) => (areUsersEqual(prev, session) ? prev : session));
    } catch (error) {
      console.log("loadSession error:", error);
      setCurrentUser((prev) =>
        areUsersEqual(prev, FALLBACK_SESSION_USER) ? prev : FALLBACK_SESSION_USER
      );
    } finally {
      setAuthChecked(true);
    }
  }, [router]);

  React.useEffect(() => {
    if (typeof window === "undefined" || authChecked) return undefined;

    const fallbackTimer = window.setTimeout(() => {
      setCurrentUser((prev) => prev || FALLBACK_SESSION_USER);
      setAuthChecked(true);
    }, 900);

    return () => window.clearTimeout(fallbackTimer);
  }, [authChecked]);

  const fetchUserDashboardConfig = React.useCallback(
    async (userId, { silent = false } = {}) => {
      if (!userId) return null;

      const controller = new AbortController();
      const timeout = setTimeout(() => controller.abort(), silent ? 1800 : 2600);

      try {
        const response = await fetch(
          `${USER_DASHBOARD_CONFIG_URL}?userId=${encodeURIComponent(userId)}`,
          {
            cache: "no-store",
            headers: {
              "Cache-Control": "no-cache",
            },
            signal: controller.signal,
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

        setLocalStorageItem(
          getUserLocalConfigKey(userId),
          JSON.stringify(remoteConfig)
        );

        return remoteConfig;
      } catch (error) {
        console.log("fetchUserDashboardConfig error:", error);
        return null;
      } finally {
        clearTimeout(timeout);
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
      const unityLayoutPayload = orderedItems.slice(0, MAX_DASHBOARD_MONITORS).map((item, index) => ({
        id: item.id,
        title: item.title,
        locked: !!item.locked,
        slot: index,
    feedUrl: isHttpFeedDashboardMonitor(item.id)
          ? normalizeMonitorFeedUrl(item.id)
          : "",
        rtspUrl: isRtspDashboardMonitor(item.id) ? normalizeRtspUrl(item.rtspUrl || "") : "",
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

      const next = createEmptyMonitorValueMap();
      Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => `monitor-${index + 1}`)
        .forEach((monitorId) => {
          next[monitorId] = data.procedures?.[monitorId] || "";
        });

      setMonitorProcedures(next);
      setProcedureDrafts(next);
      return next;
    } catch (error) {
      console.log("fetchMonitorProcedures error:", error);
      return null;
    }
  }, []);

  const waitForSceneControlAck = React.useCallback(async (seq, timeoutMs = 2600) => {
    const ackSeq = Number(seq || 0);
    if (!ackSeq) return false;

    const startedAt = Date.now();
    while (Date.now() - startedAt < timeoutMs) {
      try {
        const response = await fetch(`/api/hxtend/scene-control?ackSeq=${encodeURIComponent(ackSeq)}`, {
          cache: "no-store",
          headers: { "Cache-Control": "no-cache" },
        });
        const data = await response.json();
        if (response.ok && data?.acknowledged) return true;
      } catch (error) {
        console.log("waitForSceneControlAck error:", error);
      }

      await new Promise((resolve) => window.setTimeout(resolve, 450));
    }

    return false;
  }, []);

  const sendPatientSpeechCommand = React.useCallback(
    async ({ action = "speak_patient_answer", text = "", language = "es" } = {}) => {
      const normalizedText = String(text || "").trim();
      if (action !== "stop_patient_audio" && !normalizedText) {
        throw new Error("There is no text to send to the glasses");
      }

      // Patient speech is consumed by the active Unity runtime over the
      // shared scene-control channel. Do not pin it to a stale XREAL card:
      // the dashboard can retain a previous Beam identity while the current
      // runtime has a new SystemInfo.deviceUniqueIdentifier. With no identity
      // fields the server delivers the command to the connected runtime.
      const identityPayload = { broadcast: true };

      const response = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action,
          target: "xreal",
          priority: true,
          userId: currentUserId || "",
          profileId: currentUserId || "",
          ...identityPayload,
          payload: {
            source: "patients_panel",
            text: normalizedText,
            language: String(language || "es").trim() || "es",
            ...identityPayload,
          },
        }),
      });
      const data = await response.json().catch(() => null);

      if (!response.ok || !data?.ok || !data?.command?.seq) {
        throw new Error(data?.error || "Could not send audio to the glasses");
      }

      // The dashboard only queues the command. Audio is produced exclusively
      // by HxtendVoicePromptPlayer inside the Unity runtime scene. A missing
      // ack means the runtime is offline or still starting; the command stays
      // in scene-control so a running Unity runtime can consume it.
      const acknowledged = await waitForSceneControlAck(
        data.command.seq,
        action === "stop_patient_audio" ? 1200 : 2600
      );

      return { ...data, acknowledged };
    },
    [
      currentUserId,
      waitForSceneControlAck,
    ]
  );

  const sendPatientQuestion = React.useCallback(
    async (question) => {
      const selectedPatient = patients.find(
        (patient) => getPatientProtocolId(patient) === selectedPatientProtocol
      );
      const patientId = getPatientId(selectedPatient);
      const protocolId = getPatientProtocolId(selectedPatient);
      const patientName = getPatientDisplayName(selectedPatient);
      const normalizedQuestion = String(question || "").trim();

      if (!patientId || !protocolId || !normalizedQuestion) {
        setPatientQuestionState({
          status: "error",
          question: normalizedQuestion,
          patientName,
          answer: "",
          audioStatus: "idle",
          error: "Selecciona un paciente válido antes de hacer una pregunta.",
        });
        return;
      }

      setPatientQuestionState({
        status: "sending",
        question: normalizedQuestion,
        patientName,
        answer: "",
        audioStatus: "idle",
        error: "",
      });

      try {
        const response = await fetch(PATIENT_QUESTION_API_URL, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            Accept: "application/json",
            "Cache-Control": "no-cache",
          },
          body: JSON.stringify({
            question: normalizedQuestion,
            patientId,
            patientName,
            cedula: patientId,
            protocolId,
            language: "es",
          }),
        });
        const payload = await response.json().catch(() => null);

        if (!response.ok || !payload?.ok) {
          throw new Error(payload?.error || "No se pudo consultar al servicio del paciente.");
        }

        const answer = String(payload.answer || getPatientAnswer(payload.response) || "").trim();
        if (!answer) {
          throw new Error("El servicio respondió sin un answer para esta pregunta.");
        }

        setPatientQuestionState((previous) => ({
          ...previous,
          status: "sending",
          answer,
          audioStatus: "sending",
          error: "",
        }));

        try {
          const runtimeAudio = await sendPatientSpeechCommand({
            action: "speak_patient_answer",
            text: answer,
            language: "es",
          });
          const runtimeAcknowledged = Boolean(runtimeAudio?.acknowledged);
          setPatientQuestionState((previous) => ({
            ...previous,
            status: "success",
            audioStatus: runtimeAcknowledged ? "sent" : "queued",
            error: "",
          }));
        } catch (audioError) {
          setPatientQuestionState((previous) => ({
            ...previous,
            status: "success",
            audioStatus: "error",
            error: `Respuesta obtenida, pero no se pudo enviar el audio a la escena runtime: ${audioError?.message || "error de conexión"}`,
          }));
        }
      } catch (error) {
        setPatientQuestionState((previous) => ({
          ...previous,
          status: "error",
          audioStatus: "idle",
          error: error?.message || "No se pudo consultar al servicio del paciente.",
        }));
      }
    },
    [patients, selectedPatientProtocol, sendPatientSpeechCommand]
  );

  const stopPatientAudio = React.useCallback(async () => {
    if (!patientQuestionState.audioStatus || patientQuestionState.audioStatus === "idle") return;

    setPatientQuestionState((previous) => ({
      ...previous,
      audioStatus: "sending",
      error: "",
    }));

    try {
      await sendPatientSpeechCommand({ action: "stop_patient_audio" });
      setPatientQuestionState((previous) => ({
        ...previous,
        audioStatus: "stopped",
        error: "",
      }));
    } catch (error) {
      setPatientQuestionState((previous) => ({
        ...previous,
        audioStatus: "stopped",
        error: "",
      }));
    }
  }, [patientQuestionState.audioStatus, sendPatientSpeechCommand]);

  const selectPatientForAssistant = React.useCallback(
    (nextProtocol) => {
      if (patientQuestionState.audioStatus !== "idle") {
        sendPatientSpeechCommand({ action: "stop_patient_audio" }).catch(() => {});
      }

      setSelectedPatientProtocol(nextProtocol);
      setPatientQuestionState({
        status: "idle",
        question: "",
        patientName: "",
        answer: "",
        audioStatus: "idle",
        error: "",
      });
    },
    [patientQuestionState.audioStatus, sendPatientSpeechCommand]
  );

  const sendFirstPersonStreamCommand = React.useCallback(async ({
    action = "stream_toggle",
    source = "dashboard_modal",
    streamSlot = 0,
    toastId = "first-person-stream",
    label = "Stream",
    deviceId = "",
  } = {}) => {
    try {
      setStreamCommandState("sending");
      toast.loading(`${label} to glasses...`, { id: toastId });

      const targetIdentity = String(deviceId || "").trim()
        ? resolveDashboardXrealCommandIdentity(
            xrealDevices,
            deviceId,
            preferredXrealDevice
          )
        : null;
      const targeted = !!targetIdentity?.deviceId;

      const response = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action,
          target: "scene",
          priority: true,
          ...(targeted
            ? {
                deviceId: targetIdentity.deviceId,
                targetDeviceId: targetIdentity.deviceId,
                socketId: targetIdentity.socketId || undefined,
                deviceName: targetIdentity.deviceName || undefined,
              }
            : { broadcast: true }),
          payload: {
            source,
            streamButton: "streambtn",
            streamSlot: streamSlot || undefined,
            monitorId: pendingProcedureMonitorId || "",
            ...(targeted
              ? {
                  deviceId: targetIdentity.deviceId,
                  targetDeviceId: targetIdentity.deviceId,
                  socketId: targetIdentity.socketId || undefined,
                  deviceName: targetIdentity.deviceName || undefined,
                }
              : { broadcast: true }),
          },
        }),
      });
      const data = await response.json();

      if (!response.ok || !data?.ok || !data?.command?.seq) {
        throw new Error(data?.error || "Could not send stream button command");
      }

      const acknowledged = await waitForSceneControlAck(data.command.seq);
      if (!acknowledged) {
        throw new Error("The glasses did not acknowledge the stream button command");
      }

      setStreamCommandState("sent");
      toast.success(`${label} sent to glasses`, { id: toastId });
    } catch (error) {
      console.log("sendFirstPersonStreamCommand error:", error);
      setStreamCommandState("idle");
      toast.error(`Could not send ${label.toLowerCase()}`, { id: toastId });
    }
  }, [
    pendingProcedureMonitorId,
    preferredXrealDevice,
    waitForSceneControlAck,
    xrealDevices,
  ]);

  const saveMonitorProcedures = React.useCallback(async (
    overrideProcedures = null,
    { closeModal = true } = {}
  ) => {
    const sourceProcedures = overrideProcedures || procedureDrafts;
    const payload = createEmptyMonitorValueMap();
    Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => `monitor-${index + 1}`)
      .forEach((monitorId) => {
        payload[monitorId] = String(sourceProcedures[monitorId] || "").trim();
      });

    try {
      setProcedureSendState("sending");
      toast.loading("Sending stream to glasses...", { id: "monitor-stream-send" });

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

      const next = createEmptyMonitorValueMap();
      Array.from({ length: MAX_DASHBOARD_MONITORS }, (_, index) => `monitor-${index + 1}`)
        .forEach((monitorId) => {
          next[monitorId] = data.procedures?.[monitorId] || "";
        });
      setMonitorProcedures(next);
      setProcedureDrafts(next);

      const targetMonitorId = pendingProcedureMonitorId || "monitor-1";
      const targetRtspUrl = isRtspDashboardMonitor(targetMonitorId)
        ? normalizeRtspUrl(rtspDrafts[targetMonitorId] || "")
        : "";
      const targetFeedUrl = isHttpFeedDashboardMonitor(targetMonitorId)
        ? normalizeMonitorFeedUrl(targetMonitorId)
        : "";
      const nextLayout = monitorLayout.map((item) =>
        item.id === targetMonitorId
          ? {
              ...item,
              title: payload[targetMonitorId],
              feedUrl: targetFeedUrl,
              rtspUrl: targetRtspUrl,
            }
          : item
      );

      setMonitorLayout(nextLayout);
      await saveUnityMonitorLayout(nextLayout);

      try {
        const baseXrLayout = normalizeXrLayout(
          xrLayoutDraft || xrLayout || DEFAULT_XR_LAYOUT,
          { preserveSparse: true }
        );
        const targetNumber = getMonitorNumber(targetMonitorId);
        const hasTargetInXrLayout = baseXrLayout.monitors.some(
          (item) => String(item?.id || "") === String(targetMonitorId)
        );
        const xrLayoutWithTarget = hasTargetInXrLayout
          ? baseXrLayout
          : {
              ...baseXrLayout,
              monitors: [
                ...baseXrLayout.monitors,
                {
                  id: targetMonitorId,
                  x: 0,
                  y: 0,
                  z: XR_LAYOUT_DISTANCE,
                  inches: 43,
                  title: "",
                  monitorNumber: targetNumber,
                },
              ],
            };
        const nextXrLayout = applyMonitorLayoutTitlesToXrLayout(
          normalizeXrLayout(xrLayoutWithTarget, { preserveSparse: true }),
          nextLayout
        );
        // Persist the same title/URL/layout snapshot that is sent to Unity.
        // Saving the previous draft here allowed the next profile refresh to
        // overwrite the newly entered monitor title.
        if (currentUserId) {
          await saveUserDashboardConfig(currentUserId, {
            plan,
            monitorLayout: nextLayout,
            processorsByMonitorId,
            xrLayout: nextXrLayout,
            xrLayoutsByDevice,
            updatedAt: new Date().toISOString(),
          });
        }
        const syncResponse = await fetch("/api/hxtend/scene-control", {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "Cache-Control": "no-cache",
          },
          body: JSON.stringify({
            action: "apply_profile_layout",
            target: "scene",
            priority: true,
            userId: currentUserId || "",
            profileId: currentUserId || "",
            xrLayout: nextXrLayout,
            config: {
              plan,
              monitorLayout: nextLayout,
              processorsByMonitorId,
              xrLayout: nextXrLayout,
              xrLayoutsByDevice,
              updatedAt: new Date().toISOString(),
            },
            payload: {
              mode: "dashboard_live_layout",
              source: "dashboard_layout",
              forcePose: true,
              monitorId: targetMonitorId,
            },
          }),
        });
        const syncData = await syncResponse.json();
        const acknowledged = syncResponse.ok
          ? await waitForSceneControlAck(syncData?.command?.seq)
          : false;

        if (acknowledged) {
          setProcedureSendState("sent");
          toast.success("Stream sent to glasses", { id: "monitor-stream-send" });
        } else {
          setProcedureSendState("idle");
          toast.error("Stream saved, but glasses did not confirm it. Keep both devices on the same network.", {
            id: "monitor-stream-send",
          });
        }
      } catch (syncError) {
        console.log("refresh monitor layout command error:", syncError);
        setProcedureSendState("idle");
        toast.error("Stream saved, but the dashboard could not reach scene control.", {
          id: "monitor-stream-send",
        });
      }

      if (closeModal) {
        setProcedureModalOpen(false);
        setPendingProcedureMonitorId("");
      }
    } catch (error) {
      console.log("saveMonitorProcedures error:", error);
      setProcedureSendState("idle");
      toast.error("Could not send stream to glasses", { id: "monitor-stream-send" });
    }
  }, [
    currentUserId,
    monitorLayout,
    pendingProcedureMonitorId,
    plan,
    procedureDrafts,
    processorsByMonitorId,
    rtspDrafts,
    saveUnityMonitorLayout,
    saveUserDashboardConfig,
    waitForSceneControlAck,
    xrLayout,
    xrLayoutDraft,
    xrLayoutsByDevice,
  ]);

  const removeMonitorStream = React.useCallback(async () => {
    const targetMonitorId = pendingProcedureMonitorId || "monitor-3";
    if (!isRtspDashboardMonitor(targetMonitorId)) return;

    toast.loading("Removing stream from glasses...", { id: "monitor-stream-send" });

    const nextRtspDrafts = {
      ...rtspDrafts,
      [targetMonitorId]: "rtsp://",
    };
    setRtspDrafts(nextRtspDrafts);

    const nextLayout = monitorLayout.map((item) =>
      item.id === targetMonitorId
        ? {
            ...item,
            rtspUrl: "",
            unityUrl: "",
            feedUrl: "",
          }
        : item
    );

    setMonitorLayout(nextLayout);
    await saveUnityMonitorLayout(nextLayout);

    if (currentUserId) {
      await saveUserDashboardConfig(currentUserId, {
        plan,
        monitorLayout: nextLayout,
        processorsByMonitorId,
        xrLayout,
        xrLayoutsByDevice,
        updatedAt: new Date().toISOString(),
      });
    }

    try {
      const syncResponse = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: "refresh_monitor_layout",
          target: "scene",
          priority: true,
          payload: { monitorId: targetMonitorId, remove: true },
        }),
      });
      const syncData = await syncResponse.json();
      const acknowledged = syncResponse.ok
        ? await waitForSceneControlAck(syncData?.command?.seq)
        : false;
      if (acknowledged) {
        toast.success("Stream removed from glasses", { id: "monitor-stream-send" });
      } else {
        toast.error("Stream removed locally, but glasses did not confirm it.", {
          id: "monitor-stream-send",
        });
      }
    } catch (syncError) {
      console.log("remove monitor stream command error:", syncError);
      toast.error("Stream removed locally, but scene control was unreachable.", {
        id: "monitor-stream-send",
      });
    }

    setProcedureModalOpen(false);
    setPendingProcedureMonitorId("");
    setProcedureSendState("idle");
  }, [
    currentUserId,
    monitorLayout,
    pendingProcedureMonitorId,
    plan,
    processorsByMonitorId,
    rtspDrafts,
    saveUnityMonitorLayout,
    saveUserDashboardConfig,
    waitForSceneControlAck,
    xrLayout,
    xrLayoutsByDevice,
  ]);

  const fetchSharedFiles = React.useCallback(async () => {
    try {
      const response = await fetch(SHARED_FILES_API_URL, {
        cache: "no-store",
        headers: { "Cache-Control": "no-cache" },
      });
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Could not load shared files");
      }

      setSharedFileCases(Array.isArray(data.cases) ? data.cases : []);
      return Array.isArray(data.cases) ? data.cases : [];
    } catch (error) {
      console.log("fetchSharedFiles error:", error);
      return null;
    }
  }, []);

  const pushSharedFilesToGlasses = React.useCallback(async () => {
    try {
      const syncResponse = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: "refresh_shared_files",
          target: "scene",
          priority: true,
          payload: {
            userId: currentUserId || "",
            mode: "dashboard_shared_files",
          },
        }),
      });

      const syncData = await syncResponse.json();
      if (!syncResponse.ok || !syncData?.ok) {
        return { posted: false, acknowledged: false };
      }

      const acknowledged = await waitForSceneControlAck(syncData?.command?.seq, 11000);
      return { posted: true, acknowledged };
    } catch (error) {
      console.log("pushSharedFilesToGlasses error:", error);
      return { posted: false, acknowledged: false };
    }
  }, [currentUserId, waitForSceneControlAck]);

  const uploadSharedFiles = React.useCallback(
    async (event) => {
      const files = Array.from(event.target.files || []);
      event.target.value = "";

      if (!files || files.length === 0) return;
      if (!sharedPatientName.trim()) {
        toast.error("Add the patient name before uploading files.");
        setSharedFilesStatus({
          variant: "error",
          message: "Add the patient name before uploading files.",
        });
        return;
      }

      setSharedFilesPreparing(true);
      setSharedFilesStatus({
        variant: "info",
        message: "Preparing files. They will not be sent until you press Send to glasses.",
      });
      toast.loading("Preparing files...", { id: "shared-files" });

      try {
        const preparedFiles = await prepareSharedFiles(files);
        if (!preparedFiles.length) {
          throw new Error("Only images and PDF files can be shared.");
        }

        const fileNames = preparedFiles.map((file) => file.name).join(", ");
        setSharedPendingFiles(preparedFiles);
        setSharedFilesStatus({
          variant: "success",
          message: `Ready to send: ${fileNames}. Press Send to glasses.`,
        });
        toast.success("File ready. Press Send to glasses.", { id: "shared-files" });
      } catch (error) {
        console.log("uploadSharedFiles error:", error);
        setSharedPendingFiles([]);
        setSharedFilesStatus({
          variant: "error",
          message: error.message || "Could not prepare files.",
        });
        toast.error(error.message || "Could not prepare files", { id: "shared-files" });
      } finally {
        setSharedFilesPreparing(false);
      }
    },
    [sharedPatientName]
  );

  const sendSharedFilesToGlasses = React.useCallback(async () => {
    if (sharedFilesLoading || sharedFilesPreparing) return;

    const hasPendingFiles = sharedPendingFiles.length > 0;
    const hasExistingCase = sharedFileCases.length > 0;

    if (!hasPendingFiles && !hasExistingCase) {
      setSharedFilesStatus({
        variant: "error",
        message: "Choose an image or PDF before sending to glasses.",
      });
      toast.error("Choose a file before sending.", { id: "shared-files" });
      return;
    }

    if (hasPendingFiles && !sharedPatientName.trim()) {
      setSharedFilesStatus({
        variant: "error",
        message: "Add the patient name before sending files.",
      });
      toast.error("Add the patient name before sending files.", { id: "shared-files" });
      return;
    }

    setSharedFilesLoading(true);
    setSharedFilesStatus({
      variant: "info",
      message: "Sending files to Unity Editor...",
    });
    toast.loading("Sending files to glasses...", { id: "shared-files" });

    try {
      if (hasPendingFiles) {
        const response = await fetch(SHARED_FILES_API_URL, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "Cache-Control": "no-cache",
          },
          body: JSON.stringify({
            patientName: sharedPatientName.trim(),
            files: sharedPendingFiles,
          }),
        });
        const data = await response.json();

        if (!response.ok || !data?.ok) {
          throw new Error(data?.message || "Could not save shared files");
        }

        setSharedFileCases(Array.isArray(data.cases) ? data.cases : []);
        setSharedPendingFiles([]);
      }

      const result = await pushSharedFilesToGlasses();
      const sentAt = new Date().toLocaleTimeString([], {
        hour: "2-digit",
        minute: "2-digit",
        second: "2-digit",
      });

      if (result.acknowledged || result.posted) {
        const confirmedText = result.acknowledged
          ? `Files sent to glasses and confirmed by Unity Editor at ${sentAt}.`
          : `Files sent to the dashboard bridge at ${sentAt}. Unity Editor will refresh them automatically.`;
        setSharedFilesStatus({
          variant: "success",
          message: confirmedText,
        });
        toast.success("Files sent to glasses", { id: "shared-files" });

        if (typeof window !== "undefined") {
          window.alert("Archivo enviado a las gafas.");
        }
      } else {
        setSharedFilesStatus({
          variant: "error",
          message:
            "Files were saved, but the Unity Editor did not receive the refresh command. Keep Unity in Play Mode and try Send to glasses again.",
        });
        toast.error("Unity Editor did not receive the files.", {
          id: "shared-files",
        });
      }
    } catch (error) {
      console.log("sendSharedFilesToGlasses error:", error);
      setSharedFilesStatus({
        variant: "error",
        message: error.message || "Could not send files to glasses.",
      });
      toast.error(error.message || "Could not send files", { id: "shared-files" });
    } finally {
      setSharedFilesLoading(false);
    }
    },
    [
      pushSharedFilesToGlasses,
      sharedFileCases.length,
      sharedFilesLoading,
      sharedFilesPreparing,
      sharedPatientName,
      sharedPendingFiles,
    ]
  );

  const removeSharedCase = React.useCallback(
    async (caseId) => {
      if (!caseId || sharedFilesLoading) return;

      setSharedFilesLoading(true);
      setSharedFilesStatus({
        variant: "info",
        message: "Removing shared files from glasses...",
      });
      toast.loading("Removing shared files from glasses...", { id: "shared-files" });
      try {
        const response = await fetch(
          `${SHARED_FILES_API_URL}?id=${encodeURIComponent(caseId)}`,
          {
            method: "DELETE",
            headers: { "Cache-Control": "no-cache" },
          }
        );
        const data = await response.json();

        if (!response.ok || !data?.ok) {
          throw new Error(data?.message || "Could not remove shared files");
        }

        setSharedFileCases(Array.isArray(data.cases) ? data.cases : []);
        setSharedPendingFiles([]);
        const result = await pushSharedFilesToGlasses();
        if (result.acknowledged || result.posted) {
          setSharedFilesStatus({
            variant: "success",
            message: result.acknowledged
              ? "Shared files removed from glasses."
              : "Shared files removed from the dashboard bridge. Unity Editor will refresh automatically.",
          });
          toast.success("Shared files removed from glasses", { id: "shared-files" });
        } else {
          setSharedFilesStatus({
            variant: "error",
            message:
              "Shared files were removed from the dashboard, but the glasses did not confirm the refresh.",
          });
          toast.error("Files removed locally, but glasses did not confirm it.", {
            id: "shared-files",
          });
        }
      } catch (error) {
        console.log("removeSharedCase error:", error);
        setSharedFilesStatus({
          variant: "error",
          message: error.message || "Could not remove shared files.",
        });
        toast.error(error.message || "Could not remove shared files", {
          id: "shared-files",
        });
      } finally {
        setSharedFilesLoading(false);
      }
    },
    [pushSharedFilesToGlasses, sharedFilesLoading]
  );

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

          setLocalStorageItem(
            getUserLocalConfigKey(userId),
            JSON.stringify(normalizedSaved)
          );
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
        xrLayout:
          partial.xrLayout !== undefined
            ? partial.xrLayout
            : xrLayout,
        xrLayoutsByDevice:
          partial.xrLayoutsByDevice !== undefined
            ? partial.xrLayoutsByDevice
            : xrLayoutsByDevice,
        updatedAt: new Date().toISOString(),
      });

      applyDashboardConfig(nextConfig);

      setLocalStorageItem(
        getUserLocalConfigKey(currentUserId),
        JSON.stringify(nextConfig)
      );

      scheduleSaveDashboardConfig(currentUserId, nextConfig);
    },
    [
      currentUserId,
      plan,
      monitorLayout,
      processorsByMonitorId,
      xrLayout,
      xrLayoutsByDevice,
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

  const pushProfileLayoutToGlasses = React.useCallback(async (userId, config) => {
    try {
      const normalizedConfig = normalizeDashboardConfig(config);
      const activeIds = getActiveMonitorIdsFromDashboardConfig(normalizedConfig);
      const fullLayout = normalizeXrLayout(normalizedConfig.xrLayout);
      const liveLayout = filterXrLayoutForActiveMonitors(fullLayout, activeIds);
      const targetDeviceId = mapDeviceSelection || preferredXrealDeviceId;
      const targetIdentity = resolveDashboardXrealCommandIdentity(
        xrealDevices,
        targetDeviceId,
        preferredXrealDevice
      );

      await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: "apply_profile_layout",
          target: "scene",
          userId,
          profileId: userId,
          deviceId: targetIdentity.deviceId || undefined,
          targetDeviceId: targetIdentity.deviceId || undefined,
          socketId: targetIdentity.socketId || undefined,
          deviceName: targetIdentity.deviceName || undefined,
          xrLayout: liveLayout,
          config: {
            ...normalizedConfig,
            xrLayout: fullLayout,
          },
          payload: {
            mode: "profile_startup_layout",
            activeMonitorIds: activeIds,
            deviceId: targetIdentity.deviceId || undefined,
            targetDeviceId: targetIdentity.deviceId || undefined,
            socketId: targetIdentity.socketId || undefined,
          },
        }),
      });
    } catch (error) {
      console.log("pushProfileLayoutToGlasses error:", error);
    }
  }, [mapDeviceSelection, preferredXrealDevice, preferredXrealDeviceId, xrealDevices]);

  const pushXrLayoutToGlasses = React.useCallback(
    async (layoutOverride, options = {}) => {
      const source = options?.source || "";
      const targetIdentity = resolveDashboardXrealCommandIdentity(
        xrealDevices,
        options?.deviceId || preferredXrealDeviceId,
        preferredXrealDevice
      );
      const targetDeviceId = targetIdentity.deviceId;
      const preserveSparseLayout =
        source === "dashboard_map" || source === "dashboard_controls";
      const normalizedLayout = applyMonitorLayoutTitlesToXrLayout(
        normalizeXrLayout(layoutOverride || xrLayoutDraft, {
          preserveSparse: preserveSparseLayout,
        }),
        monitorLayout
      );
      const nextLayout = options?.liveOnly
        ? filterXrLayoutForActiveMonitors(normalizedLayout, activeMonitorIdsRef.current)
        : normalizedLayout;
      const priority =
        options?.priority === true ||
        source === "dashboard_map" ||
        source === "dashboard_controls" ||
        source === "dashboard_layout";
      const response = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: "apply_profile_layout",
          target: "scene",
          userId: currentUserId || "",
          profileId: currentUserId || "",
          deviceId: targetIdentity.deviceId || undefined,
          targetDeviceId: targetIdentity.deviceId || undefined,
          socketId: targetIdentity.socketId || undefined,
          deviceName: options?.deviceName || targetIdentity.deviceName || undefined,
          xrLayout: nextLayout,
          priority,
          config: {
            plan,
            monitorLayout,
            processorsByMonitorId,
            xrLayout: normalizedLayout,
            updatedAt: new Date().toISOString(),
          },
          payload: {
            mode: "dashboard_live_layout",
            source,
            forcePose: options?.forcePose === true,
            deviceId: targetIdentity.deviceId || undefined,
            targetDeviceId: targetIdentity.deviceId || undefined,
            socketId: targetIdentity.socketId || undefined,
            activeMonitorIds: options?.liveOnly
              ? activeMonitorIdsRef.current
              : undefined,
          },
        }),
      });

      let responseData = null;
      try {
        responseData = await response.json();
      } catch {
        responseData = null;
      }

      if (!response.ok || !responseData?.ok || !responseData?.command?.seq) {
        throw new Error(responseData?.message || "The runtime layout command was not queued.");
      }

      if (options?.awaitAck === true) {
        const acknowledged = await waitForSceneControlAck(responseData.command.seq);
        if (!acknowledged)
          throw new Error("The glasses did not acknowledge the layout command.");
      }

      return responseData;
    },
    [
      currentUserId,
      monitorLayout,
      plan,
      processorsByMonitorId,
      preferredXrealDevice,
      preferredXrealDeviceId,
      xrealDevices,
      waitForSceneControlAck,
      xrLayoutDraft,
    ]
  );

  const sendExactSwapCommand = React.useCallback(
    async (firstMonitorId, secondMonitorId, deviceIdOverride = "") => {
      const firstMonitor = Number(String(firstMonitorId || "").match(/\d+/)?.[0]) || 0;
      const secondMonitor = Number(String(secondMonitorId || "").match(/\d+/)?.[0]) || 0;
      if (!firstMonitor || !secondMonitor || firstMonitor === secondMonitor) {
        throw new Error("Two different monitors are required for a swap.");
      }

      const targetIdentity = resolveDashboardXrealCommandIdentity(
        xrealDevices,
        deviceIdOverride || preferredXrealDeviceId,
        preferredXrealDevice
      );
      const targetDeviceId = targetIdentity.deviceId;
      const response = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: "swap_monitors",
          target: firstMonitorId,
          priority: true,
          userId: currentUserId || "",
          profileId: currentUserId || "",
          deviceId: targetIdentity.deviceId || undefined,
          targetDeviceId: targetIdentity.deviceId || undefined,
          socketId: targetIdentity.socketId || undefined,
          deviceName: targetIdentity.deviceName || undefined,
          payload: {
            source: "dashboard_map",
            firstMonitor,
            secondMonitor,
            targetMonitorId: secondMonitorId,
            deviceId: targetIdentity.deviceId || undefined,
            targetDeviceId: targetIdentity.deviceId || undefined,
            socketId: targetIdentity.socketId || undefined,
          },
        }),
      });

      const data = await response.json();
      if (!response.ok || !data?.ok || !data?.command?.seq) {
        throw new Error(data?.error || data?.message || "The exact monitor swap was not queued.");
      }

      const acknowledged = await waitForSceneControlAck(data.command.seq);
      if (!acknowledged) {
        throw new Error("The glasses did not acknowledge the exact monitor swap.");
      }

      return data;
    },
    [
      currentUserId,
      preferredXrealDevice,
      preferredXrealDeviceId,
      waitForSceneControlAck,
      xrealDevices,
    ]
  );

  const schedulePushXrLayout = React.useCallback(
    (layoutOverride, options = {}) => {
      if (xrLayoutPushTimerRef.current) {
        clearTimeout(xrLayoutPushTimerRef.current);
      }

      const source = options?.source || "dashboard_layout";
      const layoutToSend = normalizeXrLayout(layoutOverride || xrLayoutDraft, {
        preserveSparse: source === "dashboard_map" || source === "dashboard_controls",
      });
      xrLayoutPushTimerRef.current = setTimeout(() => {
        pushXrLayoutToGlasses(layoutToSend, {
          liveOnly: true,
          source,
          forcePose: options?.forcePose === true,
          priority: options?.priority === true,
        });
      }, 180);
    },
    [pushXrLayoutToGlasses, xrLayoutDraft]
  );

  const pushLiveXrLayout = React.useCallback(
    (layoutOverride, options = {}) => {
      if (xrLayoutPushTimerRef.current) {
        clearTimeout(xrLayoutPushTimerRef.current);
        xrLayoutPushTimerRef.current = null;
      }
      liveXrLayoutPendingRef.current = {
        layout: layoutOverride || xrLayoutDraft,
        options: { ...options },
      };
      if (liveXrLayoutPushTimerRef.current) return;

      liveXrLayoutPushTimerRef.current = setTimeout(() => {
        liveXrLayoutPushTimerRef.current = null;
        const pending = liveXrLayoutPendingRef.current;
        liveXrLayoutPendingRef.current = null;
        if (!pending) return;

        // Latest-only delivery prevents an earlier slow request from applying
        // an obsolete pose after the user has dragged again.
        pushXrLayoutToGlasses(pending.layout, {
          liveOnly: pending.options?.liveOnly !== false,
          source: pending.options?.source || "dashboard_layout",
          forcePose: pending.options?.forcePose !== false,
          priority: pending.options?.priority === true,
          deviceId: pending.options?.deviceId || "",
          deviceName: pending.options?.deviceName || "",
        });
      }, 70);
    },
    [pushXrLayoutToGlasses, xrLayoutDraft]
  );

  const buildXrMonitorPatchLayout = React.useCallback((layout, monitorIds) => {
    const normalized = normalizeXrLayout(layout || DEFAULT_XR_LAYOUT, {
      preserveSparse: true,
    });
    const idSet = new Set(
      (Array.isArray(monitorIds) ? monitorIds : [monitorIds])
        .filter(Boolean)
        .map((id) => String(id))
    );

    return {
      ...normalized,
      monitors: normalized.monitors.filter((item) => idSet.has(String(item.id))),
    };
  }, []);

  const updateXrPreset = React.useCallback(
    (presetId) => {
      const preset = XR_LAYOUT_PRESETS[presetId] || DEFAULT_XR_LAYOUT;
      layoutMonitorCountTouchedRef.current = true;
      setLayoutMonitorCount(getLayoutPresetCount(preset));
      xrLayoutDraftTouchedRef.current = true;
      setXrLayoutDraft((currentDraft) => {
        const currentById = new Map(
          (currentDraft?.monitors || []).map((item) => [item.id, item])
        );

        return normalizeXrLayout({
          preset: preset.id,
          monitors: preset.monitors.map((item) => ({
            ...item,
            inches: currentById.get(item.id)?.inches || item.inches,
          })),
        });
      });
      setXrLayoutSaveState("idle");
    },
    []
  );

  const handleLayoutMonitorCountChange = React.useCallback(
    (value) => {
      const nextCount = Math.min(
        MAX_DASHBOARD_MONITORS,
        Math.max(1, Number(value) || 1)
      );

      layoutMonitorCountTouchedRef.current = true;
      setLayoutMonitorCount(nextCount);
      updateXrPreset(getFirstLayoutPresetForCount(nextCount).id);
      setSelectedXrMonitorId((currentId) => {
        const currentNumber = getMonitorNumber(currentId);
        return currentNumber && currentNumber <= nextCount
          ? currentId
          : "monitor-1";
      });
    },
    [updateXrPreset]
  );

  const updateXrMonitorInches = React.useCallback((monitorId, inches) => {
    const nextInches = Number(inches);
    xrLayoutDraftDeviceIdRef.current = mapDeviceSelection || preferredXrealDeviceId || "";
    xrLayoutDraftTouchedRef.current = true;
    setXrLayoutDraft((currentDraft) => {
      // Size changes are a property update, not a new placement. When the
      // glasses have reported a live pose, use it as the base so changing
      // inches never resurrects the saved preset's x/y/z coordinates.
      const liveLayout = liveXrealLayoutRef.current;
      const baseLayout = normalizeXrLayout(
        liveLayout || currentDraft || DEFAULT_XR_LAYOUT,
        { preserveSparse: !!liveLayout }
      );
      const nextLayout = normalizeXrLayout({
        ...baseLayout,
        monitors: baseLayout.monitors.map((item) =>
          item.id === monitorId
            ? {
                ...item,
                inches: nextInches,
              }
            : item
        ),
      });
      pushLiveXrLayout(buildXrMonitorPatchLayout(nextLayout, monitorId), {
        source: "dashboard_controls",
        forcePose: true,
        liveOnly: false,
        deviceId: mapDeviceSelection || preferredXrealDeviceId,
      });
      return nextLayout;
    });
    setXrLayoutSaveState("idle");
  }, [buildXrMonitorPatchLayout, mapDeviceSelection, preferredXrealDeviceId, pushLiveXrLayout]);

  const updateXrMonitorPosition = React.useCallback((monitorId, partial, baseOverride = null) => {
    xrLayoutDraftTouchedRef.current = true;
    const rawBaseLayout = baseOverride || xrLayoutDraftRef.current || DEFAULT_XR_LAYOUT;
    const monitorNumber = Number(String(monitorId || "").match(/\d+/)?.[0]) || 1;
    const basePresetCount = getLayoutMonitorCount(rawBaseLayout);
    const targetPreset =
      basePresetCount >= monitorNumber
        ? rawBaseLayout?.preset
        : getFirstLayoutPresetForCount(monitorNumber).id;
    const preserveSparse = baseOverride != null ||
      String(rawBaseLayout?.preset || "").toLowerCase() === "live";
    const baseLayout = normalizeXrLayout(
      {
        ...rawBaseLayout,
        preset: targetPreset,
      },
      { preserveSparse }
    );
    const sourceMonitors = baseLayout.monitors.some((item) => item.id === monitorId)
      ? baseLayout.monitors
      : [
          ...baseLayout.monitors,
          {
            id: monitorId,
            title: "",
            x: 0,
            y: 0,
            z: XR_LAYOUT_DISTANCE,
            inches: 43,
          },
        ];
    const nextLayout = normalizeXrLayout(
      {
        ...baseLayout,
        monitors: sourceMonitors.map((item) =>
          item.id === monitorId ? { ...item, ...partial } : item
        ),
      },
      { preserveSparse }
    );
    xrLayoutDraftDeviceIdRef.current = mapDeviceSelection || preferredXrealDeviceId || "";
    xrLayoutDraftRef.current = nextLayout;
    setXrLayoutDraft(nextLayout);
    pushLiveXrLayout(buildXrMonitorPatchLayout(nextLayout, monitorId), {
      source: "dashboard_map",
      forcePose: true,
      liveOnly: false,
      deviceId: mapDeviceSelection || preferredXrealDeviceId,
    });
    setXrLayoutSaveState("idle");
  }, [buildXrMonitorPatchLayout, mapDeviceSelection, preferredXrealDeviceId, pushLiveXrLayout]);

  const nudgeXrMonitor = React.useCallback((monitorId, delta) => {
    xrLayoutDraftDeviceIdRef.current = mapDeviceSelection || preferredXrealDeviceId || "";
    xrLayoutDraftTouchedRef.current = true;
    setXrLayoutDraft((currentDraft) => {
      const baseLayout = normalizeXrLayout(currentDraft || DEFAULT_XR_LAYOUT);
      const nextLayout = normalizeXrLayout({
        ...baseLayout,
        monitors: baseLayout.monitors.map((item) =>
          item.id === monitorId
            ? {
                ...item,
                x: Number((item.x + (delta.x || 0)).toFixed(2)),
                y: Number((item.y + (delta.y || 0)).toFixed(2)),
                z: Number((item.z + (delta.z || 0)).toFixed(2)),
              }
            : item
        ),
      });
      pushLiveXrLayout(buildXrMonitorPatchLayout(nextLayout, monitorId), { source: "dashboard_controls", forcePose: true, liveOnly: false });
      return nextLayout;
    });
    setXrLayoutSaveState("idle");
  }, [buildXrMonitorPatchLayout, pushLiveXrLayout]);

  const swapXrMonitors = React.useCallback((firstMonitorId, secondMonitorId) => {
    if (!firstMonitorId || !secondMonitorId || firstMonitorId === secondMonitorId) {
      return;
    }

    const hasLocalDraft = xrLayoutDraftTouchedRef.current;
    const draftLayout = normalizeXrLayout(
      xrLayoutDraftRef.current || DEFAULT_XR_LAYOUT,
      { preserveSparse: true }
    );
    const liveLayout = liveXrealLayoutRef.current
      ? normalizeXrLayout(liveXrealLayoutRef.current, { preserveSparse: true })
      : null;
    const liveById = new Map(
      (liveLayout?.monitors || []).map((item) => [String(item.id), item])
    );
    // The glasses are authoritative for the last world pose. Preserve the
    // local draft's labels and sizes, but always take x/y/z from the live
    // runtime snapshot when it exists, so a swap cannot resurrect startup
    // coordinates or an older saved layout.
    const baseLayout = normalizeXrLayout(
      liveLayout
        ? {
            ...draftLayout,
            monitors: draftLayout.monitors.map((item) => {
              const liveItem = liveById.get(String(item.id));
              return liveItem
                ? { ...item, x: liveItem.x, y: liveItem.y, z: liveItem.z }
                : item;
            }),
          }
        : hasLocalDraft
          ? draftLayout
          : xrLayoutDraftRef.current || DEFAULT_XR_LAYOUT,
      { preserveSparse: true }
    );
    const first = baseLayout.monitors.find((item) => item.id === firstMonitorId);
    const second = baseLayout.monitors.find((item) => item.id === secondMonitorId);

    if (!first || !second) {
      return;
    }

    xrLayoutDraftTouchedRef.current = true;

    const firstPlacement = {
      x: first.x,
      y: first.y,
      z: first.z,
    };
    const secondPlacement = {
      x: second.x,
      y: second.y,
      z: second.z,
    };
    const nextLayout = normalizeXrLayout(
      {
        ...baseLayout,
        monitors: baseLayout.monitors.map((item) => {
          if (item.id === firstMonitorId) {
            return { ...item, ...secondPlacement };
          }
          if (item.id === secondMonitorId) {
            return { ...item, ...firstPlacement };
          }
          return item;
        }),
      },
      // A swap is an atomic two-monitor pose patch. Rebuilding the selected
      // preset here would reinsert its baked coordinates for the other slots.
      { preserveSparse: true }
    );

    // Keep the dashboard preview atomic. Unity receives the dedicated swap
    // command below so it exchanges the captured world poses directly rather
    // than rebuilding camera-space coordinates from this draft.
    if (liveXrLayoutPushTimerRef.current) {
      clearTimeout(liveXrLayoutPushTimerRef.current);
      liveXrLayoutPushTimerRef.current = null;
    }
    liveXrLayoutPendingRef.current = null;
    xrLayoutDraftRef.current = nextLayout;
    liveXrealLayoutRef.current = nextLayout;
    setXrLayoutDraft(nextLayout);
    void sendExactSwapCommand(
      firstMonitorId,
      secondMonitorId,
      mapDeviceSelection || preferredXrealDeviceId
    ).catch((error) => {
      console.log("swapXrMonitors exact command error:", error);
    });

    setJustSwappedMonitorIds([firstMonitorId, secondMonitorId]);
    if (swapFxTimerRef.current) {
      clearTimeout(swapFxTimerRef.current);
    }
    swapFxTimerRef.current = setTimeout(() => {
      setJustSwappedMonitorIds([]);
    }, 850);

    setXrLayoutSaveState("idle");
  }, [mapDeviceSelection, preferredXrealDeviceId, sendExactSwapCommand]);

  const saveXrLayoutDraft = React.useCallback(async () => {
    if (!currentUserId || xrLayoutSaveState === "saving") return;

    const draftCount = getLayoutMonitorCount(xrLayoutDraft);
    const nextLayout = normalizeXrLayout(
      draftCount === Number(layoutMonitorCount)
        ? xrLayoutDraft
        : { preset: getFirstLayoutPresetForCount(layoutMonitorCount).id }
    );
    const targetDeviceId = mapDeviceSelection || preferredXrealDeviceId || "";
    const targetDeviceKey = normalizeXrealIdentity(targetDeviceId);
    const nextXrLayoutsByDevice = targetDeviceKey
      ? { ...xrLayoutsByDevice, [targetDeviceKey]: nextLayout }
      : xrLayoutsByDevice;
    const nextConfig = normalizeDashboardConfig({
      plan,
      monitorLayout,
      processorsByMonitorId,
      xrLayout: nextLayout,
      xrLayoutsByDevice: nextXrLayoutsByDevice,
      updatedAt: new Date().toISOString(),
    });

    setXrLayoutSaveState("saving");

    try {
      xrLayoutDraftDeviceIdRef.current = targetDeviceId;
      applyDashboardConfig(nextConfig);
      await pushXrLayoutToGlasses(nextLayout, {
        source: "dashboard_layout",
        forcePose: true,
        awaitAck: true,
        deviceId: targetDeviceId,
      });

    setLocalStorageItem(
      getUserLocalConfigKey(currentUserId),
      JSON.stringify(nextConfig)
    );

    const savedConfig = await saveUserDashboardConfig(currentUserId, nextConfig);
    if (savedConfig) {
      const normalizedSaved = normalizeDashboardConfig(savedConfig);
      xrLayoutDraftTouchedRef.current = false;
      applyDashboardConfig(normalizedSaved);
      setXrLayoutDraft(normalizedSaved.xrLayout);

      setLocalStorageItem(
        getUserLocalConfigKey(currentUserId),
        JSON.stringify(normalizedSaved)
      );

      await pushProfileLayoutToGlasses(currentUserId, normalizedSaved);
      await pushXrLayoutToGlasses(normalizedSaved.xrLayout, {
        source: "dashboard_layout",
        forcePose: true,
        awaitAck: true,
        deviceId: targetDeviceId,
      });
      setXrLayoutSaveState("saved");
      window.setTimeout(() => setXrLayoutSaveState("idle"), 1600);
      return;
    }
    } catch (error) {
      console.error("saveXrLayoutDraft error:", error);
    }

    setXrLayoutSaveState("error");
  }, [
    applyDashboardConfig,
    currentUserId,
    getUserLocalConfigKey,
    mapDeviceSelection,
    monitorLayout,
    plan,
    processorsByMonitorId,
    pushProfileLayoutToGlasses,
    pushXrLayoutToGlasses,
    preferredXrealDeviceId,
    saveUserDashboardConfig,
    layoutMonitorCount,
    xrLayoutDraft,
    xrLayoutsByDevice,
    xrLayoutSaveState,
  ]);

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
        setXrealDevices(normalizeXrealDeviceList(respjson.data));
      }
    } catch (error) {
      console.log("Initial XREAL status error:", error);
    }
  }, []);

  const clearProcessorMessageTimer = React.useCallback(() => {
    if (processorMessageTimerRef.current) {
      window.clearTimeout(processorMessageTimerRef.current);
      processorMessageTimerRef.current = null;
    }
  }, []);

  const showProcessorMessage = React.useCallback(
    (message) => {
      setProcessorMessage(message);
      if (typeof window === "undefined") return;

      clearProcessorMessageTimer();
      processorMessageTimerRef.current = window.setTimeout(() => {
        setProcessorMessage("");
        processorMessageTimerRef.current = null;
      }, 2600);
    },
    [clearProcessorMessageTimer]
  );

  const refreshProcessorStatus = React.useCallback(async ({ wake = false } = {}) => {
    try {
      const response = await fetch(
        wake ? `${PROCESSOR_CONTROL_URL}?refresh=1` : PROCESSOR_CONTROL_URL,
        {
        cache: "no-store",
        }
      );
      const data = await response.json();
      const now = Date.now();
      const isOnline = Boolean(
        data?.online ||
          data?.processorOnline ||
          data?.serverOnline ||
          data?.heartbeat ||
          data?.signalOnline ||
          data?.deviceOnline
      );

      if (isOnline) {
        processorLastOnlineAtRef.current = now;
      }

      setProcessorStatus((prev) => ({
        ...prev,
        ...data,
        name: data?.name || PROCESSOR_NAME,
        lastOnlineAt: isOnline
          ? now
          : prev.lastOnlineAt || processorLastOnlineAtRef.current || 0,
      }));

      return data;
    } catch (error) {
      setProcessorStatus((prev) => ({
        ...prev,
        ok: false,
        online: false,
        processorOnline: false,
        serverOnline: false,
        signalOnline: false,
        heartbeat: false,
        deviceOnline: false,
        connected: false,
        powered: false,
        error: error?.message || "Processor control offline",
      }));
      return null;
    }
  }, []);

  const reloadProcessorServer = React.useCallback(async () => {
    if (processorRefreshLoading) return;

    setProcessorRefreshLoading(true);
    setProcessorMessage("Checking server...");

    let lastData = null;
    let signalDetected = false;

    try {
      for (let attempt = 0; attempt < 10; attempt += 1) {
        lastData = await refreshProcessorStatus({ wake: true });

        const serverOnline = Boolean(
          lastData?.online || lastData?.processorOnline || lastData?.serverOnline
        );
        signalDetected = Boolean(
          lastData?.signalOnline ||
            lastData?.heartbeat ||
            lastData?.deviceOnline ||
            lastData?.connected
        );

        if (signalDetected) {
          showProcessorMessage("Device signal detected");
          break;
        }

        if (serverOnline) {
          setProcessorMessage("Server online. Waiting for device signal...");
        } else {
          setProcessorMessage("Waking server...");
        }

        await new Promise((resolve) => window.setTimeout(resolve, 1200));
      }

      if (!signalDetected) {
        const serverOnline = Boolean(
          lastData?.online || lastData?.processorOnline || lastData?.serverOnline
        );
        showProcessorMessage(
          serverOnline
            ? "Server online. Waiting for device signal."
            : "Server is still starting. Try again."
        );
      }
    } finally {
      setProcessorRefreshLoading(false);
    }
  }, [
    processorRefreshLoading,
    refreshProcessorStatus,
    showProcessorMessage,
  ]);

  const sendProcessorAction = React.useCallback(
    async (action, label) => {
      setProcessorActionLoading(action);
      setProcessorMessage("");

      try {
        const response = await fetch(PROCESSOR_CONTROL_URL, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
            "Cache-Control": "no-cache",
          },
          body: JSON.stringify({ action }),
        });
        const data = await response.json();

        if (!response.ok || data?.ok === false) {
          throw new Error(data?.error || "Processor command failed");
        }

        showProcessorMessage(`${label} sent to ${data?.name || PROCESSOR_NAME}`);
        await refreshProcessorStatus();
      } catch (error) {
        showProcessorMessage(error?.message || "Processor control offline");
        await refreshProcessorStatus();
      } finally {
        setProcessorActionLoading("");
      }
    },
    [refreshProcessorStatus, showProcessorMessage]
  );

  const toggleGlassesControlPanel = React.useCallback(async () => {
    if (controlPanelLoading) return;

    const nextVisible = !controlPanelVisible;
    setControlPanelLoading(true);
    try {
      const response = await fetch("/api/hxtend/scene-control", {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "Cache-Control": "no-cache",
        },
        body: JSON.stringify({
          action: nextVisible ? "show_control_panel" : "hide_control_panel",
          target: "xreal",
          userId: currentUserId || "",
          profileId: currentUserId || "",
          deviceId: preferredXrealDeviceId || undefined,
          deviceName:
            preferredXrealDevice?.deviceName ||
            preferredXrealDevice?.name ||
            undefined,
          payload: {
            deviceId: preferredXrealDeviceId || undefined,
            source: "dashboard_control_panel",
          },
          priority: true,
        }),
      });
      const data = await response.json();
      if (!response.ok || data?.ok === false) {
        throw new Error(data?.error || "Control panel command failed");
      }

      const acknowledged = await waitForSceneControlAck(data?.command?.seq);
      if (!acknowledged) {
        throw new Error("The glasses did not acknowledge the control panel command.");
      }

      setControlPanelVisible(nextVisible);
      showProcessorMessage(
        nextVisible
          ? "Control panel shown in glasses"
          : "Control panel hidden in glasses"
      );
    } catch (error) {
      showProcessorMessage(error?.message || "Control panel command failed");
    } finally {
      setControlPanelLoading(false);
    }
  }, [
    controlPanelLoading,
    controlPanelVisible,
    currentUserId,
    preferredXrealDevice,
    preferredXrealDeviceId,
    showProcessorMessage,
    waitForSceneControlAck,
  ]);

  React.useEffect(() => {
    if (typeof window === "undefined") return undefined;

    loadInitialXrealStatus();

    let socket = null;
    try {
      socket = io(Parameters.socketUrl || Parameters.url, {
        transports: ["websocket", "polling"],
        reconnection: true,
        reconnectionAttempts: Infinity,
        reconnectionDelay: 750,
      });

      socket.on("xreal_status_changed", (payload) => {
        if (payload?.status === "ok" && Array.isArray(payload?.data)) {
          setXrealDevices(normalizeXrealDeviceList(payload.data));
        }
      });
    } catch (error) {
      console.log("XREAL realtime socket error:", error);
    }

    const interval = window.setInterval(() => {
      loadInitialXrealStatus();
    }, 6000);

    return () => {
      window.clearInterval(interval);
      socket?.disconnect?.();
    };
  }, [loadInitialXrealStatus]);

  React.useEffect(() => {
    if (typeof window === "undefined") return undefined;

    refreshProcessorStatus();
    const interval = window.setInterval(refreshProcessorStatus, 2500);

    return () => {
      window.clearInterval(interval);
      clearProcessorMessageTimer();
    };
  }, [clearProcessorMessageTimer, refreshProcessorStatus]);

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
        const localRaw = getLocalStorageItem(getUserLocalConfigKey(currentUserId));

        if (localRaw) {
          localFallback = normalizeDashboardConfig(JSON.parse(localRaw));
          applyDashboardConfig(localFallback);
        }
      } catch (error) {
        console.log("local user config parse error:", error);
      }

      if (!localFallback) {
        applyDashboardConfig(DEFAULT_DASHBOARD_CONFIG);
      }

      setConfigReady(true);

      const remoteConfig = await fetchUserDashboardConfig(currentUserId);

      if (!remoteConfig && localFallback) {
        applyDashboardConfig(localFallback);
      }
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
    xrLayoutDraftTouchedRef.current = false;
    layoutMonitorCountTouchedRef.current = false;
  }, [currentUserId]);

  React.useEffect(() => {
    if (xrLayoutDraftTouchedRef.current) return;

    setXrLayoutDraft(normalizeXrLayout(xrLayout));
    setXrLayoutSaveState("idle");
  }, [xrLayout]);

  React.useEffect(() => {
    const monitorIds = (xrLayoutDraft?.monitors || []).map((item) => item.id);
    if (monitorIds.length > 0 && !monitorIds.includes(selectedXrMonitorId)) {
      setSelectedXrMonitorId(monitorIds[0]);
    }
  }, [selectedXrMonitorId, xrLayoutDraft]);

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
    fetchSharedFiles();

    return () => {
      window.removeEventListener("resize", onResize);
    };
  }, [authChecked, configReady, getOtherDevices, loadInitialXrealStatus, fetchMonitorProcedures, fetchSharedFiles]);

  React.useEffect(() => {
    if (!authChecked || !configReady) return;

    const interval = setInterval(() => {
      getOtherDevices();
      fetchMonitorProcedures();
      fetchSharedFiles();
    }, 9000);

    return () => clearInterval(interval);
  }, [authChecked, configReady, getOtherDevices, fetchMonitorProcedures, fetchSharedFiles]);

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
    }, 7000);

    return () => clearInterval(interval);
  }, [authChecked, configReady, loadInitialXrealStatus]);

  React.useEffect(() => {
    if (!authChecked || !currentUserId || !configReady) return;

    const interval = setInterval(() => {
      fetchUserDashboardConfig(currentUserId, { silent: true });
    }, 12000);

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
        console.debug("Mappings proxy unavailable:", error?.message || error);
      }
    };

    fetchMappings();
    interval = setInterval(fetchMappings, 5000);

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
      if (xrLayoutPushTimerRef.current) clearTimeout(xrLayoutPushTimerRef.current);
      if (liveXrLayoutPushTimerRef.current) clearTimeout(liveXrLayoutPushTimerRef.current);
      if (swapFxTimerRef.current) clearTimeout(swapFxTimerRef.current);
    };
  }, []);

  const xrealCards = React.useMemo(() => {
    // XREAL cards are driven only by the live XREAL status endpoint. The
    // generic device store can contain stale records from an earlier session,
    // so it must never be used to add another Beam Pro card.
    return normalizeXrealDeviceList(xrealDevices).filter(isXrealDeviceConnected);
  }, [xrealDevices]);

  const canonicalXrealDevices = React.useMemo(
    () => normalizeXrealDeviceList(xrealDevices).filter(isXrealDeviceConnected),
    [xrealDevices]
  );

  const mapDeviceOptions = React.useMemo(
    () =>
      canonicalXrealDevices
        .map((device) => ({
          id: getDashboardXrealDeviceId(device),
          name: getXrealDeviceName(device),
          device,
        }))
        .filter((option) => option.id),
    [canonicalXrealDevices]
  );

  React.useEffect(() => {
    if (mapDeviceOptions.length === 0) {
      setMapDeviceSelection("");
      return;
    }

    const availableIds = mapDeviceOptions.map((option) => option.id);
    setMapDeviceSelection((current) =>
      availableIds.includes(current)
        ? current
        : preferredXrealDeviceId && availableIds.includes(preferredXrealDeviceId)
        ? preferredXrealDeviceId
      : availableIds[0]
    );
  }, [mapDeviceOptions, preferredXrealDeviceId]);

  React.useEffect(() => {
    const deviceKey = normalizeXrealIdentity(
      mapDeviceSelection || preferredXrealDeviceId
    );
    const scopedLayout = deviceKey ? xrLayoutsByDevice?.[deviceKey] : null;
    const nextLayout = normalizeXrLayout(
      scopedLayout || globalXrLayoutRef.current || DEFAULT_XR_LAYOUT
    );
    const nextSignature = JSON.stringify(nextLayout);

    xrLayoutDraftTouchedRef.current = false;
    layoutMonitorCountTouchedRef.current = false;
    xrLayoutDraftDeviceIdRef.current = mapDeviceSelection || preferredXrealDeviceId || "";
    globalXrLayoutRef.current = globalXrLayoutRef.current || nextLayout;

    setXrLayout((current) =>
      JSON.stringify(current) === nextSignature ? current : nextLayout
    );
    setXrLayoutDraft((current) =>
      JSON.stringify(current) === nextSignature ? current : nextLayout
    );
    setLayoutMonitorCount(getLayoutMonitorCount(nextLayout));
    setXrLayoutSaveState("idle");
  }, [mapDeviceSelection, preferredXrealDeviceId, xrLayoutsByDevice]);

  const liveXrealMonitorPayload = React.useMemo(() => {
    const devices = canonicalXrealDevices;
    const activeDevice =
      devices.find(
        (device) => getDashboardXrealDeviceId(device) === mapDeviceSelection
      ) || preferredXrealDevice;
    const monitors = activeDevice?.monitorLayout?.monitors;
    const status = String(
      activeDevice?.status ||
        activeDevice?.connectionState ||
        activeDevice?.state ||
        ""
    ).toLowerCase();
    const explicitlyDisconnected =
      activeDevice?.connected === false ||
      activeDevice?.isConnected === false ||
      activeDevice?.online === false ||
      activeDevice?.isOnline === false ||
      Number(activeDevice?.status) === 0 ||
      status === "offline" ||
      status === "disconnected";

    return Array.isArray(monitors) && monitors.length > 0 && !explicitlyDisconnected
      ? activeDevice.monitorLayout
      : null;
  }, [canonicalXrealDevices, mapDeviceSelection, preferredXrealDevice]);

  const liveXrealMonitorIds = React.useMemo(() => {
    const monitors = Array.isArray(liveXrealMonitorPayload?.monitors)
      ? liveXrealMonitorPayload.monitors
      : [];

    return monitors
      .map((monitor) => String(monitor?.id || "").trim())
      .filter((id) => /^monitor-(?:[1-9]|10)$/.test(id));
  }, [liveXrealMonitorPayload]);

  const liveXrealLayout = React.useMemo(() => {
    if (!Array.isArray(liveXrealMonitorPayload?.monitors) || liveXrealMonitorIds.length === 0) {
      return null;
    }

    return normalizeXrLayout(
      {
        preset: getFirstLayoutPresetForCount(MAX_DASHBOARD_MONITORS).id,
        monitors: liveXrealMonitorPayload.monitors,
      },
      { preserveSparse: true }
    );
  }, [liveXrealMonitorIds.length, liveXrealMonitorPayload]);

  React.useEffect(() => {
    liveXrealLayoutRef.current = liveXrealLayout;
  }, [liveXrealLayout]);

  const visibleMonitorLayout = React.useMemo(() => {
    const byId = new Map(monitorLayout.map((item) => [item.id, item]));
    return visualMonitorOrder
      .filter((id) => {
        const monitorNumber = getMonitorNumber(id);
        return monitorNumber >= 1 && monitorNumber <= layoutMonitorCount;
      })
      .map((id) => byId.get(id))
      .filter(Boolean);
  }, [layoutMonitorCount, monitorLayout, visualMonitorOrder]);

  const configuredActiveMonitorIds = React.useMemo(
    () =>
      visibleMonitorLayout
        .filter((item) => {
          if (!item || item.locked) return false;

          const monitorNumber = getMonitorNumber(item.id);
          if (monitorNumber < 1 || monitorNumber > layoutMonitorCount) return false;

          return hasConfiguredMonitorSource(item);
        })
        .map((item) => item.id),
    [layoutMonitorCount, visibleMonitorLayout]
  );

  const mapActiveMonitorIds = React.useMemo(() => {
    const configuredSet = new Set(configuredActiveMonitorIds);
    const liveConfiguredIds = liveXrealMonitorIds.filter((id) => configuredSet.has(id));
    if (liveConfiguredIds.length > 0) {
      return liveConfiguredIds;
    }

    // The dashboard count is the source of truth. Do not resurrect monitors
    // merely because Unity still reports an old pose or draft layout.
    return configuredActiveMonitorIds;
  }, [configuredActiveMonitorIds, liveXrealMonitorIds]);

  const activeMonitorIds = React.useMemo(
    () => mapActiveMonitorIds,
    [mapActiveMonitorIds]
  );

  React.useEffect(() => {
    activeMonitorIdsRef.current = activeMonitorIds;
  }, [activeMonitorIds]);

  const monitorDisplayLabels = React.useMemo(
    () =>
      Object.fromEntries(
        monitorLayout.map((item) => [
          item.id,
          formatMonitorDisplayName(
            item.id,
            item.title || monitorProcedures[item.id] || ""
          ),
        ])
      ),
    [monitorLayout, monitorProcedures]
  );

  const mapSwapOptions = React.useMemo(
    () =>
      mapActiveMonitorIds.map((id) => ({
        id,
        label: monitorDisplayLabels[id] || `M${getMonitorNumber(id) || 1}`,
      })),
    [mapActiveMonitorIds, monitorDisplayLabels]
  );

  const activeMonitorSignature = mapActiveMonitorIds.join("|");
  React.useEffect(() => {
    if (mapSwapOptions.length === 0) return;

    const optionIds = mapSwapOptions.map((option) => option.id);
    setMapSwapFromId((current) =>
      optionIds.includes(current) ? current : optionIds[0]
    );
    setMapSwapToId((current) => {
      if (optionIds.includes(current) && current !== mapSwapFromId) {
        return current;
      }
      return optionIds.find((id) => id !== mapSwapFromId) || optionIds[0];
    });
  }, [activeMonitorSignature, mapSwapFromId, mapSwapOptions]);

  const selectedLayoutGroup =
    XR_LAYOUT_PRESET_GROUPS.find((group) => group.count === Number(layoutMonitorCount)) ||
    XR_LAYOUT_PRESET_GROUPS[0];

  const selectedXrMonitor =
    (xrLayoutDraft?.monitors || []).find(
      (monitor) => monitor.id === selectedXrMonitorId
    ) || (xrLayoutDraft?.monitors || [])[0];

  const hasUnsavedXrLayout = React.useMemo(
    () => !areXrLayoutsEqual(xrLayoutDraft, xrLayout),
    [xrLayoutDraft, xrLayout]
  );

  const processorRecentlyOnline =
    Boolean(processorStatus?.lastOnlineAt) &&
    Date.now() - Number(processorStatus.lastOnlineAt) < PROCESSOR_ONLINE_GRACE_MS;
  const processorOnline = Boolean(
    processorStatus?.online ||
      processorStatus?.processorOnline ||
      processorStatus?.serverOnline ||
      processorRecentlyOnline
  );
  const processorSignalOnline = Boolean(
    processorStatus?.signalOnline ||
      processorStatus?.heartbeat ||
      processorStatus?.deviceOnline ||
      processorStatus?.connected
  );
  const processorPowered = Boolean(processorStatus?.powered);
  const processorDisplayName = processorStatus?.name || PROCESSOR_NAME;
  const processorDeviceId = processorStatus?.deviceId || "procesadora-01";

  if (!authChecked || !currentUser) {
    return (
      <ThemeProvider theme={mdTheme}>
        <Box
          sx={{
            minHeight: "100vh",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
                background: "#f6f8fb",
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
        <MobileDashboardNavigation section={mobileSection} onSectionChange={navigateMobileSection} user={currentUser} />
        <div className={mobileStyles.desktopNavigation}><DashboardContainer /></div>

        <Box
          component="main"
          className={mobileStyles.main}
          sx={{
            flexGrow: 1,
            minHeight: "100vh",
            overflow: "auto",
            width: "100%",
            pt: { xs: "88px", sm: "100px", md: "108px" },
            px: { xs: 1.25, sm: 2, md: 2.5 },
            pb: { xs: 2, md: 3 },
            background: "#f6f8fb",
          }}
        >
          <Toaster position="bottom-center" />

          <Box sx={{ px: 0, pb: 2 }}>
            {mobileSection !== "overview" && (
              <div key={mobileSection} className={mobileStyles.sectionIntro}>
                <p className={mobileStyles.sectionEyebrow}>Dashboard</p>
                <h1>{{ monitors: "Monitors", controls: "Controls", devices: "Devices" }[mobileSection]}</h1>
                <p>{{ monitors: "View and configure your screen feeds.", controls: "Manage layouts, patients, files and processor settings.", devices: "Manage your connected equipment." }[mobileSection]}</p>
              </div>
            )}
            {mobileSection === "overview" && (
              <MobileDashboardOverview
                user={currentUser}
                plan={plan}
                configuredMonitors={configuredActiveMonitorIds.length}
                monitorSlots={visibleMonitorLayout.length}
                connectedGlasses={xrealCards.length}
                processorName={processorDisplayName}
                processorOnline={processorOnline}
                onNavigate={navigateMobileSection}
              />
            )}
            <Card
              className={mobileVisible()}
              elevation={0}
              sx={{
                mb: { xs: 2.5, md: 4 },
                borderRadius: { xs: "22px", md: "28px" },
                background: "#1f7ed6",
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
                  background: "transparent",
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

            <Stack className={mobileStyles.sectionStack} spacing={{ xs: 2.5, md: 4.5 }}>
              <Card
                className={`${mobileStyles.sectionCard} ${mobileVisible("monitors", "controls") || ""}`}
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent className={mobileStyles.sectionContent} sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    className={mobileStyles.desktopHeading}
                    title="Monitors"
                    subtitle={`Your current ${plan.name} includes ${plan.monitors} monitor${
                      plan.monitors > 1 ? "s" : ""
                    }. Locked cards can be unlocked by changing the plan in Profile.`}
                  />

                  <Box
                    className={mobileStyles.monitorGrid}
                    sx={{
                      display: "grid",
                      gridTemplateColumns: {
                        xs: "1fr",
                        lg: "minmax(280px, 0.82fr) minmax(0, 1.55fr)",
                      },
                      gap: { xs: 1.5, md: 2 },
                      alignItems: "stretch",
                      borderRadius: { xs: "16px", md: "18px" },
                      border: "1px solid rgba(15,23,42,0.08)",
                      background: "#f7faf9",
                      p: { xs: 1.1, sm: 1.4, md: 1.7 },
                    }}
                  >
                    <Box
                      className={`${mobileStyles.monitorPanel} ${mobileVisible("monitors") || ""}`}
                      sx={{
                        borderRadius: "14px",
                        background: "#eef8f5",
                        border: "1px solid rgba(20,184,166,0.18)",
                        p: { xs: 1.2, sm: 1.4 },
                        minWidth: 0,
                      }}
                    >
                      <Stack
                        direction={{ xs: "column", sm: "row" }}
                        justifyContent="space-between"
                        alignItems={{ xs: "stretch", sm: "center" }}
                        spacing={1}
                        sx={{ mb: 1.2 }}
                      >
                        <Typography
                          sx={{
                            color: "#0f172a",
                            fontWeight: 900,
                            fontSize: "0.95rem",
                          }}
                        >
                          Available Screens
                        </Typography>
                        <Stack
                          direction="row"
                          spacing={0.8}
                          alignItems="center"
                          justifyContent={{ xs: "space-between", sm: "flex-end" }}
                        >
                          <FormControl size="small" sx={{ minWidth: 140 }}>
                            <InputLabel>Monitors</InputLabel>
                            <Select
                              value={layoutMonitorCount}
                              label="Monitors"
                              onChange={(event) =>
                                handleLayoutMonitorCountChange(event.target.value)
                              }
                              sx={{
                                borderRadius: "10px",
                                background: "#ffffff",
                                fontWeight: 800,
                                ".MuiSelect-select": {
                                  py: 0.75,
                                  fontSize: "0.8rem",
                                },
                              }}
                            >
                              {XR_LAYOUT_PRESET_GROUPS.map((group) => (
                                <MenuItem key={group.count} value={group.count}>
                                  {group.count} monitor{group.count > 1 ? "s" : ""}
                                </MenuItem>
                              ))}
                            </Select>
                          </FormControl>
                          <Chip
                            size="small"
                            label={`${visibleMonitorLayout.length} screens`}
                            sx={{
                              background: "#ffffff",
                              color: "#0f766e",
                              fontWeight: 800,
                            }}
                          />
                        </Stack>
                      </Stack>

                      <Box
                        className={mobileStyles.monitorList}
                        sx={{
                          display: "grid",
                          gridTemplateColumns: {
                            xs: "1fr",
                            sm: "repeat(2, minmax(0, 1fr))",
                            lg: "1fr",
                            xl: "repeat(2, minmax(0, 1fr))",
                          },
                          gap: 1,
                          maxHeight: { lg: 740 },
                          overflowY: "auto",
                          pr: { lg: 0.4 },
                          alignItems: "stretch",
                        }}
                      >
                        {(!isMobileDashboard || mobileSection === "monitors") && visibleMonitorLayout.map((assignment, visualIndex) => {
                          const locked = assignment.locked;
                          const connected = hasConfiguredMonitorSource(assignment);

                          const feedUrl = buildMonitorPreviewFeedUrl(
                            assignment.id,
                            assignment.rtspUrl,
                            assignment.feedUrl
                          );
                          const feedUrls = buildMonitorPreviewFeedUrls(
                            assignment.id,
                            assignment.rtspUrl,
                            assignment.feedUrl
                          );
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
                                willChange: "transform",
                                "&:active": {
                                  cursor: locked ? "pointer" : "grabbing",
                                },
                              }}
                            >
                              <AvailableMonitorTile
                                monitorId={assignment.id}
                                title={
                                  monitorProcedures[assignment.id] ||
                                  assignment.title
                                }
                                selected={selectedXrMonitorId === assignment.id}
                                connected={connected}
                                feedUrl={feedUrl}
                                feedUrls={feedUrls}
                                processorType={processorType}
                                locked={locked}
                                visualSlot={visualIndex}
                                isDragging={draggedMonitorId === assignment.id}
                                isDragOver={dragOverMonitorId === dragId}
                                isSwapping={justSwappedMonitorIds.includes(
                                  assignment.id
                                )}
                                planName={plan.name}
                                onClick={() => {
                                  if (locked) {
                                    router.push("/profile");
                                    return;
                                  }

                                  setSelectedXrMonitorId(assignment.id);
                                  setPendingProcedureMonitorId(assignment.id);
                                  setProcedureDrafts((prev) => ({
                                    ...prev,
                                    [assignment.id]:
                                      monitorProcedures[assignment.id] ||
                                      prev[assignment.id] ||
                                      assignment.title ||
                                      "",
                                  }));
                                  setRtspDrafts((prev) => ({
                                    ...prev,
                                    [assignment.id]:
                                      assignment.rtspUrl ||
                                      prev[assignment.id] ||
                                      (isRtspDashboardMonitor(assignment.id) ? "rtsp://" : ""),
                                  }));
                                  setProcedureSendState("idle");
                                  setStreamCommandState("idle");
                                  setProcedureModalOpen(true);
                                }}
                              />
                            </Box>
                          );
                        })}
                      </Box>
                    </Box>

                    <Box
                      className={`${mobileStyles.controlPanel} ${mobileVisible("controls") || ""}`}
                      sx={{
                        borderRadius: "14px",
                        background: "#ffffff",
                        border: "1px solid rgba(15,23,42,0.08)",
                        boxShadow: "0 16px 32px rgba(15,23,42,0.06)",
                        p: { xs: 1.2, sm: 1.6 },
                        minWidth: 0,
                      }}
                    >
                      <Stack
                        className={mobileStyles.panelTabs}
                        role="group"
                        aria-label="Control panels"
                        direction={{ xs: "column", sm: "row" }}
                        spacing={1}
                        sx={{
                          mb: 2,
                          p: 0.5,
                          borderRadius: "12px",
                          background: "#f1f5f9",
                          border: "1px solid #e2e8f0",
                        }}
                      >
                        {[
                          ["layout", "Layout"],
                          ["map", "Map"],
                          ["patients", "Patients"],
                          ["share", "Share files"],
                          ["processor", processorDisplayName],
                        ].map(([tabId, label]) => {
                          const selected = monitorPanelTab === tabId;
                          return (
                            <Button
                              key={tabId}
                              aria-pressed={selected}
                              onClick={() => setMonitorPanelTab(tabId)}
                              sx={{
                                flex: 1,
                                minHeight: 38,
                                borderRadius: "9px",
                                textTransform: "none",
                                fontWeight: 900,
                                background: selected ? "#ffffff" : "transparent",
                                color: selected ? "#0f172a" : "#64748b",
                                boxShadow: selected
                                  ? "0 8px 18px rgba(15,23,42,0.08)"
                                  : "none",
                                "&:hover": {
                                  background: selected ? "#ffffff" : "#e2e8f0",
                                },
                              }}
                            >
                              {label}
                            </Button>
                          );
                        })}
                      </Stack>

                      {monitorPanelTab === "layout" ? (
                        <>
                      <SectionHeader
                        title="Layout"
                        subtitle={
                          mapDeviceOptions.length > 0
                            ? "Saved independently for the selected glasses."
                            : "Connect glasses to save an individual layout."
                        }
                        action={
                          <Stack
                            direction={{ xs: "column", sm: "row" }}
                            spacing={1}
                            sx={{ width: { xs: "100%", md: "auto" } }}
                          >
                            <FormControl
                              size="small"
                              sx={{ minWidth: { xs: "100%", sm: 210 } }}
                              disabled={mapDeviceOptions.length === 0}
                            >
                              <InputLabel>Glasses</InputLabel>
                              <Select
                                label="Glasses"
                                value={
                                  mapDeviceSelection ||
                                  mapDeviceOptions[0]?.id ||
                                  ""
                                }
                                onChange={(event) =>
                                  setMapDeviceSelection(event.target.value)
                                }
                              >
                                {mapDeviceOptions.map((option) => (
                                  <MenuItem key={option.id} value={option.id}>
                                    {option.name}
                                  </MenuItem>
                                ))}
                              </Select>
                            </FormControl>
                            <Button
                              variant="contained"
                              onClick={saveXrLayoutDraft}
                              disabled={
                                xrLayoutSaveState === "saving" ||
                                !currentUserId
                              }
                              sx={{
                                borderRadius: "10px",
                                textTransform: "none",
                                fontWeight: 900,
                                background: xrLayoutSaveState === "saved"
                                  ? "#16a34a"
                                  : "#2563eb",
                                boxShadow: "0 12px 24px rgba(37,99,235,0.16)",
                                width: { xs: "100%", sm: "auto" },
                                minWidth: { sm: 104 },
                              }}
                            >
                              {xrLayoutSaveState === "saving"
                                ? "Applying..."
                                : xrLayoutSaveState === "saved"
                                ? "Applied"
                                : xrLayoutSaveState === "error"
                                ? "Retry"
                                : "Apply"}
                            </Button>
                          </Stack>
                        }
                      />

                      <Stack spacing={1.1}>
                        <Stack
                          direction={{ xs: "column", sm: "row" }}
                          alignItems={{ xs: "stretch", sm: "center" }}
                          justifyContent="space-between"
                          spacing={1}
                          sx={{
                            borderRadius: "12px",
                            border: "1px solid #e5edf4",
                            background: "#f8fbff",
                            p: 1,
                          }}
                        >
                          <Stack direction="row" alignItems="center" spacing={0.8}>
                            <Box
                              sx={{
                                width: 36,
                                height: 36,
                                borderRadius: "999px",
                                border: "1px solid #2563eb",
                                display: "flex",
                                alignItems: "center",
                                justifyContent: "center",
                                color: "#2563eb",
                                background: "#ffffff",
                                flexShrink: 0,
                                p: "5px",
                              }}
                            >
                              <Box
                                sx={{
                                  width: "100%",
                                  height: "100%",
                                  borderRadius: "5px",
                                  background:
                                    "linear-gradient(145deg, #f8faf7, #d7dbd3)",
                                  border: "1px solid rgba(148,163,184,0.8)",
                                  p: "2px",
                                }}
                              >
                                <Box
                                  sx={{
                                    width: "100%",
                                    height: "73%",
                                    borderRadius: "2px",
                                    background:
                                      "linear-gradient(135deg, #05070a, #111827)",
                                  }}
                                />
                                <Box
                                  sx={{
                                    width: "44%",
                                    height: "2px",
                                    mx: "auto",
                                    mt: "2px",
                                    borderRadius: "999px",
                                    background: "#0ea5e9",
                                  }}
                                />
                              </Box>
                            </Box>
                            <Typography
                              sx={{
                                color: "#0f172a",
                                fontWeight: 950,
                                fontSize: "0.98rem",
                              }}
                            >
                              {layoutMonitorCount} monitor{layoutMonitorCount > 1 ? "s" : ""}
                            </Typography>
                          </Stack>
                        </Stack>

                        <Box
                          sx={{
                            display: "grid",
                            gridTemplateColumns: {
                              xs: "repeat(1, minmax(0, 1fr))",
                              sm: "repeat(2, minmax(0, 1fr))",
                              xl: "repeat(4, minmax(0, 1fr))",
                            },
                            gap: 1,
                          }}
                        >
                          {selectedLayoutGroup.presets.map((preset) => (
                            <LayoutPresetTile
                              key={preset.id}
                              preset={preset}
                              selected={xrLayoutDraft?.preset === preset.id}
                              onClick={() => updateXrPreset(preset.id)}
                            />
                          ))}
                        </Box>
                      </Stack>
                        </>
                      ) : monitorPanelTab === "map" ? (
                        <Box
                          sx={{
                            borderRadius: "14px",
                            border: "1px solid rgba(14,165,233,0.18)",
                            background: "#f8fbff",
                            p: { xs: 1.2, sm: 1.6 },
                          }}
                        >
                          <SectionHeader
                            title="Map"
                            subtitle="Drag each monitor to move it live in the glasses."
                            action={
                              <Stack
                                direction={{ xs: "column", sm: "row" }}
                                spacing={1}
                                alignItems={{ xs: "stretch", sm: "center" }}
                                sx={{
                                  width: { xs: "100%", md: "auto" },
                                  flexWrap: { xs: "nowrap", sm: "wrap" },
                                }}
                              >
                                <FormControl
                                  size="small"
                                  sx={{ minWidth: { xs: "100%", sm: 190 } }}
                                  disabled={mapDeviceOptions.length === 0}
                                >
                                  <InputLabel>Glasses</InputLabel>
                                  <Select
                                    label="Glasses"
                                    value={
                                      mapDeviceSelection ||
                                      mapDeviceOptions[0]?.id ||
                                      ""
                                    }
                                    onChange={(event) =>
                                      setMapDeviceSelection(event.target.value)
                                    }
                                  >
                                    {mapDeviceOptions.map((option) => (
                                      <MenuItem key={option.id} value={option.id}>
                                        {option.name}
                                      </MenuItem>
                                    ))}
                                  </Select>
                                </FormControl>
                                <Button
                                  variant="outlined"
                                  startIcon={<CastConnected />}
                                  disabled={
                                    mapDeviceOptions.length === 0 ||
                                    streamCommandState === "sending"
                                  }
                                  onClick={() =>
                                    sendFirstPersonStreamCommand({
                                      action: "stream_toggle",
                                      source: "dashboard_map_stream",
                                      toastId: "map-stream",
                                      label: "Stream",
                                      deviceId: mapDeviceSelection,
                                    })
                                  }
                                  sx={{
                                    borderRadius: "10px",
                                    textTransform: "none",
                                    fontWeight: 900,
                                    color: "#0f766e",
                                    borderColor: "rgba(20,184,166,0.45)",
                                    whiteSpace: "nowrap",
                                    width: { xs: "100%", md: "auto" },
                                    "&:hover": {
                                      borderColor: "#0f766e",
                                      background: "rgba(20,184,166,0.06)",
                                    },
                                  }}
                                >
                                  {streamCommandState === "sending" ? "Sending..." : "Stream"}
                                </Button>
                                <FormControl size="small" sx={{ minWidth: { xs: "100%", sm: 150 } }}>
                                  <InputLabel>From</InputLabel>
                                  <Select
                                    label="From"
                                    value={mapSwapFromId}
                                    onChange={(event) => setMapSwapFromId(event.target.value)}
                                  >
                                    {mapSwapOptions.map((option) => (
                                      <MenuItem key={option.id} value={option.id}>
                                        {option.label}
                                      </MenuItem>
                                    ))}
                                  </Select>
                                </FormControl>
                                <FormControl size="small" sx={{ minWidth: { xs: "100%", sm: 150 } }}>
                                  <InputLabel>To</InputLabel>
                                  <Select
                                    label="To"
                                    value={mapSwapToId}
                                    onChange={(event) => setMapSwapToId(event.target.value)}
                                  >
                                    {mapSwapOptions.map((option) => (
                                      <MenuItem key={option.id} value={option.id}>
                                        {option.label}
                                      </MenuItem>
                                    ))}
                                  </Select>
                                </FormControl>
                                <Button
                                  variant="contained"
                                  disabled={
                                    mapSwapOptions.length < 2 ||
                                    !mapSwapFromId ||
                                    !mapSwapToId ||
                                    mapSwapFromId === mapSwapToId
                                  }
                                  onClick={() => swapXrMonitors(mapSwapFromId, mapSwapToId)}
                                  sx={{
                                    borderRadius: "10px",
                                    textTransform: "none",
                                    fontWeight: 950,
                                    background: "#0f172a",
                                    boxShadow: "0 12px 24px rgba(15,23,42,0.16)",
                                    width: { xs: "100%", md: "auto" },
                                    "&:hover": { background: "#1e293b" },
                                  }}
                                >
                                  Swap
                                </Button>
                              </Stack>
                            }
                          />

                          <XrMonitorMapPanel
                            // A click only selects. Once a drag starts, the last pose
                            // reported by the glasses is the base for the edit so the
                            // map and device remain in the same camera space.
                            layout={
                              mapDragging ||
                              (hasUnsavedXrLayout &&
                                mapDeviceSelection &&
                                xrLayoutDraftDeviceIdRef.current === mapDeviceSelection)
                                ? xrLayoutDraft
                                : liveXrealLayout || xrLayoutDraft
                            }
                            activeMonitorIds={mapActiveMonitorIds}
                            selectedMonitorId={selectedXrMonitorId}
                            onSelectMonitor={setSelectedXrMonitorId}
                            onDragStateChange={setMapDragging}
                            onMoveMonitor={(monitorId, partial) => {
                              setSelectedXrMonitorId(monitorId);
                              updateXrMonitorPosition(monitorId, partial, liveXrealLayout || null);
                            }}
                          />
                        </Box>
                      ) : monitorPanelTab === "patients" ? (
                        <PatientsPanel
                          patients={patients}
                          selectedProtocol={selectedPatientProtocol}
                          onSelect={selectPatientForAssistant}
                          loading={patientsLoading}
                          error={patientsError}
                          onRefresh={fetchPatients}
                          commandState={patientCommandState}
                          onCommand={sendPatientCommand}
                          questionState={patientQuestionState}
                          onQuestion={sendPatientQuestion}
                          onStopAudio={stopPatientAudio}
                        />
                      ) : monitorPanelTab === "share" ? (
                        <ShareFilesPanel
                          patientName={sharedPatientName}
                          onPatientNameChange={setSharedPatientName}
                          cases={sharedFileCases}
                          pendingFiles={sharedPendingFiles}
                          loading={sharedFilesLoading}
                          preparing={sharedFilesPreparing}
                          status={sharedFilesStatus}
                          onUpload={uploadSharedFiles}
                          onSend={sendSharedFilesToGlasses}
                          onRemove={removeSharedCase}
                        />
                      ) : (
                        <Box
                          sx={{
                            borderRadius: "14px",
                            border: processorOnline
                              ? "1px solid rgba(34,197,94,0.26)"
                              : "1px solid rgba(239,68,68,0.22)",
                            background: processorOnline ? "#f0fdf4" : "#fff7f7",
                            p: { xs: 1.2, sm: 1.6 },
                          }}
                        >
                          <Stack spacing={2}>
                            <Stack
                              direction={{ xs: "column", md: "row" }}
                              spacing={1.5}
                              justifyContent="space-between"
                              alignItems={{ xs: "flex-start", md: "center" }}
                            >
                              <Stack spacing={0.35}>
                                <Typography
                                  sx={{
                                    color: "#0f172a",
                                    fontWeight: 950,
                                    fontSize: { xs: "1.25rem", md: "1.45rem" },
                                  }}
                                >
                                  {processorDisplayName}
                                </Typography>
                                <Typography
                                  sx={{
                                    color: "#64748b",
                                    fontWeight: 750,
                                    fontSize: "0.82rem",
                                  }}
                                >
                                  Remote processor • {processorDeviceId}
                                </Typography>
                              </Stack>

                              <Stack
                                direction="row"
                                spacing={1}
                                flexWrap="wrap"
                                alignItems="center"
                              >
                                <Chip
                                  label={processorOnline ? "Online" : "Offline"}
                                  sx={{
                                    color: processorOnline ? "#166534" : "#991b1b",
                                    background: processorOnline
                                      ? "#dcfce7"
                                      : "#fee2e2",
                                    border: processorOnline
                                      ? "1px solid #86efac"
                                      : "1px solid #fecaca",
                                    fontWeight: 950,
                                  }}
                                />
                                <Chip
                                  label={
                                    processorSignalOnline
                                      ? "Signal receiving"
                                      : "Waiting signal"
                                  }
                                  sx={{
                                    color: processorSignalOnline
                                      ? "#075985"
                                      : "#64748b",
                                    background: processorSignalOnline
                                      ? "#e0f2fe"
                                      : "#f1f5f9",
                                    fontWeight: 850,
                                  }}
                                />
                                <Chip
                                  label={
                                    processorPowered
                                      ? "Power on"
                                      : processorStatus?.powerState === "off"
                                      ? "Power off"
                                      : "Power unknown"
                                  }
                                  sx={{
                                    color: processorPowered ? "#166534" : "#64748b",
                                    background: processorPowered
                                      ? "#dcfce7"
                                      : "#f1f5f9",
                                    fontWeight: 850,
                                  }}
                                />
                                <Button
                                  variant="outlined"
                                  size="small"
                                  startIcon={<Refresh />}
                                  disabled={processorRefreshLoading}
                                  onClick={reloadProcessorServer}
                                  sx={{
                                    minHeight: 32,
                                    borderRadius: "999px",
                                    textTransform: "none",
                                    fontWeight: 950,
                                    color: "#1d4ed8",
                                    borderColor: "rgba(37,99,235,0.32)",
                                    background: "#ffffff",
                                    "&:hover": {
                                      borderColor: "#2563eb",
                                      background: "#eff6ff",
                                    },
                                  }}
                                >
                                  {processorRefreshLoading
                                    ? "Checking..."
                                    : "Reload server"}
                                </Button>
                                <Button
                                  variant="contained"
                                  size="small"
                                  startIcon={<DashboardCustomize />}
                                  disabled={controlPanelLoading}
                                  onClick={toggleGlassesControlPanel}
                                  sx={{
                                    minHeight: 32,
                                    borderRadius: "999px",
                                    textTransform: "none",
                                    fontWeight: 950,
                                    color: "#ffffff",
                                    background: controlPanelVisible
                                      ? "#0f766e"
                                      : "#0f172a",
                                    boxShadow:
                                      "0 10px 22px rgba(15,23,42,0.14)",
                                    "&:hover": {
                                      background: controlPanelVisible
                                        ? "#115e59"
                                        : "#1e293b",
                                    },
                                  }}
                                >
                                  {controlPanelLoading
                                    ? "Sending..."
                                    : controlPanelVisible
                                    ? "Hide panel"
                                    : "Show panel"}
                                </Button>
                              </Stack>
                            </Stack>

                            {processorMessage ? (
                              <Box
                                sx={{
                                  borderRadius: "10px",
                                  background: "#ffffff",
                                  border: "1px solid rgba(15,23,42,0.08)",
                                  px: 1.2,
                                  py: 1,
                                  color: "#334155",
                                  fontWeight: 800,
                                  fontSize: "0.82rem",
                                }}
                              >
                                {processorMessage}
                              </Box>
                            ) : null}

                            <Box
                              sx={{
                                display: "grid",
                                gridTemplateColumns: {
                                  xs: "1fr",
                                  sm: "repeat(2, minmax(0, 1fr))",
                                  xl: "repeat(4, minmax(0, 1fr))",
                                },
                                gap: 1,
                              }}
                            >
                              {[
                                ["processor_power_on", "Power On", PowerSettingsNew],
                                ["processor_power_off", "Power Off", PowerSettingsNew],
                                ["processor_flash", "Flash", Bolt],
                                ["processor_more_flash", "+ Flash", Bolt],
                                ["processor_less_flash", "- Flash", Bolt],
                                ["processor_white_balance", "White Balance", Tune],
                                ["processor_border_type", "Frame", DashboardCustomize],
                                ["processor_zoom", "Zoom", OpenInFull],
                              ].map(([action, label, Icon]) => (
                                <Button
                                  key={action}
                                  variant="contained"
                                  disabled={!!processorActionLoading}
                                  startIcon={<Icon />}
                                  onClick={() => sendProcessorAction(action, label)}
                                  sx={{
                                    minHeight: 46,
                                    borderRadius: "10px",
                                    textTransform: "none",
                                    fontWeight: 900,
                                    background:
                                      action === "processor_power_off"
                                        ? "#ef4444"
                                        : action === "processor_power_on"
                                        ? "#16a34a"
                                        : "#2563eb",
                                    boxShadow: "0 12px 24px rgba(37,99,235,0.13)",
                                    "&:hover": {
                                      background:
                                        action === "processor_power_off"
                                          ? "#dc2626"
                                          : action === "processor_power_on"
                                          ? "#15803d"
                                          : "#1d4ed8",
                                    },
                                  }}
                                >
                                  {processorActionLoading === action
                                    ? "Sending..."
                                    : label}
                                </Button>
                              ))}
                            </Box>

                            {processorStatus?.error && !processorOnline ? (
                              <Typography
                                sx={{
                                  color: "#991b1b",
                                  fontWeight: 750,
                                  fontSize: "0.8rem",
                                  lineHeight: 1.45,
                                }}
                              >
                                {processorStatus.error}
                              </Typography>
                            ) : null}
                          </Stack>
                        </Box>
                      )}
                    </Box>
                  </Box>
                </CardContent>
              </Card>

              <Card
                className={`${mobileStyles.deviceCard} ${mobileVisible("devices") || ""}`}
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent className={mobileStyles.sectionContent} sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    title="Xreal Devices"
                    subtitle="Manage connected holographic visualization devices and review their current status."
                  />

                  <Stack
                    className={mobileStyles.deviceList}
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
                          key={getDashboardXrealDeviceId(item) || item.socketId || i}
                          spacing={1}
                          sx={{ width: { xs: "100%", sm: "auto" } }}
                        >
                          <DeviceCard
                            item={item}
                            type="holo"
                            onClick={() => {
                              setNameDevice(item.name || item.deviceName || "");
                              setIdDevice(getDashboardXrealDeviceId(item));
                              handleOpenModalEdit("xreal");
                            }}
                          />

                          {isConnected ? (
                            <Button
                              variant="outlined"
                              startIcon={<Settings />}
                              onClick={() => {
                                setNameDevice(item.name || item.deviceName || "");
                                setIdDevice(getDashboardXrealDeviceId(item));
                                handleOpenModalEdit("xreal");
                              }}
                              sx={{
                                borderRadius: "14px",
                                textTransform: "none",
                                fontWeight: 700,
                                borderColor: "rgba(37,99,235,0.22)",
                                color: "#2563eb",
                                background: "rgba(255,255,255,0.8)",
                              }}
                            >
                              Controls
                            </Button>
                          ) : null}
                        </Stack>
                      );
                    })}

                    <AddDeviceCard
                      label="Add Xreal device"
                      onClick={() => {
                        handleClickOpenModal("xreal");
                      }}
                    />
                  </Stack>
                </CardContent>
              </Card>

              <Card
                className={`${mobileStyles.deviceCard} ${mobileVisible("devices") || ""}`}
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: "rgba(255,255,255,0.74)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.14)",
                  boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                }}
              >
                <CardContent className={mobileStyles.sectionContent} sx={{ p: { xs: 1.6, sm: 2.5, md: 4 } }}>
                  <SectionHeader
                    title="Other Devices"
                    subtitle="Connected auxiliary devices available for configuration and management."
                  />

                  <Stack
                    className={mobileStyles.deviceList}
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
                      <Box className={mobileStyles.legacyAddDevice} sx={{ width: { xs: "100%", sm: "auto" } }}>
                        <AddAddom
                          onClick={() => {
                            handleClickOpenModal("phone");
                          }}
                        />
                      </Box>
                    ) : (
                      <AddDeviceCard
                        label="Add other device"
                        onClick={() => {
                          handleClickOpenModal("phone");
                        }}
                      />
                    )}
                    {otherDevices.length === 0 && (
                      <Box className={mobileStyles.mobileOnlyAddDevice}>
                        <AddDeviceCard label="Add other device" onClick={() => handleClickOpenModal("phone")} />
                      </Box>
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
        mobileDashboard
        openModal={openModal}
        width={width}
        device={device}
        height={height}
        handleCloseModal={handleCloseModal}
        xrealDevices={xrealDevices}
        monitorLabels={monitorDisplayLabels}
      />

      <ModalDevice
        title="Edit Device"
        mobileDashboard
        openModal={openModalEdit}
        width={width}
        height={height}
        handleCloseModal={handleCloseModalEdit}
        edit={true}
        device={device}
        id={idDevice}
        nameDevice={nameDevice}
        xrealDevices={xrealDevices}
        monitorLabels={monitorDisplayLabels}
      />

      <ModalAdminMonitor
        title="Add Monitor"
        openModal={openModalAdminMonitor}
        width={width}
        height={height}
        handleCloseModal={handleCloseModalAdminMonitor}
      />

      <Dialog
        aria-labelledby="procedure-setup-title"
        aria-describedby="procedure-setup-description"
        open={procedureModalOpen}
        onClose={() => {
          setProcedureModalOpen(false);
          setPendingProcedureMonitorId("");
          setProcedureSendState("idle");
          setStreamCommandState("idle");
        }}
        maxWidth="sm"
        fullWidth
        PaperProps={{
          className: mobileStyles.procedureSheet,
          sx: {
            borderRadius: "28px",
            background: "#ffffff",
            border: "1px solid rgba(37,99,235,0.14)",
            boxShadow: "0 30px 80px rgba(15,23,42,0.22)",
          },
        }}
      >
        <DialogTitle
          id="procedure-setup-title"
          className={mobileStyles.procedureTitle}
          sx={{
            color: "#0f172a",
            fontWeight: 900,
            pb: 1,
          }}
        >
          Procedure setup
        </DialogTitle>
        <DialogContent className={mobileStyles.procedureContent}>
          <Typography id="procedure-setup-description" sx={{ color: "#64748b", mb: 2.5, lineHeight: 1.7 }}>
            Write the procedure name for this monitor. Monitors 1 and 2 use their direct low-latency
            feeds; monitors 3 to 10 use the configured RTSP URL through the dashboard relay.
          </Typography>
          <Stack spacing={2}>
            <TextField
              fullWidth
              label={`Monitor ${getMonitorNumber(pendingProcedureMonitorId || "monitor-1")} procedure`}
              value={procedureDrafts[pendingProcedureMonitorId || "monitor-1"] || ""}
              placeholder="Fluoroscopy"
              onChange={(event) => {
                const monitorId = pendingProcedureMonitorId || "monitor-1";
                setProcedureDrafts((prev) => ({
                  ...prev,
                  [monitorId]: event.target.value,
                }));
              }}
              sx={{
                "& .MuiOutlinedInput-root": {
                  borderRadius: "16px",
                },
              }}
            />
            {isRtspDashboardMonitor(pendingProcedureMonitorId) ? (
              <TextField
                fullWidth
                label="RTSP URL"
                value={rtspDrafts[pendingProcedureMonitorId] || "rtsp://"}
                placeholder="rtsp://192.168.8.113:554/stream"
                onChange={(event) => {
                  const monitorId = pendingProcedureMonitorId || "monitor-3";
                  setRtspDrafts((prev) => ({
                    ...prev,
                    [monitorId]: event.target.value,
                  }));
                }}
                helperText="The desktop relay opens this RTSP stream and sends a light preview to the glasses."
                sx={{
                  "& .MuiOutlinedInput-root": {
                    borderRadius: "16px",
                  },
                }}
              />
            ) : null}
            {procedureSendState === "sent" ? (
              <Box
                sx={{
                  borderRadius: "16px",
                  px: 2,
                  py: 1.35,
                  background: "linear-gradient(135deg, rgba(20,184,166,0.13), rgba(37,99,235,0.10))",
                  border: "1px solid rgba(20,184,166,0.28)",
                  color: "#0f766e",
                  fontWeight: 800,
                }}
              >
                Stream sent to glasses
              </Box>
            ) : null}
          </Stack>
        </DialogContent>
        <DialogActions className={mobileStyles.procedureActions} sx={{ px: 3, pb: 3 }}>
          <Button
            variant="outlined"
            startIcon={<CastConnected />}
            onClick={sendFirstPersonStreamCommand}
            disabled={streamCommandState === "sending"}
            sx={{
              borderRadius: "14px",
              textTransform: "none",
              fontWeight: 800,
              color: "#0f766e",
              borderColor: "rgba(20,184,166,0.45)",
            }}
          >
            {streamCommandState === "sending" ? "Sending..." : "Stream"}
          </Button>
          <Button
            onClick={removeMonitorStream}
            disabled={!isRtspDashboardMonitor(pendingProcedureMonitorId)}
            sx={{
              borderRadius: "14px",
              textTransform: "none",
              fontWeight: 800,
              color: "#dc2626",
              borderColor: "#fca5a5",
            }}
            variant="outlined"
          >
            Remove stream
          </Button>
          <Button
            onClick={() => {
              setProcedureModalOpen(false);
              setPendingProcedureMonitorId("");
              setProcedureSendState("idle");
              setStreamCommandState("idle");
            }}
            sx={{ borderRadius: "14px", textTransform: "none", fontWeight: 700 }}
          >
            Later
          </Button>
          <Button
            variant="contained"
            onClick={() => saveMonitorProcedures()}
            disabled={
              procedureSendState === "sending" ||
              !String(procedureDrafts[pendingProcedureMonitorId || "monitor-1"] || "").trim() ||
              (isRtspDashboardMonitor(pendingProcedureMonitorId) &&
                !normalizeRtspUrl(rtspDrafts[pendingProcedureMonitorId] || ""))
            }
            sx={{
              borderRadius: "14px",
              textTransform: "none",
              fontWeight: 800,
              px: 2.4,
            }}
          >
            {procedureSendState === "sending" ? "Sending..." : "Open and send to glasses"}
          </Button>
        </DialogActions>
      </Dialog>
    </ThemeProvider>
  );
}

export default function Dashboard() {
  return <DashboardContent />;
}
