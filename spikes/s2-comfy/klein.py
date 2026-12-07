"""Spike S2: FLUX.2 klein 4B (distilled) through ComfyUI's HTTP API, in API format.

Builds the graphs from the official template "image_flux2_klein_image_edit_4b_distilled"
(UI format, subgraphs) flattened by hand:
  text -> CLIPTextEncode -> [ReferenceLatent(VAEEncode(ref_i))]* -> positive
  ZeroOut(text)          -> [ReferenceLatent(VAEEncode(ref_i))]* -> negative
  CFGGuider(cfg=1) + euler + Flux2Scheduler(4 steps) + RandomNoise -> SamplerCustomAdvanced -> VAEDecode
With no references it is plain text-to-image. Stdlib only.
"""

from __future__ import annotations

import json
import time
import urllib.parse
import urllib.request
import uuid
from pathlib import Path

COMFY = "http://127.0.0.1:8188"
UNET, CLIP, VAE = "flux-2-klein-4b-fp8.safetensors", "qwen_3_4b.safetensors", "flux2-vae.safetensors"


def graph(prompt: str, seed: int, width: int = 1024, height: int = 768, refs: list[str] = (), prefix: str = "rpggen") -> dict:
    g: dict[str, dict] = {}

    def node(cls: str, **inputs) -> list:
        nid = str(len(g) + 1)
        g[nid] = {"class_type": cls, "inputs": inputs}
        return [nid, 0]

    unet = node("UNETLoader", unet_name=UNET, weight_dtype="default")
    clip = node("CLIPLoader", clip_name=CLIP, type="flux2", device="default")
    vae = node("VAELoader", vae_name=VAE)
    pos = node("CLIPTextEncode", clip=clip, text=prompt)
    neg = node("ConditioningZeroOut", conditioning=pos)
    for ref in refs:  # files already uploaded to ComfyUI's input folder
        img = node("LoadImage", image=ref)
        scaled = node("ImageScaleToTotalPixels", image=img, upscale_method="nearest-exact", megapixels=1.0, resolution_steps=1)
        lat = node("VAEEncode", pixels=scaled, vae=vae)
        pos = node("ReferenceLatent", conditioning=pos, latent=lat)
        neg = node("ReferenceLatent", conditioning=neg, latent=lat)
    guider = node("CFGGuider", model=unet, positive=pos, negative=neg, cfg=1.0)
    sampler = node("KSamplerSelect", sampler_name="euler")
    sigmas = node("Flux2Scheduler", steps=4, width=width, height=height)
    noise = node("RandomNoise", noise_seed=seed)
    latent = node("EmptyFlux2LatentImage", width=width, height=height, batch_size=1)
    out = node("SamplerCustomAdvanced", noise=noise, guider=guider, sampler=sampler, sigmas=sigmas, latent_image=latent)
    image = node("VAEDecode", samples=out, vae=vae)
    node("SaveImage", images=image, filename_prefix=prefix)
    return g


def _post(path: str, body: dict) -> dict:
    req = urllib.request.Request(COMFY + path, data=json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read())


def _get(path: str):
    with urllib.request.urlopen(COMFY + path) as r:
        return r.read()


def upload(path: Path) -> str:
    """Upload an image to ComfyUI's input folder; returns the name LoadImage uses."""
    boundary = uuid.uuid4().hex
    data = path.read_bytes()
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"image\"; filename=\"{path.name}\"\r\n"
            f"Content-Type: image/png\r\n\r\n").encode() + data + f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"overwrite\"\r\n\r\ntrue\r\n--{boundary}--\r\n".encode()
    req = urllib.request.Request(COMFY + "/upload/image", data=body, headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read())["name"]


def run(g: dict, out: Path) -> float:
    """Queue, wait, download the first image to `out`. Returns seconds."""
    t = time.perf_counter()
    pid = _post("/prompt", {"prompt": g, "client_id": "rpggen-spike"})["prompt_id"]
    while True:
        h = json.loads(_get(f"/history/{pid}"))
        if pid in h:
            entry = h[pid]
            if entry.get("status", {}).get("status_str") == "error":
                raise RuntimeError(json.dumps(entry["status"])[:2000])
            if entry.get("outputs"):
                break
        time.sleep(0.05)
    took = time.perf_counter() - t
    img = next(i for o in entry["outputs"].values() for i in o.get("images", []))
    q = urllib.parse.urlencode({"filename": img["filename"], "subfolder": img["subfolder"], "type": img["type"]})
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(_get(f"/view?{q}"))
    return took
