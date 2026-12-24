#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
docker compose up -d --wait db
dotnet test backend/XuongKenh.slnx
(cd frontend && npm test -- --watch=false && npm run build)
docker compose build
echo "Đạt hết"
