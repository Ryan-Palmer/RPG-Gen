# The pitch of each WAV of the listening test (#345; docs/design/npc-voices.md, 11): median of librosa's pYIN, CPU only.
#   voice/.venv/Scripts/python.exe spikes/voices-345/pitch.py <folder>
# On a folder boys.fsx made it gives each kept clip beside the first take of its three, and the mean of the difference.
# On a folder made with `takes` it also gives new minus old: each child's mean, their mean, and its 95% interval.
import re
import sys
from pathlib import Path

import librosa
import numpy as np


def pitch(path):
    sound, rate = librosa.load(path, sr=16000)
    found, voiced, _ = librosa.pyin(sound, fmin=60, fmax=500, sr=rate, frame_length=1024)
    return float(np.median(found[voiced]))


folder = Path(sys.argv[1])
if (folder / "kept").exists():
    gains, low = [], [0, 0]
    for path in sorted((folder / "kept").glob("*.wav")):
        kept, first = pitch(path), pitch(folder / "takes" / f"{path.stem}-1.wav")
        gains.append(kept - first)
        low = [low[0] + (kept < 200), low[1] + (first < 200)]
        print(f"{path.stem:16} kept {kept:4.0f} Hz, first take {first:4.0f} Hz")
    half = 1.96 * np.std(gains, ddof=1) / np.sqrt(len(gains))
    print(f"below 200 Hz: kept {low[0]}, first take {low[1]}, of {len(gains)}")
    print(f"kept minus first: {np.mean(gains):+.0f} Hz, 95% interval {np.mean(gains) - half:+.0f} to {np.mean(gains) + half:+.0f}")
    sys.exit()

takes = {}
for path in sorted(folder.glob("*.wav")):
    hz = pitch(path)
    print(f"{path.stem:24} {hz:4.0f} Hz")
    if match := re.fullmatch(r"(.+)-(old|new)-\d+", path.stem):
        takes.setdefault(match[1], {"old": [], "new": []})[match[2]].append(hz)

if takes:
    gains, errors = [], []
    for who, by in takes.items():
        old, new = np.array(by["old"]), np.array(by["new"])
        gains.append(new.mean() - old.mean())
        errors.append(new.var(ddof=1) / len(new) + old.var(ddof=1) / len(old))
        print(f"{who}: old {old.mean():.0f} ({len(old)}), new {new.mean():.0f} ({len(new)}), new minus old {gains[-1]:+.0f}")
    gain, half = np.mean(gains), 1.96 * np.sqrt(sum(errors)) / len(errors)
    print(f"all children: {gain:+.0f} Hz, 95% interval {gain - half:+.0f} to {gain + half:+.0f}")
