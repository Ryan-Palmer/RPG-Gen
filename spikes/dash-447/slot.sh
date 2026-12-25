#!/usr/bin/env bash
# #447's run on the graphics card: starts the voice sidecar on 8766, says the lines (run.fsx speak), stops the sidecar it started.
#   bash /i/Repos/RPGGen/.run/gpu.sh 447 bash spikes/dash-447/slot.sh <new folder>
# At most 10 minutes. Exit: 0 said, 2 not begun, 1 anything else. The hearing and the marks come after, without the card.
cd "$(dirname "$0")/../.." || exit 2
out=$1; python=I:/Repos/RPGGen/voice/.venv/Scripts/python.exe; url=http://127.0.0.1:8766
memory() { nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | tr -d '\r '; }
[ -n "$out" ] && [ ! -e "$out" ] || { echo "NOT BEGUN: name a new folder"; exit 2; }
[ -f voice/data/narrator/reference.wav ] || { echo "NOT BEGUN: no narrator voice"; exit 2; }
curl -s -m 2 -o /dev/null $url/health && { echo "NOT BEGUN: something answers on 8766 already"; exit 2; }
used=$(memory); echo "$(date +%T) $used MiB in use before, build $(git rev-parse --short HEAD)"
[ "${used:-99999}" -le 23500 ] || { echo "NOT BEGUN: the voice needs about 7 GB more, and the limit is 30.5"; exit 2; }
started=$SECONDS
HF_HOME='I:\.cache\huggingface' HF_HUB_OFFLINE=1 PYTHONDONTWRITEBYTECODE=1 "$python" -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port 8766 > "$out.sidecar.log" 2>&1 &
job=$!; win=$(cat /proc/$job/winpid)
stop() { kill -0 $job 2>/dev/null && taskkill //F //T //PID "$win" > /dev/null 2>&1; sleep 2; echo "$(date +%T) sidecar stopped, $(memory) MiB in use after, $((SECONDS - started)) s in all"; }
trap stop EXIT; trap 'exit 1' INT TERM HUP
until curl -s -m 2 $url/health | grep -qE '"has_reference": *true'; do
  kill -0 $job 2>/dev/null && [ $((SECONDS - started)) -lt 120 ] || { echo "the sidecar did not start"; tail -20 "$out.sidecar.log"; exit 1; }
  sleep 1
done
echo "$(date +%T) the sidecar is ready"
timeout -k 5 $((590 - SECONDS + started)) dotnet fsi spikes/dash-447/run.fsx speak "$out" $((540 - SECONDS + started)) &
said=$!; most=0
while kill -0 $said 2>/dev/null; do
  used=$(memory); [ "$used" -gt $most ] && most=$used
  [ "$used" -gt 31200 ] && { echo "over 30.5 GB: $used MiB, stopped"; kill $said; exit 1; }
  sleep 3
done
wait $said; code=$?; echo "the most memory in use: $most MiB"; exit $code
