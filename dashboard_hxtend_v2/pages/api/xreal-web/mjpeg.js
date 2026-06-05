export const config = {
  api: {
    bodyParser: false,
    responseLimit: false,
  },
};

export default async function handler(req, res) {
  try {
    const baseUrl = process.env.XREAL_BRIDGE_URL || "http://127.0.0.1:8010";
    const response = await fetch(`${baseUrl}/mjpeg`, {
      cache: "no-store",
    });

    if (!response.ok || !response.body) {
      const text = await response.text().catch(() => "");
      res.status(response.status || 500).json({
        ok: false,
        error: "Unable to open POV MJPEG stream",
        raw: text,
      });
      return;
    }

    res.setHeader(
      "Content-Type",
      response.headers.get("content-type") ||
        "multipart/x-mixed-replace; boundary=frame"
    );
    res.setHeader(
      "Cache-Control",
      "no-store, no-cache, must-revalidate, proxy-revalidate"
    );
    res.setHeader("Pragma", "no-cache");
    res.setHeader("Expires", "0");

    const reader = response.body.getReader();

    req.on("close", () => {
      try {
        reader.cancel();
      } catch {}
    });

    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      res.write(Buffer.from(value));
    }

    res.end();
  } catch (error) {
    console.error("XREAL MJPEG proxy error:", error);
    if (!res.headersSent) {
      res.status(500).json({
        ok: false,
        error: "Failed to proxy POV MJPEG stream",
      });
    } else {
      res.end();
    }
  }
}