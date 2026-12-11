import WebSocket from "ws";

const STREAMING_AUDIO_URL =
  process.env.HXTEND_PATIENT_WS_URL || "wss://streaming-audio.onrender.com";
const APP_ID =
  process.env.HXTEND_PATIENT_APPID ||
  "Bc2P+1RsKsV#D2hDgL5iPQ65q8%B!mVn=";
const COMMAND_TIMEOUT_MS = 12000;
const NOTIFICATION_GRACE_MS = 350;
const ALLOWED_EVENTS = new Set(["tomar_foto", "tomar_video", "parar_video"]);

function normalizeProtocolId(value) {
  const text = String(value ?? "").trim();
  if (!text) return "";
  return /^\d+$/.test(text) ? Number(text) : text;
}

function parseSocketMessage(message) {
  const text = message?.toString?.() || "";
  if (!text) return null;

  try {
    return JSON.parse(text);
  } catch {
    return text.trim();
  }
}

function isAcceptedCommandResponse(response, evento) {
  if (typeof response === "string") {
    return response === "orden_aceptada" || response === evento;
  }

  if (!response || typeof response !== "object") return false;

  const acceptedEvent = response.evento || response.event || response.type;
  const acceptedOrder = response.orden || response.order || response.command;
  if (acceptedEvent === "orden_aceptada") return true;
  if (acceptedOrder === evento) return true;
  if (response.command_id || response.commandId) return true;

  return (
    (response.ok === true || response.success === true) &&
    Boolean(acceptedEvent || acceptedOrder || response.message)
  );
}

function findAcceptedCommandResponse(response, evento, depth = 0) {
  if (isAcceptedCommandResponse(response, evento)) return response;
  if (!response || typeof response !== "object" || depth >= 2) return null;

  for (const key of ["data", "response", "result", "payload"]) {
    const nested = findAcceptedCommandResponse(response[key], evento, depth + 1);
    if (nested) return response;
  }

  return null;
}

function getResponseField(response, fieldNames, depth = 0) {
  if (!response || typeof response !== "object" || depth > 2) return undefined;

  for (const fieldName of fieldNames) {
    if (response[fieldName] !== undefined) return response[fieldName];
  }

  for (const key of ["data", "response", "result", "payload"]) {
    const value = getResponseField(response[key], fieldNames, depth + 1);
    if (value !== undefined) return value;
  }

  return undefined;
}

function sendPatientCommand(evento, idProtocolo) {
  return new Promise((resolve, reject) => {
    let settled = false;
    let socket;
    const timer = setTimeout(() => {
      finish(new Error("The patient command service timed out"));
    }, COMMAND_TIMEOUT_MS);

    const finish = (error, response) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);

      if (error) {
        try {
          socket?.close();
        } catch {}
        reject(error);
        return;
      }

      // Return the HTTP response immediately. Keep the socket briefly alive
      // so the upstream service can finish notifying the paired capture box.
      resolve(response);
      setTimeout(() => {
        try {
          socket?.close();
        } catch {}
      }, NOTIFICATION_GRACE_MS);
    };

    try {
      socket = new WebSocket(STREAMING_AUDIO_URL, {
        headers: {
          appid: APP_ID,
        },
        handshakeTimeout: COMMAND_TIMEOUT_MS,
        perMessageDeflate: false,
      });
    } catch (error) {
      finish(error);
      return;
    }

    socket.on("open", () => {
      socket.send(
        JSON.stringify({
          evento,
          id_protocolo: idProtocolo,
        }),
        (error) => {
          if (error) finish(error);
        }
      );
    });

    socket.on("message", (message) => {
      const response = parseSocketMessage(message);
      const acceptedResponse = findAcceptedCommandResponse(response, evento);
      if (!acceptedResponse) return;

      finish(null, acceptedResponse);
    });

    socket.on("error", (error) => finish(error));
    socket.on("close", () => {
      if (!settled) finish(new Error("The patient command service closed the connection"));
    });
  });
}

export default async function handler(req, res) {
  if (req.method !== "POST") {
    res.setHeader("Allow", "POST");
    return res.status(405).json({ ok: false, error: "Method not allowed" });
  }

  let body = req.body || {};
  if (typeof body === "string") {
    try {
      body = JSON.parse(body || "{}");
    } catch {
      return res.status(400).json({ ok: false, error: "Invalid JSON body" });
    }
  }
  const evento = String(body.evento || body.event || "").trim();
  const idProtocolo = normalizeProtocolId(
    body.id_protocolo ?? body.hc_protocolo ?? body.id_hc_protocolo
  );

  if (!ALLOWED_EVENTS.has(evento)) {
    return res.status(400).json({
      ok: false,
      error: "Invalid patient event",
      allowed: Array.from(ALLOWED_EVENTS),
    });
  }

  if (idProtocolo === "") {
    return res.status(400).json({ ok: false, error: "id_protocolo is required" });
  }

  try {
    const response = await sendPatientCommand(evento, idProtocolo);
    const notifiedClients = getResponseField(response, [
      "clientes_notificados",
      "clients_notified",
    ]);
    const responseProtocolId = getResponseField(response, [
      "id_protocolo",
      "id_hc_protocolo",
      "hc_protocolo",
    ]);

    if (
      responseProtocolId !== undefined &&
      String(responseProtocolId).trim() !== String(idProtocolo).trim()
    ) {
      return res.status(502).json({
        ok: false,
        error: "The command acknowledgement belongs to a different protocol",
        evento,
        id_protocolo: idProtocolo,
        response,
      });
    }

    if (Number.isFinite(Number(notifiedClients)) && Number(notifiedClients) < 1) {
      return res.status(409).json({
        ok: false,
        error: "The command was accepted but no capture client was notified",
        evento,
        id_protocolo: idProtocolo,
        clientes_notificados: Number(notifiedClients),
        response,
      });
    }

    return res.status(200).json({
      ok: true,
      evento,
      id_protocolo: idProtocolo,
      clientes_notificados:
        notifiedClients === undefined ? null : Number(notifiedClients),
      response,
    });
  } catch (error) {
    return res.status(502).json({
      ok: false,
      error: error?.message || "Unable to send patient command",
    });
  }
}
