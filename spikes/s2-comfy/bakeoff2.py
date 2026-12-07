"""Image quality bake-off: FLUX.2 klein 4B (4 and 8 steps) vs FLUX.3 klein (16 steps), engraving style,
each with its own portraits as references. Then Gemma 4 vision scores every scene for anatomy errors.

    python spikes/s2-comfy/bakeoff2.py generate   # needs ComfyUI on 8188 (LLM may be unloaded)
    python spikes/s2-comfy/bakeoff2.py score      # needs Gemma loaded in LM Studio (ComfyUI models freed)
    python spikes/s2-comfy/bakeoff2.py sheet
"""

from __future__ import annotations

import base64
import json
import statistics
import sys
import time
import urllib.request
from pathlib import Path

import klein
import klein3
from klein import run, upload
from bakeoff import MIRA, BRAM, SCENES

OUT = Path(__file__).parent / "out" / "bakeoff2"
STYLE = ("hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, "
         "old fairy-tale book plate, no text, no lettering, no signature")
SEEDS = (100, 101)

MODELS = {
    "f2-4": lambda p, s, refs, w=1024, h=768: klein.graph(p, s, w, h, refs),
    "f2-8": lambda p, s, refs, w=1024, h=768: _f2(p, s, refs, w, h, steps=8),
    "f3-16": lambda p, s, refs, w=1024, h=768: klein3.graph(p, s, w, h, refs),
}


def _f2(p, s, refs, w, h, steps):
    g = klein.graph(p, s, w, h, refs)
    for n in g.values():
        if n["class_type"] == "Flux2Scheduler":
            n["inputs"]["steps"] = steps
    return g


def ref_words(model: str) -> tuple[str, str]:
    return ("<ref_image_0>", "<ref_image_1>") if model.startswith("f3") else ("image 1", "image 2")


def generate(*only: str) -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    tf = OUT / "timings.json"
    log = json.loads(tf.read_text()) if tf.exists() else {}
    for model, build in MODELS.items():
        if only and model not in only:
            continue
        run(build("a lantern on a table", 1, [], 512, 512), OUT / f"warm-{model}.png")
        portraits = []
        for who, desc in (("mira", MIRA), ("bram", BRAM)):
            f = OUT / f"{model}-portrait-{who}.png"
            run(build(f"Full-length character portrait, standing, plain parchment background, facing the viewer. {desc}. Style: {STYLE}.", 7, [], 768, 1024), f)
            portraits.append(upload(f))
        a, b = ref_words(model)
        times = []
        for i, scene in enumerate(SCENES):
            for seed in SEEDS:
                prompt = (f"{scene}. Mira is the halfling woman in {a}; Bram is the man in {b}; keep their faces, hair, "
                          f"clothes and equipment exactly as in the references. Clear, natural anatomy: each person has two arms, "
                          f"two hands and two legs. Style: {STYLE}.")
                f = OUT / f"{model}-scene{i}-{seed}.png"
                t = run(build(prompt, seed, portraits), f)
                times.append(t)
                print(model, i, seed, f"{t:.2f}s", flush=True)
        log[model] = {"median_s": statistics.median(times), "max_s": max(times)}
    tf.write_text(json.dumps(log, indent=2))
    print(json.dumps(log, indent=2))


ACTION_SCENES = (2, 4, 5)  # wolf, cliff, bridge


def action(*mps: str) -> None:
    """FLUX.3 action scenes with smaller reference images, reusing the f3-16 portraits.
    Run with TE_DEVICE=cpu. Output: f3-16-mp<NN>-scene<i>-<seed>.png"""
    portraits = [upload(OUT / f"f3-16-portrait-{who}.png") for who in ("mira", "bram")]
    a, b = ref_words("f3")
    for mp in map(float, mps or ("0.25", "0.5")):
        tag = f"f3-16-mp{int(mp * 100):02d}"
        for i in ACTION_SCENES:
            for seed in SEEDS:
                prompt = (f"{SCENES[i]}. Mira is the halfling woman in {a}; Bram is the man in {b}; keep their faces, hair, "
                          f"clothes and equipment exactly as in the references. Clear, natural anatomy: each person has two arms, "
                          f"two hands and two legs. Style: {STYLE}.")
                t = run(klein3.graph(prompt, seed, refs=portraits, ref_mp=mp), OUT / f"{tag}-scene{i}-{seed}.png")
                print(tag, i, seed, f"{t:.2f}s", flush=True)


HINT = "Show the action in mid-movement, seen from the side, not posing for the viewer. "


def staging(tag: str, crop: str = "0", desc: str = "0") -> None:
    """Action scenes with the staging hint, refs at 0.5 MP. crop = fraction of the portrait height kept from the
    top (0 = full portrait); desc = 1 pastes the MIRA/BRAM visual descriptions. Output: f3-16-<tag>-scene<i>-<seed>.png
    Phase 0 runs: hint (crop 0, desc 0), crop (crop 0.5, desc 0), cropdesc (crop 0.5, desc 1)."""
    from PIL import Image
    frac, with_desc = float(crop), desc == "1"
    refs = []
    for who in ("mira", "bram"):
        src = OUT / f"f3-16-portrait-{who}.png"
        if frac:
            im = Image.open(src)
            src = OUT / f"crop{int(frac * 100)}-{who}.png"
            im.crop((0, 0, im.width, int(im.height * frac))).save(src)
        refs.append(upload(src))
    who_text = f" {MIRA}. {BRAM}." if with_desc else ""
    for i in ACTION_SCENES:
        for seed in SEEDS:
            prompt = (f"{SCENES[i]}. {HINT}Mira is the halfling woman in <ref_image_0>; Bram is the man in <ref_image_1>; "
                      f"keep their faces, hair, clothes and equipment.{who_text} Clear, natural anatomy. Style: {STYLE}.")
            t = run(klein3.graph(prompt, seed, refs=refs, ref_mp=0.5), OUT / f"f3-16-{tag}-scene{i}-{seed}.png")
            print(tag, i, seed, f"{t:.2f}s", flush=True)


def staging_sheet(*tags: str) -> None:
    """One sheet per tag: rows wolf/cliff/bridge, columns seeds."""
    from PIL import Image
    W, H = 512, 384
    for tag in tags:
        img = Image.new("RGB", (W * len(SEEDS), H * len(ACTION_SCENES)), "white")
        for r, i in enumerate(ACTION_SCENES):
            for c, s in enumerate(SEEDS):
                img.paste(Image.open(OUT / f"f3-16-{tag}-scene{i}-{s}.png").resize((W - 4, H - 4)), (c * W, r * H))
        img.save(OUT / f"action-{tag}-sheet.jpg", quality=85)


JUDGE = """You are checking an illustration for drawing errors before it goes into a printed storybook.
The scene should show exactly two people: Mira (a small halfling woman, copper-red hair, green hooded cloak) and Bram (a tall grey-bearded man in a steel breastplate with a round shield).
Look closely at hands, arms, legs, feet, shields, ropes and weapons. Count clear errors such as: a limb merging into an object, extra or missing limbs or fingers, feet or legs tangled or fused, a hand gripping nothing or passing through an object, a third person or missing person, a face badly distorted.
You are also told the scene the picture is meant to show. action_shown is true only if each person is visibly doing what the scene says (climbing, holding the rope, raising the shield, ducking, gripping the ropes and so on); people merely standing or posing near the props is false.
Return JSON."""

SCHEMA = {"type": "object", "additionalProperties": False, "required": ["errors", "people_ok", "action_shown", "notes"],
          "properties": {"errors": {"type": "integer", "minimum": 0, "maximum": 10},
                         "people_ok": {"type": "boolean"},
                         "action_shown": {"type": "boolean"},
                         "notes": {"type": "string"}}}


def score(out_name: str = "scores2.json", *prefixes: str) -> None:
    """Judge v2 (adds action_shown). Writes to a new file so the v1 scores stay as recorded."""
    rows = {}
    for f in sorted(OUT.glob("*-scene*.png")):
        if prefixes and not f.name.startswith(prefixes):
            continue
        scene = SCENES[int(f.name.split("-scene")[1].split("-")[0])]
        b64 = base64.b64encode(f.read_bytes()).decode()
        body = {"model": "google/gemma-4-26b-a4b-qat", "reasoning_effort": "none", "temperature": 0.0,
                "messages": [{"role": "system", "content": JUDGE},
                             {"role": "user", "content": [{"type": "text", "text": f"The scene: {scene}. Check this illustration."},
                                                          {"type": "image_url", "image_url": {"url": f"data:image/png;base64,{b64}"}}]}],
                "response_format": {"type": "json_schema", "json_schema": {"name": "check", "strict": True, "schema": SCHEMA}}}
        req = urllib.request.Request("http://127.0.0.1:1234/v1/chat/completions", data=json.dumps(body).encode(),
                                     headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req) as r:
            v = json.loads(json.loads(r.read())["choices"][0]["message"]["content"])
        rows[f.name] = v
        print(f.name, v["errors"], v["people_ok"], v["action_shown"], v["notes"][:90], flush=True)
    (OUT / out_name).write_text(json.dumps(rows, indent=2))
    for model in sorted({k.split("-scene")[0] for k in rows}):
        vs = [v for k, v in rows.items() if k.startswith(model + "-scene")]
        print(model, "mean errors", round(statistics.mean(v["errors"] for v in vs), 2),
              "people ok", sum(v["people_ok"] for v in vs), "/", len(vs),
              "action shown", sum(v["action_shown"] for v in vs), "/", len(vs))


def sheet() -> None:
    from PIL import Image, ImageDraw
    scores = json.loads((OUT / "scores.json").read_text()) if (OUT / "scores.json").exists() else {}
    W, H = 400, 300
    cols = [(m, s) for m in MODELS for s in SEEDS]
    img = Image.new("RGB", (W * len(cols), H * (len(SCENES) + 1) + 30), "white")
    d = ImageDraw.Draw(img)
    for c, (m, s) in enumerate(cols):
        d.text((c * W + 6, 8), f"{m}  seed {s}", fill="black")
        for who_i, who in enumerate(("mira", "bram")):
            if s == SEEDS[0]:
                p = Image.open(OUT / f"{m}-portrait-{who}.png").resize((W // 2 - 4, H - 4))
                img.paste(p, (c * W + who_i * (W // 2), 30))
    for r in range(len(SCENES)):
        for c, (m, s) in enumerate(cols):
            name = f"{m}-scene{r}-{s}.png"
            img.paste(Image.open(OUT / name).resize((W - 4, H - 4)), (c * W, 30 + (r + 1) * H))
            if name in scores:
                d.rectangle((c * W, 30 + (r + 1) * H, c * W + 60, 30 + (r + 1) * H + 16), fill="white")
                d.text((c * W + 4, 30 + (r + 1) * H + 2), f"err {scores[name]['errors']}", fill="red")
    img.save(OUT / "sheet.jpg", quality=80)
    print(OUT / "sheet.jpg")


if __name__ == "__main__":
    {"generate": generate, "action": action, "staging": staging, "staging_sheet": staging_sheet,
     "score": score, "sheet": sheet}[sys.argv[1]](*sys.argv[2:])
