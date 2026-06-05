export default async function handler(req, res) {
  if (req.method !== "POST") {
    res.setHeader("Allow", "POST");
    return res.status(405).json({
      ok: false,
      error: "Method not allowed",
    });
  }

  try {
    const baseUrl = process.env.XREAL_BRIDGE_URL || "http://127.0.0.1:8010";

    const response = await fetch(`${baseUrl}/webrtc/offer`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify(req.body),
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
    console.error("XREAL WebRTC offer proxy error:", error);
    res.status(500).json({
      ok: false,
      error: "Failed to proxy WebRTC offer",
    });
  }
}