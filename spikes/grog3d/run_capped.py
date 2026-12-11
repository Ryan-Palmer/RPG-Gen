"""grog3d CLI with a VRAM cap and peak measurements (spike #127).

Runs `grog3d.inference.run.main` with the same arguments, after:
- capping PyTorch's allocator at GROG3D_VRAM_GB (default 30.5) of the GPU;
- optionally casting the flow DiTs to GROG3D_FLOW_DTYPE (bf16 or fp16; default: fp32 as shipped);
- sampling process RSS every 0.5 s.
Writes <out>/metrics.json: seconds per stage, torch peak allocated/reserved, peak RSS.
The cap covers PyTorch tensors only; read the whole-GPU figure from nvidia-smi on the host.
"""

from __future__ import annotations

import json
import os
import shutil
import sys
import tarfile
import threading
import time

import psutil
import torch

T0 = time.time()
CAP_GB = float(os.environ.get("GROG3D_VRAM_GB", "30.5"))
FLOW_DTYPE = os.environ.get("GROG3D_FLOW_DTYPE", "").lower()

# Kernel caches on the mounted /cache, seeded once from the Space's (tuned on sm_120).
SEED = "/opt/kernel_seed"
os.makedirs("/cache/flex_gemm", exist_ok=True)
flex_home = os.path.expanduser("~/.flex_gemm")
if not os.path.exists(flex_home):
    os.symlink("/cache/flex_gemm", flex_home)
if not os.path.isfile("/cache/flex_gemm/autotune_cache.json") and os.path.isdir(SEED):
    shutil.copy(f"{SEED}/autotune_cache.json", "/cache/flex_gemm/autotune_cache.json")
    with tarfile.open(f"{SEED}/triton.tar.xz") as tar:
        tar.extractall("/cache", filter="data")  # holds triton/

# WSL2: the driver mounts libcuda.so.1 but no libcuda.so, and Triton links with -lcuda.
if not os.environ.get("TRITON_LIBCUDA_PATH"):
    import glob

    found = glob.glob("/usr/lib/wsl/drivers/*/libcuda.so.1")
    if found:
        os.makedirs("/opt/libcuda", exist_ok=True)
        if not os.path.exists("/opt/libcuda/libcuda.so"):
            os.symlink(found[0], "/opt/libcuda/libcuda.so")
        os.environ["TRITON_LIBCUDA_PATH"] = "/opt/libcuda"

total = torch.cuda.get_device_properties(0).total_memory
torch.cuda.set_per_process_memory_fraction(min(1.0, CAP_GB * 1024**3 / total), 0)

from grog3d.inference import pipeline, run  # noqa: E402

# As the Space's app.py: xformers turns on FlashAttention-3 for capability >= 9, but its FA3
# kernels are Hopper-only; on Blackwell (sm_120) sparse attention fails with "invalid argument".
if torch.cuda.get_device_capability()[0] != 9:
    from xformers.ops.fmha import dispatch

    dispatch._set_use_fa3(False)

stages: dict[str, float] = {}
peak_rss = 0


def _sample_rss() -> None:
    global peak_rss
    process = psutil.Process()
    while True:
        rss = process.memory_info().rss + sum(c.memory_info().rss for c in process.children(True))
        peak_rss = max(peak_rss, rss)
        time.sleep(0.5)


threading.Thread(target=_sample_rss, daemon=True).start()

_models_init = pipeline.Models.__init__


def _models_init_timed(self, device):  # type: ignore[no-untyped-def]
    start = time.time()
    _models_init(self, device)
    if FLOW_DTYPE in ("bf16", "fp16"):
        dtype = torch.bfloat16 if FLOW_DTYPE == "bf16" else torch.float16
        for name in ("ss", "geo"):
            getattr(self, name).to(dtype)
        torch.cuda.empty_cache()
    torch.cuda.synchronize()
    stages["load_models_s"] = round(time.time() - start, 1)
    stages["after_load_allocated_gb"] = round(torch.cuda.memory_allocated() / 1024**3, 2)


def _cgroup_peak() -> float | None:
    try:
        with open("/sys/fs/cgroup/memory.peak") as f:
            return round(int(f.read()) / 1024**3, 2)
    except (OSError, ValueError):
        return None


pipeline.Models.__init__ = _models_init_timed  # type: ignore[method-assign]

# GROG3D_OFFLOAD=1 (for --texture, which the README sizes for a far larger GPU): keep on the GPU only
# what the current stage uses. The geometry flows and decoders go to system RAM before the texture
# models load (texturing uses only DINOv3, VGGT's camera tokens and the texture models), and every
# model goes to system RAM while the bake runs in its child process, then comes back for the next mesh.
if os.environ.get("GROG3D_OFFLOAD") == "1":
    loaded: dict[str, object] = {}
    _models_init_offload = pipeline.Models.__init__

    def _models_init_remembered(self, device):  # type: ignore[no-untyped-def]
        _models_init_offload(self, device)
        loaded["models"] = self

    pipeline.Models.__init__ = _models_init_remembered  # type: ignore[method-assign]

    def _modules(names: tuple[str, ...]) -> list[torch.nn.Module]:
        models = loaded["models"]
        found = [getattr(models, name) for name in names]
        # VGGT and DINOv3 are wrappers around `.model`.
        return [getattr(module, "model", module) for module in found]

    def _move(modules: list[torch.nn.Module], device: str) -> None:
        for module in modules:
            module.to(device)
        torch.cuda.empty_cache()
        torch.cuda.synchronize()

    def _gb() -> float:
        return round(torch.cuda.memory_allocated() / 1024**3, 2)

    _texture_models = run.TextureModels

    def _texture_models_offloaded(device):  # type: ignore[no-untyped-def]
        _move(_modules(("ss", "geo", "ss_decoder", "shape_decoder")), "cpu")
        stages["before_texture_models_allocated_gb"] = _gb()
        texture = _texture_models(device)
        loaded["texture"] = texture
        stages["with_texture_models_allocated_gb"] = _gb()
        return texture

    run.TextureModels = _texture_models_offloaded  # type: ignore[assignment,misc]

    _bake = run.bake

    def _bake_offloaded(*args, **kwargs):  # type: ignore[no-untyped-def]
        texture = loaded["texture"]
        resident = _modules(("vggt", "dino")) + [texture.flow, texture.encoder]  # type: ignore[attr-defined]
        _move(resident, "cpu")
        stages["during_bake_parent_allocated_gb"] = _gb()
        start = time.time()
        try:
            _bake(*args, **kwargs)
        finally:
            stages["bake_s"] = round(stages.get("bake_s", 0) + time.time() - start, 1)
            _move(resident, "cuda")

    run.bake = _bake_offloaded  # type: ignore[assignment]

argv = sys.argv[1:]
out = argv[argv.index("--out") + 1]
status = "ok"
try:
    run.main(argv)
except torch.OutOfMemoryError as error:
    status = f"oom: {error}".splitlines()[0]
    raise
except BaseException as error:
    status = f"error: {error!r}".splitlines()[0]
    raise
finally:
    os.makedirs(out, exist_ok=True)
    metrics = {
        "status": status,
        "cap_gb": CAP_GB,
        "flow_dtype": FLOW_DTYPE or "fp32",
        "total_s": round(time.time() - T0, 1),
        **stages,
        "torch_peak_allocated_gb": round(torch.cuda.max_memory_allocated() / 1024**3, 2),
        "torch_peak_reserved_gb": round(torch.cuda.max_memory_reserved() / 1024**3, 2),
        "peak_rss_gb": round(peak_rss / 1024**3, 2),
        "cgroup_memory_peak_gb": _cgroup_peak(),
        "argv": argv,
    }
    with open(os.path.join(out, "metrics.json"), "w") as f:
        json.dump(metrics, f, indent=2)
    print("METRICS", json.dumps(metrics), flush=True)
