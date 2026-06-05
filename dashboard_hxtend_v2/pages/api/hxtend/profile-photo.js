import { getHxtendProfilePhoto } from "../../../lib/hxtendAppStore";

export default function handler(req, res) {
  try {
    const id = String(req.query.id || "").trim();
    const dataUrl = getHxtendProfilePhoto(id);

    if (!dataUrl || !dataUrl.startsWith("data:image/")) {
      return res.status(404).end();
    }

    const [meta, base64] = dataUrl.split(",");
    const contentType = meta.match(/^data:(.*);base64$/)?.[1] || "image/png";
    const buffer = Buffer.from(base64 || "", "base64");

    res.setHeader("Access-Control-Allow-Origin", "*");
    res.setHeader("Content-Type", contentType);
    res.setHeader("Cache-Control", "no-store");
    return res.status(200).send(buffer);
  } catch (error) {
    return res.status(500).json({ ok: false, message: error.message });
  }
}
