import * as React from "react";
import Alert from "@mui/material/Alert";
import Box from "@mui/material/Box";
import Button from "@mui/material/Button";
import Chip from "@mui/material/Chip";
import CircularProgress from "@mui/material/CircularProgress";
import Divider from "@mui/material/Divider";
import List from "@mui/material/List";
import ListItemButton from "@mui/material/ListItemButton";
import Paper from "@mui/material/Paper";
import Refresh from "@mui/icons-material/Refresh";
import CameraAlt from "@mui/icons-material/CameraAlt";
import QuestionAnswer from "@mui/icons-material/QuestionAnswer";
import RecordVoiceOver from "@mui/icons-material/RecordVoiceOver";
import StopCircle from "@mui/icons-material/StopCircle";
import Videocam from "@mui/icons-material/Videocam";
import AccessTime from "@mui/icons-material/AccessTime";
import MeetingRoom from "@mui/icons-material/MeetingRoom";
import RadioButtonChecked from "@mui/icons-material/RadioButtonChecked";
import Search from "@mui/icons-material/Search";
import InputAdornment from "@mui/material/InputAdornment";
import Stack from "@mui/material/Stack";
import TextField from "@mui/material/TextField";
import Typography from "@mui/material/Typography";

function getProtocolId(patient) {
  return String(
    patient?.hc_protocolo ??
      patient?.id_hc_protocolo ??
      patient?.id_protocolo ??
      patient?.protocolo ??
      ""
  ).trim();
}

function getPatientName(patient) {
  const fullName = [patient?.nombres, patient?.apellidos]
    .map((value) => String(value || "").trim())
    .filter(Boolean)
    .join(" ");

  return fullName || patient?.nombre_completo || "Unnamed patient";
}

function getProcedureName(patient) {
  if (patient?.procedimientos) return String(patient.procedimientos).trim();

  return Array.isArray(patient?.procedimientos_detalle)
    ? patient.procedimientos_detalle
        .map((item) => String(item?.nombre_completo || "").trim())
        .filter(Boolean)
        .join(" + ")
    : "Procedure not specified";
}

const PATIENT_QUESTIONS = [
  "¿Qué paciente me toca hoy?",
  "¿Qué procedimientos tengo hoy?",
  "¿Qué le apliqué al paciente?",
  "¿Qué tiene el paciente?",
  "¿Qué edad tiene el paciente?",
  "Dime la historia clínica del paciente.",
  "¿Qué alergias tiene el paciente?",
  "¿Qué medicamentos usa el paciente?",
  "¿Qué antecedentes importantes tiene el paciente?",
  "¿Cuál es el plan o siguiente paso para el paciente?",
];

function PatientMeta({ icon, children }) {
  return (
    <Stack direction="row" spacing={0.45} alignItems="center">
      {React.cloneElement(icon, { sx: { fontSize: 15, color: "#64748b" } })}
      <Typography sx={{ color: "#64748b", fontWeight: 700, fontSize: "0.76rem" }}>
        {children}
      </Typography>
    </Stack>
  );
}

export function PatientsPanel({
  patients = [],
  selectedProtocol = "",
  onSelect,
  loading = false,
  error = "",
  onRefresh,
  commandState = {},
  onCommand,
  questionState = {},
  onQuestion,
  onStopAudio,
}) {
  const [searchTerm, setSearchTerm] = React.useState("");
  const selectedPatient = patients.find(
    (patient) => getProtocolId(patient) === String(selectedProtocol || "")
  );
  const commandAction = commandState.action || "";
  const hasSelection = Boolean(selectedPatient && getProtocolId(selectedPatient));
  const pendingCommands = Number(commandState.pendingCount || 0);
  const questionBusy =
    questionState.status === "sending" || questionState.audioStatus === "sending";
  const audioActive = ["sending", "sent", "playing", "queued"].includes(
    questionState.audioStatus
  );
  const normalizedSearch = searchTerm.trim().toLowerCase();
  const visiblePatients = React.useMemo(() => {
    if (!normalizedSearch) return patients;

    return patients.filter((patient) => {
      const searchableText = [
        getPatientName(patient),
        getProcedureName(patient),
        getProtocolId(patient),
        patient?.id_paciente,
        patient?.sala_procedimiento,
        patient?.hora_procedimiento,
      ]
        .map((value) => String(value || "").toLowerCase())
        .join(" ");

      return searchableText.includes(normalizedSearch);
    });
  }, [normalizedSearch, patients]);

  return (
    <Box
      sx={{
        borderRadius: "14px",
        border: "1px solid rgba(37,99,235,0.16)",
        background: "#f8fbff",
        p: { xs: 1.2, sm: 1.6 },
      }}
    >
      <Stack spacing={1.6}>
        <Stack
          direction={{ xs: "column", sm: "row" }}
          justifyContent="space-between"
          alignItems={{ xs: "stretch", sm: "center" }}
          spacing={1}
        >
          <Box>
            <Typography sx={{ color: "#0f172a", fontWeight: 950, fontSize: "1.15rem" }}>
              Patients
            </Typography>
            <Typography sx={{ color: "#64748b", fontWeight: 650, fontSize: "0.82rem" }}>
              Today&apos;s procedures. Select one patient to control the connected capture system.
            </Typography>
          </Box>
          <Button
            variant="outlined"
            startIcon={loading ? <CircularProgress size={16} /> : <Refresh />}
            onClick={onRefresh}
            disabled={loading}
            sx={{
              alignSelf: { xs: "stretch", sm: "center" },
              borderRadius: "10px",
              textTransform: "none",
              fontWeight: 850,
              borderColor: "rgba(37,99,235,0.30)",
              color: "#2563eb",
            }}
          >
            {loading ? "Loading..." : "Refresh"}
          </Button>
        </Stack>

        {error ? <Alert severity="error">{error}</Alert> : null}

        {patients.length > 0 ? (
          <TextField
            fullWidth
            value={searchTerm}
            onChange={(event) => setSearchTerm(event.target.value)}
            placeholder="Search by patient, procedure, protocol or room"
            aria-label="Search patients"
            size="small"
            InputProps={{
              startAdornment: (
                <InputAdornment position="start">
                  <Search sx={{ color: "#64748b", fontSize: 20 }} />
                </InputAdornment>
              ),
            }}
            sx={{
              "& .MuiOutlinedInput-root": {
                borderRadius: "10px",
                background: "#ffffff",
              },
            }}
          />
        ) : null}

        {loading && patients.length === 0 ? (
          <Box sx={{ py: 6, display: "grid", placeItems: "center" }}>
            <CircularProgress size={30} />
          </Box>
        ) : patients.length === 0 ? (
          <Box
            sx={{
              py: 6,
              px: 2,
              textAlign: "center",
              borderRadius: "12px",
              border: "1px dashed #cbd5e1",
              background: "#ffffff",
            }}
          >
            <Typography sx={{ color: "#334155", fontWeight: 850 }}>
              No procedures found for today
            </Typography>
            <Typography sx={{ color: "#64748b", mt: 0.5, fontSize: "0.82rem" }}>
              Refresh the list when the procedure schedule changes.
            </Typography>
          </Box>
        ) : visiblePatients.length === 0 ? (
          <Box
            sx={{
              py: 4,
              px: 2,
              textAlign: "center",
              borderRadius: "12px",
              border: "1px dashed #cbd5e1",
              background: "#ffffff",
            }}
          >
            <Typography sx={{ color: "#334155", fontWeight: 850 }}>
              No matching patients
            </Typography>
            <Typography sx={{ color: "#64748b", mt: 0.5, fontSize: "0.82rem" }}>
              Try another name, procedure, protocol or room.
            </Typography>
          </Box>
        ) : (
          <List
            disablePadding
            sx={{
              display: "grid",
              gap: 0.8,
              maxHeight: 430,
              overflowY: "auto",
              pr: 0.4,
            }}
          >
            {visiblePatients.map((patient) => {
              const protocolId = getProtocolId(patient);
              const selected = protocolId === String(selectedProtocol || "");
              return (
                <ListItemButton
                  key={protocolId || `${patient?.id_agenda}-${patient?.id_paciente}`}
                  selected={selected}
                  onClick={() => onSelect?.(protocolId)}
                  sx={{
                    alignItems: "stretch",
                    borderRadius: "11px",
                    border: selected ? "1px solid #60a5fa" : "1px solid #e2e8f0",
                    background: selected ? "#eff6ff" : "#ffffff",
                    px: { xs: 1.1, sm: 1.35 },
                    py: 1.05,
                    "&.Mui-selected": { background: "#eff6ff" },
                    "&.Mui-selected:hover": { background: "#dbeafe" },
                    "&:hover": { background: selected ? "#dbeafe" : "#f8fafc" },
                  }}
                >
                  <Stack spacing={0.55} sx={{ width: "100%", minWidth: 0 }}>
                    <Stack
                      direction={{ xs: "column", sm: "row" }}
                      justifyContent="space-between"
                      alignItems={{ xs: "flex-start", sm: "center" }}
                      spacing={0.8}
                    >
                      <Typography
                        sx={{
                          color: "#0f172a",
                          fontWeight: 950,
                          fontSize: "0.96rem",
                          lineHeight: 1.2,
                        }}
                      >
                        {getPatientName(patient)}
                      </Typography>
                      <Chip
                        size="small"
                        label={`HC ${protocolId || "-"}`}
                        sx={{
                          height: 22,
                          color: selected ? "#1d4ed8" : "#475569",
                          background: selected ? "#dbeafe" : "#f1f5f9",
                          fontWeight: 850,
                          fontSize: "0.68rem",
                        }}
                      />
                    </Stack>
                    <Typography
                      sx={{
                        color: "#1d4ed8",
                        fontWeight: 800,
                        fontSize: "0.8rem",
                        whiteSpace: "nowrap",
                        overflow: "hidden",
                        textOverflow: "ellipsis",
                      }}
                    >
                      {getProcedureName(patient)}
                    </Typography>
                    <Stack direction="row" spacing={1.2} flexWrap="wrap" useFlexGap>
                      <PatientMeta icon={<AccessTime />}>
                        {patient?.hora_procedimiento || "Time not set"}
                      </PatientMeta>
                      <PatientMeta icon={<MeetingRoom />}>
                        {patient?.sala_procedimiento || "Room not set"}
                      </PatientMeta>
                      <Typography sx={{ color: "#94a3b8", fontWeight: 700, fontSize: "0.74rem" }}>
                        {patient?.id_paciente ? `ID ${patient.id_paciente}` : ""}
                      </Typography>
                    </Stack>
                  </Stack>
                </ListItemButton>
              );
            })}
          </List>
        )}

        <Divider />

        <Box
          sx={{
            borderRadius: "12px",
            border: "1px solid #dbe5ee",
            background: "#ffffff",
            p: { xs: 1.1, sm: 1.35 },
          }}
        >
          <Stack spacing={1.1}>
            <Stack direction="row" alignItems="center" justifyContent="space-between" spacing={1}>
              <Box sx={{ minWidth: 0 }}>
                <Typography sx={{ color: "#0f172a", fontWeight: 900, fontSize: "0.88rem" }}>
                  Capture controls
                </Typography>
                <Typography
                  sx={{
                    color: "#64748b",
                    fontSize: "0.76rem",
                    fontWeight: 650,
                    overflow: "hidden",
                    textOverflow: "ellipsis",
                    whiteSpace: "nowrap",
                  }}
                >
                  {hasSelection
                    ? `${getPatientName(selectedPatient)} • HC ${getProtocolId(selectedPatient)}`
                    : "Select a patient first"}
                </Typography>
              </Box>
              <RadioButtonChecked
                sx={{ color: hasSelection ? "#16a34a" : "#cbd5e1", fontSize: 20, flexShrink: 0 }}
              />
            </Stack>

            <Stack direction={{ xs: "column", sm: "row" }} spacing={0.9}>
              <Button
                fullWidth
                variant="contained"
                startIcon={<CameraAlt />}
                onClick={() => onCommand?.("tomar_foto")}
                disabled={!hasSelection}
                sx={{
                  minHeight: 44,
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 900,
                  background: "#2563eb",
                  "&:hover": { background: "#1d4ed8" },
                }}
              >
                {commandAction === "tomar_foto" && pendingCommands > 0
                  ? `Take photo (${pendingCommands})`
                  : "Take photo"}
              </Button>
              <Button
                fullWidth
                variant="contained"
                startIcon={<Videocam />}
                onClick={() => onCommand?.("tomar_video")}
                disabled={!hasSelection}
                sx={{
                  minHeight: 44,
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 900,
                  background: "#0f766e",
                  "&:hover": { background: "#115e59" },
                }}
              >
                {commandAction === "tomar_video" && pendingCommands > 0
                  ? `Start video (${pendingCommands})`
                  : "Start video"}
              </Button>
              <Button
                fullWidth
                variant="outlined"
                startIcon={<StopCircle />}
                onClick={() => onCommand?.("parar_video")}
                disabled={!hasSelection}
                sx={{
                  minHeight: 44,
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 900,
                  color: "#b91c1c",
                  borderColor: "rgba(185,28,28,0.30)",
                  "&:hover": { borderColor: "#b91c1c", background: "#fef2f2" },
                }}
              >
                {commandAction === "parar_video" && pendingCommands > 0
                  ? `Stop video (${pendingCommands})`
                  : "Stop video"}
              </Button>
            </Stack>

            {pendingCommands > 0 ? (
              <Typography sx={{ color: "#2563eb", fontSize: "0.74rem", fontWeight: 800 }}>
                {pendingCommands} command{pendingCommands === 1 ? "" : "s"} in progress
              </Typography>
            ) : null}

            {commandState.message ? (
              <Alert severity={commandState.status === "error" ? "error" : "success"}>
                {commandState.message}
              </Alert>
            ) : null}
          </Stack>
        </Box>

        <Divider />

        <Box
          sx={{
            borderRadius: "12px",
            border: "1px solid #dbe5ee",
            background: "#ffffff",
            p: { xs: 1.1, sm: 1.35 },
          }}
        >
          <Stack spacing={1.15}>
            <Stack
              direction={{ xs: "column", sm: "row" }}
              alignItems={{ xs: "flex-start", sm: "center" }}
              justifyContent="space-between"
              spacing={1}
            >
              <Box>
                <Typography sx={{ color: "#0f172a", fontWeight: 900, fontSize: "0.88rem" }}>
                  Asistente del paciente
                </Typography>
                <Typography sx={{ color: "#64748b", fontSize: "0.76rem", fontWeight: 650 }}>
                  Selecciona una pregunta. La respuesta también se enviará a las gafas.
                </Typography>
              </Box>
              <Chip
                size="small"
                icon={<RecordVoiceOver sx={{ fontSize: 16 }} />}
                label={
                    questionState.audioStatus === "sent"
                    ? "Audio en gafas"
                    : questionState.audioStatus === "queued"
                    ? "Runtime en cola"
                    : questionState.audioStatus === "stopped"
                    ? "Audio detenido"
                    : questionState.audioStatus === "error"
                    ? "Audio no enviado"
                    : "Solo en gafas"
                }
                sx={{
                  color: questionState.audioStatus === "error" ? "#b91c1c" : "#1d4ed8",
                  background: questionState.audioStatus === "error" ? "#fef2f2" : "#eff6ff",
                  fontWeight: 850,
                }}
              />
            </Stack>

            <Stack
              direction={{ xs: "column", sm: "row" }}
              spacing={0.9}
              sx={{ flexWrap: { sm: "wrap" }, rowGap: { sm: 0.9 } }}
            >
              {PATIENT_QUESTIONS.map((question) => (
                <Button
                  key={question}
                  variant="outlined"
                  startIcon={<QuestionAnswer />}
                  onClick={() => onQuestion?.(question)}
                  disabled={!hasSelection || questionBusy}
                  sx={{
                    minHeight: 42,
                    flex: { sm: "1 1 calc(50% - 8px)" },
                    justifyContent: "flex-start",
                    borderRadius: "10px",
                    borderColor: "#bfdbfe",
                    color: "#1e40af",
                    textTransform: "none",
                    fontWeight: 800,
                    textAlign: "left",
                    background: "#f8fbff",
                    "&:hover": { borderColor: "#2563eb", background: "#eff6ff" },
                  }}
                >
                  {question}
                </Button>
              ))}
            </Stack>

            <Stack direction="row" spacing={0.9}>
              <Button
                fullWidth
                variant="outlined"
                startIcon={<StopCircle />}
                onClick={onStopAudio}
                disabled={!audioActive}
                sx={{
                  minHeight: 44,
                  borderRadius: "10px",
                  textTransform: "none",
                  fontWeight: 900,
                  color: "#b91c1c",
                  borderColor: "rgba(185,28,28,0.30)",
                  "&:hover": { borderColor: "#b91c1c", background: "#fef2f2" },
                }}
              >
                Detener audio
              </Button>
            </Stack>

            {questionState.status === "sending" ? (
              <Alert severity="info" icon={<CircularProgress size={18} />}>
                {questionState.answer
                  ? "Enviando la respuesta a las gafas…"
                  : `Consultando al servicio para ${questionState.patientName || "el paciente"}…`}
              </Alert>
            ) : null}

            {questionState.error ? <Alert severity="error">{questionState.error}</Alert> : null}

            {questionState.audioStatus === "queued" ? (
              <Alert severity="info" icon={<RecordVoiceOver sx={{ fontSize: 18 }} />}>
                Respuesta lista para la escena runtime. El dashboard no reproduce audio.
              </Alert>
            ) : null}

            {questionState.answer ? (
              <Paper
                elevation={0}
                sx={{
                  borderRadius: "11px",
                  border: "1px solid #bfdbfe",
                  background: "#eff6ff",
                  p: 1.3,
                }}
              >
                <Stack direction="row" alignItems="flex-start" spacing={1}>
                  <Box sx={{ flex: 1, minWidth: 0 }}>
                    <Typography sx={{ color: "#1d4ed8", fontSize: "0.7rem", fontWeight: 900 }}>
                      RESPUESTA
                    </Typography>
                    <Typography sx={{ color: "#1e3a8a", mt: 0.35, fontSize: "0.88rem", lineHeight: 1.5 }}>
                      {questionState.answer}
                    </Typography>
                    {questionState.audioStatus === "error" ? (
                      <Typography sx={{ color: "#b91c1c", mt: 0.55, fontSize: "0.74rem" }}>
                        La respuesta está visible, pero el runtime no recibió el audio.
                      </Typography>
                    ) : null}
                  </Box>
                </Stack>
              </Paper>
            ) : null}

            {!hasSelection ? (
              <Typography sx={{ color: "#64748b", fontSize: "0.74rem", fontWeight: 700 }}>
                Selecciona un paciente para habilitar las preguntas.
              </Typography>
            ) : null}
          </Stack>
        </Box>
      </Stack>
    </Box>
  );
}

export default PatientsPanel;
