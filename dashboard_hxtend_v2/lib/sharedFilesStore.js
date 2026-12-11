import fs from "fs";
import path from "path";
import crypto from "crypto";

const DATA_DIR = path.join(process.cwd(), "data");
const PUBLIC_DIR = path.join(process.cwd(), "public");
const SHARED_DIR = path.join(PUBLIC_DIR, "hxtend-shared");
const FILE_PATH = path.join(DATA_DIR, "shared-files.json");

const DEFAULT_STATE = {
  cases: [],
  updatedAt: null,
};

function ensureStore() {
  if (!fs.existsSync(DATA_DIR)) fs.mkdirSync(DATA_DIR, { recursive: true });
  if (!fs.existsSync(SHARED_DIR)) fs.mkdirSync(SHARED_DIR, { recursive: true });
  if (!fs.existsSync(FILE_PATH)) {
    fs.writeFileSync(FILE_PATH, JSON.stringify(DEFAULT_STATE, null, 2), "utf8");
  }
}

function sanitizeText(value, fallback = "") {
  return String(value || fallback || "").trim().replace(/\s+/g, " ").slice(0, 120);
}

function sanitizeFileName(value, fallback = "file") {
  const clean = sanitizeText(value, fallback)
    .replace(/[^a-z0-9._-]+/gi, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 80);
  return clean || fallback;
}

function parseDataUrl(dataUrl) {
  const match = String(dataUrl || "").match(/^data:([^;]+);base64,(.+)$/);
  if (!match) return null;
  return {
    contentType: match[1],
    buffer: Buffer.from(match[2], "base64"),
  };
}

function extensionForContentType(contentType) {
  if (/jpe?g/i.test(contentType)) return "jpg";
  if (/webp/i.test(contentType)) return "webp";
  return "png";
}

function normalizeState(raw = {}) {
  return {
    cases: Array.isArray(raw.cases)
      ? raw.cases
          .map((item) => ({
            id: sanitizeText(item?.id),
            patientName: sanitizeText(item?.patientName, "Patient"),
            createdAt: item?.createdAt || new Date().toISOString(),
            files: Array.isArray(item?.files)
              ? item.files
                  .map((file) => ({
                    id: sanitizeText(file?.id),
                    name: sanitizeText(file?.name, "Reference"),
                    type: sanitizeText(file?.type, "image"),
                    pages: Array.isArray(file?.pages)
                      ? file.pages
                          .map((page) => ({
                            id: sanitizeText(page?.id),
                            url: String(page?.url || "").trim(),
                            width: Number(page?.width || 0),
                            height: Number(page?.height || 0),
                            pageNumber: Number(page?.pageNumber || 1),
                          }))
                          .filter((page) => page.url)
                      : [],
                  }))
                  .filter((file) => file.id && file.pages.length > 0)
              : [],
          }))
          .filter((item) => item.id && item.files.length > 0)
      : [],
    updatedAt: raw.updatedAt || null,
  };
}

function readRawState() {
  ensureStore();

  try {
    return normalizeState(JSON.parse(fs.readFileSync(FILE_PATH, "utf8") || "{}"));
  } catch (error) {
    console.error("readSharedFiles error:", error);
    return { ...DEFAULT_STATE };
  }
}

function writeState(nextState) {
  ensureStore();
  const normalized = normalizeState({
    ...nextState,
    updatedAt: new Date().toISOString(),
  });
  fs.writeFileSync(FILE_PATH, JSON.stringify(normalized, null, 2), "utf8");
  return normalized;
}

function getBaseUrl(req) {
  const forwardedProto = req.headers["x-forwarded-proto"];
  const protocol = Array.isArray(forwardedProto) ? forwardedProto[0] : forwardedProto || "http";
  const host = req.headers["x-forwarded-host"] || req.headers.host || "localhost:3000";
  return `${protocol}://${host}`;
}

function withAbsoluteUrls(state, req) {
  const baseUrl = getBaseUrl(req).replace(/\/+$/, "");
  return {
    ...state,
    cases: state.cases.map((item) => ({
      ...item,
      files: item.files.map((file) => ({
        ...file,
        pages: file.pages.map((page) => ({
          ...page,
          url: page.url.startsWith("http") ? page.url : `${baseUrl}${page.url}`,
        })),
      })),
    })),
  };
}

function deleteCaseAssets(item) {
  if (!item || !Array.isArray(item.files)) return;

  item.files.forEach((file) => {
    (file.pages || []).forEach((page) => {
      const relative = String(page.url || "").replace(/^https?:\/\/[^/]+/i, "");
      if (!relative.startsWith("/hxtend-shared/")) return;

      const filePath = path.join(PUBLIC_DIR, relative);
      if (filePath.startsWith(SHARED_DIR) && fs.existsSync(filePath)) {
        try {
          fs.unlinkSync(filePath);
        } catch (error) {
          console.error("delete shared page error:", error);
        }
      }
    });
  });
}

export function readSharedFiles(req = null) {
  const state = readRawState();
  return req ? withAbsoluteUrls(state, req) : state;
}

export function upsertSharedCase(input = {}, req = null) {
  ensureStore();

  const state = readRawState();
  const caseId = sanitizeText(input.id) || crypto.randomUUID();
  const patientName = sanitizeText(input.patientName, "Patient");
  const incomingFiles = Array.isArray(input.files) ? input.files : [];

  const savedFiles = incomingFiles
    .map((file, fileIndex) => {
      const fileId = sanitizeText(file?.id) || crypto.randomUUID();
      const fileName = sanitizeText(file?.name, `Reference ${fileIndex + 1}`);
      const fileType = sanitizeText(file?.type, "image");
      const pages = Array.isArray(file?.pages) ? file.pages : [];

      const savedPages = pages
        .map((page, pageIndex) => {
          if (page?.url && !String(page.url).startsWith("data:")) {
            return {
              id: sanitizeText(page.id) || `${fileId}-p${pageIndex + 1}`,
              url: String(page.url).replace(/^https?:\/\/[^/]+/i, ""),
              width: Number(page.width || 0),
              height: Number(page.height || 0),
              pageNumber: Number(page.pageNumber || pageIndex + 1),
            };
          }

          const parsed = parseDataUrl(page?.dataUrl);
          if (!parsed || !parsed.buffer.length) return null;

          const ext = extensionForContentType(parsed.contentType);
          const safeBase = sanitizeFileName(`${patientName}-${fileName}-${pageIndex + 1}`, "shared");
          const diskName = `${caseId}-${fileId}-${pageIndex + 1}-${safeBase}.${ext}`;
          const diskPath = path.join(SHARED_DIR, diskName);
          fs.writeFileSync(diskPath, parsed.buffer);

          return {
            id: sanitizeText(page.id) || `${fileId}-p${pageIndex + 1}`,
            url: `/hxtend-shared/${diskName}`,
            width: Number(page.width || 0),
            height: Number(page.height || 0),
            pageNumber: Number(page.pageNumber || pageIndex + 1),
          };
        })
        .filter(Boolean);

      return savedPages.length > 0
        ? {
            id: fileId,
            name: fileName,
            type: fileType,
            pages: savedPages,
          }
        : null;
    })
    .filter(Boolean);

  const previous = state.cases.find((item) => item.id === caseId);
  if (previous) deleteCaseAssets(previous);

  const nextCase = {
    id: caseId,
    patientName,
    createdAt: previous?.createdAt || new Date().toISOString(),
    files: savedFiles,
  };

  const next = writeState({
    cases: [nextCase, ...state.cases.filter((item) => item.id !== caseId)].slice(0, 24),
  });
  return req ? withAbsoluteUrls(next, req) : next;
}

export function deleteSharedCase(caseId, req = null) {
  const state = readRawState();
  const target = sanitizeText(caseId);
  const removed = state.cases.find((item) => item.id === target);
  if (removed) deleteCaseAssets(removed);

  const next = writeState({
    cases: state.cases.filter((item) => item.id !== target),
  });
  return req ? withAbsoluteUrls(next, req) : next;
}
