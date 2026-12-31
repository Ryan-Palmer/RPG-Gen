#!/usr/bin/env bash
# One server with stand-ins for all its programs, until killed. bash stack.sh <base port> <folder> [app folder]
# app on base, model on base+1, pictures on base+2 (told on base+12), voice on base+3. Nothing real is touched: a made-up
# nvidia-smi.exe in the folder (build it from smi.cs) stands before the real one; without it the real one is read.
set -u
base=$1 dir=$(mkdir -p "$2" && cd "$2" && pwd) here=$(cd "$(dirname "$0")" && pwd) root=$(cd "$(dirname "$0")/../.." && pwd)
app=$(cd "${3:-$root/src/RPGGen.Server/bin/Debug/net11.0}" && pwd)
node "$here/../breakdowns-594/stub.mjs" $((base + 1)) > "$dir/model.log" 2>&1 & one=$!
node "$here/services.mjs" $((base + 2)) $((base + 3)) > "$dir/services.log" 2>&1 & two=$!
trap 'kill $one $two 2>/dev/null' EXIT
cd "$dir"
# With this set (some shells do) Windows does not look for nvidia-smi in the folder.
unset NoDefaultCurrentDirectoryInExePath
OTEL_SDK_DISABLED=true dotnet "$(cygpath -w "$app")/RPGGen.Server.dll" --urls "http://127.0.0.1:$base" --stories "$(cygpath -w "$dir")/stories" --characters "$(cygpath -w "$dir")/characters" \
  --model "http://127.0.0.1:$((base + 1))" --comfy "http://127.0.0.1:$((base + 2))" --voice "http://127.0.0.1:$((base + 3))" > "$dir/app.log" 2>&1
