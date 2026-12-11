import crypto from "node:crypto";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFile } from "node:child_process";
import { promisify } from "node:util";

const AGENDA_AUDIO_URL =
  process.env.HXTEND_AGENDA_AUDIO_URL ||
  process.env.AUDIO_ENDPOINT ||
  "https://tmp-takes-costa-disabilities.trycloudflare.com/v1/agenda/actions/audio";
const AGENDA_APP_ID =
  process.env.HXTEND_AGENDA_APPID ||
  process.env.AGENDA_APPID ||
  "";
const REQUEST_TIMEOUT_MS = 120000;
const execFileAsync = promisify(execFile);

export const config = {
  api: {
    bodyParser: {
      sizeLimit: "1mb",
    },
  },
};

function getAnswer(payload, depth = 0) {
  if (depth > 4 || payload === null || payload === undefined) return "";

  if (typeof payload === "string") return payload.trim();
  if (Array.isArray(payload)) {
    for (const item of payload) {
      const answer = getAnswer(item, depth + 1);
      if (answer) return answer;
    }
    return "";
  }
  if (typeof payload !== "object") return "";

  for (const key of ["answer", "respuesta", "responseText", "text"]) {
    if (typeof payload[key] === "string" && payload[key].trim()) {
      return payload[key].trim();
    }
  }

  for (const key of ["data", "response", "result", "payload"]) {
    const answer = getAnswer(payload[key], depth + 1);
    if (answer) return answer;
  }

  return "";
}

function getPatientId(body) {
  return String(
    body?.patientId || body?.cedula || body?.id_paciente || body?.identificacion || ""
  ).trim();
}

function getProtocolId(body) {
  return String(
    body?.protocolId || body?.id_protocolo || body?.hc_protocolo || body?.id_hc_protocolo || ""
  ).trim();
}

function appendIfValue(form, name, value) {
  const normalized = String(value || "").trim();
  if (normalized) form.append(name, normalized);
}

function quotePowerShell(value) {
  return `'${String(value).replace(/'/g, "''")}'`;
}

async function createQuestionWav(question) {
  if (
    process.platform !== "win32" ||
    String(process.env.HXTEND_AGENDA_SKIP_QUESTION_TTS || "") === "1"
  ) {
    return null;
  }

  const filename = `hxtend-question-${crypto.randomUUID()}.wav`;
  const outputPath = path.join(os.tmpdir(), filename);
  const encodedQuestion = Buffer.from(question, "utf8").toString("base64");
  const powerShellScript = [
    "$ErrorActionPreference = 'Stop'",
    `$outputPath = ${quotePowerShell(outputPath)}`,
    `$question = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(${quotePowerShell(encodedQuestion)}))`,
    "[Reflection.Assembly]::LoadWithPartialName('System.Speech') | Out-Null",
    "$synthesizer = New-Object System.Speech.Synthesis.SpeechSynthesizer",
    "$femaleSpanishVoice = $synthesizer.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Gender -eq 'Female' -and $_.VoiceInfo.Culture.Name -like 'es-*' } | Select-Object -First 1",
    "if ($femaleSpanishVoice) { $synthesizer.SelectVoice($femaleSpanishVoice.VoiceInfo.Name) }",
    "$synthesizer.Rate = 0",
    "$synthesizer.Volume = 100",
    "$synthesizer.SetOutputToWaveFile($outputPath)",
    "try { $synthesizer.Speak($question) } finally { $synthesizer.Dispose() }",
  ].join("; ");

  try {
    // The Codex/runtime PATH can resolve `powershell.exe` to PowerShell Core.
    // System.Speech is a Windows PowerShell/.NET Framework assembly, so prefer
    // the system binary explicitly and keep the env override for deployments.
    const powershellPath =
      process.env.HXTEND_POWERSHELL_PATH ||
      (process.platform === "win32"
        ? "C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe"
        : "powershell.exe");
    await execFileAsync(
      powershellPath,
      [
        "-NoLogo",
        "-NoProfile",
        "-NonInteractive",
        "-ExecutionPolicy",
        "Bypass",
        "-Command",
        powerShellScript,
      ],
      { timeout: 15000, windowsHide: true, maxBuffer: 1024 * 1024 }
    );

    const buffer = await fs.promises.readFile(outputPath);
    return { buffer, filename };
  } finally {
    await fs.promises.unlink(outputPath).catch(() => {});
  }
}

export default async function handler(req, res) {
  if (req.method !== "POST") {
    res.setHeader("Allow", "POST");
    return res.status(405).json({ ok: false, error: "Method not allowed" });
  }

  const body = req.body && typeof req.body === "object" ? req.body : {};
  const question = String(body.question || body.pregunta || "").trim();
  const patientId = getPatientId(body);
  const protocolId = getProtocolId(body);
  const cedula = String(body.cedula || patientId).trim();
  const language = String(body.language || "es").trim();

  if (!question) {
    return res.status(400).json({ ok: false, error: "Question is required" });
  }
  if (!patientId || !cedula) {
    return res.status(400).json({ ok: false, error: "A patient is required" });
  }
  if (!protocolId) {
    return res.status(400).json({ ok: false, error: "The patient protocol is required" });
  }
  if (!AGENDA_APP_ID) {
    return res.status(500).json({
      ok: false,
      error: "Agenda API is not configured",
      detail: "Set HXTEND_AGENDA_APPID or AGENDA_APPID in .env.local.",
    });
  }

  let questionAudio = null;
  try {
    questionAudio = await createQuestionWav(question);
  } catch (error) {
    // Text fields remain in the request so deployments with no Windows voice
    // engine can use an upstream text-question contract.
    console.warn("Could not synthesize patient question WAV:", error?.message || error);
  }

  const form = new FormData();
  appendIfValue(form, "cedula", cedula);
  appendIfValue(form, "id_protocolo", protocolId);
  appendIfValue(form, "language", language);

  // The agenda service used by the supplied connection accepts multipart
  // form-data. Keep both names so Spanish and English contracts work with the
  // same dashboard.
  appendIfValue(form, "question", question);
  appendIfValue(form, "pregunta", question);
  if (questionAudio) {
    form.append(
      "audio",
      new Blob([questionAudio.buffer], { type: "audio/wav" }),
      questionAudio.filename
    );
  }

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);

  try {
    const upstream = await fetch(AGENDA_AUDIO_URL, {
      method: "POST",
      headers: {
        appid: AGENDA_APP_ID,
        Accept: "application/json",
      },
      body: form,
      cache: "no-store",
      signal: controller.signal,
    });
    const raw = await upstream.text();
    let responseData = raw;

    try {
      responseData = raw ? JSON.parse(raw) : null;
    } catch {
      // Keep a text response intact when the upstream service does not return JSON.
    }

    const answer = getAnswer(responseData);
    return res.status(upstream.ok ? 200 : 502).json({
      ok: upstream.ok,
      upstreamStatus: upstream.status,
      questionAudioGenerated: Boolean(questionAudio),
      question,
      patient: {
        id: patientId,
        name: String(body.patientName || "").trim(),
        protocolId,
      },
      answer,
      response: responseData,
    });
  } catch (error) {
    return res.status(502).json({
      ok: false,
      error: error?.name === "AbortError"
        ? "The agenda service timed out"
        : "Unable to reach the agenda service",
      detail: error?.message || "Unknown agenda service error",
    });
  } finally {
    clearTimeout(timeout);
  }
}
