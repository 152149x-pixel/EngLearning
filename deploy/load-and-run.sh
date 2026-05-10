#!/usr/bin/env sh
set -eu

cd "$(dirname "$0")"

docker load -i eng-learning_latest.tar

if docker compose version >/dev/null 2>&1; then
  docker compose up -d
else
  docker rm -f eng-learning >/dev/null 2>&1 || true
  mkdir -p audio keys wordbanks
  docker run -d \
    --name eng-learning \
    --restart unless-stopped \
    --env-file ./docker.env \
    -p 8080:8080 \
    -v "$(pwd)/appsettings.Production.json:/app/appsettings.Production.json:ro" \
    -v "$(pwd)/audio:/app/wwwroot/audio" \
    -v "$(pwd)/keys:/app/.keys" \
    -v "$(pwd)/wordbanks:/app/wordbanks" \
    eng-learning:latest
fi

echo "EngLearning is starting on http://localhost:8080"
