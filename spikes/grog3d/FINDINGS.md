# grog3d spike (#127): findings

Question: can `facebook/grog3d` (stills → scene mesh) run on this machine (RTX 5090, 32.6 GB;
128 GB RAM) in a Linux container, inside 30.5 GB of VRAM, as an overnight job?

## Answer

Phase B (the GPU run) is pending. See below for what is known so far.

## Phase A: setup (10 Dec)

- **Code source.** The GitHub repo `facebookresearch/grog3d` is not public (404 on 10 Dec). The
  official demo Space `huggingface.co/spaces/facebook/grog3d` ships prebuilt Linux wheels
  (cp312: grog3d 0.1.0, trellis2_cuda, cumesh, flex_gemm, nvdiffrast 0.3.3, flash_attn 2.8.2,
  vggt_omega) and the pinned pip list. The image uses those, pinned to Space revision `84e7b88`.
  The Space runs on ZeroGPU Blackwell (sm_120), so the wheels have kernels for the 5090.
- **Image.** `spikes/grog3d/Dockerfile`, which builds `rpggen-grog3d:0.1` (19.1 GB, in Docker's
  disk on I:). It is based on `nvidia/cuda:12.8.1-runtime-ubuntu24.04`, with Python 3.12,
  torch 2.8.0+cu128 and xformers 0.0.32.post2. Build time: about 15 min, most of it downloads on
  a 15 MB/s line.
- **Weights.** In `I:\.cache\grog3d` (24 GB on disk, model revision `2ab6dfc`; sizes match the
  Hub listing), mounted read-only at `/weights`. Download: about 30 min at 9–15 MB/s. The model card says the flows are stored in fp32.
- **GPU in the container.** `docker run --gpus all ... nvidia-smi` sees the RTX 5090 with
  32607 MiB, driver 621.40.
- **Import check.** All of these import: xformers, flash_attn, cumesh, flex_gemm,
  nvdiffrast.torch, trellis2_cuda, vggt_omega and grog3d. Torch sees capability (12, 0), and its
  arch list includes sm_120. A bf16 attention call runs through both xformers (with FA3 off) and
  flash_attn. `grog3d --help` works. Torch imports the CUDA driver at import time, so the CLI
  needs `--gpus all` even for `--help`.
- **WSL2 VM.** There is no `.wslconfig`, so the VM gets the WSL defaults: 62 GB RAM (half of
  128), 16 GB swap and 32 CPUs. The container has no cgroup memory limit, so 62 GB is its RAM
  ceiling, even though Windows had about 80 GB free (10 Dec). Raising it needs a `.wslconfig`
  edit and a WSL restart; ask first, because other containers live in that VM. A VRAM-to-RAM
  spill, if the driver allows it under WSL2, would use Windows shared GPU memory (about half of
  RAM, Windows side), not the VM's RAM.
- **Requirement gap.** The model card asks for at least 80 GB of VRAM for the CLI. The Space
  README says the models keep about 28 GB resident, with the texture models loaded, on a 40 GB+
  GPU. With the texture bake off, the CLI loads VGGT-Ω, DINOv3, two flows and two decoders,
  about 18 GB of weights in fp32.
- **Runner.** `run_capped.py` (the image's entrypoint) wraps the CLI. It does four things:
  - caps PyTorch's allocator with `GROG3D_VRAM_GB` (default 30.5);
  - turns xformers' FA3 off on non-Hopper GPUs, as the Space does;
  - can cast the flows to `GROG3D_FLOW_DTYPE=bf16`;
  - seeds the Triton and flex_gemm kernel caches from the Space's (tuned on sm_120) into a
    mounted `/cache`.

  It writes `metrics.json` with the stage times, torch peaks, peak RSS and the cgroup memory peak.

## Phase B: run

Not run yet. It waits for the GPU to be free.

Planned command, one place picture (`stories/20261209-154035-the-lantern-road/pages/0.png`),
no texture bake:

```
docker run --rm --gpus all -v I:/.cache/grog3d:/weights:ro -v I:/.cache/grog3d-kernels:/cache \
  -v I:/.cache/grog3d-work:/work -e GROG3D_VRAM_GB=<30.5 - baseline - 1> rpggen-grog3d:0.1 in/lantern0.png --out out/run1
```

Peak VRAM comes from `nvidia-smi --query-gpu=memory.used -lms 500` on the host.
