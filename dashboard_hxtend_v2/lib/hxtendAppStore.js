import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "hxtend-app-state.json");

const DEFAULT_STATE = {
  language: "en-US",
  updatedAt: null,
  profiles: [],
};

function ensureDataDir() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }
}

function normalizeProfile(profile = {}) {
  const rawName = String(profile.name || profile.full_name || profile.display_name || "").trim();
  const name = rawName.replace(/^dr\.?\s+/i, "").trim();
  const id = String(profile.id || profile.email || name || Date.now()).trim();
  const photoDataUrl = profile.photoDataUrl || profile.photo || "";

  return {
    id,
    username: name,
    name,
    full_name: name,
    display_name: name,
    email: String(profile.email || "").trim().toLowerCase(),
    role: profile.role || "doctor",
    image_url: photoDataUrl ? `/api/hxtend/profile-photo?id=${encodeURIComponent(id)}` : "",
    image_version: Number(profile.image_version || Date.now()),
    photoDataUrl,
    updatedAt: profile.updatedAt || new Date().toISOString(),
  };
}

function normalizeState(rawState = {}) {
  return {
    ...DEFAULT_STATE,
    ...rawState,
    profiles: Array.isArray(rawState.profiles)
      ? rawState.profiles.map(normalizeProfile).filter((item) => item.id && item.name)
      : [],
  };
}

export function readHxtendAppState() {
  try {
    ensureDataDir();

    if (!fs.existsSync(FILE_PATH)) {
      writeHxtendAppState(DEFAULT_STATE);
      return { ...DEFAULT_STATE };
    }

    const parsed = JSON.parse(fs.readFileSync(FILE_PATH, "utf8"));
    return normalizeState(parsed);
  } catch (error) {
    console.error("readHxtendAppState error:", error);
    return { ...DEFAULT_STATE };
  }
}

export function writeHxtendAppState(nextState) {
  ensureDataDir();
  const normalized = normalizeState({
    ...nextState,
    updatedAt: new Date().toISOString(),
  });
  fs.writeFileSync(FILE_PATH, JSON.stringify(normalized, null, 2), "utf8");
  return normalized;
}

export function setHxtendLanguage(language) {
  const state = readHxtendAppState();
  return writeHxtendAppState({
    ...state,
    language: language || DEFAULT_STATE.language,
  });
}

export function upsertHxtendProfile(profile) {
  const state = readHxtendAppState();
  const normalized = normalizeProfile(profile);
  const profiles = state.profiles.filter(
    (item) => String(item.id) !== String(normalized.id) && item.email !== normalized.email
  );
  profiles.push(normalized);

  return writeHxtendAppState({
    ...state,
    profiles,
  });
}

export function deleteHxtendProfile(id) {
  const state = readHxtendAppState();
  const target = String(id || "").trim();

  if (!target) {
    return writeHxtendAppState(state);
  }

  return writeHxtendAppState({
    ...state,
    profiles: state.profiles.filter(
      (item) => String(item.id) !== target && String(item.email) !== target
    ),
  });
}

export function getHxtendProfilePhoto(id) {
  const state = readHxtendAppState();
  const profile = state.profiles.find((item) => String(item.id) === String(id));
  return profile?.photoDataUrl || "";
}
