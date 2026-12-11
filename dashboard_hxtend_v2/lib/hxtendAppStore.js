import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "hxtend-app-state.json");

const DEFAULT_STATE = {
  language: "en-US",
  updatedAt: null,
  profiles: [],
};

const CARLOS_PROFILE = {
  id: "carlos-robles",
  username: "Carlos Robles",
  name: "Carlos Robles",
  full_name: "Carlos Robles",
  display_name: "Carlos Robles",
  email: "crobles@hxtend.com",
  role: "admin",
  image_url: "/carlos-robles-profile.png",
  image_version: 1,
  photoDataUrl: "",
  updatedAt: new Date().toISOString(),
};

const LEGACY_PROFILE_EMAILS = new Set([
  "jm@jm.com",
  "sarellano@mdconsgroup.com",
]);

const LEGACY_PROFILE_NAMES = new Set([
  "juan manuel alcivar",
  "santiago arellano",
]);

function ensureDataDir() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }
}

function normalizeProfile(profile = {}) {
  const rawName = String(profile.name || profile.full_name || profile.display_name || "").trim();
  const name = rawName.replace(/^dr\.?\s+/i, "").trim();
  const id = String(profile.id || profile.email || name || Date.now()).trim();
  const rawPhoto = String(profile.photoDataUrl || profile.photo || "").trim();
  const photoDataUrl = rawPhoto.startsWith("data:image/") ? rawPhoto : "";
  const existingImageUrl = String(profile.image_url || (rawPhoto.startsWith("/") ? rawPhoto : "")).trim();

  return {
    id,
    username: name,
    name,
    full_name: name,
    display_name: name,
    email: String(profile.email || "").trim().toLowerCase(),
    role: profile.role || "doctor",
    image_url: photoDataUrl
      ? `/api/hxtend/profile-photo?id=${encodeURIComponent(id)}`
      : existingImageUrl,
    image_version: Number(profile.image_version || Date.now()),
    photoDataUrl,
    updatedAt: profile.updatedAt || new Date().toISOString(),
  };
}

function isLegacyProfile(profile = {}) {
  const email = String(profile.email || "").trim().toLowerCase();
  const name = String(profile.name || profile.full_name || profile.display_name || "").trim().toLowerCase();
  return LEGACY_PROFILE_EMAILS.has(email) || LEGACY_PROFILE_NAMES.has(name);
}

function ensureCarlosProfile(profiles = []) {
  const filtered = profiles.filter((profile) => profile && !isLegacyProfile(profile));
  const carlosIndex = filtered.findIndex(
    (profile) =>
      String(profile.email || "").toLowerCase() === CARLOS_PROFILE.email ||
      String(profile.id || "") === CARLOS_PROFILE.id
  );

  if (carlosIndex >= 0) {
    filtered[carlosIndex] = normalizeProfile({
      ...CARLOS_PROFILE,
      ...filtered[carlosIndex],
      id: CARLOS_PROFILE.id,
      email: CARLOS_PROFILE.email,
      name: CARLOS_PROFILE.name,
      username: CARLOS_PROFILE.name,
      full_name: CARLOS_PROFILE.name,
      display_name: CARLOS_PROFILE.name,
      role: "admin",
      image_url: filtered[carlosIndex].image_url || CARLOS_PROFILE.image_url,
    });
    return filtered;
  }

  return [normalizeProfile(CARLOS_PROFILE), ...filtered];
}

function normalizeState(rawState = {}) {
  const normalizedProfiles = Array.isArray(rawState.profiles)
    ? rawState.profiles.map(normalizeProfile).filter((item) => item.id && item.name)
    : [];

  return {
    ...DEFAULT_STATE,
    ...rawState,
    profiles: ensureCarlosProfile(normalizedProfiles),
  };
}

export function readHxtendAppState() {
  try {
    ensureDataDir();

    if (!fs.existsSync(FILE_PATH)) {
      return writeHxtendAppState(DEFAULT_STATE);
    }

    const parsed = JSON.parse(fs.readFileSync(FILE_PATH, "utf8"));
    return normalizeState(parsed);
  } catch (error) {
    console.error("readHxtendAppState error:", error);
    return normalizeState(DEFAULT_STATE);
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
