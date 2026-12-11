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

  const imageUrl = String(user.image_url || user.photo || photo || "").startsWith("/")
    ? String(user.image_url || user.photo || photo || "")
    : "";
  const photoDataUrl = String(photo || user.photo || "").startsWith("data:image/")
    ? String(photo || user.photo || "")
    : "";

  try {
    await fetch("/api/hxtend/profiles", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        id: user.id,
        name: user.name,
        email: user.email,
        role: user.role || "doctor",
        image_url: imageUrl,
        photoDataUrl,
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
