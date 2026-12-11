#!/bin/zsh
set -e

PROJECT_DIR="$(cd "$(dirname "$0")" && pwd)"
DASHBOARD_DIR="$PROJECT_DIR/dashboard_hxtend_v2"

if [ ! -d "$DASHBOARD_DIR" ]; then
  echo "Dashboard folder not found: $DASHBOARD_DIR"
  exit 1
fi

cd "$DASHBOARD_DIR"

LAN_IP="$(ipconfig getifaddr en0 2>/dev/null || true)"
if [ -z "$LAN_IP" ]; then
  LAN_IP="$(ipconfig getifaddr en1 2>/dev/null || true)"
fi
if [ -z "$LAN_IP" ]; then
  LAN_IP="127.0.0.1"
fi

export HOST="0.0.0.0"
export PORT="${PORT:-3000}"
export HTTPS=0
unset SSL_CRT_FILE
unset SSL_KEY_FILE
unset NEXT_PUBLIC_HTTPS
unset NEXT_PUBLIC_SSL
export HXTEND_STREAM_HOST="${HXTEND_STREAM_HOST:-$LAN_IP}"
export NEXT_PUBLIC_HXTEND_STREAM_HOST="${NEXT_PUBLIC_HXTEND_STREAM_HOST:-$HXTEND_STREAM_HOST}"
export HXTEND_SERVER_HOST="${HXTEND_SERVER_HOST:-$LAN_IP}"
export NEXT_PUBLIC_DASHBOARD_PROTOCOL="http"

DASHBOARD_URL="http://localhost:$PORT/dashboard"
NETWORK_URL="http://$LAN_IP:$PORT/dashboard"

echo "Starting Hxtend dashboard"
echo "Local:   $DASHBOARD_URL"
echo "Network: $NETWORK_URL"
echo "Viewer:  http://$LAN_IP:$PORT/HxtendViewer"
echo "Protocol forced to HTTP to avoid browser certificate warnings."
echo "If a browser tab says the connection is insecure, close old https:// tabs and open the Local URL above."
echo ""

EXISTING_PIDS="$(lsof -ti tcp:$PORT -sTCP:LISTEN 2>/dev/null || true)"
if [ -n "$EXISTING_PIDS" ]; then
  echo "Stopping old dashboard process on port $PORT..."
  kill $EXISTING_PIDS >/dev/null 2>&1 || true
  sleep 1
fi

for AUX_PORT in 8000 8848 9001; do
  AUX_PIDS="$(lsof -ti tcp:$AUX_PORT -sTCP:LISTEN 2>/dev/null || true)"
  if [ -n "$AUX_PIDS" ]; then
    echo "Stopping old Hxtend helper process on port $AUX_PORT..."
    kill $AUX_PIDS >/dev/null 2>&1 || true
  fi
done

if [ ! -d "node_modules" ]; then
  echo "Installing dashboard dependencies..."
  npm install
fi

(for i in {1..45}; do
  if curl -fsS "$DASHBOARD_URL" >/dev/null 2>&1; then
    open "$DASHBOARD_URL?protocol=http&secure=false" >/dev/null 2>&1 || true
    exit 0
  fi
  sleep 1
done) &

npm run dev
