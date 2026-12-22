"""Speech to text with faster-whisper large-v3-turbo, loaded on first use. Two transcribers (server.py):

- the voice evals (#14): on the GPU, and unfiltered, since the eval must see what Whisper heard;
- dictation in play (#45): on the CPU, so it adds no VRAM beside Gemma, FLUX.3 and VoxCPM2 (the reader speaks while
  the last page's picture is drawn). Silence is cut out first (the Silero VAD that ships with faster-whisper), and a
  transcript that is only one of Whisper's stock lines for noise is dropped.

Ported from Holly (I:/Repos/Holly/app/stt.py): the model, the English-only settings and the 16 kHz float array that
faster-whisper wants (its own decode_audio breaks with the installed `av`, Phase 0 S3).

Nothing loads at import or at startup, so a game without them pays nothing. `unload` frees the model (for /park).
"""

from __future__ import annotations

import io
import re
import struct
import threading
import time

import numpy as np
import torch  # noqa: F401  (puts PyTorch's cuBLAS and cuDNN DLLs on the path for CTranslate2)

MODEL = "large-v3-turbo"  # cached as mobiuslabsgmbh/faster-whisper-large-v3-turbo in HF_HOME
DEVICE = "cuda"
COMPUTE_TYPE = "int8_float16"  # Holly's choice; ~1.6 GB
SAMPLE_RATE = 16_000  # what Whisper reads
# Dictation in play (#45). int8 is converted from the cached files at load: nothing new is downloaded.
PLAY_DEVICE = "cpu"
PLAY_COMPUTE_TYPE = "int8"
PLAY_CPU_THREADS = 8  # 4, 8 and 16 timed about the same (4-5 s an utterance)
# Whisper's stock lines for breath or noise (Holly's list), dropped only when one is the whole transcript.
STOCK_LINES = {"you", "thanks for watching", "thank you for watching", "uh", "um", "hmm"}


# The longest recording /dictate takes: a 44-byte header and 31 s of 16 kHz 16-bit mono (server Dictation.maxBytes).
DICTATION_MAX_BYTES = 44 + 16_000 * 2 * 31


def is_dictation_wav(data: bytes) -> bool:
    """Is `data` the page's own WAV: the 44-byte header of 16 kHz mono 16-bit PCM, then its samples? Another rate could
    make a few bytes into hours of audio when resampled."""
    if len(data) < 44:
        return False
    header = struct.pack("<4sI8sIHHIIHH4sI", b"RIFF", len(data) - 8, b"WAVEfmt ", 16, 1, 1, 16_000, 32_000, 2, 16,
                         b"data", len(data) - 44)
    return bytes(data[:44]) == header


def stock_line(text: str) -> bool:
    return re.sub(r"[^\w\s]", "", text).strip().lower() in STOCK_LINES


def decode_wav(data: bytes) -> np.ndarray:
    """WAV bytes (any rate, any channel count) as mono float32 at 16 kHz. ValueError if it is no readable audio."""
    import soundfile as sf
    import torchaudio.functional as taf

    try:
        samples, rate = sf.read(io.BytesIO(data), dtype="float32", always_2d=True)
    except Exception as error:  # soundfile raises its own error type for a bad file
        raise ValueError(f"not readable audio: {error}") from error
    mono = samples.mean(axis=1)
    if rate != SAMPLE_RATE:
        mono = taf.resample(torch.from_numpy(mono), rate, SAMPLE_RATE).numpy()
    return np.ascontiguousarray(mono, dtype=np.float32)


class Transcriber:
    def __init__(self, device: str = DEVICE, compute_type: str = COMPUTE_TYPE, cpu_threads: int = 0,
                 filtered: bool = False) -> None:
        self.device, self.compute_type, self.cpu_threads = device, compute_type, cpu_threads
        self.filtered = filtered
        self._model = None
        self._lock = threading.Lock()

    @property
    def loaded(self) -> bool:
        return self._model is not None

    def _load(self):
        from faster_whisper import WhisperModel

        if self._model is None:
            self._model = WhisperModel(MODEL, device=self.device, compute_type=self.compute_type,
                                       cpu_threads=self.cpu_threads)
        return self._model

    def unload(self) -> None:
        """Drop the model (it cannot be moved to RAM as VoxCPM2 is); the next transcription loads it again."""
        import gc

        with self._lock:
            self._model = None
        gc.collect()
        torch.cuda.empty_cache()

    def transcribe(self, audio: np.ndarray) -> dict:
        """The text Whisper hears in `audio` (mono float32, 16 kHz), and how long it took (model load included)."""
        started = time.perf_counter()
        with self._lock:
            model = self._load()
            # Greedy and without temperature fallback, so the same audio always gives the same words. Timestamps stay
            # on: a page is longer than 30 s, and Whisper then seeks window to window at a pause, not mid-word.
            segments, _ = model.transcribe(
                audio,
                language="en",
                beam_size=1,
                temperature=0.0,
                condition_on_previous_text=False,
                vad_filter=self.filtered,
            )
            text = " ".join(segment.text.strip() for segment in segments).strip()
        if self.filtered and stock_line(text):
            text = ""
        return {
            "text": text,
            "audio_seconds": round(len(audio) / SAMPLE_RATE, 2),
            "seconds": round(time.perf_counter() - started, 2),
        }
