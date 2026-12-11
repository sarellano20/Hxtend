import { buildHttpUrl } from "../../../utils/network";
import { getCameraStreamHost } from "../../../utils/stream-hosts";

const DEFAULT_STREAM_HOST = getCameraStreamHost();

export default function handler(req, res) {
  const rawPort = String(req.query.port || "").trim();
  const safePort = Number(rawPort);

  if (!safePort || Number.isNaN(safePort)) {
    return res.status(400).json({
      ok: false,
      message: "Invalid port",
    });
  }

  return res.status(200).json({
    ok: true,
    port: safePort,
    feedUrl: buildHttpUrl(DEFAULT_STREAM_HOST, safePort, "/feed"),
    ts: Date.now(),
  });
}
