const PATIENTS_URL =
  process.env.HXTEND_PATIENTS_URL ||
  "https://ieced.siaam.ec/sis_medico/public/bd/consultar/lista/paciente/procedimiento";
const APP_ID =
  process.env.HXTEND_PATIENTS_APPID ||
  "Bc2P+1RsKsV#D2hDgL5iPQ65q8%B!mVn=";

function protocolId(item) {
  return String(
    item?.hc_protocolo ??
      item?.id_hc_protocolo ??
      item?.id_protocolo ??
      ""
  ).trim();
}

function extractRows(payload) {
  if (Array.isArray(payload)) return payload;
  if (Array.isArray(payload?.data)) return payload.data;
  if (Array.isArray(payload?.results)) return payload.results;
  return [];
}

export default async function handler(req, res) {
  if (req.method !== "GET") {
    res.setHeader("Allow", "GET");
    return res.status(405).json({ ok: false, error: "Method not allowed" });
  }

  const requestedProtocol = String(req.query?.hc_protocolo || "").trim();
  const url = new URL(PATIENTS_URL);
  if (requestedProtocol) url.searchParams.set("hc_protocolo", requestedProtocol);

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), 12000);

  try {
    const response = await fetch(url.toString(), {
      method: "GET",
      headers: {
        appid: APP_ID,
        Accept: "application/json",
      },
      cache: "no-store",
      signal: controller.signal,
    });
    const raw = await response.text();
    let payload = null;

    try {
      payload = raw ? JSON.parse(raw) : null;
    } catch {
      payload = null;
    }

    if (!response.ok || !payload) {
      return res.status(response.ok ? 502 : response.status).json({
        ok: false,
        error: "The patient service returned an invalid response",
      });
    }

    let rows = extractRows(payload);
    if (requestedProtocol) {
      rows = rows.filter((item) => protocolId(item) === requestedProtocol);
    }

    res.setHeader("Cache-Control", "no-store, max-age=0");
    return res.status(200).json({
      ok: payload.success !== false,
      success: payload.success !== false,
      message: payload.message || "Patients loaded",
      data: rows,
      fetchedAt: new Date().toISOString(),
    });
  } catch (error) {
    const message = error?.name === "AbortError" ? "Patient service timed out" : error?.message;
    return res.status(502).json({
      ok: false,
      error: message || "Unable to reach the patient service",
    });
  } finally {
    clearTimeout(timeout);
  }
}
