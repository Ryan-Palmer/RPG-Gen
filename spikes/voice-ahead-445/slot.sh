#!/usr/bin/env bash
# The marks of #445 in one go: starts the voice sidecar on 8766, waits until it is ready, runs marks.fsx from the build that is
# already in this checkout, and stops the sidecar it started, whatever happens. Gemma (play mode) and ComfyUI must be up already.
# Run it from anywhere:
#   bash spikes/voice-ahead-445/slot.sh [<output folder>] [try|chain|chain-try]
# Writes <output folder>/log.txt, sidecar.log and marks/ (default .run/445-ahead). About 14 minutes, stopped after 20.
# `chain`: marks 8 and 9 only, about 6 to 9 minutes, stopped after 12. `try`: the same without the GPU: a stand-in server on 8799 and the fake voice.
# Exit: 0 the marks were run (read the log for pass or fail), 2 not begun, 1 anything else.
here=$(cd "$(dirname "$0")" && pwd); cd "$here/../.." || exit 2
out=${1:-.run/445-ahead}; only=; most=1080
case "$2" in chain*) only=chain; most=690;; esac
case "$2" in *try) try=try;; *) try=;; esac
python=I:/Repos/RPGGen/voice/.venv/Scripts/python.exe
[ -e "$out/marks" ] && { echo "NOT BEGUN: $out/marks is there already"; exit 2; }
mkdir -p "$out"; exec > >(tee -a "$out/log.txt") 2>&1
echo "$(date +%T) build $(git rev-parse --short HEAD), $(ls -l --time-style=+%F_%T src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll | awk '{print $6}')"

for file in "$python" I:/Repos/RPGGen/evals/runs/20261224-054406-379-blind-new/pages.jsonl src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll; do
  [ -f "$file" ] || { echo "NOT BEGUN: no $file"; exit 2; }
done

if [ "$try" = try ]; then
  port=8799; fake=fake; server=("$python" -m http.server $port --bind 127.0.0.1 --directory "$here"); ready=/pages.jsonl; looks=Source
else
  port=8766; fake=; server=("$python" -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port $port); ready=/health; looks='"has_reference": *true'
  # Without it the sidecar starts and cannot speak.
  [ -f voice/data/narrator/reference.wav ] || { echo "NOT BEGUN: no narrator voice in voice/data"; exit 2; }
  # Loaded, not only listed: play mode is 12288 tokens and one request at a time.
  loaded=$(lms ps 2>/dev/null | grep gemma-4-26b); echo "$loaded"
  echo "$loaded" | grep -qE ' 12288 +1 ' || { echo "NOT BEGUN: Gemma is not loaded in play mode"; exit 2; }
  curl -s -m 5 -o /dev/null http://127.0.0.1:8188/system_stats || { echo "NOT BEGUN: no ComfyUI on 8188"; exit 2; }
  used=$(nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | tr -d '\r ')
  echo "$used MiB in use before"
  [ "${used:-99999}" -le 22500 ] || { echo "NOT BEGUN: the voice needs about 7 GB more, and the limit is 30.5"; exit 2; }
fi
curl -s -m 2 -o /dev/null "http://127.0.0.1:$port/" && { echo "NOT BEGUN: something answers on $port already"; exit 2; }

job=; win=; marks=
stop() {
  [ -n "$win" ] || return
  [ -n "$marks" ] && kill "$marks" 2>/dev/null
  [ -n "$load" ] && kill "$load" 2>/dev/null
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
# The PC's load every 5 s, until its count is up or the script ends.
typeperf '\Processor(_Total)\% Processor Time' -si 5 -sc 220 > "$out/cpu.csv" 2>/dev/null &
load=$!
timeout -k 10 $most dotnet fsi spikes/voice-ahead-445/marks.fsx "$out/marks" $only $fake &
marks=$!
wait $marks
code=$?
echo "$(date +%T) marks.fsx ended with $code (124: out of time; 3: too much GPU memory)"
[ "$code" = 0 ] || exit 1
