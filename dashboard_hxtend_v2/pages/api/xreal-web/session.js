let sessionsByUserId = global.__xrealSessionsByUserId || new Map();
global.__xrealSessionsByUserId = sessionsByUserId;

export default async function handler(req, res) {
  try {
    if (req.method === "GET") {
      const { userId } = req.query;

      if (!userId) {
        return res.status(400).json({
          ok: false,
          error: "userId is required",
        });
      }

      const session = sessionsByUserId.get(String(userId)) || {
        userId: String(userId),
        isOpen: false,
        sessionId: "",
        updatedAt: Date.now(),
      };

      return res.status(200).json({
        ok: true,
        session,
      });
    }

    if (req.method === "POST") {
      const { userId, isOpen, sessionId } = req.body || {};

      if (!userId) {
        return res.status(400).json({
          ok: false,
          error: "userId is required",
        });
      }

      const nextSession = {
        userId: String(userId),
        isOpen: Boolean(isOpen),
        sessionId: sessionId ? String(sessionId) : "",
        updatedAt: Date.now(),
      };

      sessionsByUserId.set(String(userId), nextSession);

      return res.status(200).json({
        ok: true,
        session: nextSession,
      });
    }

    return res.status(405).json({
      ok: false,
      error: "Method not allowed",
    });
  } catch (error) {
    console.error("xreal session api error:", error);
    return res.status(500).json({
      ok: false,
      error: "Internal server error",
    });
  }
}