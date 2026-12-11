"""VGGT-Omega alone on each image: depth and confidence statistics (spike #127 diagnosis).

grog3d keeps only pixels with raw confidence > config.CONF_THRESHOLD (2.0); if none pass,
fit_cube fails. This shows whether that is the picture or a numerical problem.
Usage (in the container): python /work/diag_vggt.py <image> [<image> ...]
"""

import sys

import torch
from grog3d import config
from grog3d.inference.weights import local_file
from grog3d.models.encoders import VGGT, load_views, vggt_pixels

torch.cuda.set_per_process_memory_fraction(12 * 1024**3 / torch.cuda.get_device_properties(0).total_memory)
vggt = VGGT(local_file(config.WEIGHTS["vggt_omega"]), torch.device("cuda"))
for path in sys.argv[1:]:
    pixels = vggt_pixels(load_views([path]))
    with torch.no_grad():
        geometry = vggt(pixels)
    confidence = geometry.confidence.float()
    finite = torch.isfinite(confidence)
    values = confidence[finite]
    quantiles = torch.quantile(values.flatten()[:: max(1, values.numel() // 100000)],
                               torch.tensor([0.0, 0.1, 0.5, 0.9, 1.0], device=values.device))
    print(f"{path}: input {tuple(pixels.shape)}, confidence finite {finite.float().mean():.3f}, "
          f"quantiles(0,.1,.5,.9,1) {[round(q, 3) for q in quantiles.tolist()]}, "
          f"> {config.CONF_THRESHOLD}: {(values > config.CONF_THRESHOLD).float().mean():.4f}",
          flush=True)
    for name in ("depth", "points", "world_points"):
        value = getattr(geometry, name, None)
        if isinstance(value, torch.Tensor):
            print(f"  {name}: shape {tuple(value.shape)}, finite {torch.isfinite(value).float().mean():.3f}")
print("fields:", [f for f in dir(geometry) if not f.startswith("_")])
