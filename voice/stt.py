"""Speech to text for the voice evals (#14): faster-whisper large-v3-turbo, loaded on first use.

Ported from Holly (I:/Repos/Holly/app/stt.py): the model, the English-only settings and the 16 kHz float array that
faster-whisper wants (its own decode_audio breaks with the installed `av`, Phase 0 S3). Holly's hotwords and
noise-hallucination filters are left out: the eval must see what Whisper heard, not a cleaned-up version.

Nothing loads at import or at startup, so normal play pays nothing for it. `unload` frees the model's VRAM (for /park).
"""

from __future__ import annotations

import io
import threading
import time

import numpy as np
import torch  # noqa: F401  (puts PyTorch's cuBLAS and cuDNN DLLs on the path for CTranslate2)

MODEL = "large-v3-turbo"  # cached as mobiuslabsgmbh/faster-whisper-large-v3-turbo in HF_HOME
DEVICE = "cuda"
COMPUTE_TYPE = "int8_float16"  # Holly's choice; ~1.6 GB
SAMPLE_RATE = 16_000  # what Whisper reads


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
    def __init__(self) -> None:
        self._model = None
        self._lock = threading.Lock()

    @property
    def loaded(self) -> bool:
        return self._model is not None

    def _load(self):
        from faster_whisper import WhisperModel

        if self._model is None:
            self._model = WhisperModel(MODEL, device=DEVICE, compute_type=COMPUTE_TYPE)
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
            )
            text = " ".join(segment.text.strip() for segment in segments).strip()
        return {
            "text": text,
            "audio_seconds": round(len(audio) / SAMPLE_RATE, 2),
            "seconds": round(time.perf_counter() - started, 2),
        }
