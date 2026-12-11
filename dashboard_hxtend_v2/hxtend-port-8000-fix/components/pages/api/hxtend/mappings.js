import { buildHttpUrl, getRealtimePort, getRequestHost } from "../../../utils/network";

export default async function handler(req, res) {
  try {
    const response = await fetch(buildHttpUrl(getRequestHost(req), getRealtimePort(), "/mappings"));
    const text = await response.text();

    if (!response.ok) {
      if (response.status === 404) {
        return res.status(200).json([]);
      }

      return res.status(response.status).send(text);
    }

    try {
      const json = JSON.parse(text);
      return res.status(200).json(json);
    } catch {
      return res.status(200).send(text);
    }
  } catch (error) {
    if (error?.cause?.code === "ECONNREFUSED" || /fetch failed/i.test(error.message || "")) {
      return res.status(200).json([]);
    }

    return res.status(500).json({
      error: true,
      message: error.message || "Failed to fetch mappings",
    });
  }
}
