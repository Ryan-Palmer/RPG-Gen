# grog3d spike (#127): findings

Question: can `facebook/grog3d` (stills → scene mesh) run on this machine (RTX 5090, 32.6 GB;
128 GB RAM) in a Linux container, inside 30.5 GB of VRAM, as an overnight job?

## Answer (11 Dec): not on our pictures, and not reliably on this machine yet

No mesh came out. There are three findings, in order of importance:

1. **Our pictures do not work as input.** The model's first stage (VGGT-Ω, depth and camera)
   is not confident on illustrations. grog3d keeps only pixels with confidence above 2.0.
   - Engraving, our default style: 0 % of pixels in every scene tested. The highest value is 1.13–1.77.
   - The Space's example photo: 89 % (highest 15).
   - Painted styles pass in patches (table below). Two of them, gouache and illuminated, got
     through VGGT, but the sparse-structure flow then produced an empty structure, so no
     geometry.

   Dioramas from our plates would need a different depth front end, or pictures drawn for it.
2. **CUDA in the container is unstable on this machine.** After the first four runs, CUDA ops
   segfault intermittently, even a plain 4096×4096 matmul (2 of 6 tries). The crash happens on
   the host side, at a different place each time. It persisted after `wsl --shutdown`, and also
   with `CUDA_LAUNCH_BLOCKING=1`. The Windows System log has corrected CPU machine-check errors
   (TLB and parity, APIC 32/33) since 9 Dec, one at 14:32 during run 1. Random host-side
   segfaults fit a flaky core, but this is not proven.
3. **VRAM is not the problem.**
   - Weights are 16.6 GB resident (fp32, texture models not loaded).
   - The example photo got through VGGT, DINOv3, both flows and the sparse-structure decoder
     with a whole-GPU peak of 24.7 GB (torch 20.4 GB allocated, 21.6 GB reserved). That
     includes the 1.7 GB desktop baseline.
   - The last step, mesh decoding, never ran, so the true peak is unknown. It is likely under
     30.5 GB.

   Model loading took 73–88 s from the I: bind mount. The flows took about 20 s for one image.
   RAM peak: 11.7 GB (cgroup).

**Cost of the attempt:** each segfault made WSL write a 1.5–5 GB crash dump to
`%TEMP%\wsl-crashes` on C:. Ten of them filled C: (36 GB) at about 14:50, and Windows dropped
the C: shadow copies. The dumps are deleted. `run.sh` now passes `--ulimit core=1` and stops a
run if C: falls below 10 GB.

**Next, if we want this:**
- (a) Find the crash first: run the matmul loop pinned to CPU sets (`--cpuset-cpus`), or run
  a CPU stress test. A flaky core would hurt everything, not just this spike.
- (b) Retry the example photo to get a mesh and a true peak.
- (c) Only then look at the input: try a painted style, or feed grog3d depth from a model that
  copes with illustrations. It needs VGGT's points, so that is a code change in its pipeline,
  not a flag.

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

## Phase B: runs (11 Dec, 14:30–15:05, GPU freed by unloading Gemma; baseline 1.7 GB)

All runs: fp32 as shipped, texture bake off, PyTorch capped at 27.8 GB (30.5 − 1.7 − 1), and a
host watchdog at 31.2 GB. Whole-GPU peak is from `nvidia-smi` every 0.5 s.

| Run | Input | Whole-GPU peak | Result |
|---|---|---|---|
| 1 | lantern-road p0 (engraving) | 19.9 GB | VGGT: no pixel above 2.0, so `fit_cube` failed |
| 2 | illuminated / compass-shore | 22.8 GB | VGGT ok (cube 0.57); sparse structure empty |
| 3 | gouache / bell-night | 20.6 GB | same as run 2 (cube 0.29) |
| 4 | Space example (meeting room photo) | 24.7 GB | both flows ok; mesh decode failed: Triton `-lcuda` link (no `libcuda.so` under WSL; fixed in `run_capped.py`) |
| 5–9 | Space example | ≤ 20 GB | segfault in VGGT (cuBLAS, conv, divide, at random) |

VGGT-only confidence, share of pixels above 2.0. All pictures are page 0 from the 10 Dec style
evals, plus the lantern-road story; `base` is the engraving style.

| Style | compass-shore | bell-night | greyhollow-descent |
|---|---|---|---|
| engraving | 0 % (max 1.13) | 0 % (1.26) | 0 % (1.77) |
| watercolour | 3.5 % | 0 % | 3.3 % |
| ink and wash | 13 % | 0 % | 5.3 % |
| gouache | 21 % | 43 % | 33 % |
| illuminated | 99.98 % | 0 % | 15.7 % |
| lantern-road p0 (engraving) | 0 % (1.67) | | |
| Space example photo | 88.6 % (max 15.0) | | |

`results.html` shows these pictures (thumbnails in `results/`) with their numbers.
`diag_vggt.py` runs VGGT alone, and `run.sh` runs one capped, watched job.

Command used:

```
bash spikes/grog3d/run.sh run1 27.8 -- in/lantern0.png --out out/run1
```

The work folder is `I:\.cache\grog3d-work` (inputs, logs, `*.vram.csv`, `out/<run>/metrics.json`).
