#!/usr/bin/env bash
# Browser smoke test: starts the app and geckodriver, runs smoke.mjs in headless Firefox, stops both.
# Needs a built app (dotnet build), Node.js, Firefox and geckodriver.
#   tests/e2e/run.sh                      # Debug build
#   CONFIGURATION=Release tests/e2e/run.sh
# Screenshots and logs end up in tests/e2e/artifacts.
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/../.." && pwd)
APP_PORT=${APP_PORT:-5280}
WD_PORT=${WD_PORT:-4444}
CONFIGURATION=${CONFIGURATION:-Debug}
ARTIFACTS="$ROOT/tests/e2e/artifacts"
# Inside the home folder on purpose: the Ubuntu snap of Firefox cannot read profiles in /tmp.
PROFILES="$ROOT/tests/e2e/.profiles"
mkdir -p "$ARTIFACTS" "$PROFILES"

GECKODRIVER=${GECKODRIVER:-$(command -v geckodriver || command -v firefox.geckodriver || true)}
if [[ -z "$GECKODRIVER" && -n "${GECKOWEBDRIVER:-}" ]]; then GECKODRIVER="$GECKOWEBDRIVER/geckodriver"; fi
if [[ -z "$GECKODRIVER" ]]; then
  echo "geckodriver not found. Install Firefox and geckodriver, or set GECKODRIVER." >&2
  exit 1
fi

groups=()
cleanup() {
  for group in "${groups[@]}"; do kill -- "-$group" 2>/dev/null || true; done
  rm -rf "$PROFILES"
}
trap cleanup EXIT

# Each in its own process group, so stopping it also stops its children (the dev server, Firefox).
setsid dotnet run --project "$ROOT/src/Headroom.Web" -c "$CONFIGURATION" --no-build --no-launch-profile \
  --urls "http://localhost:$APP_PORT" >"$ARTIFACTS/app.log" 2>&1 &
groups+=($!)
setsid "$GECKODRIVER" --port "$WD_PORT" --profile-root "$PROFILES" >"$ARTIFACTS/geckodriver.log" 2>&1 &
groups+=($!)

wait_for() {
  for _ in $(seq 1 120); do
    if curl -fs -o /dev/null "$1"; then return 0; fi
    sleep 1
  done
  echo "Timed out waiting for $1" >&2
  return 1
}
wait_for "http://localhost:$APP_PORT/"
wait_for "http://localhost:$WD_PORT/status"

node "$ROOT/tests/e2e/smoke.mjs" --app "http://localhost:$APP_PORT" --webdriver "http://localhost:$WD_PORT" --out "$ARTIFACTS"
