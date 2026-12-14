import fs from "fs";
import path from "path";

const DATA_DIR = path.join(process.cwd(), "data");
const FILE_PATH = path.join(DATA_DIR, "scene-control.json");
const STREAM_COMMANDS = new Set(["stream_start", "stream_stop", "stream_toggle"]);
const RUNTIME_COMMANDS = new Set([
  "scale_grow",
  "scale_shrink",
  "layout_1",
  "layout_2",
  "move_left",
  "move_right",
  "move_up",
  "move_down",
  "move_forward",
  "move_backward",
  "dashboard_move_monitor",
  "dashboard_set_monitor_size",
  "dashboard_reset_monitor",
  "dashboard_reset_monitors",
  "refresh_monitor_layout",
  "apply_profile_layout",
  "reset_all",
  "recenter_objects",
  "monitor_1",
  "monitor_2",
  "monitor_3",
  "monitor_4",
  "monitor_5",
  "monitor_6",
  "monitor_7",
  "monitor_8",
  "monitor_9",
  "monitor_10",
  "swap_monitors",
  "show_aitrol",
  "close_aitrol",
  "show_control_panel",
  "hide_control_panel",
  "stop_follow_me_all_monitors",
  "speak_patient_answer",
  "stop_patient_audio",
]);
const RUNTIME_CLIENT_TTL_MS = 12000;
const runtimePollers = new Map();

function ensureFile() {
  if (!fs.existsSync(DATA_DIR)) {
    fs.mkdirSync(DATA_DIR, { recursive: true });
  }

  if (!fs.existsSync(FILE_PATH)) {
    fs.writeFileSync(
      FILE_PATH,
      JSON.stringify(
        {
          seq: 0,
          pending: null,
          acks: [],
          updatedAt: Date.now(),
        },
        null,
        2
      ),
      "utf8"
    );
  }
}

function readStore() {
  ensureFile();

  try {
    const raw = fs.readFileSync(FILE_PATH, "utf8");
    const parsed = JSON.parse(raw);
    const queue = Array.isArray(parsed?.queue)
      ? parsed.queue.filter((item) => item && !isExpired(item) && !item.consumed)
      : [];
    const acks = Array.isArray(parsed?.acks)
      ? parsed.acks
          .filter((item) => item && Number(item.seq) > 0)
          .slice(-80)
      : [];

    if (parsed?.pending && !isExpired(parsed.pending) && !parsed.pending.consumed) {
      const exists = queue.some((item) => Number(item.seq) === Number(parsed.pending.seq));
      if (!exists) queue.unshift(parsed.pending);
    }

    return {
      seq: Number(parsed?.seq || 0),
      pending: queue[0] || null,
      queue,
      acks,
      updatedAt: Number(parsed?.updatedAt || Date.now()),
    };
  } catch (error) {
    return {
      seq: 0,
      pending: null,
      queue: [],
      acks: [],
      updatedAt: Date.now(),
    };
  }
}

function writeStore(data) {
  ensureFile();
  fs.writeFileSync(FILE_PATH, JSON.stringify(data, null, 2), "utf8");
}

function isExpired(command) {
  if (!command || !command.expiresAt) return true;
  return Date.now() > Number(command.expiresAt);
}

function matchesChannel(command, channel) {
  if (!channel) return true;
  if (channel === "first_person_stream") {
    return STREAM_COMMANDS.has(String(command?.action || ""));
  }
  if (channel === "runtime") {
    return RUNTIME_COMMANDS.has(String(command?.action || ""));
  }
  return false;
}

function normalizeDeviceId(value) {
  return String(value || "").trim().toLowerCase();
}

function commandDeviceIds(command) {
  const values = [
    command?.deviceId,
    command?.targetDeviceId,
    command?.socketId,
    command?.payload?.deviceId,
    command?.payload?.targetDeviceId,
    command?.payload?.socketId,
  ];

  return values.map(normalizeDeviceId).filter(Boolean);
}

function matchesDevice(command, requestedDeviceIds) {
  const requested = (Array.isArray(requestedDeviceIds)
    ? requestedDeviceIds
    : [requestedDeviceIds]
  )
    .map(normalizeDeviceId)
    .filter(Boolean);
  const targetedIds = commandDeviceIds(command);

  // Commands without a target retain broadcast behavior. Commands with a
  // target are visible only to a bridge that advertises one matching alias.
  if (targetedIds.length === 0) return true;
  if (requested.length === 0) return false;
  return requested.some((id) => targetedIds.includes(id));
}

function getQueryDeviceIds(query) {
  return [query?.deviceId, query?.targetDeviceId, query?.socketId]
    .map(normalizeDeviceId)
    .filter(Boolean);
}

function pruneRuntimePollers(now = Date.now()) {
  for (const [socketId, client] of runtimePollers) {
    if (!client || now - client.lastSeen > RUNTIME_CLIENT_TTL_MS)
      runtimePollers.delete(socketId);
  }
}

function recordRuntimePoller(query, channel) {
  if (channel !== "runtime") return "";

  const socketId = String(query?.socketId || "").trim();
  const deviceId = normalizeDeviceId(query?.deviceId || query?.targetDeviceId);
  if (!socketId || !deviceId) return socketId;

  const now = Date.now();
  pruneRuntimePollers(now);
  runtimePollers.set(socketId, { socketId, deviceId, lastSeen: now });
  return socketId;
}

function snapshotRuntimeRecipients(requestedDeviceIds) {
  const requested = new Set(
    (Array.isArray(requestedDeviceIds) ? requestedDeviceIds : [requestedDeviceIds])
      .map(normalizeDeviceId)
      .filter(Boolean)
  );
  if (requested.size === 0) return [];

  const now = Date.now();
  pruneRuntimePollers(now);
  const recipients = new Map();
  for (const client of runtimePollers.values()) {
    if (
      client &&
      now - client.lastSeen <= RUNTIME_CLIENT_TTL_MS &&
      (requested.has(client.deviceId) || requested.has(normalizeDeviceId(client.socketId)))
    ) {
      recipients.set(normalizeDeviceId(client.socketId), client.socketId);
    }
  }

  return Array.from(recipients.values());
}

function isPendingForRuntimeSocket(command, socketId) {
  const recipients = Array.isArray(command?.fanoutSocketIds)
    ? command.fanoutSocketIds
    : [];
  if (recipients.length === 0) return true;
  if (!socketId || !recipients.includes(socketId)) return false;

  const deliveredTo = Array.isArray(command.deliveredTo) ? command.deliveredTo : [];
  return !deliveredTo.includes(socketId);
}

function isBroadcastStreamCommand(command) {
  if (!STREAM_COMMANDS.has(String(command?.action || ""))) return false;
  return command?.broadcast === true || commandDeviceIds(command).length === 0;
}

function getBodyDeviceId(body) {
  return (
    body?.deviceId ||
    body?.targetDeviceId ||
    body?.socketId ||
    body?.payload?.deviceId ||
    body?.payload?.targetDeviceId ||
    body?.payload?.socketId ||
    ""
  );
}

function getBodyDeviceIds(body) {
  return [
    body?.deviceId,
    body?.targetDeviceId,
    body?.socketId,
    body?.payload?.deviceId,
    body?.payload?.targetDeviceId,
    body?.payload?.socketId,
  ]
    .map(normalizeDeviceId)
    .filter(Boolean);
}

function markCommandDelivered(store, command, socketId) {
  if (!store || !command || Number(command.seq) <= 0) {
    return;
  }

  const deliveredSeq = Number(command.seq);
  const deliveredAt = Date.now();

  const fanoutSocketIds = Array.isArray(command.fanoutSocketIds)
    ? command.fanoutSocketIds
    : [];
  if (fanoutSocketIds.length > 0) {
    const deliveredTo = new Set(Array.isArray(command.deliveredTo) ? command.deliveredTo : []);
    if (socketId) deliveredTo.add(socketId);
    const deliveredSocketIds = Array.from(deliveredTo);
    store.queue = (store.queue || []).map((item) =>
      Number(item?.seq) === deliveredSeq
        ? { ...item, deliveredTo: deliveredSocketIds }
        : item
    );
    store.pending = store.queue[0] || null;
    store.updatedAt = deliveredAt;
    return;
  }

  store.queue = (store.queue || [])
    .map((item) =>
      Number(item?.seq) === deliveredSeq
        ? {
            ...item,
            consumed: true,
            acknowledgedAt: deliveredAt,
          }
        : item
    )
    .filter((item) => item && !item.consumed && !isExpired(item));
  store.pending = store.queue[0] || null;

  const alreadyAcked = (store.acks || []).some((item) => Number(item.seq) === deliveredSeq);
  if (!alreadyAcked) {
    store.acks = [
      ...(store.acks || []),
      {
        seq: deliveredSeq,
        action: command.action || "",
        target: command.target || "",
        payload: command.payload || null,
        acknowledgedAt: deliveredAt,
        delivered: true,
      },
    ].slice(-80);
    if (!isBroadcastStreamCommand(command)) {
      store.acks[store.acks.length - 1].deviceId = command.deviceId || "";
      store.acks[store.acks.length - 1].deviceName = command.deviceName || "";
    }
  }

  store.updatedAt = deliveredAt;
}

export default function handler(req, res) {
  try {
    if (req.method === "GET") {
      const store = readStore();
      const ackSeq = Number(req.query.ackSeq || 0);

      if (ackSeq > 0) {
        const ack = (store.acks || []).find((item) => Number(item.seq) === ackSeq) || null;
        return res.status(200).json({
          ok: true,
          acknowledged: !!ack && ack.complete !== false,
          ack,
          serverTime: Date.now(),
        });
      }

      const channel = String(req.query.channel || "").trim();
      const requestedDeviceIds = getQueryDeviceIds(req.query);
      const requestedSocketId = recordRuntimePoller(req.query, channel);
      const nextCommand = store.queue.find(
        (command) =>
          command &&
          !command.consumed &&
          !isExpired(command) &&
          matchesChannel(command, channel) &&
          matchesDevice(command, requestedDeviceIds) &&
          isPendingForRuntimeSocket(command, requestedSocketId)
      );

      const hasValidPending = !!nextCommand;

      if (!channel && !hasValidPending && (store.pending || store.queue.length > 0)) {
        store.pending = null;
        store.queue = [];
        store.updatedAt = Date.now();
        writeStore(store);
      }

      const response = {
        ok: true,
        hasCommand: hasValidPending,
        seq: hasValidPending ? nextCommand.seq : 0,
        action: hasValidPending ? nextCommand.action : "",
        target: hasValidPending ? nextCommand.target : "",
        channel,
        profileId: hasValidPending ? nextCommand.profileId || "" : "",
        userId: hasValidPending ? nextCommand.userId || "" : "",
        xrLayout: hasValidPending ? nextCommand.xrLayout || null : null,
        command: hasValidPending ? nextCommand : null,
        serverTime: Date.now(),
      };

      if (hasValidPending && !isBroadcastStreamCommand(nextCommand)) {
        response.deviceId = nextCommand.deviceId || "";
        response.deviceName = nextCommand.deviceName || "";
      }

      if (hasValidPending) {
        markCommandDelivered(store, nextCommand, requestedSocketId);
        writeStore(store);
      }

      return res.status(200).json(response);
    }

    if (req.method === "POST") {
      const body =
        typeof req.body === "string"
          ? JSON.parse(req.body || "{}")
          : req.body || {};

      if (body.type === "ack") {
        const store = readStore();
        const ackSeq = Number(body.seq);
        const acknowledgedAt = Date.now();
        const ackSocketId = String(body.socketId || "").trim();
        const commandToAck = (store.queue || []).find((command) => Number(command.seq) === ackSeq) ||
          (store.pending && Number(store.pending.seq) === ackSeq ? store.pending : null);
        const fanoutSocketIds = Array.isArray(commandToAck?.fanoutSocketIds)
          ? commandToAck.fanoutSocketIds
          : [];
        const acknowledgedBy = new Set(
          Array.isArray(commandToAck?.acknowledgedBy) ? commandToAck.acknowledgedBy : []
        );
        const isExpectedFanoutAck = fanoutSocketIds.length > 0 &&
          !!ackSocketId && fanoutSocketIds.includes(ackSocketId);
        if (isExpectedFanoutAck)
          acknowledgedBy.add(ackSocketId);
        const fanoutComplete = fanoutSocketIds.length > 0 &&
          fanoutSocketIds.every((socketId) => acknowledgedBy.has(socketId));
        const existingAckIndex = (store.acks || []).findIndex(
          (item) => Number(item.seq) === ackSeq
        );
        const existingAck = existingAckIndex >= 0 ? store.acks[existingAckIndex] : null;

        store.queue = store.queue
          .map((command) => {
            if (Number(command.seq) !== ackSeq)
              return command;

            if (fanoutSocketIds.length > 0) {
              if (!isExpectedFanoutAck)
                return command;

              return {
                ...command,
                acknowledgedBy: Array.from(acknowledgedBy),
                consumed: fanoutComplete,
                ...(fanoutComplete ? { acknowledgedAt } : {}),
              };
            }

            return {
              ...command,
              consumed: true,
              acknowledgedAt,
            };
          })
          .filter((command) => !command.consumed && !isExpired(command));
        store.pending = store.queue[0] || null;
        const ackEntry = {
          seq: ackSeq,
          action: commandToAck?.action || existingAck?.action || "",
          target: commandToAck?.target || existingAck?.target || "",
          payload: commandToAck?.payload || existingAck?.payload || null,
          acknowledgedAt,
          complete: fanoutSocketIds.length > 0 ? fanoutComplete : true,
          acknowledgedBy: fanoutSocketIds.length > 0 ? Array.from(acknowledgedBy) :
            ackSocketId ? [ackSocketId] : [],
        };
        if (ackSocketId)
          ackEntry.socketId = ackSocketId;
        if (fanoutSocketIds.length > 0)
          ackEntry.recipientCount = fanoutSocketIds.length;
        if (commandToAck && !isBroadcastStreamCommand(commandToAck)) {
          ackEntry.deviceId = commandToAck?.deviceId || "";
          ackEntry.deviceName = commandToAck?.deviceName || "";
        } else if (existingAck) {
          ackEntry.deviceId = existingAck.deviceId || "";
          ackEntry.deviceName = existingAck.deviceName || "";
        }
        if (existingAckIndex >= 0) {
          const mergedAcknowledgedBy = new Set([
            ...(Array.isArray(existingAck.acknowledgedBy) ? existingAck.acknowledgedBy : []),
            ...ackEntry.acknowledgedBy,
          ]);
          store.acks[existingAckIndex] = {
            ...existingAck,
            ...ackEntry,
            acknowledgedBy: Array.from(mergedAcknowledgedBy),
          };
        } else {
          store.acks = [...(store.acks || []), ackEntry].slice(-80);
        }
        store.updatedAt = Date.now();
        writeStore(store);

        return res.status(200).json({
          ok: true,
          acknowledged: fanoutSocketIds.length === 0 || fanoutComplete,
          ackSeq,
        });
      }

      const validActions = [
        "scale_grow",
        "scale_shrink",
        "layout_1",
        "layout_2",
        "move_left",
        "move_right",
        "move_up",
        "move_down",
        "move_forward",
        "move_backward",
        "dashboard_move_monitor",
        "dashboard_set_monitor_size",
        "dashboard_reset_monitor",
        "dashboard_reset_monitors",
        "refresh_monitor_layout",
        "refresh_shared_files",
        "reset_all",
        "recenter_objects",
        "apply_profile_layout",
        "monitor_1",
        "monitor_2",
        "monitor_3",
        "monitor_4",
        "monitor_5",
        "monitor_6",
        "monitor_7",
        "monitor_8",
        "monitor_9",
        "monitor_10",
        "swap_monitors",
        "follow_me",
        "follow_me_all_monitors",
        "stop_follow_me",
        "stop_follow_me_all_monitors",
        "show_aitrol",
        "close_aitrol",
         "show_control_panel",
         "hide_control_panel",
         "show_voice_commands",
         "close_voice_commands",
         "speak_patient_answer",
         "stop_patient_audio",
         "settings",
        "capture",
        "record_start",
        "record_stop",
        "stop",
        "set_43_inch",
        "set_50_inch",
        "set_60_inch",
        "set_70_inch",
        "set_80_inch",
        "set_90_inch",
        "set_55_inch",
        "set_65_inch",
        "set_75_inch",
        "set_95_inch",
        "set_120_inch",
        "set_150_inch",
        "stream_start",
        "stream_stop",
        "stream_pause",
        "stream_resume",
        "stream_toggle",
        "processor_white_balance",
        "processor_flash",
        "processor_more_flash",
        "processor_less_flash",
        "processor_border_type",
        "processor_zoom",
        "processor_power_on",
        "processor_power_off",
        "processor_power_on_press",
        "processor_power_on_release",
        "processor_power_off_press",
        "processor_power_off_release",
      ];

      const validTargets = [
        "monitor-1",
        "monitor-2",
        "monitor-3",
        "monitor-4",
        "monitor-5",
        "monitor-6",
        "monitor-7",
        "monitor-8",
        "monitor-9",
        "monitor-10",
        "both",
        "layout",
        "scene",
        "xreal",
        "processor",
      ];

      const action = String(body.action || "").trim();
      const target = String(body.target || "").trim();
      const isFirstPersonStreamCommand = STREAM_COMMANDS.has(action);
      const isGeneralStreamCommand =
        isFirstPersonStreamCommand &&
        (body.broadcast === true ||
          body.general === true ||
          body.payload?.broadcast === true ||
          body.payload?.general === true);
      const requestedDeviceId = isGeneralStreamCommand
        ? ""
        : String(getBodyDeviceId(body) || "").trim();
      const requestedDeviceIds = isGeneralStreamCommand
        ? []
        : getBodyDeviceIds(body);
      const fanoutSocketIds = RUNTIME_COMMANDS.has(action) && requestedDeviceIds.length > 0
        ? snapshotRuntimeRecipients(requestedDeviceIds)
        : [];
      const requestedDeviceName = String(body.deviceName || body.payload?.deviceName || "").trim();
      const commandPayload =
        body.payload && typeof body.payload === "object"
          ? { ...body.payload }
          : null;
      if (isGeneralStreamCommand && commandPayload) {
        delete commandPayload.deviceId;
        delete commandPayload.targetDeviceId;
        delete commandPayload.socketId;
      }

      if (!validActions.includes(action)) {
        return res.status(400).json({
          ok: false,
          error: "Invalid action",
          received: action,
          allowed: validActions,
        });
      }

      if (!validTargets.includes(target)) {
        return res.status(400).json({
          ok: false,
          error: "Invalid target",
          received: target,
          allowed: validTargets,
        });
      }

      const store = readStore();
      const nextSeq = Number(store.seq || 0) + 1;
      const ttlMs =
        action === "apply_profile_layout"
          ? 120000
          : action === "refresh_monitor_layout"
          ? 60000
          : [
              "speak_patient_answer",
              "stop_patient_audio",
            ].includes(action)
          ? 60000
          : action.startsWith("dashboard_") || target.startsWith("monitor-")
          ? 60000
          : target === "xreal"
          ? 60000
          : 12000;
      const isPriorityCommand =
        Boolean(body.priority) ||
        action === "refresh_monitor_layout" ||
        (action === "apply_profile_layout" &&
          target === "scene" &&
          body?.payload?.mode === "dashboard_live_layout") ||
        action.startsWith("dashboard_") ||
        target.startsWith("monitor-") ||
        (target === "xreal" &&
          [
            "capture",
            "record_start",
            "record_stop",
            "stop",
            "stream_start",
            "stream_stop",
            "stream_pause",
            "stream_resume",
            "stream_toggle",
          ].includes(action));

      store.seq = nextSeq;
      const nextCommand = {
        seq: nextSeq,
        action,
        target,
        userId: typeof body.userId === "string" ? body.userId.trim() : "",
        profileId: typeof body.profileId === "string" ? body.profileId.trim() : "",
        xrLayout: body.xrLayout && typeof body.xrLayout === "object" ? body.xrLayout : null,
        config: body.config && typeof body.config === "object" ? body.config : null,
        payload: commandPayload,
        broadcast: isGeneralStreamCommand,
        consumed: false,
        createdAt: Date.now(),
        expiresAt: Date.now() + ttlMs,
      };
      if (!isGeneralStreamCommand) {
        nextCommand.deviceId = requestedDeviceId;
        nextCommand.targetDeviceId = String(body.targetDeviceId || "").trim();
        nextCommand.socketId = String(body.socketId || "").trim();
        nextCommand.deviceName = requestedDeviceName;
      }
      if (fanoutSocketIds.length > 0) {
        nextCommand.fanoutSocketIds = fanoutSocketIds;
        nextCommand.deliveredTo = [];
        nextCommand.acknowledgedBy = [];
      }
      const queue = (store.queue || []).filter((command) => {
        if (command?.consumed || isExpired(command)) return false;
        const previousDeviceIds = commandDeviceIds(command);
        const sameDevice =
          requestedDeviceIds.length > 0
            ? previousDeviceIds.length > 0 &&
              requestedDeviceIds.some((id) => previousDeviceIds.includes(id))
            : previousDeviceIds.length === 0;
        const sameStreamChannel =
          !isFirstPersonStreamCommand || STREAM_COMMANDS.has(String(command?.action || ""));
        if (
          isPriorityCommand &&
          sameDevice &&
          sameStreamChannel &&
          (command.target === target ||
            (target.startsWith("monitor-") && String(command.target || "").startsWith("monitor-")) ||
            (target === "scene" && command.target === "scene"))
        ) {
          return false;
        }
        return true;
      });

      store.queue = (isPriorityCommand ? [nextCommand, ...queue] : [...queue, nextCommand])
        .filter((command) => !command.consumed && !isExpired(command))
        .slice(-24);
      store.pending = store.queue[0] || nextCommand;
      store.updatedAt = Date.now();

      writeStore(store);

      return res.status(200).json({
        ok: true,
        command: nextCommand,
      });
    }

    return res.status(405).json({
      ok: false,
      error: "Method not allowed",
    });
  } catch (error) {
    console.error("scene-control error:", error);
    return res.status(500).json({
      ok: false,
      error: "Internal server error",
    });
  }
}
