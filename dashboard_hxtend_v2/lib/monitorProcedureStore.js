import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "monitor-procedures.json");
const MAX_MONITORS = 10;

const DEFAULT_STATE = {
  procedures: createEmptyProcedureMap(),
  updatedAt: null,
};

function createEmptyProcedureMap() {
  return Array.from({ length: MAX_MONITORS }, (_, index) => `monitor-${index + 1}`)
    .reduce((result, monitorId) => {
      result[monitorId] = "";
      return result;
    }, {});
}

function ensureFile() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }

  if (!fs.existsSync(FILE_PATH)) {
    fs.writeFileSync(FILE_PATH, JSON.stringify(DEFAULT_STATE, null, 2), "utf8");
  }
}

function normalizeProcedureName(value) {
  return String(value || "").trim().slice(0, 80);
}

function normalizeState(raw = {}) {
  const procedures = createEmptyProcedureMap();
  Object.keys(procedures).forEach((monitorId) => {
    const underscoreId = monitorId.replace("-", "_");
    procedures[monitorId] = normalizeProcedureName(
      raw?.procedures?.[monitorId] || raw?.procedures?.[underscoreId]
    );
  });

  return {
    procedures,
    updatedAt: raw?.updatedAt || null,
  };
}

export function readMonitorProcedures() {
  try {
    ensureFile();
    const parsed = JSON.parse(fs.readFileSync(FILE_PATH, "utf8") || "{}");
    return normalizeState(parsed);
  } catch (error) {
    console.log("readMonitorProcedures error:", error);
    return { ...DEFAULT_STATE };
  }
}

export function writeMonitorProcedures(nextProcedures = {}) {
  ensureFile();

  const current = readMonitorProcedures();
  const next = normalizeState({
    procedures: {
      ...current.procedures,
      ...nextProcedures,
    },
    updatedAt: new Date().toISOString(),
  });

  fs.writeFileSync(FILE_PATH, JSON.stringify(next, null, 2), "utf8");
  return next;
}
