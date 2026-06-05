import { addDevice } from "../../lib/deviceStore";

export default function handler(req, res) {
  try {
    if (req.method !== "GET" && req.method !== "POST") {
      return res.status(405).json({
        status: "error",
        message: "Method not allowed",
      });
    }

    const payload = req.method === "POST" ? req.body || {} : req.query || {};
    const device = addDevice({
      id: payload.id,
      name: payload.name,
      devicetype: payload.devicetype,
      streamUrl: payload.streamUrl,
      host: req.headers.host || "",
      userAgent: req.headers["user-agent"] || "",
    });

    return res.status(200).json({
      status: "ok",
      data: device,
    });
  } catch (error) {
    console.error("API /add-device error:", error);

    return res.status(500).json({
      status: "error",
      message: error.message || "Internal server error",
    });
  }
}
