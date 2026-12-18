#!/usr/bin/env bash
set -euo pipefail

DOMAIN="${DOMAIN:-jobplanet.world}"
APP_DIR="${APP_DIR:-/opt/jobplanet}"
BACKEND_REPO="${BACKEND_REPO:-https://github.com/CODEXSQUAD/jobmatch-backend.git}"
FRONTEND_REPO="${FRONTEND_REPO:-https://github.com/CODEXSQUAD/jobmatch-frontend.git}"

echo "==> [1/5] Checking Docker..."
if ! command -v docker >/dev/null 2>&1; then
  curl -fsSL https://get.docker.com | sh
  systemctl enable --now docker
fi

if ! docker compose version >/dev/null 2>&1; then
  echo "ERROR: docker compose plugin is not available." >&2
  exit 1
fi

echo "==> [2/5] Opening firewall ports (if UFW is active)..."
if command -v ufw >/dev/null 2>&1 && ufw status | grep -q "Status: active"; then
  ufw allow 22/tcp >/dev/null || true
  ufw allow 80/tcp >/dev/null || true
  ufw allow 443/tcp >/dev/null || true
  ufw allow 443/udp >/dev/null || true
fi

echo "==> [3/5] Cloning or updating repositories in ${APP_DIR}..."
mkdir -p "${APP_DIR}"

if [ -d "${APP_DIR}/jobmatch-backend/.git" ]; then
  git -C "${APP_DIR}/jobmatch-backend" pull --ff-only
else
  git clone "${BACKEND_REPO}" "${APP_DIR}/jobmatch-backend"
fi

if [ -d "${APP_DIR}/jobmatch-frontend/.git" ]; then
  git -C "${APP_DIR}/jobmatch-frontend" pull --ff-only
else
  git clone "${FRONTEND_REPO}" "${APP_DIR}/jobmatch-frontend"
fi

echo "==> [4/5] Preparing production .env..."
ENV_FILE="${APP_DIR}/jobmatch-backend/.env"
GENERATED_DEMO_PASS=""
if [ ! -f "${ENV_FILE}" ]; then
  PG_PASS="$(openssl rand -hex 24)"
  cat > "${ENV_FILE}" <<EOF
POSTGRES_DB=jobmatch
POSTGRES_USER=jobmatch
POSTGRES_PASSWORD=${PG_PASS}
FRONTEND_PORT=8080
DOMAIN=${DOMAIN}
EOF
  chmod 600 "${ENV_FILE}"
  echo "Created ${ENV_FILE} with a generated POSTGRES_PASSWORD."
fi

if ! grep -q '^DEMO_AUTH_PASS_HASH=' "${ENV_FILE}"; then
  DEMO_AUTH_USER="${DEMO_AUTH_USER:-demo}"
  GENERATED_DEMO_PASS="$(openssl rand -base64 12 | tr -dc 'A-Za-z0-9' | head -c 14)"
  DEMO_AUTH_PASS_HASH="$(docker run --rm caddy:2-alpine caddy hash-password --plaintext "${GENERATED_DEMO_PASS}")"
  cat >> "${ENV_FILE}" <<EOF
DEMO_AUTH_USER=${DEMO_AUTH_USER}
DEMO_AUTH_PASS_HASH='${DEMO_AUTH_PASS_HASH}'
EOF
  chmod 600 "${ENV_FILE}"
  echo "Added Basic Auth credentials for ${DOMAIN} to ${ENV_FILE}."
fi

echo "==> [5/5] Building and starting containers..."
cd "${APP_DIR}/jobmatch-backend"
docker compose -f compose.yaml -f compose.prod.yaml up -d --build

echo ""
echo "Done! Containers status:"
docker compose -f compose.yaml -f compose.prod.yaml ps
echo ""
echo "Site will be live with HTTPS at: https://${DOMAIN}"
if [ -n "${GENERATED_DEMO_PASS}" ]; then
  echo ""
  echo "=========================================="
  echo "Basic Auth credentials (save these!):"
  echo "  User:     ${DEMO_AUTH_USER}"
  echo "  Password: ${GENERATED_DEMO_PASS}"
  echo "=========================================="
fi
