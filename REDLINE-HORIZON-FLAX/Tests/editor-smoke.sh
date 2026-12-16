#!/usr/bin/env bash
# Run against the shipped Editor. All writes and player preferences go to an isolated copy.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$(mktemp -d)
echo "Smoke workspace $root"
cp -r Content Source RedlineHorizon.flaxproj "$root/"
cp Tests/PlayChecks.cs.txt "$root/Source/Game/PlayChecks.cs"
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet}
tools=$HOME/.local/opt/redline
export PATH="$DOTNET_ROOT:$tools/local/usr/bin:$PATH"
engine=${FLAX_ROOT:-$tools/flax-1.13.1}
editor=$engine/Binaries/Editor/Linux/Development/FlaxEditor
test -x "$editor"
cd "$root"
export HOME=$root/runtime
export XDG_RUNTIME_DIR=$HOME
mkdir -m 700 "$HOME"
if [ -z "${DISPLAY:-}" ]; then
    export LD_LIBRARY_PATH=$tools/local/usr/lib/x86_64-linux-gnu${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}
    export VK_DRIVER_FILES=$tools/local/usr/share/vulkan/icd.d/lvp_icd.json
    test -f "$VK_DRIVER_FILES"
    Xvfb -displayfd 3 -screen 0 1280x800x24 -nolisten tcp -noreset 3>display.txt >xvfb.log 2>&1 &
    xpid=$!
    trap 'kill "$xpid" 2>/dev/null || true' EXIT
    for i in {1..100}; do
        if [ -s display.txt ]; then break; fi
        sleep .1
    done
    test -s display.txt
    export DISPLAY=:$(cat display.txt)
fi
"$engine/Binaries/Tools/Flax.Build" -build -project=RedlineHorizon.flaxproj -buildTargets=GameEditorTarget -platform=Linux -arch=x64 -configuration=Development
"$editor" -project="$root/RedlineHorizon.flaxproj" -mute -std -play 13388e0ef9c34d528f971bf0a3cb82dc >editor.log 2>&1 &
pid=$!
while [ -f "/proc/$pid/status" ]; do
    grep VmHWM "/proc/$pid/status" >>memory.log || true
    if grep -q 'Smoke failure' editor.log; then kill "$pid"; break; fi
    sleep .25
done
wait "$pid"
tr -d '\0' < "$(find Logs -name '*.txt' -print -quit)" > outcome.log
grep 'TEST PASS' outcome.log
grep 'REDLINE SMOKE COMPLETE' outcome.log
tail -1 memory.log
