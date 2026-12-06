#!/usr/bin/env bash
# Offline test (M4): publishes the app (the service worker only caches in a published build), then
# runs offline.mjs in headless Firefox, which serves it, caches it and takes the server away.
#   tests/e2e/offline.sh                      # Debug build
#   CONFIGURATION=Release tests/e2e/offline.sh
# Needs a built app (dotnet build), Node.js, Firefox and geckodriver.
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/../.." && pwd)
WD_PORT=${WD_PORT:-4445}
CONFIGURATION=${CONFIGURATION:-Debug}
ARTIFACTS="$ROOT/tests/e2e/artifacts"
PUBLISH="$ROOT/tests/e2e/.publish"
PROFILES="$ROOT/tests/e2e/.profiles-offline"
mkdir -p "$ARTIFACTS" "$PROFILES"

GECKODRIVER=${GECKODRIVER:-$(command -v geckodriver || command -v firefox.geckodriver || true)}
if [[ -z "$GECKODRIVER" && -n "${GECKOWEBDRIVER:-}" ]]; then GECKODRIVER="$GECKOWEBDRIVER/geckodriver"; fi
if [[ -z "$GECKODRIVER" ]]; then
  echo "geckodriver not found. Install Firefox and geckodriver, or set GECKODRIVER." >&2
  exit 1
fi

group=""
cleanup() {
  [[ -n "$group" ]] && kill -- "-$group" 2>/dev/null || true
  rm -rf "$PROFILES" "$PUBLISH"
}
trap cleanup EXIT

# Not --no-build: publishing fills in the fingerprinted asset names in index.html. The audio engine
# bundle is already built by dotnet build.
dotnet publish "$ROOT/src/Headroom.Web" -c "$CONFIGURATION" -p:SkipAudioEngineBuild=true -o "$PUBLISH" >"$ARTIFACTS/publish.log"

setsid "$GECKODRIVER" --port "$WD_PORT" --profile-root "$PROFILES" >"$ARTIFACTS/geckodriver-offline.log" 2>&1 &
group=$!

node "$ROOT/tests/e2e/offline.mjs" --root "$PUBLISH/wwwroot" --webdriver "http://localhost:$WD_PORT" --out "$ARTIFACTS"
