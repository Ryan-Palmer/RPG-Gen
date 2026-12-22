"""What StrayTail (#291) would cut from saved WAVs, each taken as one line. CPU only: no VRAM, no sidecar.

A file with its words beside it (<name>.txt) is always transcribed, and listed when Whisper hears it end differently;
any file that is cut is transcribed before and after.

Run: voice/.venv/Scripts/python.exe voice/check_tails.py "<glob>" ...
"""

from __future__ import annotations

import io
import re
import sys
from difflib import SequenceMatcher
from glob import glob
from pathlib import Path

import numpy as np
import soundfile as sf

import engine
import stt

whisper = stt.Transcriber(stt.PLAY_DEVICE, stt.PLAY_COMPUTE_TYPE, stt.PLAY_CPU_THREADS)


def heard(sound: np.ndarray, rate: int) -> str:
    wav = io.BytesIO()
    sf.write(wav, sound, rate, format="WAV")
    return whisper.transcribe(stt.decode_wav(wav.getvalue()))["text"]


def words(text: str) -> list[str]:
    return re.findall(r"[a-z0-9']+", text.lower())


def ending(expected: str, got: str) -> str:
    """How what was heard ends against the text: "extra" words after its last, "lost" words of it, or neither."""
    want, have = words(expected), words(got)
    last = SequenceMatcher(a=want, b=have, autojunk=False).get_opcodes()[-1]
    return {"insert": "extra", "delete": "lost", "replace": "differs", "equal": ""}[last[0]]


def main(patterns: list[str]) -> None:
    paths = [Path(p) for pattern in patterns for p in sorted(glob(pattern))]
    cut = 0
    for path in paths:
        sound, rate = sf.read(path, dtype="float32", always_2d=True)
        sound = sound.mean(axis=1)
        tail = engine.StrayTail(rate)
        kept = [tail.feed(sound[at:at + 7_680]) for at in range(0, len(sound), 7_680)]
        out = np.concatenate(kept) if kept else sound
        text = path.with_suffix(".txt")
        expected = text.read_text(encoding="utf-8") if text.exists() else None
        is_cut = len(out) < len(sound)
        if not is_cut and expected is None:
            continue
        before = heard(sound, rate)
        after = heard(out, rate) if is_cut else before
        cut += is_cut
        was, now = (ending(expected, before), ending(expected, after)) if expected else ("", "")
        if is_cut or was:
            print(f"{'CUT' if is_cut else 'kept'} {path.name}: {(len(sound) - len(out)) / rate:.2f} s; "
                  f"ending {was or 'as written'} -> {now or 'as written'}")
            print(f"  text:   {expected}\n  before: {before}\n  after:  {after}", flush=True)
    print(f"{len(paths)} files, {cut} cut")


if __name__ == "__main__":
    main(sys.argv[1:])
