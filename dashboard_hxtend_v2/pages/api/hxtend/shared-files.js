import {
  deleteSharedCase,
  readSharedFiles,
  upsertSharedCase,
} from "../../../lib/sharedFilesStore";

export const config = {
  api: {
    bodyParser: {
      sizeLimit: "60mb",
    },
  },
};

export default function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "GET,POST,DELETE,OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Content-Type, Cache-Control");

  if (req.method === "OPTIONS") return res.status(200).end();

  try {
    if (req.method === "GET") {
      return res.status(200).json({
        ok: true,
        ...readSharedFiles(req),
      });
    }

    if (req.method === "POST") {
      const next = upsertSharedCase(req.body || {}, req);
      return res.status(200).json({
        ok: true,
        ...next,
      });
    }

    if (req.method === "DELETE") {
      const id = String(req.query.id || req.body?.id || "").trim();
      if (!id) {
        return res.status(400).json({ ok: false, message: "Missing shared case id" });
      }

      const next = deleteSharedCase(id, req);
      return res.status(200).json({
        ok: true,
        ...next,
      });
    }

    return res.status(405).json({ ok: false, message: "Method not allowed" });
  } catch (error) {
    console.error("shared-files api error:", error);
    return res.status(500).json({
      ok: false,
      message: error.message || "Could not process shared files",
    });
  }
}
