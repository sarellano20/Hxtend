import {
  deleteHxtendProfile,
  readHxtendAppState,
  upsertHxtendProfile,
} from "../../../lib/hxtendAppStore";

export default function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "GET,POST,DELETE,OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Content-Type");

  if (req.method === "OPTIONS") return res.status(200).end();

  try {
    if (req.method === "GET") {
      const state = readHxtendAppState();
      const doctors = state.profiles.map(({ photoDataUrl, ...profile }) => profile);
      return res.status(200).json({
        ok: true,
        doctors,
        profiles: doctors,
        language: state.language,
        updatedAt: state.updatedAt,
      });
    }

    if (req.method === "POST") {
      const next = upsertHxtendProfile(req.body || {});
      const doctors = next.profiles.map(({ photoDataUrl, ...profile }) => profile);
      return res.status(200).json({ ok: true, doctors, profiles: doctors, updatedAt: next.updatedAt });
    }

    if (req.method === "DELETE") {
      const id = req.query.id || req.body?.id;
      const next = deleteHxtendProfile(id);
      const doctors = next.profiles.map(({ photoDataUrl, ...profile }) => profile);
      return res.status(200).json({ ok: true, doctors, profiles: doctors, updatedAt: next.updatedAt });
    }

    return res.status(405).json({ ok: false, message: "Method not allowed" });
  } catch (error) {
    return res.status(500).json({ ok: false, message: error.message });
  }
}
