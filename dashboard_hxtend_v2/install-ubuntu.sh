#!/usr/bin/env bash
set -Eeuo pipefail
IFS=$'\n\t'

readonly APP_DIR="/opt/hxtend-dashboard"
readonly NODE_ROOT="/opt/hxtend/node"
readonly NODE_LINK="${NODE_ROOT}/current"
readonly MEDIA_DIR="${APP_DIR}/runtime/mediamtx"
readonly MEDIA_VERSION="v1.20.1"
readonly SERVICE_USER="hxtend"
readonly ENV_FILE="/etc/default/hxtend-dashboard"
readonly MEDIA_CONFIG="/etc/hxtend/mediamtx.yml"
readonly SYSTEMD_DIR="/etc/systemd/system"

log() { printf '\n[HXTEND] %s\n' "$*"; }
warn() { printf '\n[HXTEND] AVISO: %s\n' "$*" >&2; }
die() { printf '\n[HXTEND] ERROR: %s\n' "$*" >&2; exit 1; }

detect_lan_ip() {
  local address=""
  address="$(ip -4 route get 1.1.1.1 2>/dev/null | awk '{for (i=1; i<=NF; i++) if ($i == "src") {print $(i+1); exit}}' || true)"
  if [[ -z "$address" ]]; then
    address="$(ip -o -4 addr show up scope global 2>/dev/null | awk '$2 !~ /^(docker|br-|virbr|veth|zt|wg)/ {split($4, a, "/"); if (a[1] !~ /^169\.254\./) {print a[1]; exit}}' || true)"
  fi
  printf '%s' "$address"
}

[[ "$(id -u)" -eq 0 ]] || die "Ejecuta este archivo así: sudo bash install-ubuntu.sh"
[[ -r /etc/os-release ]] || die "No se pudo identificar el sistema operativo."
# shellcheck disable=SC1091
. /etc/os-release
[[ "${ID:-}" == "ubuntu" && "${VERSION_ID:-}" == "24.04" ]] || \
  die "Este instalador requiere Ubuntu 24.04 LTS (incluye 24.04.2). Sistema detectado: ${PRETTY_NAME:-desconocido}."
[[ "$(dpkg --print-architecture)" == "amd64" ]] || \
  die "Este instalador está preparado para Ubuntu amd64, como el equipo Intel indicado."

SOURCE_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
for required_file in package.json package-lock.json next.config.js realtime-server/server.js scripts/start-rtsp-publishers.js data/monitor-layout.json; do
  [[ -f "${SOURCE_DIR}/${required_file}" ]] || \
    die "Falta ${required_file}. Copia el instalador dentro de la carpeta completa del dashboard."
done

DASHBOARD_IP="${1:-$(detect_lan_ip)}"
[[ -n "$DASHBOARD_IP" ]] || die "No pude detectar la IP de red. Usa: sudo bash install-ubuntu.sh IP_DEL_DASHBOARD [IP_DE_LAS_CAMARAS]"
python3 - "$DASHBOARD_IP" <<'PY' || die "La IP del dashboard debe ser una dirección IPv4 válida."
import ipaddress, sys
try:
    ipaddress.IPv4Address(sys.argv[1])
except ipaddress.AddressValueError:
    raise SystemExit(1)
PY

# The current dashboard data and launchers use this host for the two HTTP feeds.
CAMERA_STREAM_HOST="${2:-192.168.8.237}"
[[ "$CAMERA_STREAM_HOST" =~ ^[A-Za-z0-9.-]{1,253}$ ]] || \
  die "IP/nombre de host inválido para las cámaras: ${CAMERA_STREAM_HOST}"

log "Instalando dependencias de Ubuntu 24.04..."
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y --no-install-recommends ca-certificates curl ffmpeg gzip pciutils python3 rsync tar xz-utils

GPU_REBOOT_REQUIRED=0
if lspci -nn 2>/dev/null | grep -qi '10de:'; then
  if ! command -v nvidia-smi >/dev/null 2>&1; then
    log "Detecté NVIDIA y voy a instalar el controlador recomendado por Ubuntu."
    apt-get install -y --no-install-recommends ubuntu-drivers-common
    if ubuntu-drivers install; then
      GPU_REBOOT_REQUIRED=1
    else
      warn "Ubuntu no pudo terminar la instalación automática del controlador NVIDIA. El dashboard seguirá con FFmpeg por CPU hasta que haya un controlador operativo."
    fi
  else
    log "Controlador NVIDIA detectado: $(nvidia-smi --query-gpu=name --format=csv,noheader 2>/dev/null | head -n 1 || true)"
  fi
else
  warn "No apareció una GPU NVIDIA en PCI. Las funciones seguirán disponibles con codificación por CPU."
fi

if ! getent group video >/dev/null 2>&1; then
  groupadd --system video
fi
if ! getent group "$SERVICE_USER" >/dev/null 2>&1; then
  groupadd --system "$SERVICE_USER"
fi
if ! id "$SERVICE_USER" >/dev/null 2>&1; then
  useradd --system --gid "$SERVICE_USER" --create-home --home-dir /var/lib/hxtend --shell /usr/sbin/nologin "$SERVICE_USER"
fi
usermod -aG video "$SERVICE_USER"
install -d -o "$SERVICE_USER" -g "$SERVICE_USER" -m 0750 /var/lib/hxtend

log "Instalando Node.js 22 LTS oficial y verificando su checksum..."
NODE_VERSION="$(curl -fsSL https://nodejs.org/dist/index.json | python3 -c 'import json,sys; rows=json.load(sys.stdin); print(next((r["version"] for r in rows if r.get("version", "").startswith("v22.")), ""))')"
[[ "$NODE_VERSION" =~ ^v22\.[0-9]+\.[0-9]+$ ]] || die "No pude obtener una versión estable de Node.js 22 desde nodejs.org."
NODE_FILE="node-${NODE_VERSION}-linux-x64.tar.xz"
NODE_RELEASE_URL="https://nodejs.org/dist/${NODE_VERSION}"
TEMP_DIR="$(mktemp -d /tmp/hxtend-install.XXXXXX)"
cleanup() { rm -rf -- "$TEMP_DIR"; }
trap cleanup EXIT
curl -fL --retry 3 --retry-delay 2 -o "${TEMP_DIR}/${NODE_FILE}" "${NODE_RELEASE_URL}/${NODE_FILE}"
curl -fL --retry 3 --retry-delay 2 -o "${TEMP_DIR}/SHASUMS256.txt" "${NODE_RELEASE_URL}/SHASUMS256.txt"
awk -v file="$NODE_FILE" '$2 == file {print $1 "  " $2}' "${TEMP_DIR}/SHASUMS256.txt" > "${TEMP_DIR}/node.sha256"
[[ -s "${TEMP_DIR}/node.sha256" ]] || die "El checksum oficial de ${NODE_FILE} no aparece en SHASUMS256.txt."
(cd "$TEMP_DIR" && sha256sum --check --status node.sha256) || die "No coincide el checksum de Node.js."

install -d -m 0755 "$NODE_ROOT"
NODE_INSTALL_DIR="${NODE_ROOT}/${NODE_VERSION}"
if [[ ! -x "${NODE_INSTALL_DIR}/bin/node" ]]; then
  NODE_STAGE="$(mktemp -d "${NODE_ROOT}/.node-stage.XXXXXX")"
  tar -xJf "${TEMP_DIR}/${NODE_FILE}" --strip-components=1 -C "$NODE_STAGE"
  mv -- "$NODE_STAGE" "$NODE_INSTALL_DIR"
fi
chmod -R a+rX "$NODE_INSTALL_DIR"
ln -sfn "$NODE_INSTALL_DIR" "$NODE_LINK"

log "Preparando el código en ${APP_DIR}..."
install -d -m 0755 "$APP_DIR"
rsync -a \
  --exclude='node_modules/' \
  --exclude='.next*/' \
  --exclude='.env.local' \
  --exclude='.env.production' \
  --exclude='data/' \
  --exclude='runtime/' \
  "$SOURCE_DIR/" "$APP_DIR/"
if [[ ! -d "${APP_DIR}/data" ]]; then
  install -d -m 0750 "${APP_DIR}/data"
  cp -a "${SOURCE_DIR}/data/." "${APP_DIR}/data/"
fi
if [[ ! -f "${APP_DIR}/.env.local" ]]; then
  if [[ -f "${SOURCE_DIR}/.env.local" ]]; then
    cp -p "${SOURCE_DIR}/.env.local" "${APP_DIR}/.env.local"
  else
    install -m 0600 /dev/null "${APP_DIR}/.env.local"
    warn "No vino .env.local en el paquete. Las integraciones que usan claves privadas deben configurarse en ${APP_DIR}/.env.local y luego reconstruir con: sudo bash ${APP_DIR}/install-ubuntu.sh ${DASHBOARD_IP} ${CAMERA_STREAM_HOST}"
  fi
fi

if [[ ! -f "$ENV_FILE" ]]; then
  install -d -m 0755 "$(dirname "$ENV_FILE")"
  cat > "$ENV_FILE" <<EOF
HOST=0.0.0.0
PORT=3000
HXTEND_REALTIME_PORT=18000
NEXT_PUBLIC_HXTEND_REALTIME_PORT=18000
HXTEND_DASHBOARD_HOST=${DASHBOARD_IP}
NEXT_PUBLIC_HXTEND_DASHBOARD_HOST=${DASHBOARD_IP}
HXTEND_SERVER_HOST=${DASHBOARD_IP}
HXTEND_CAMERA_STREAM_HOST=${CAMERA_STREAM_HOST}
HXTEND_STREAM_HOST=${CAMERA_STREAM_HOST}
NEXT_PUBLIC_HXTEND_CAMERA_STREAM_HOST=${CAMERA_STREAM_HOST}
NEXT_PUBLIC_HXTEND_STREAM_HOST=${CAMERA_STREAM_HOST}
NEXT_PUBLIC_DASHBOARD_PROTOCOL=http
HTTPS=0
NEXT_DIST_DIR=.next-dev
HXTEND_FFMPEG_PATH=/usr/bin/ffmpeg
HXTEND_RTSP_MAX_MONITORS=10
HXTEND_RTSP_RELAY_WIDTH=854
HXTEND_RTSP_RELAY_FPS=24
HXTEND_RTSP_RELAY_BITRATE=1.5M
HXTEND_RTSP_EXTRA_WIDTH=640
HXTEND_RTSP_EXTRA_FPS=20
HXTEND_RTSP_EXTRA_BITRATE=900k
HXTEND_HTTP_RTSP_WIDTH=960
HXTEND_HTTP_RTSP_FPS=25
HXTEND_HTTP_RTSP_BITRATE=1.5M
HXTEND_RTSP_OUTPUT_FORMAT=mp4
HXTEND_RTSP_HWACCEL=cuda
HXTEND_RTSP_GPU=0
HXTEND_RTSP_SERVER_HOST=${DASHBOARD_IP}
HXTEND_RTSP_SERVER_PORT=8554
HXTEND_RTSP_PUBLISH_TRANSPORT=tcp
HXTEND_RTSP_RELAY_WIDTH=854
HXTEND_RTSP_RELAY_FPS=24
HXTEND_RTSP_RELAY_BITRATE=2M
HXTEND_HTTP_RTSP_WIDTH=960
HXTEND_HTTP_RTSP_FPS=25
HXTEND_HTTP_RTSP_BITRATE=2M
NEXT_TELEMETRY_DISABLED=1
EOF
  chmod 0644 "$ENV_FILE"
else
  log "Conservo ${ENV_FILE}; se respetan los valores configurados previamente."
fi

# The Ubuntu Hxtend LCD service already owns port 8000 on some installations.
# Move this dashboard's realtime API to a separate port while keeping the
# existing Hxtend service and its monitor feeds untouched.
set_env_value() {
  local key="$1"
  local value="$2"
  if grep -q "^${key}=" "$ENV_FILE"; then
    sed -i "s|^${key}=.*|${key}=${value}|" "$ENV_FILE"
  else
    printf '%s=%s\n' "$key" "$value" >> "$ENV_FILE"
  fi
}
set_env_value HXTEND_REALTIME_PORT 18000
set_env_value NEXT_PUBLIC_HXTEND_REALTIME_PORT 18000
set_env_value HXTEND_CAMERA_STREAM_HOST "$CAMERA_STREAM_HOST"
set_env_value HXTEND_STREAM_HOST "$CAMERA_STREAM_HOST"
set_env_value NEXT_PUBLIC_HXTEND_CAMERA_STREAM_HOST "$CAMERA_STREAM_HOST"
set_env_value NEXT_PUBLIC_HXTEND_STREAM_HOST "$CAMERA_STREAM_HOST"

# Migrate the default monitor feed URLs in deployed data without touching
# custom URLs or RTSP camera sources.
python3 - "$CAMERA_STREAM_HOST" "${APP_DIR}/data/monitor-layout.json" "${APP_DIR}/data/user-dashboard-config.json" <<'PY'
from pathlib import Path
import sys

stream_host = sys.argv[1]
replacements = {
    "http://192.168.8.221:8001/feed": f"http://{stream_host}:8001/feed",
    "http://192.168.8.221:8002/feed": f"http://{stream_host}:8002/feed",
}
for filename in sys.argv[2:]:
    path = Path(filename)
    if not path.is_file():
        continue
    content = path.read_text(encoding="utf-8")
    updated = content
    for old, new in replacements.items():
        updated = updated.replace(old, new)
    if updated != content:
        path.write_text(updated, encoding="utf-8")
PY

install -d -m 0755 /etc/hxtend
if [[ ! -f "$MEDIA_CONFIG" ]]; then
  cat > "$MEDIA_CONFIG" <<'YAML'
# Hxtend's low-latency RTSP fan-out for the XREAL Android client.
# FFmpeg publishes H.264/NVENC streams to these paths and MediaMTX forwards
# the RTP packets to each viewer. UDP is preferred; RTSP/TCP remains enabled
# as the automatic fallback for networks that block RTP/UDP.
logLevel: warn

rtsp: true
rtspTransports: [udp, tcp]
rtspEncryption: "no"
rtspAddress: :8554
# Keep the RTP pair away from the dashboard's realtime server on port 8000.
rtpAddress: :10000
rtcpAddress: :10001

rtmp: false
hls: false
webrtc: true
webrtcAddress: :8889
webrtcEncryption: false
webrtcAllowOrigins: ["*"]
webrtcLocalUDPAddress: :8189
webrtcLocalTCPAddress: :8189
# Discover the current LAN address so DHCP changes do not leave a stale IP.
webrtcIPsFromInterfaces: true
webrtcAdditionalHosts: []
srt: false

paths:
  all_others:
YAML
  chmod 0644 "$MEDIA_CONFIG"
fi
install -d -m 0755 "$MEDIA_DIR"

log "Descargando MediaMTX ${MEDIA_VERSION} para Linux amd64 y verificando su checksum..."
MEDIA_FILE="mediamtx_${MEDIA_VERSION}_linux_amd64.tar.gz"
MEDIA_RELEASE_URL="https://github.com/bluenviron/mediamtx/releases/download/${MEDIA_VERSION}"
curl -fL --retry 3 --retry-delay 2 -o "${TEMP_DIR}/${MEDIA_FILE}" "${MEDIA_RELEASE_URL}/${MEDIA_FILE}"
curl -fL --retry 3 --retry-delay 2 -o "${TEMP_DIR}/mediamtx-checksums.sha256" "${MEDIA_RELEASE_URL}/checksums.sha256"
# MediaMTX publishes sha256sum binary-mode entries as "HASH *filename".
# Strip the leading marker before matching, then write a check-file line that
# sha256sum --check accepts without changing the official digest.
awk -v file="$MEDIA_FILE" '{name=$2; sub(/^\*/, "", name); if (name == file) print $1 "  " name}' "${TEMP_DIR}/mediamtx-checksums.sha256" > "${TEMP_DIR}/mediamtx.sha256"
[[ -s "${TEMP_DIR}/mediamtx.sha256" ]] || die "El checksum oficial de ${MEDIA_FILE} no aparece en checksums.sha256."
(cd "$TEMP_DIR" && sha256sum --check --status mediamtx.sha256) || die "No coincide el checksum de MediaMTX."
tar -xzf "${TEMP_DIR}/${MEDIA_FILE}" -C "$TEMP_DIR" mediamtx
install -m 0755 "${TEMP_DIR}/mediamtx" "${MEDIA_DIR}/mediamtx"
if [[ -f "${TEMP_DIR}/LICENSE" ]]; then
  install -m 0644 "${TEMP_DIR}/LICENSE" "${MEDIA_DIR}/LICENSE"
fi

log "Instalando unidades persistentes de systemd..."
for unit in hxtend-mediamtx hxtend-publishers hxtend-realtime hxtend-peer hxtend-dashboard; do
  systemctl stop "${unit}.service" 2>/dev/null || true
done

cat > "${SYSTEMD_DIR}/hxtend-mediamtx.service" <<EOF
[Unit]
Description=Hxtend MediaMTX RTSP and WebRTC server
Wants=network-online.target
After=network-online.target

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
SupplementaryGroups=video
WorkingDirectory=${MEDIA_DIR}
ExecStart=${MEDIA_DIR}/mediamtx ${MEDIA_CONFIG}
Restart=always
RestartSec=3
NoNewPrivileges=true
PrivateTmp=true
ProtectHome=true
ProtectSystem=strict
ReadOnlyPaths=${MEDIA_CONFIG}

[Install]
WantedBy=multi-user.target
EOF

cat > "${SYSTEMD_DIR}/hxtend-publishers.service" <<EOF
[Unit]
Description=Hxtend FFmpeg camera stream publishers
Wants=network-online.target
After=network-online.target hxtend-mediamtx.service hxtend-realtime.service

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
SupplementaryGroups=video
WorkingDirectory=${APP_DIR}
EnvironmentFile=${ENV_FILE}
Environment=PATH=${NODE_LINK}/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
ExecStart=${NODE_LINK}/bin/node ${APP_DIR}/scripts/start-rtsp-publishers.js
Restart=always
RestartSec=3
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

cat > "${SYSTEMD_DIR}/hxtend-realtime.service" <<EOF
[Unit]
Description=Hxtend realtime Socket.IO server
Wants=network-online.target
After=network-online.target

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
WorkingDirectory=${APP_DIR}
EnvironmentFile=${ENV_FILE}
Environment=NODE_ENV=production
Environment=PATH=${NODE_LINK}/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
ExecStart=${NODE_LINK}/bin/node ${APP_DIR}/realtime-server/server.js
Restart=always
RestartSec=3
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

cat > "${SYSTEMD_DIR}/hxtend-peer.service" <<EOF
[Unit]
Description=Hxtend PeerJS signaling server
Wants=network-online.target
After=network-online.target

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
WorkingDirectory=${APP_DIR}
EnvironmentFile=${ENV_FILE}
Environment=NODE_ENV=production
Environment=PATH=${NODE_LINK}/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
ExecStart=${NODE_LINK}/bin/node ${APP_DIR}/node_modules/peer/dist/bin/peerjs.js --port 9001 --key peerjs --path /
Restart=always
RestartSec=3
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

cat > "${SYSTEMD_DIR}/hxtend-dashboard.service" <<EOF
[Unit]
Description=Hxtend Next.js dashboard
Wants=network-online.target
After=network-online.target hxtend-realtime.service hxtend-peer.service hxtend-mediamtx.service hxtend-publishers.service

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
WorkingDirectory=${APP_DIR}
EnvironmentFile=${ENV_FILE}
Environment=NODE_ENV=production
Environment=PATH=${NODE_LINK}/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin
ExecStart=${NODE_LINK}/bin/node ${APP_DIR}/node_modules/next/dist/bin/next start -H 0.0.0.0 -p 3000
Restart=always
RestartSec=3
TimeoutStartSec=120
NoNewPrivileges=true
PrivateTmp=true

[Install]
WantedBy=multi-user.target
EOF

chown -R "${SERVICE_USER}:${SERVICE_USER}" "$APP_DIR" /var/lib/hxtend
chmod 0600 "${APP_DIR}/.env.local"

log "Instalando dependencias Node bloqueadas por package-lock.json..."
runuser -u "$SERVICE_USER" -- env PATH="${NODE_LINK}/bin:/usr/bin:/bin" sh -c 'cd "$1" && npm ci --omit=dev' sh "$APP_DIR"

log "Compilando el dashboard para producción..."
runuser -u "$SERVICE_USER" -- env PATH="${NODE_LINK}/bin:/usr/bin:/bin" NODE_ENV=production sh -c 'set -a; . "$1"; set +a; export NODE_ENV=production; cd "$2"; npm run build' sh "$ENV_FILE" "$APP_DIR"

if [[ -f /etc/ufw/ufw.conf ]] && grep -q '^ENABLED=yes' /etc/ufw/ufw.conf && command -v ufw >/dev/null 2>&1; then
  log "UFW está activo; abriendo los puertos LAN usados por el dashboard y sus streams..."
  ufw allow 3000/tcp comment 'Hxtend dashboard'
  ufw allow 8000/tcp comment 'Hxtend LCD stream service'
  ufw allow 8001/tcp comment 'Hxtend monitor 1 feed'
  ufw allow 8002/tcp comment 'Hxtend monitor 2 feed'
  ufw allow 18000/tcp comment 'Hxtend dashboard realtime'
  ufw allow 9001/tcp comment 'Hxtend PeerJS'
  ufw allow 8554/tcp comment 'Hxtend RTSP'
  ufw allow 8554/udp comment 'Hxtend RTSP'
  ufw allow 8889/tcp comment 'Hxtend WebRTC signaling'
  ufw allow 8189/tcp comment 'Hxtend WebRTC media'
  ufw allow 8189/udp comment 'Hxtend WebRTC media'
  ufw allow 10000:10001/udp comment 'Hxtend RTSP media'
fi

systemctl daemon-reload
systemctl enable --now hxtend-mediamtx.service hxtend-realtime.service hxtend-peer.service hxtend-publishers.service hxtend-dashboard.service

log "Instalación terminada."
printf 'Dashboard:       http://%s:3000/dashboard\n' "$DASHBOARD_IP"
printf 'Visor XREAL:     http://%s:3000/HxtendViewer\n' "$DASHBOARD_IP"
printf 'Realtime API:    http://%s:18000\n' "$DASHBOARD_IP"
printf 'RTSP:            rtsp://%s:8554/monitor-1 .. monitor-10\n' "$DASHBOARD_IP"
printf 'Configuración:   %s\n' "$ENV_FILE"
printf 'Logs:            sudo journalctl -u hxtend-dashboard -f\n'
printf 'Servicios:       sudo systemctl status hxtend-dashboard hxtend-realtime hxtend-peer hxtend-mediamtx hxtend-publishers\n'
if [[ "$GPU_REBOOT_REQUIRED" -eq 1 ]]; then
  warn "Ubuntu instaló un controlador NVIDIA. Reinicia el equipo para activar NVENC; los servicios ya quedaron habilitados para arrancar solos."
elif command -v nvidia-smi >/dev/null 2>&1; then
  FFMPEG_ENCODERS="$(ffmpeg -hide_banner -encoders 2>/dev/null || true)"
  if grep -q h264_nvenc <<< "$FFMPEG_ENCODERS"; then
    printf 'GPU:             NVIDIA y encoder h264_nvenc disponibles; se usará CUDA/NVENC con fallback automático por software.\n'
  else
    warn "FFmpeg de Ubuntu no anuncia h264_nvenc. El dashboard funcionará con libx264 por CPU."
  fi
else
  warn "No hay un controlador NVIDIA operativo todavía. Instálalo con 'sudo ubuntu-drivers install' y reinicia para activar CUDA/NVENC."
fi
