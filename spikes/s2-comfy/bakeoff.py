"""Spike S2 runs: timings, art-style samples, and a character-consistency set.

    python spikes/s2-comfy/bakeoff.py styles       # 4 art styles x 1 scene (for Ryan to pick)
    python spikes/s2-comfy/bakeoff.py consistency  # portraits, then 6 scenes: refs vs text-only
Outputs go to spikes/s2-comfy/out/ with an index.html contact sheet.
"""

from __future__ import annotations

import html
import json
import statistics
import sys
from pathlib import Path

from klein import graph, run, upload

OUT = Path(__file__).parent / "out"

STYLES = {
    "watercolour": "storybook illustration, loose watercolour and ink, soft washes, visible paper texture, warm muted palette",
    "gouache": "classic children's book illustration, opaque gouache painting, rich colour, gentle lighting, painterly brushwork",
    "engraving": "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book",
    "oil": "epic fantasy oil painting, dramatic chiaroscuro, rich detailed brushwork, golden-age book plate",
}

MIRA = "Mira, a young halfling rogue with short copper-red hair, freckles, green hooded cloak, brown leather jerkin, a dagger at her belt"
BRAM = "Bram, a tall broad human fighter in his forties, close-cropped grey beard, scar across his left eyebrow, dented steel breastplate over a blue tunic, round shield"

SCENES = [
    "Mira and Bram stand at the edge of a misty pine forest at dawn, looking at a crumbling stone signpost",
    "Mira picks the lock of an iron-bound chest in a candlelit cellar while Bram keeps watch at the door",
    "Bram raises his shield against a snarling grey wolf in deep snow as Mira ducks behind him",
    "Mira and Bram sit by a campfire under the stars, sharing bread, the fire lighting their faces",
    "Mira climbs a slick cliff face in the rain while Bram holds the rope below",
    "Mira and Bram cross a rope bridge over a misty gorge, Bram gripping the ropes tightly",
]


def sheet(rows: list[tuple[str, list[tuple[str, str]]]], title: str) -> None:
    body = "".join(
        f"<h3>{html.escape(label)}</h3><div style='display:flex;gap:8px;flex-wrap:wrap'>"
        + "".join(f"<figure style='margin:0;width:300px'><img src='{f}' style='width:300px'><figcaption><small>{html.escape(c)}</small></figcaption></figure>" for f, c in imgs)
        + "</div>" for label, imgs in rows)
    (OUT / f"{title}.html").write_text(f"<!doctype html><meta charset=utf-8><title>{title}</title><body style='font-family:sans-serif'>{body}", encoding="utf-8")


def styles() -> None:
    scene = SCENES[0] + f". {MIRA}. {BRAM}."
    run(graph("a lantern on a table", seed=1, width=512, height=512), OUT / "warmup.png")  # load models
    times, imgs = [], []
    for name, style in STYLES.items():
        for seed in (11, 12):
            f = f"style-{name}-{seed}.png"
            t = run(graph(f"{scene} Style: {style}.", seed=seed), OUT / f)
            times.append(t); imgs.append((f, f"{name} (seed {seed}) {t:.1f}s"))
            print(f, f"{t:.2f}s", flush=True)
    sheet([(n, [i for i in imgs if i[0].startswith(f"style-{n}-")]) for n in STYLES], "styles")
    print(json.dumps({"t2i_1024x768_s": {"median": statistics.median(times), "max": max(times)}}))


def consistency(style_name: str = "gouache") -> None:
    style = STYLES[style_name]
    run(graph("a lantern on a table", seed=1, width=512, height=512), OUT / "warmup.png")
    portraits = {}
    for who, desc in (("mira", MIRA), ("bram", BRAM)):
        f = OUT / f"portrait-{who}.png"
        t = run(graph(f"Character portrait, head and shoulders, plain parchment background, facing the viewer. {desc}. Style: {style}.", seed=7, width=768, height=1024), f)
        portraits[who] = upload(f)
        print(f.name, f"{t:.2f}s", flush=True)
    rows, t_ref, t_txt = [], [], []
    for i, scene in enumerate(SCENES):
        text = f"{scene}. {MIRA}. {BRAM}. Style: {style}."
        a = f"scene{i}-text.png"; ta = run(graph(text, seed=100 + i), OUT / a); t_txt.append(ta)
        refprompt = (f"{scene}. Mira is the halfling woman from image 1; Bram is the man from image 2; keep their faces, hair and clothes exactly. Style: {style}.")
        b = f"scene{i}-refs.png"; tb = run(graph(refprompt, seed=100 + i, refs=[portraits["mira"], portraits["bram"]]), OUT / b); t_ref.append(tb)
        rows.append((scene, [(a, f"text only {ta:.1f}s"), (b, f"2 portrait refs {tb:.1f}s")]))
        print(i, f"text {ta:.2f}s refs {tb:.2f}s", flush=True)
    rows.insert(0, ("portraits", [("portrait-mira.png", "Mira"), ("portrait-bram.png", "Bram")]))
    sheet(rows, f"consistency-{style_name}")
    print(json.dumps({"text_only_s": statistics.median(t_txt), "two_refs_s": statistics.median(t_ref)}))


if __name__ == "__main__":
    {"styles": styles, "consistency": lambda: consistency(*sys.argv[2:])}[sys.argv[1]]()
