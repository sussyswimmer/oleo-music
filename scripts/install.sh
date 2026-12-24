#!/bin/bash
# Builds Cadence in Release and installs it as /Applications/Cadence.app, replacing
# any copy already there, then opens it. Run from anywhere: scripts/install.sh
set -euo pipefail

cd "$(dirname "$0")/.."
build_dir="build"
app="$build_dir/Build/Products/Release/Cadence.app"

echo "Building Cadence (Release)…"
xcodebuild -scheme Cadence -configuration Release -destination 'platform=macOS' \
    -derivedDataPath "$build_dir" -quiet build

# Quit the running copy so it can be replaced. pkill rather than AppleScript, which
# would ask for permission for Terminal to control Cadence.
if pgrep -x Cadence >/dev/null; then
    echo "Quitting the running Cadence…"
    pkill -x Cadence
    for _ in $(seq 1 20); do
        pgrep -x Cadence >/dev/null || break
        sleep 0.25
    done
fi

echo "Installing to /Applications…"
rm -rf /Applications/Cadence.app
ditto "$app" /Applications/Cadence.app

open /Applications/Cadence.app
echo "Done: Cadence is running from /Applications."
