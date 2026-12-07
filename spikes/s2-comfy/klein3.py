"""FLUX.3 klein (distilled, int8) graph in API format, from the official template
image_flux3_klein_distilled_image_edit (prompt upsampler and layout boxes left out).

  text -> CLIPTextEncode(flux3) ; ZeroOut -> negative
  ReferenceMultiLatent(positive, negative, vae, images...) when there are references
  KSampler(steps 16, cfg 1, euler, simple) on EmptyFlux2LatentImage -> VAEDecode
References are cited in the prompt as <ref_image_0>, <ref_image_1>, ...
"""

from __future__ import annotations

UNET = "flux3-image-klein-int8-convrot.safetensors"
CLIP = "qwen3vl_4b_int8_convrot.safetensors"
VAE = "flux2-vae.safetensors"
import os
TE_DEVICE = os.environ.get("TE_DEVICE", "default")  # "cpu" keeps the text encoder in system RAM


def graph(prompt: str, seed: int, width: int = 1024, height: int = 768, refs: list[str] = (),
          steps: int = 16, prefix: str = "rpggen3", ref_latent: bool = False, ref_mp: float = 1.0) -> dict:
    g: dict[str, dict] = {}

    def node(cls: str, **inputs) -> list:
        nid = str(len(g) + 1)
        g[nid] = {"class_type": cls, "inputs": inputs}
        return [nid, 0]

    unet = node("UNETLoader", unet_name=UNET, weight_dtype="default")
    clip = node("CLIPLoader", clip_name=CLIP, type="flux3", device=TE_DEVICE)
    vae = node("VAELoader", vae_name=VAE)
    pos = node("CLIPTextEncode", clip=clip, text=prompt)
    neg = node("ConditioningZeroOut", conditioning=pos)
    latent = node("EmptyFlux2LatentImage", width=width, height=height, batch_size=1)
    if refs:
        inputs = {"positive": pos, "negative": neg, "vae": vae, "resolution": "resize", "resolution.megapixels": ref_mp}
        for i, ref in enumerate(refs):
            inputs[f"images.image{i}"] = node("LoadImage", image=ref)
        rml = node("ReferenceMultiLatent", **inputs)
        pos, neg = [rml[0], 0], [rml[0], 1]
        if ref_latent:
            latent = [rml[0], 2]
    out = node("KSampler", model=unet, positive=pos, negative=neg, latent_image=latent, seed=seed, steps=steps,
               cfg=1.0, sampler_name="euler", scheduler="simple", denoise=1.0)
    image = node("VAEDecode", samples=out, vae=vae)
    node("SaveImage", images=image, filename_prefix=prefix)
    return g
