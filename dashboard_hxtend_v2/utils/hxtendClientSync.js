export const HXTEND_LANGUAGES = [
  { code: "en-US", label: "English" },
  { code: "es-ES", label: "Español" },
  { code: "de-DE", label: "Deutsch" },
  { code: "it-IT", label: "Italiano" },
  { code: "fr-FR", label: "Français" },
  { code: "ru-RU", label: "Русский" },
  { code: "pt-PT", label: "Português" },
];

export async function syncHxtendDoctorProfile(user, photo = "") {
  if (!user?.id || !user?.name) return;

  try {
    await fetch("/api/hxtend/profiles", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        id: user.id,
        name: user.name,
        email: user.email,
        role: user.role || "doctor",
        photoDataUrl: photo || user.photo || "",
        image_version: Date.now(),
      }),
    });
  } catch (error) {
    console.log("syncHxtendDoctorProfile error:", error);
  }
}

export async function setHxtendAppLanguage(language) {
  try {
    await fetch("/api/hxtend/language", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ language }),
    });
  } catch (error) {
    console.log("setHxtendAppLanguage error:", error);
  }
}
