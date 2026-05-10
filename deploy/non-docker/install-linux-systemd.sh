#!/usr/bin/env bash
set -euo pipefail

SERVICE_NAME="${SERVICE_NAME:-eng-learning}"
APP_DIR="${APP_DIR:-/opt/eng-learning}"
RUN_USER="${RUN_USER:-englearning}"
PORT="${PORT:-8080}"
ENV_FILE="${ENV_FILE:-/etc/eng-learning.env}"
SOURCE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ "$(id -u)" -ne 0 ]; then
  echo "Please run as root: sudo bash install-linux-systemd.sh"
  exit 1
fi

if [ ! -f "$SOURCE_DIR/EngLearning.Api.dll" ]; then
  echo "EngLearning.Api.dll not found in $SOURCE_DIR"
  echo "Run this script from the extracted non-docker publish package."
  exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo ".NET ASP.NET Core Runtime 10.0 is required. Install it first, then rerun this script."
  exit 1
fi

if ! id "$RUN_USER" >/dev/null 2>&1; then
  useradd --system --create-home --shell /usr/sbin/nologin "$RUN_USER"
fi

systemctl stop "$SERVICE_NAME" 2>/dev/null || true
mkdir -p "$APP_DIR" "$APP_DIR/logs" "$APP_DIR/wwwroot/audio" "$APP_DIR/.keys" "$APP_DIR/wordbanks"

if command -v rsync >/dev/null 2>&1; then
  rsync -a --delete \
    --exclude 'logs/' \
    --exclude 'wwwroot/audio/' \
    --exclude '.keys/' \
    --exclude 'wordbanks/' \
    "$SOURCE_DIR/" "$APP_DIR/"
else
  find "$APP_DIR" -mindepth 1 \
    ! -path "$APP_DIR/logs*" \
    ! -path "$APP_DIR/wwwroot/audio*" \
    ! -path "$APP_DIR/.keys*" \
    ! -path "$APP_DIR/wordbanks*" \
    -exec rm -rf {} + 2>/dev/null || true
  cp -a "$SOURCE_DIR/." "$APP_DIR/"
fi

chown -R "$RUN_USER:$RUN_USER" "$APP_DIR"

if [ ! -f "$ENV_FILE" ]; then
  cat > "$ENV_FILE" <<EOF
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://0.0.0.0:${PORT}
# ConnectionStrings__Default=Server=your-mysql-host;Port=3306;Database=eng_learning;User ID=your_user;Password=your_password;
# OpenAI__ApiKey=CHANGE_ME
EOF
  chmod 600 "$ENV_FILE"
fi

cat > "/etc/systemd/system/${SERVICE_NAME}.service" <<EOF
[Unit]
Description=EngLearning Web
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=${RUN_USER}
WorkingDirectory=${APP_DIR}
EnvironmentFile=-${ENV_FILE}
ExecStart=/usr/bin/dotnet ${APP_DIR}/EngLearning.Api.dll
Restart=always
RestartSec=5
KillSignal=SIGINT
SyslogIdentifier=${SERVICE_NAME}

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable "$SERVICE_NAME"
systemctl restart "$SERVICE_NAME"
systemctl --no-pager --full status "$SERVICE_NAME"

echo "Deployed: http://SERVER_IP:${PORT}/"
