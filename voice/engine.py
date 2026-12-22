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
# A sound this short, this long after the last one, at the end of a line is no word of it (#291: 1.4 s, then 0.4 s).
PAUSE_S = 1.0
STRAY_S = 0.5
MAX_VOICES = 16  # encoded clips kept besides the narrator's; far more than one page's speakers
# The longest a person's clip may be (its words take about 8 s): a design that runs past it is rambling, and is refused.
MAX_CLIP_S = 20.0
MIN_WORD_S = 0.12  # nobody says a word faster: a clip shorter than this for each word stopped early
MAX_PEAK = 0.89  # -1 dBFS: a clip is never made louder than this to match the narrator
_DONE = object()


class Stopped(Exception):
    """Whoever asked for the work is gone."""


class StrayTail:
    """Holds back what may be a stray sound at the end of a line (#291): VoxCPM2 can pause and then add a sound that is no
    word of the text. `feed` gives what can be passed on; what it still holds when the line ends is the stray, and is
    never sent. Any other sound after a long pause is passed on as soon as it has run too long to be one."""

    def __init__(self, sample_rate: int):
        self.pause, self.longest = int(PAUSE_S * sample_rate), int(STRAY_S * sample_rate)
        self.quiet: int | None = None  # silent samples since the last sound; None until the first
        self.held: np.ndarray | None = None  # from the first sound after a long pause

    def feed(self, chunk: np.ndarray) -> np.ndarray:
        out = chunk[:0]
        loud = np.flatnonzero(np.abs(chunk) > SILENCE_LEVEL)
        if loud.size:
            # The first sound of the line has no pause before it, however late it starts.
            before = loud[0] - 1 if self.quiet is None else -1 - self.quiet
            after_pause = loud[np.diff(loud, prepend=before) > self.pause]
            self.quiet = len(chunk) - 1 - loud[-1]
            if after_pause.size:  # a new possible stray, so whatever was held is not at the end: pass it on
                start = after_pause[-1]
                out = chunk[:start] if self.held is None else np.concatenate([self.held, chunk[:start]])
                self.held, chunk = chunk[:0], chunk[start:]
        elif self.quiet is not None:
            self.quiet += len(chunk)
        if self.held is None:
            return chunk
        self.held = np.concatenate([self.held, chunk])
        if np.flatnonzero(np.abs(self.held) > SILENCE_LEVEL)[-1] >= self.longest:  # too long for a stray: words
            out, self.held = np.concatenate([out, self.held]), None
        return out


def _quiet_progress_bars() -> None:
    import voxcpm.model.voxcpm2 as voxcpm2
    from tqdm import tqdm

    voxcpm2.tqdm = lambda *a, **k: tqdm(*a, **{**k, "disable": True})


def loudness(wav: np.ndarray, rate: int) -> float:
    """The level (RMS) of a voice while it speaks: the 10 ms windows that are not silence. 0 if there are none."""
    size = rate // 100
    windows = wav[:wav.size // size * size].reshape(-1, size)
    spoken = windows[np.abs(windows).max(axis=1) > SILENCE_LEVEL]
    return float(np.sqrt(np.mean(np.square(spoken, dtype=np.float64)))) if spoken.size else 0.0


def at_level(wav: np.ndarray, rate: int, level: float) -> np.ndarray:
    """The clip at the narrator's `level`, or as near as MAX_PEAK lets it be. A cloned line keeps its clip's level, so a
    person is as loud as the narrator on every page."""
    gain = min(level / loudness(wav, rate), MAX_PEAK / float(np.abs(wav).max()))
    return wav * np.float32(gain)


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
        self.level = 0.0  # the narrator's loudness, from its reference
        self.voices: dict[str, tuple[dict, int]] = {}  # other people's encoded clips (#46), by their bytes
        self._dtype = dtype
        self._reference: tuple[Path, str] | None = None
        self.parked = False
        self._lock = threading.Lock()

    # ---- reference voice
    def set_reference(self, wav: Path, text: str) -> None:
        import soundfile as sf
        sound, rate = sf.read(wav, dtype="float32", always_2d=True)
        self._reference = (wav, text)
        with self._lock:
            self._wake()
            self.prompt, self.prompt_tokens = self._encode(wav, text)
            self.level = loudness(sound.mean(axis=1), rate)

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
        with self._lock:
            self._wake()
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
        with self._lock:
            self._wake()

    def _wake(self) -> None:
        """Bring the voice back if it is parked, the narrator's reference encoded. Call with the lock held, by whatever is
        about to use the model: a park can then never fall between waking it and using it."""
        import torch
        if not self.parked:
            return
        self.tts.to("cuda")
        for lm in (self.tts.base_lm, self.tts.residual_lm):
            lm.setup_cache(1, CACHE_TOKENS, self.tts.device, self._dtype)
        if self._reference:
            self.prompt, self.prompt_tokens = self._encode(*self._reference)
        torch.cuda.synchronize()
        self.parked = False

    # ---- voice design (no reference): one whole clip
    def design(self, description: str, text: str, stop: threading.Event, cfg_value: float = 2.0) -> np.ndarray:
        """One try, made piece by piece so `stop` ends it. ValueError: a clip that runs on, stops early or is silent, which
        would be a person's voice for good."""
        most, made, chunks = int(MAX_CLIP_S * self.sample_rate), 0, []
        with self._lock:
            if stop.is_set():
                raise Stopped()
            self._wake()
            pieces = self.model.generate_streaming(text=f"({description}){text}", cfg_value=cfg_value,
                                                   inference_timesteps=self.timesteps, retry_badcase=False)
            try:
                for piece in pieces:
                    if stop.is_set():
                        raise Stopped()
                    chunks.append(np.asarray(piece, dtype=np.float32).reshape(-1))
                    made += chunks[-1].size
                    if made > most:
                        raise ValueError(f"the designed clip ran past {MAX_CLIP_S:.0f} s")
            finally:
                pieces.close()
        wav = np.concatenate(chunks) if chunks else np.zeros(0, dtype=np.float32)
        wav = StrayTail(self.sample_rate).feed(wav)  # the clip is kept and cloned from, so its stray would be too
        loud = np.flatnonzero(np.abs(wav) > SILENCE_LEVEL)
        if not loud.size:
            raise ValueError("the designed clip is silent")
        if (loud[-1] - loud[0]) / self.sample_rate < MIN_WORD_S * len(text.split()):
            raise ValueError("the designed clip is too short for its words")
        return at_level(wav, self.sample_rate, self.level) if self.level else wav

    # ---- cloned streaming speech
    def _generate(self, text: str, clip: tuple[bytes, str] | None):
        prompt, prompt_tokens = self._voice(clip)
        text = re.sub(r"\s+", " ", text).strip()
        room = CACHE_TOKENS - prompt_tokens - len(self.tts.text_tokenizer(text))
        result = self.tts._generate_with_prompt_cache(
            target_text=text, prompt_cache=prompt, max_len=max(room, 16),
            inference_timesteps=self.timesteps, streaming=True)
        tail = StrayTail(self.sample_rate)
        try:
            for wav, _, _ in result:
                sound = tail.feed(wav.squeeze(0).cpu().numpy())
                if sound.size:
                    yield sound
        finally:
            result.close()

    async def stream(self, text: str, trim_lead: bool = False,
                     clip: tuple[bytes, str] | None = None) -> AsyncIterator[np.ndarray]:
        if not self.has_reference:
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
                    if stop.is_set():
                        return  # nobody is listening any more: do not bring a parked voice back
                    self._wake()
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
