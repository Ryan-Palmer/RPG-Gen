"""Spike S4: VRAM and GPU contention with LLM + image + voice loaded together.

Runs each stage alone, then all three at once (as a turn would), sampling
nvidia-smi for peak memory. Run with the voice venv python (needs numpy only via stdlib? no: stdlib only).
    python spikes/s4-contention/contention.py
"""

from __future__ import annotations

import json
import statistics
import subprocess
import sys
import threading
import time
import urllib.request
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parents[1] / "s2-comfy"))
from klein import graph, run, upload  # noqa: E402
import klein3  # noqa: E402

OUT = Path(__file__).parent / "out"
LLM = "http://127.0.0.1:1234/v1/chat/completions"
VOICE = "http://127.0.0.1:8766/speak"
STYLE = "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book, no text, no signature"
SENTENCES = [
    "The rain came down in silver sheets as Mira found her first handhold on the cliff.",
    "Below her, Bram braced his boots against the stones and let the rope run slowly through his fists.",
    "At last she hauled herself onto the ledge, scraped and soaked, and laughed into the wind.",
]

peak = {"mb": 0}
sampling = threading.Event()


def sampler() -> None:
    while sampling.is_set():
        out = subprocess.run(["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"],
                             capture_output=True, text=True).stdout.strip()
        peak["mb"] = max(peak["mb"], int(out))
        time.sleep(0.1)


def narrate() -> dict:
    body = {"model": "google/gemma-4-26b-a4b-qat", "reasoning_effort": "none", "stream": True, "temperature": 0.9,
            "messages": [{"role": "system", "content": "You narrate an illustrated fantasy storybook. About 120 words."},
                         {"role": "user", "content": "Mira climbs the slick cliff in the rain while Bram holds the rope. She makes it. Narrate."}]}
    req = urllib.request.Request(LLM, data=json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    t = time.perf_counter(); first = None; words = 0
    with urllib.request.urlopen(req) as r:
        for line in r:
            line = line.decode().strip()
            if not line.startswith("data:") or line.endswith("[DONE]"):
                continue
            delta = json.loads(line[5:])["choices"][0]["delta"].get("content") or ""
            if delta and first is None:
                first = time.perf_counter() - t
            words += len(delta.split())
    return {"first_text_s": first, "total_s": time.perf_counter() - t, "words": words}


def speak() -> dict:
    t = time.perf_counter(); first = None; samples = 0
    for s in SENTENCES:
        req = urllib.request.Request(VOICE, data=json.dumps({"text": s, "trim_lead": first is None}).encode(),
                                     headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req) as r:
            while chunk := r.read(4096):
                if first is None:
                    first = time.perf_counter() - t
                samples += len(chunk) // 2
    audio_s = samples / 48000
    total = time.perf_counter() - t
    return {"first_audio_s": first, "total_s": total, "audio_s": audio_s, "realtime_x": audio_s / total}


USE_F3 = True


def illustrate(refs: list[str], seed: int) -> dict:
    a, b = ("<ref_image_0>", "<ref_image_1>") if USE_F3 else ("image 1", "image 2")
    prompt = (f"Mira, the halfling woman in {a}, climbs a slick cliff face in the rain while Bram, the man in {b}, "
              f"holds the rope below; keep their faces, hair and clothes. Style: {STYLE}.")
    build = klein3.graph if USE_F3 else graph
    t = run(build(prompt, seed=seed, refs=refs), OUT / f"scene-{seed}.png")
    return {"image_s": t}


def parallel(refs: list[str], seed: int) -> dict:
    res: dict = {}
    jobs = [threading.Thread(target=lambda: res.update(narrate=narrate())),
            threading.Thread(target=lambda: res.update(image=illustrate(refs, seed))),
            threading.Thread(target=lambda: res.update(voice=speak()))]
    t = time.perf_counter()
    for j in jobs: j.start()
    for j in jobs: j.join()
    res["wall_s"] = time.perf_counter() - t
    return res


def free_comfy() -> None:
    req = urllib.request.Request("http://127.0.0.1:8188/free", data=json.dumps({"unload_models": True, "free_memory": True}).encode(),
                                 headers={"Content-Type": "application/json"})
    urllib.request.urlopen(req).read()


def vram() -> int:
    return int(subprocess.run(["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"],
                              capture_output=True, text=True).stdout.strip())


def sequential(te: str) -> None:
    """narrate -> image -> voice, one at a time; with and without evicting ComfyUI's models after each image."""
    OUT.mkdir(parents=True, exist_ok=True)
    s2 = Path(__file__).parents[1] / "s2-comfy" / "out" / "bakeoff2"
    refs = [upload(s2 / "f3-16-portrait-mira.png"), upload(s2 / "f3-16-portrait-bram.png")]
    sampling.set(); threading.Thread(target=sampler, daemon=True).start()
    narrate(); illustrate(refs, 1); speak()
    rows = {"resident": [], "evict": []}
    for mode in ("resident", "evict"):
        for i in range(3):
            if mode == "evict":
                free_comfy(); time.sleep(1)
            before = vram()
            n = narrate(); im = illustrate(refs, 30 + i); v = speak()
            rows[mode].append({"narrate": n, "image": im, "voice": v, "vram_before_mb": before})
    sampling.clear()
    summary = {m: {"first_text": statistics.median(r["narrate"]["first_text_s"] for r in rs),
                   "narration": statistics.median(r["narrate"]["total_s"] for r in rs),
                   "image": statistics.median(r["image"]["image_s"] for r in rs),
                   "first_audio": statistics.median(r["voice"]["first_audio_s"] for r in rs),
                   "voice_rt_x": statistics.median(r["voice"]["realtime_x"] for r in rs),
                   "vram_before_mb": statistics.median(r["vram_before_mb"] for r in rs)} for m, rs in rows.items()}
    summary = {k: {kk: round(vv, 2) for kk, vv in v.items()} for k, v in summary.items()}
    summary["peak_vram_mb"] = peak["mb"]; summary["text_encoder"] = te
    (OUT / f"sequential-{te}.json").write_text(json.dumps({"summary": summary, "raw": rows}, indent=2))
    print(json.dumps(summary, indent=2))


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    s2 = Path(__file__).parents[1] / "s2-comfy" / "out"
    refs = [upload(s2 / "portrait-mira.png"), upload(s2 / "portrait-bram.png")]
    sampling.set(); threading.Thread(target=sampler, daemon=True).start()
    # warm everything
    narrate(); illustrate(refs, 1); speak()
    report = {"solo": [], "parallel": []}
    for i in range(3):
        report["solo"].append({"narrate": narrate(), "image": illustrate(refs, 10 + i), "voice": speak()})
    for i in range(3):
        report["parallel"].append(parallel(refs, 20 + i))
    sampling.clear()
    report["peak_vram_mb"] = peak["mb"]

    def med(rows, *path):
        vals = []
        for r in rows:
            v = r
            for p in path: v = v[p]
            vals.append(v)
        return round(statistics.median(vals), 2)

    summary = {
        "solo": {"first_text": med(report["solo"], "narrate", "first_text_s"), "narration": med(report["solo"], "narrate", "total_s"),
                 "image": med(report["solo"], "image", "image_s"), "first_audio": med(report["solo"], "voice", "first_audio_s"),
                 "voice_rt_x": med(report["solo"], "voice", "realtime_x")},
        "parallel": {"first_text": med(report["parallel"], "narrate", "first_text_s"), "narration": med(report["parallel"], "narrate", "total_s"),
                     "image": med(report["parallel"], "image", "image_s"), "first_audio": med(report["parallel"], "voice", "first_audio_s"),
                     "voice_rt_x": med(report["parallel"], "voice", "realtime_x"), "wall": med(report["parallel"], "wall_s")},
        "peak_vram_mb": peak["mb"],
    }
    (OUT / "report.json").write_text(json.dumps({"summary": summary, "raw": report}, indent=2))
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "sequential":
        sequential(sys.argv[2] if len(sys.argv) > 2 else "flux3")
    else:
        main()
