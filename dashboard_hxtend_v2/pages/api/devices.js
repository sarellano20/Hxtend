import { getDevices, markStaleDevices } from "../../lib/deviceStore";

export default function handler(req, res) {
  try {
    if (req.method !== "GET") {
      return res.status(405).json({
        status: "error",
        message: "Method not allowed",
      });
    }

    markStaleDevices();

    return res.status(200).json(getDevices());
  } catch (error) {
    console.error("API /devices error:", error);

    return res.status(500).json({
      status: "error",
      message: error.message || "Internal server error",
    });
  }
}
