#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
VENV_DIR="${SCRIPT_DIR}/.venv"
STAMP_FILE="${VENV_DIR}/.hxtend_requirements_installed"

if [ ! -x "${VENV_DIR}/bin/python" ]; then
  python3 -m venv "${VENV_DIR}"
fi

if [ ! -f "${STAMP_FILE}" ] || [ "${SCRIPT_DIR}/requirements.txt" -nt "${STAMP_FILE}" ]; then
  "${VENV_DIR}/bin/python" -m pip install --upgrade pip
  "${VENV_DIR}/bin/python" -m pip install -r "${SCRIPT_DIR}/requirements.txt"
  touch "${STAMP_FILE}"
fi

exec "${VENV_DIR}/bin/python" "${SCRIPT_DIR}/bridge.py"
