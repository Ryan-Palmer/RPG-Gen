#!/usr/bin/env bash
# The marks of #445 in one go: starts the voice sidecar on 8766, waits until it is ready, runs marks.fsx from the build that is
# already in this checkout, and stops the sidecar it started, whatever happens. Run it from anywhere, in play mode:
#   bash spikes/voice-ahead-445/slot.sh [<output folder>] [try]
# Writes <output folder>/log.txt, sidecar.log and marks/heard/*.wav (default .run/445-marks). About 16 minutes, stopped after 20.
# `try`: the same without the GPU: a stand-in server on 8799 and the fake voice.
# Exit: 0 the marks were run (read the log for pass or fail), 2 not begun, 1 anything else.
here=$(cd "$(dirname "$0")" && pwd); cd "$here/../.." || exit 2
out=${1:-.run/445-marks}; try=$2
python=I:/Repos/RPGGen/voice/.venv/Scripts/python.exe
[ -e "$out" ] && { echo "NOT BEGUN: $out is there already"; exit 2; }
mkdir -p "$out"; exec > >(tee -a "$out/log.txt") 2>&1
echo "$(date +%T) build $(git rev-parse --short HEAD), $(ls -l --time-style=+%F_%T src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll | awk '{print $6}')"

for file in "$python" spikes/voice-ahead-445/pages.jsonl src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll; do
  [ -f "$file" ] || { echo "NOT BEGUN: no $file"; exit 2; }
done
[ "$(wc -l < spikes/voice-ahead-445/pages.jsonl)" = 6 ] || { echo "NOT BEGUN: not six pages"; exit 2; }

if [ "$try" = try ]; then
  port=8799; fake=fake; server=("$python" -m http.server $port --bind 127.0.0.1 --directory "$here"); ready=/pages.jsonl; looks=Source
else
  port=8766; fake=; server=("$python" -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port $port); ready=/health; looks='"has_reference": *true'
  # Without it the sidecar starts and cannot speak.
  [ -f voice/data/narrator/reference.wav ] || { echo "NOT BEGUN: no narrator voice in voice/data"; exit 2; }
  used=$(nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | tr -d '\r ')
  echo "$used MiB in use before"
  [ "${used:-99999}" -le 22000 ] || { echo "NOT BEGUN: the voice needs about 8 GB more"; exit 2; }
fi
curl -s -m 2 -o /dev/null "http://127.0.0.1:$port/" && { echo "NOT BEGUN: something answers on $port already"; exit 2; }

job=; win=; marks=
stop() {
  [ -n "$win" ] || return
  [ -n "$marks" ] && kill "$marks" 2>/dev/null
  if kill -0 "$job" 2>/dev/null; then taskkill //F //T //PID "$win" > /dev/null 2>&1; fi
  win=; sleep 2
  if curl -s -m 2 -o /dev/null "http://127.0.0.1:$port/"; then echo "WARNING: $port still answers"; else echo "$(date +%T) the sidecar is stopped"; fi
  [ "$try" = try ] || echo "$(nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | tr -d '\r ') MiB in use after"
}
trap stop EXIT
trap 'exit 1' INT TERM HUP

HF_HOME='I:\.cache\huggingface' HF_HUB_OFFLINE=1 PYTHONDONTWRITEBYTECODE=1 "${server[@]}" > "$out/sidecar.log" 2>&1 &
job=$!; win=$(cat "/proc/$job/winpid"); echo "$(date +%T) sidecar started, PID $win"
for wait in $(seq 1 120); do
  kill -0 "$job" 2>/dev/null || { echo "the sidecar ended:"; tail -20 "$out/sidecar.log"; exit 1; }
  curl -s -m 2 "http://127.0.0.1:$port$ready" | grep -qE "$looks" && { up=1; break; }
  sleep 1
done
[ -n "$up" ] || { echo "the sidecar was not ready in time:"; tail -20 "$out/sidecar.log"; exit 1; }
echo "$(date +%T) the sidecar is ready"

# In the background, so that a signal to this script is acted on at once.
timeout -k 10 1080 dotnet fsi spikes/voice-ahead-445/marks.fsx "$out/marks" $fake &
marks=$!
wait $marks
code=$?
echo "$(date +%T) marks.fsx ended with $code (124: out of time; 3: too much GPU memory)"
[ "$code" = 0 ] || exit 1
