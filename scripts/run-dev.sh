#!/usr/bin/env bash
set -euo pipefail
(cd src/SmartX.Api && dotnet run --urls http://localhost:5088) &
API_PID=$!
trap 'kill $API_PID 2>/dev/null || true' EXIT
cd src/SmartX.Client
[ -d node_modules ] || npm install
npm run dev
