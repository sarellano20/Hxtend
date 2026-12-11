const DEFAULT_CONTROL_BASE_URL =
  process.env.HXTEND_CONTROL_URL || "https://hxtend-controller.onrender.com";
import { getCameraStreamHost } from "../../../utils/stream-hosts";

const DEFAULT_DEVICE_ID = process.env.HXTEND_DEVICE_ID || "procesadora-01";
const PROCESSOR_NAME = process.env.HXTEND_PROCESSOR_NAME || "eyeMAX";
const STREAM_HOST = getCameraStreamHost();
const LEGACY_STREAM_HOSTS = ["192.168.8.22", "192.168.8.250", "192.168.66.93"];
const CONTROL_TOKEN =
  process.env.HXTEND_API_TOKEN ||
  process.env.API_TOKEN ||
  "hxtend-control-santiago-2026-8f7c2a91";

const ACTION_MAP = {
  processor_power_on: ["power_on_toggle"],
  processor_power_off: ["power_off_toggle"],
  processor_flash: ["led"],
  processor_more_flash: ["led_plus"],
  processor_less_flash: ["led_minus"],
  processor_white_balance: ["white_balance"],
  processor_border_type: ["frame"],
  processor_zoom: ["in_out"],
  power_on: ["power_on_toggle"],
  power_off: ["power_off_toggle"],
  led: ["led"],
  led_plus: ["led_plus"],
  led_minus: ["led_minus"],
  white_balance: ["white_balance"],
  frame: ["frame"],
  in_out: ["in_out"],
};

function controlUrl(path) {
  const baseUrl = String(DEFAULT_CONTROL_BASE_URL || "").replace(/\/+$/, "");
  const safePath = path.startsWith("/") ? path : `/${path}`;
  return `${baseUrl}${safePath}`;
}

function authHeaders(extra = {}) {
  return {
    ...extra,
    Authorization: `Bearer ${CONTROL_TOKEN}`,
  };
}

function wait(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function readableError(error) {
  const message = error?.message || "";
  if (
    error?.name === "AbortError" ||
    /aborted|fetch failed|econnrefused|enotfound|network/i.test(message)
  ) {
    return "Processor control offline";
  }

  return message || "Unable to reach processor control";
}

function normalizeStreamUrl(value) {
  if (typeof value !== "string") return value;

  return LEGACY_STREAM_HOSTS.reduce(
    (nextValue, legacyHost) => nextValue.replaceAll(legacyHost, STREAM_HOST),
    value
  );
}

function normalizeRemoteStatus(value) {
  if (Array.isArray(value)) {
    return value.map((item) => normalizeRemoteStatus(item));
  }

  if (!value || typeof value !== "object") {
    return normalizeStreamUrl(value);
  }

  return Object.fromEntries(
    Object.entries(value).map(([key, item]) => [
      key,
      normalizeRemoteStatus(item),
    ])
  );
}

async function fetchJson(url, options = {}, timeoutMs = 3500) {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), timeoutMs);

  let response;
  try {
    response = await fetch(url, {
      ...options,
      cache: "no-store",
      signal: controller.signal,
    });
  } finally {
    clearTimeout(timeout);
  }

  const text = await response.text();
  let data = null;

  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    data = { raw: text };
  }

  return { response, data };
}

async function wakeProcessorServer(timeoutMs = 12000) {
  try {
    await fetchJson(
      controlUrl("/health"),
      {
        method: "GET",
        headers: {
          Accept: "application/json",
        },
      },
      timeoutMs
    );
  } catch {}

  try {
    await fetchJson(
      controlUrl("/isalive"),
      {
        method: "GET",
        headers: {
          Accept: "text/plain, application/json",
        },
      },
      3500
    );
  } catch {}
}

async function readProcessorStatus(deviceId, { timeoutMs = 3500 } = {}) {
  const { response, data } = await fetchJson(
    controlUrl(`/api/device/test/${encodeURIComponent(deviceId)}`),
    {
      method: "GET",
      headers: authHeaders({
        Accept: "application/json",
      }),
    },
    timeoutMs
  );

  if (!response.ok) {
    throw new Error(data?.detail || data?.message || "Processor status failed");
  }

  return data;
}

async function sendProcessorCommand(deviceId, action) {
  const { response, data } = await fetchJson(controlUrl("/api/command"), {
    method: "POST",
    headers: authHeaders({
      "Content-Type": "application/json",
      Accept: "application/json",
    }),
    body: JSON.stringify({
      device_id: deviceId,
      action,
    }),
  }, 3200);

  if (!response.ok || data?.ok === false) {
    throw new Error(data?.detail || data?.message || `Command ${action} failed`);
  }

  return data;
}

export default async function handler(req, res) {
  const deviceId = String(
    req.query.deviceId || req.body?.deviceId || DEFAULT_DEVICE_ID
  ).trim();

  if (!deviceId) {
    return res.status(400).json({
      ok: false,
      error: "deviceId is required",
    });
  }

  if (req.method === "GET") {
    try {
      const shouldWake =
        req.query.refresh === "1" ||
        req.query.wake === "1" ||
        req.query.reload === "1";

      if (shouldWake) {
        await wakeProcessorServer();
      }

      const status = normalizeRemoteStatus(await readProcessorStatus(deviceId, {
        timeoutMs: shouldWake ? 12000 : 3500,
      }));
      const processorOnline = Boolean(
        status?.processor_online || status?.ok !== false
      );
      const signalOnline = Boolean(
        status?.receiving_info ||
          status?.connected ||
          status?.device_online ||
          status?.status?.online
      );
      const powered = Boolean(
        status?.device_powered &&
          status?.power_state &&
          status.power_state !== "unknown" &&
          status.power_state !== "off"
      );

      return res.status(200).json({
        ok: true,
        name: PROCESSOR_NAME,
        deviceId,
        online: processorOnline,
        processorOnline,
        serverOnline: processorOnline,
        signalOnline,
        heartbeat: signalOnline,
        deviceOnline: Boolean(status?.device_online),
        connected: Boolean(status?.connected),
        powered,
        powerState: status?.power_state || "",
        status,
      });
    } catch (error) {
      return res.status(200).json({
        ok: false,
        name: PROCESSOR_NAME,
        deviceId,
        online: false,
        processorOnline: false,
        serverOnline: false,
        signalOnline: false,
        heartbeat: false,
        deviceOnline: false,
        connected: false,
        powered: false,
        powerState: "",
        error: readableError(error),
      });
    }
  }

  if (req.method === "POST") {
    try {
      const actionKey = String(req.body?.action || "").trim();
      const actions = ACTION_MAP[actionKey];

      if (!actions) {
        return res.status(400).json({
          ok: false,
          error: "Invalid processor action",
          received: actionKey,
          allowed: Object.keys(ACTION_MAP),
        });
      }

      const commands = [];
      for (let i = 0; i < actions.length; i += 1) {
        if (i > 0) {
          await wait(180);
        }
        commands.push(await sendProcessorCommand(deviceId, actions[i]));
      }

      let status = null;
      try {
        status = normalizeRemoteStatus(await readProcessorStatus(deviceId));
      } catch {}

      return res.status(200).json({
        ok: true,
        name: PROCESSOR_NAME,
        deviceId,
        action: actionKey,
        mappedActions: actions,
        commands,
        status,
      });
    } catch (error) {
      return res.status(502).json({
        ok: false,
        name: PROCESSOR_NAME,
        deviceId,
        error: readableError(error) || "Processor command failed",
      });
    }
  }

  res.setHeader("Allow", "GET, POST");
  return res.status(405).json({
    ok: false,
    error: "Method not allowed",
  });
}
