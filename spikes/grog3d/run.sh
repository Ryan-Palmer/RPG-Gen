#!/usr/bin/env bash
# One grog3d run in the container, with a host-side VRAM watchdog (spike #127).
# Usage: spikes/grog3d/run.sh <name> <torch cap GB> [extra docker -e ...] -- <grog3d args>
# Writes I:/.cache/grog3d-work/<name>.log and <name>.vram.csv; stops the container if the
# whole GPU goes above 31200 MiB (31.5 GB is the machine's hard ceiling) or C: drops below
# 10 GB free. The NVIDIA compute cache persists in I:/.cache/grog3d-nv: an empty one makes the
# WSL driver JIT PTX, which segfaults in libcuda (FINDINGS, "Crash diagnosis").
# --ulimit core=1 stops WSL writing multi-GB crash dumps to %TEMP%\wsl-crashes on C:.
set -u
name=$1; cap=$2; shift 2
envs=()
while [ $# -gt 0 ] && [ "$1" != "--" ]; do envs+=("$1"); shift; done
shift
work="I:/.cache/grog3d-work"
container="rpggen-grog3d-$name"
start=$(date +%s)
MSYS_NO_PATHCONV=1 docker run -d --gpus all --ulimit core=1 --name "$container" \
  -v I:/.cache/grog3d:/weights:ro -v I:/.cache/grog3d-kernels:/cache -v I:/.cache/grog3d-nv:/root/.nv -v "$work":/work \
  -e GROG3D_VRAM_GB="$cap" "${envs[@]}" rpggen-grog3d:0.1 "$@" > /dev/null || exit 1
: > "$work/$name.vram.csv"
while [ "$(docker inspect -f '{{.State.Running}}' "$container" 2>/dev/null)" = "true" ]; do
  used=$(nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits | tr -d ' \r')
  echo "$(( $(date +%s) - start )),$used" >> "$work/$name.vram.csv"
  if [ "$used" -gt 31200 ]; then
    echo "WATCHDOG: $used MiB at $(( $(date +%s) - start )) s, stopping $container"
    docker stop -t 2 "$container" > /dev/null
  fi
  free_c=$(df -BG /c | awk 'NR==2 {gsub("G","",$4); print $4}')
  if [ "$free_c" -lt 10 ]; then
    echo "WATCHDOG: C: has ${free_c} GB free, stopping $container"
    docker stop -t 2 "$container" > /dev/null
  fi
  sleep 0.5
done
docker logs "$container" > "$work/$name.log" 2>&1
code=$(docker inspect -f '{{.State.ExitCode}}' "$container")
docker rm "$container" > /dev/null
peak=$(cut -d, -f2 "$work/$name.vram.csv" | sort -n | tail -1)
echo "$name: exit=$code wall=$(( $(date +%s) - start )) s peak_gpu=${peak} MiB"
