# The pitch of each WAV of the listening test (#345; docs/design/npc-voices.md, 11): median of librosa's pYIN, CPU only.
#   voice/.venv/Scripts/python.exe spikes/voices-345/pitch.py <folder>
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


takes = {}
for path in sorted(Path(sys.argv[1]).glob("*.wav")):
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
