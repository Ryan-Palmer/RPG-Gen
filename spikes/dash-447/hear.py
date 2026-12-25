"""What Whisper hears in each WAV of a folder, on the CPU, as /transcribe hears it (unfiltered): heard.tsv.
hear.py <the sidecar's folder> <folder of WAVs>"""
import sys
from pathlib import Path

sys.path.insert(0, sys.argv[1])
from stt import PLAY_COMPUTE_TYPE, PLAY_CPU_THREADS, Transcriber, decode_wav  # noqa: E402

transcriber, folder = Transcriber("cpu", PLAY_COMPUTE_TYPE, PLAY_CPU_THREADS), Path(sys.argv[2])
with open(folder / "heard.tsv", "w", encoding="utf-8") as out:
    for wav in sorted(folder.glob("*.wav")):
        out.write(f"{wav.stem}\t{transcriber.transcribe(decode_wav(wav.read_bytes()))['text']}\n")
