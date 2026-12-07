"""Phase 0 S4 follow-up: run real turns in the chosen VRAM layout and measure each stage.

Turn: narrate (Gemma) -> illustrate (FLUX.3, voice parked) -> free FLUX.3 (poll until VRAM drops)
      -> unpark voice -> speak the whole narration (saved as WAV) -> park voice.
Needs: LM Studio (Gemma loaded), ComfyUI on 8188, voice sidecar on 8766. Stdlib only.

    python spikes/s4-contention/layout.py [turns]
"""

from __future__ import annotations

import json
import subprocess
import sys
import threading
import time
import urllib.request
import wave
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parents[1] / "s2-comfy"))
import klein3  # noqa: E402
from klein import run, upload  # noqa: E402

OUT = Path(__file__).parent / "out" / "layout"
LLM = "http://127.0.0.1:1234/v1/chat/completions"
VOICE = "http://127.0.0.1:8766"
COMFY = "http://127.0.0.1:8188"
STYLE = "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate, no text, no lettering, no signature"
BEATS = [
    "Mira climbs the slick cliff in the rain while Bram holds the rope below. She reaches the ledge, scraped but alive.",
    "In the cave above the ledge, Mira finds an old iron-bound chest, and Bram squeezes in after her, shield raised.",
    "The chest springs open with a click; inside lies a silver compass whose needle points not north, but down.",
]


def vram() -> int:
    return int(subprocess.run(["nvidia-smi", "--query-gpu=memory.used", "--format=csv,noheader,nounits"],
                              capture_output=True, text=True).stdout.strip())


class Peak:
    def __init__(self):
        self.mb = 0
        self._on = threading.Event()

    def __enter__(self):
        self.mb = vram()
        self._on.set()
        threading.Thread(target=self._run, daemon=True).start()
        return self

    def _run(self):
        while self._on.is_set():
            self.mb = max(self.mb, vram())
            time.sleep(0.1)

    def __exit__(self, *a):
        self._on.clear()
        time.sleep(0.15)


def post(url: str, body: dict | None = None) -> dict:
    req = urllib.request.Request(url, data=json.dumps(body or {}).encode(), headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        raw = r.read()
    return json.loads(raw) if raw else {}


def narrate(beat: str) -> tuple[str, dict]:
    body = {"model": "google/gemma-4-26b-a4b-qat", "reasoning_effort": "none", "stream": True, "temperature": 0.9,
            "messages": [{"role": "system", "content": "You narrate an illustrated fantasy storybook for an old storyteller to read aloud. About 120 words, plain prose, no headings or lists."},
                         {"role": "user", "content": beat}]}
    req = urllib.request.Request(LLM, data=json.dumps(body).encode(), headers={"Content-Type": "application/json"})
    t = time.perf_counter(); first = None; parts = []
    with urllib.request.urlopen(req) as r:
        for line in r:
            line = line.decode().strip()
            if not line.startswith("data:") or line.endswith("[DONE]"):
                continue
            d = json.loads(line[5:])["choices"][0]["delta"].get("content") or ""
            if d and first is None:
                first = time.perf_counter() - t
            parts.append(d)
    text = "".join(parts).strip()
    return text, {"first_text_s": round(first, 3), "total_s": round(time.perf_counter() - t, 3), "words": len(text.split())}


def free_comfy(idle_before: int) -> dict:
    t = time.perf_counter()
    post(f"{COMFY}/free", {"unload_models": True, "free_memory": True})
    while vram() > idle_before + 1500 and time.perf_counter() - t < 20:  # wait until the memory is really released
        time.sleep(0.1)
    return {"free_s": round(time.perf_counter() - t, 2), "vram_after_mb": vram()}


def speak(text: str, wav_path: Path) -> dict:
    t = time.perf_counter(); first = None; pcm = bytearray()
    req = urllib.request.Request(f"{VOICE}/speak", data=json.dumps({"text": text, "trim_lead": True}).encode(),
                                 headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req) as r:
        while chunk := r.read(8192):
            if first is None:
                first = time.perf_counter() - t
            pcm += chunk
    with wave.open(str(wav_path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(48000); w.writeframes(bytes(pcm))
    audio_s = len(pcm) / 2 / 48000
    total = time.perf_counter() - t
    return {"first_audio_s": round(first, 3), "audio_s": round(audio_s, 2), "total_s": round(total, 2), "realtime_x": round(audio_s / total, 2)}


def main(turns: int) -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    s2 = Path(__file__).parents[1] / "s2-comfy" / "out" / "bakeoff2"
    refs = [upload(s2 / "f3-16-portrait-mira.png"), upload(s2 / "f3-16-portrait-bram.png")]
    post(f"{VOICE}/park")
    post(f"{COMFY}/free", {"unload_models": True, "free_memory": True}); time.sleep(3)
    report = []
    for i in range(turns):
        beat = BEATS[i % len(BEATS)]
        row = {"turn": i, "idle_before_mb": vram()}
        with Peak() as p:
            text, row["narrate"] = narrate(beat)
        row["narrate"]["peak_mb"] = p.mb
        prompt = (f"{beat} Mira is the halfling woman in <ref_image_0>; Bram is the man in <ref_image_1>; keep their faces, hair, clothes "
                  f"and equipment. Style: {STYLE}.")
        with Peak() as p:
            ti = time.perf_counter()
            run(klein3.graph(prompt, seed=200 + i, refs=refs), OUT / f"turn{i}.png")
            row["image"] = {"total_s": round(time.perf_counter() - ti, 2)}
        row["image"]["peak_mb"] = p.mb
        row["free"] = free_comfy(row["idle_before_mb"])
        with Peak() as p:
            u = post(f"{VOICE}/unpark")
            row["voice"] = {"unpark_s": u.get("seconds")}
            row["voice"].update(speak(text, OUT / f"turn{i}.wav"))
            pk = post(f"{VOICE}/park")
            row["voice"]["park_s"] = pk.get("seconds")
        row["voice"]["peak_mb"] = p.mb
        row["idle_after_mb"] = vram()
        (OUT / f"turn{i}.txt").write_text(text, encoding="utf-8")
        report.append(row)
        print(json.dumps(row), flush=True)
    (OUT / "report.json").write_text(json.dumps(report, indent=2))


if __name__ == "__main__":
    main(int(sys.argv[1]) if len(sys.argv) > 1 else 3)
