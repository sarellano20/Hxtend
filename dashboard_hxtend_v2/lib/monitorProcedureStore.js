import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "monitor-procedures.json");

const DEFAULT_STATE = {
  procedures: {
    "monitor-1": "",
    "monitor-2": "",
  },
  updatedAt: null,
};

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
  return {
    procedures: {
      "monitor-1": normalizeProcedureName(raw?.procedures?.["monitor-1"]),
      "monitor-2": normalizeProcedureName(raw?.procedures?.["monitor-2"]),
    },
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
