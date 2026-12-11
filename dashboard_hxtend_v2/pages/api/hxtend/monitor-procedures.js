import {
  readMonitorProcedures,
  writeMonitorProcedures,
} from "../../../lib/monitorProcedureStore";

function withUnityKeys(state) {
  const procedures = state.procedures || {};
  const unityProcedures = { ...procedures };

  for (let index = 1; index <= 8; index += 1) {
    unityProcedures[`monitor_${index}`] =
      procedures[`monitor-${index}`] || procedures[`monitor_${index}`] || "";
  }

  return {
    ...state,
    procedures: unityProcedures,
  };
}

export default function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "GET,POST,OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Content-Type");
  res.setHeader("Cache-Control", "no-cache, no-store, must-revalidate");

  if (req.method === "OPTIONS") return res.status(200).end();

  try {
    if (req.method === "GET") {
      return res.status(200).json({
        ok: true,
        ...withUnityKeys(readMonitorProcedures()),
      });
    }

    if (req.method === "POST") {
      const body =
        typeof req.body === "string" ? JSON.parse(req.body || "{}") : req.body || {};
      const next = writeMonitorProcedures(body.procedures || body || {});
      return res.status(200).json({
        ok: true,
        ...withUnityKeys(next),
      });
    }

    return res.status(405).json({ ok: false, message: "Method not allowed" });
  } catch (error) {
    console.error("monitor-procedures error:", error);
    return res.status(500).json({
      ok: false,
      message: error.message || "Internal server error",
    });
  }
}
