import { removeDevice } from "../../lib/deviceStore";

export default function handler(req, res) {
  try {
    if (req.method !== "GET") {
      return res.status(405).json({
        status: "error",
        message: "Method not allowed",
      });
    }

    const { id } = req.query;
    const ok = removeDevice(id);

    if (!ok) {
      return res.status(404).json({
        status: "error",
        message: "Device not found",
      });
    }

    return res.status(200).json({
      status: "ok",
    });
  } catch (error) {
    console.error("API /delete-device error:", error);

    return res.status(500).json({
      status: "error",
      message: error.message || "Internal server error",
    });
  }
}