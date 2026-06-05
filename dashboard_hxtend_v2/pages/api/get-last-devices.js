import { getLastDevice } from "../../lib/deviceStore";

export default function handler(req, res) {
  try {
    if (req.method !== "GET") {
      return res.status(405).json({
        status: "error",
        message: "Method not allowed",
      });
    }

    const { empid = 1 } = req.query;
    const device = getLastDevice(empid);

    return res.status(200).json({
      status: "ok",
      data: device,
      devicetype: device?.devicetype || "",
    });
  } catch (error) {
    console.error("API /get-last-device error:", error);

    return res.status(500).json({
      status: "error",
      message: error.message || "Internal server error",
    });
  }
}