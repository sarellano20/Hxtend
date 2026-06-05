import { readHxtendAppState, setHxtendLanguage } from "../../../lib/hxtendAppStore";

export default function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "GET,POST,OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Content-Type");

  if (req.method === "OPTIONS") return res.status(200).end();

  try {
    if (req.method === "GET") {
      return res.status(200).json({
        ok: true,
        ...readHxtendAppState(),
      });
    }

    if (req.method === "POST") {
      const next = setHxtendLanguage(req.body?.language);
      return res.status(200).json({
        ok: true,
        ...next,
      });
    }

    return res.status(405).json({ ok: false, message: "Method not allowed" });
  } catch (error) {
    return res.status(500).json({ ok: false, message: error.message });
  }
}
