"""The narrator's voice: VoxCPM2 on the GPU, cloned from a reference clip.

Ported from Holly (I:/Repos/Holly/app/tts_voxcpm.py and tts_common.py).
The reference clip is encoded once; each sentence is generated with VoxCPM's
private `_generate_with_prompt_cache`, so voxcpm is pinned to 2.0.3.
Generation is blocking GPU code, so it runs in a worker thread and hands
float32 chunks to the event loop.
"""

from __future__ import annotations

import asyncio
import hashlib
import re
import tempfile
import threading
from collections.abc import AsyncIterator
from pathlib import Path

import numpy as np

MODEL_ID = "openbmb/VoxCPM2"
DATA_DIR = Path(__file__).parent / "data"
# VoxCPM sizes its KV caches for 8,192 tokens and attends over all of it every
# step. A sentence plus the reference needs well under 2,048 (Holly's finding).
CACHE_TOKENS = 2048
SILENCE_LEVEL = 0.01  # -40 dBFS
LEAD_IN_S = 0.02
MAX_VOICES = 16  # encoded clips kept besides the narrator's; far more than one page's speakers
_DONE = object()


def _quiet_progress_bars() -> None:
    import voxcpm.model.voxcpm2 as voxcpm2
    from tqdm import tqdm

    voxcpm2.tqdm = lambda *a, **k: tqdm(*a, **{**k, "disable": True})


class Narrator:
    def __init__(self, inference_timesteps: int = 10, compile: bool = False):
        from voxcpm import VoxCPM
        from voxcpm.model.utils import get_dtype

        _quiet_progress_bars()
        self.timesteps = inference_timesteps
        self.model = VoxCPM.from_pretrained(MODEL_ID, load_denoiser=False, optimize=False, device="cuda")
        self.tts = tts = self.model.tts_model
        dtype = get_dtype(tts.config.dtype)
        for lm in (tts.base_lm, tts.residual_lm):
            lm.kv_cache = None
            lm.setup_cache(1, CACHE_TOKENS, tts.device, dtype)
        if compile:
            tts.optimize()
        self.sample_rate = int(getattr(tts, "sample_rate", 48_000))
        self.prompt = None
        self.prompt_tokens = 0
        self.voices: dict[str, tuple[dict, int]] = {}  # other people's encoded clips (#46), by their bytes
        self._dtype = dtype
        self._reference: tuple[Path, str] | None = None
        self.parked = False
        self._lock = threading.Lock()

    # ---- reference voice
    def set_reference(self, wav: Path, text: str) -> None:
        self._reference = (wav, text)
        with self._lock:
            self.prompt, self.prompt_tokens = self._encode(wav, text)

    def _encode(self, wav: Path, text: str) -> tuple[dict, int]:
        prompt = self.tts.build_prompt_cache(
            prompt_text=text, prompt_wav_path=str(wav), reference_wav_path=str(wav))
        return prompt, (prompt["ref_audio_feat"].shape[0] + prompt["audio_feat"].shape[0]
                        + len(self.tts.text_tokenizer(text)) + 8)

    # ---- the voices of other people (#46): (WAV bytes, words) sent with the sentence, encoded once and kept until park
    def _voice(self, clip: tuple[bytes, str] | None) -> tuple[dict, int]:
        """The encoded clip, or the narrator's. Call with the lock held."""
        if clip is None:
            return self.prompt, self.prompt_tokens
        wav, text = clip
        key = hashlib.sha256(wav + text.encode("utf-8")).hexdigest()
        if key not in self.voices:
            if len(self.voices) >= MAX_VOICES:
                self.voices.clear()
            with tempfile.TemporaryDirectory(dir=DATA_DIR) as folder:
                path = Path(folder) / "clip.wav"
                path.write_bytes(wav)
                self.voices[key] = self._encode(path, text)
        return self.voices[key]

    def learn(self, clip: tuple[bytes, str]) -> None:
        """Encode a clip before its sentence is spoken, so a bad one is an error and not a broken stream."""
        if self.parked:
            self.unpark()
        with self._lock:
            self._voice(clip)

    @property
    def has_reference(self) -> bool:
        return self._reference is not None

    # ---- parking: move the model to system RAM between uses (~0.5 s each way, frees ~5.3 GB).
    # The KV caches and the encoded reference are dropped on park and rebuilt on unpark;
    # moving them across devices left stray CPU tensors (Phase 0, S4).
    def park(self) -> None:
        import torch
        with self._lock:
            if self.parked:
                return
            for lm in (self.tts.base_lm, self.tts.residual_lm):
                lm.kv_cache = None
            self.prompt = None
            self.voices.clear()
            self.tts.to("cpu")
            torch.cuda.empty_cache()
            self.parked = True

    def unpark(self) -> None:
        import torch
        with self._lock:
            if not self.parked:
                return
            self.tts.to("cuda")
            for lm in (self.tts.base_lm, self.tts.residual_lm):
                lm.setup_cache(1, CACHE_TOKENS, self.tts.device, self._dtype)
            self.parked = False
        if self._reference:
            self.set_reference(*self._reference)
        torch.cuda.synchronize()

    # ---- voice design (no reference): one whole clip
    def design(self, description: str, text: str, cfg_value: float = 2.0) -> np.ndarray:
        if self.parked:
            self.unpark()
        with self._lock:
            wav = self.model.generate(text=f"({description}){text}", cfg_value=cfg_value,
                                      inference_timesteps=self.timesteps)
        return np.asarray(wav, dtype=np.float32).reshape(-1)

    # ---- cloned streaming speech
    def _generate(self, text: str, clip: tuple[bytes, str] | None):
        prompt, prompt_tokens = self._voice(clip)
        text = re.sub(r"\s+", " ", text).strip()
        room = CACHE_TOKENS - prompt_tokens - len(self.tts.text_tokenizer(text))
        result = self.tts._generate_with_prompt_cache(
            target_text=text, prompt_cache=prompt, max_len=max(room, 16),
            inference_timesteps=self.timesteps, streaming=True)
        try:
            for wav, _, _ in result:
                yield wav.squeeze(0).cpu().numpy()
        finally:
            result.close()

    async def stream(self, text: str, trim_lead: bool = False,
                     clip: tuple[bytes, str] | None = None) -> AsyncIterator[np.ndarray]:
        if self.parked:
            self.unpark()
        if self.prompt is None:
            raise RuntimeError("No narrator reference voice set")
        chunks = self._stream(text, clip)
        if trim_lead:
            chunks = trim_leading_silence(chunks, self.sample_rate)
        async for c in chunks:
            yield c

    async def _stream(self, text: str, clip: tuple[bytes, str] | None) -> AsyncIterator[np.ndarray]:
        loop = asyncio.get_running_loop()
        queue: asyncio.Queue = asyncio.Queue()
        stop = threading.Event()

        def work() -> None:
            try:
                with self._lock:
                    for chunk in self._generate(text, clip):
                        if stop.is_set():
                            break
                        loop.call_soon_threadsafe(queue.put_nowait, np.asarray(chunk, dtype=np.float32).reshape(-1))
            except BaseException as e:  # noqa: BLE001 - re-raised in the event loop
                loop.call_soon_threadsafe(queue.put_nowait, e)
            finally:
                loop.call_soon_threadsafe(queue.put_nowait, _DONE)

        threading.Thread(target=work, name="voxcpm", daemon=True).start()
        try:
            while (item := await queue.get()) is not _DONE:
                if isinstance(item, BaseException):
                    raise item
                yield item
        finally:
            stop.set()


async def trim_leading_silence(chunks: AsyncIterator[np.ndarray], sample_rate: int) -> AsyncIterator[np.ndarray]:
    lead_in = int(LEAD_IN_S * sample_rate)
    held = np.zeros(0, dtype=np.float32)
    voiced = False
    async for chunk in chunks:
        if voiced:
            yield chunk
            continue
        held = np.concatenate([held, chunk])
        loud = np.flatnonzero(np.abs(held) > SILENCE_LEVEL)
        if loud.size:
            voiced = True
            yield held[max(0, loud[0] - lead_in):]
        else:
            held = held[-lead_in:]
    if not voiced and held.size:
        yield held


def to_pcm16(chunk: np.ndarray) -> bytes:
    return (np.clip(chunk, -1.0, 1.0) * 32767.0).astype("<i2").tobytes()
