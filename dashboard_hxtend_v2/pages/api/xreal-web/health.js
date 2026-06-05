export default async function handler(req, res) {
  try {
    const baseUrl = process.env.XREAL_BRIDGE_URL || "http://127.0.0.1:8010";
    const response = await fetch(`${baseUrl}/health`, {
      cache: "no-store",
    });

    const data = await response.json();

    res.setHeader(
      "Cache-Control",
      "no-store, no-cache, must-revalidate, proxy-revalidate"
    );
    res.setHeader("Pragma", "no-cache");
    res.setHeader("Expires", "0");

    res.status(response.status).json(data);
  } catch (error) {
    console.error("XREAL WebRTC health proxy error:", error);
    res.status(500).json({
      ok: false,
      error: "Unable to reach XREAL WebRTC bridge",
    });
  }
}