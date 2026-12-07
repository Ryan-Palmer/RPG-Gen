"""Make narrator voice candidates from text descriptions (no reference audio).

Writes voice/data/candidates/<name>-<take>.wav plus a .txt transcript each, and
an index.html to listen to them. The chosen one is copied to
voice/data/narrator/reference.wav (+ .txt) with `--pick <file stem>`.

    voice/.venv/Scripts/python.exe voice/design.py
    voice/.venv/Scripts/python.exe voice/design.py --pick grandfather-2
"""

from __future__ import annotations

import argparse
import html
import shutil
import time
from pathlib import Path

import numpy as np
import soundfile as sf

HERE = Path(__file__).parent
OUT = HERE / "data" / "candidates"
NARRATOR = HERE / "data" / "narrator"

# What the reference clip says: ~15 s of varied storybook narration.
LINE = ("Long ago, when the roads were narrow and the forests deep, a small band of travellers "
        "set out from the village of Ashford. They carried little: a lantern, a map that did not "
        "quite agree with the land, and a promise they did not yet understand.")

VOICES = {
    "grandfather": "An elderly man, warm and gentle, slow and unhurried, a grandfather telling a bedtime story by the fire",
    "bard": "An old male storyteller with a deep, resonant, slightly gravelly voice, theatrical and expressive",
    "sage": "An aged wise man with a soft, calm, low voice, measured pacing and a hint of mystery",
    "innkeeper": "An old man with a rich, rumbling, friendly voice and a gentle British accent, like a tavern storyteller",
}
TAKES = 2


def make() -> None:
    from engine import Narrator

    OUT.mkdir(parents=True, exist_ok=True)
    n = Narrator()
    rows = []
    for name, desc in VOICES.items():
        for take in range(1, TAKES + 1):
            t = time.perf_counter()
            wav = n.design(desc, LINE)
            secs = len(wav) / n.sample_rate
            peak = float(np.max(np.abs(wav))) if wav.size else 0.0
            stem = f"{name}-{take}"
            sf.write(OUT / f"{stem}.wav", wav, n.sample_rate, subtype="PCM_16")
            (OUT / f"{stem}.txt").write_text(LINE, encoding="utf-8")
            took = time.perf_counter() - t
            rows.append((stem, desc, secs, peak, took))
            print(f"{stem}: {secs:.1f}s audio in {took:.1f}s, peak {peak:.2f}", flush=True)
    body = "".join(
        f"<tr><td><b>{s}</b><br><small>{html.escape(d)}</small></td><td><audio controls src='{s}.wav'></audio></td>"
        f"<td>{secs:.1f}s, peak {peak:.2f}</td></tr>" for s, d, secs, peak, _ in rows)
    (OUT / "index.html").write_text(
        f"<!doctype html><meta charset=utf-8><title>Narrator candidates</title>"
        f"<body style='font-family:sans-serif'><p>{html.escape(LINE)}</p><table>{body}</table>", encoding="utf-8")


def pick(stem: str) -> None:
    NARRATOR.mkdir(parents=True, exist_ok=True)
    shutil.copy(OUT / f"{stem}.wav", NARRATOR / "reference.wav")
    shutil.copy(OUT / f"{stem}.txt", NARRATOR / "reference.txt")
    (NARRATOR / "SOURCE.txt").write_text(f"{stem}: {VOICES[stem.rsplit('-', 1)[0]]}\n", encoding="utf-8")
    print(f"narrator voice set to {stem}")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--pick")
    a = ap.parse_args()
    pick(a.pick) if a.pick else make()
