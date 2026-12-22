"""Tests for the voices of other people (#46). No model is loaded and the server is never started, so no GPU is used: the
VoxCPM2 model is replaced by a fake.

Run: voice/.venv/Scripts/python.exe -m unittest discover -s voice -p "test_*.py"
"""

from __future__ import annotations

import asyncio
import base64
import io
import json
import sys
import threading
import time
import unittest
import wave
from pathlib import Path
from unittest import mock

import numpy as np
import torch

sys.path.insert(0, str(Path(__file__).parent))

import engine  # noqa: E402
import server  # noqa: E402

RATE = 48_000
WORDS = "Well now, you have come a long way."


class FakeLm:
    kv_cache = None

    def setup_cache(self, *_):
        self.kv_cache = "made"


class FakeTts:
    """The narrator speaks at 0.5, anyone else at 0.25. Notes each clip it encodes."""

    device = "cpu"

    def __init__(self):
        self.base_lm, self.residual_lm, self.encoded = FakeLm(), FakeLm(), []

    def text_tokenizer(self, text):
        return text.split()

    def build_prompt_cache(self, prompt_text, prompt_wav_path, reference_wav_path):
        self.encoded.append(prompt_text)
        return {"ref_audio_feat": np.zeros((5, 1)), "audio_feat": np.zeros((5, 1)), "who": prompt_text}

    def _generate_with_prompt_cache(self, target_text, prompt_cache, **_):
        yield torch.full((1, 100), 0.5 if prompt_cache["who"] == "narrator" else 0.25), None, None

    def to(self, _):
        return self


class FakeModel:
    """Designs `seconds` of sound at `level`, 0.1 s a piece, `pause` between pieces."""

    seconds, level, pause = 5.0, 0.5, 0.0

    def __init__(self):
        self.tts_model, self.asked, self.made = FakeTts(), [], 0

    def generate_streaming(self, text, **options):
        self.asked.append((text, options))
        for _ in range(int(self.seconds * 10)):
            time.sleep(self.pause)
            self.made += 1
            yield np.full(RATE // 10, self.level, np.float32)


def fake_narrator() -> engine.Narrator:
    narrator = object.__new__(engine.Narrator)
    narrator.model = FakeModel()
    narrator.tts = narrator.model.tts_model
    narrator.timesteps, narrator.sample_rate, narrator._dtype = 10, RATE, None
    narrator.prompt, narrator.prompt_tokens, narrator.voices = None, 0, {}
    narrator._reference, narrator.parked, narrator._lock = None, False, threading.Lock()
    narrator.set_reference(engine.DATA_DIR / "narrator" / "reference.wav", "narrator")
    return narrator


def wav(seconds: float = 1.0, channels: int = 1) -> bytes:
    out = io.BytesIO()
    with wave.open(out, "wb") as clip:
        clip.setnchannels(channels)
        clip.setsampwidth(2)
        clip.setframerate(RATE)
        clip.writeframes(b"\1\1" * int(RATE * seconds * channels))
    return out.getvalue()


def line(*parts: float) -> np.ndarray:
    """Sound and silence in turn, in seconds, starting with sound."""
    return np.concatenate([np.full(round(seconds * RATE), 0.0 if i % 2 else 0.5, np.float32)
                           for i, seconds in enumerate(parts)])


def spoken(sound: np.ndarray, size: int) -> np.ndarray:
    """What is passed on of a line made `size` samples at a time."""
    tail = engine.StrayTail(RATE)
    return np.concatenate([tail.feed(sound[at:at + size]) for at in range(0, len(sound), size)])


def voice(data: bytes) -> dict:
    return {"wav": base64.b64encode(data).decode(), "text": "keeper"}


async def call(path: str, body=None, content_type: str = "application/json; charset=utf-8", leaves_after=None):
    """The app's status and body bytes; the caller goes away after `leaves_after` seconds."""
    raw = body if isinstance(body, bytes) else json.dumps(body).encode()
    messages = [{"type": "http.request", "body": raw, "more_body": False}]
    answer = {"status": 0, "body": b""}
    leaves_at = time.perf_counter() + (leaves_after or 0)

    async def receive():
        if messages:
            return messages.pop()
        # As uvicorn's: waits while the caller is there, and answers at once when it is gone.
        left = float("inf") if leaves_after is None else leaves_at - time.perf_counter()
        if left > 0:
            await asyncio.sleep(min(left, 3600))
        return {"type": "http.disconnect"}

    async def send(message):
        if message["type"] == "http.response.start":
            answer["status"] = message["status"]
        else:
            answer["body"] += message.get("body", b"")

    scope = {"type": "http", "method": "POST", "path": path, "raw_path": path.encode(), "query_string": b"",
             "headers": [(b"content-type", content_type.encode())], "http_version": "1.1", "scheme": "http",
             "server": ("127.0.0.1", 8766), "client": ("127.0.0.1", 1), "root_path": ""}
    await server.app(scope, receive, send)
    return answer["status"], answer["body"]


def level(pcm: bytes) -> float:
    return round(float(np.frombuffer(pcm, "<i2")[0]) / 32767, 2)


class Voices(unittest.TestCase):
    def setUp(self):
        self.narrator = fake_narrator()
        for patch in (mock.patch.object(server, "narrator", self.narrator),
                      mock.patch.object(torch.cuda, "synchronize", lambda: None),
                      mock.patch.object(torch.cuda, "empty_cache", lambda: None)):
            patch.start()
            self.addCleanup(patch.stop)

    def post(self, path, body=None, **options):
        return asyncio.run(call(path, body, **options))

    def design(self, **options):
        return self.post("/design", {"description": "A man (old)", "text": WORDS}, **options)

    # ---- /speak
    def test_a_clip_is_encoded_once_and_again_after_a_park(self):
        keeper = {"text": "Go home.", "voice": voice(wav())}
        self.assertEqual(level(self.post("/speak", {"text": "Go home.", "voice": None})[1]), 0.5)
        self.assertEqual(level(self.post("/speak", keeper)[1]), 0.25)
        self.assertEqual(level(self.post("/speak", keeper)[1]), 0.25)
        self.assertEqual(self.narrator.tts.encoded, ["narrator", "keeper"])
        self.assertEqual(self.post("/park")[0], 200)
        self.assertEqual(level(self.post("/speak", keeper)[1]), 0.25)
        self.assertEqual(self.narrator.tts.encoded, ["narrator", "keeper"] * 2)
        self.assertEqual(level(self.post("/speak", {"text": "Go home."})[1]), 0.5)

    def test_a_clip_that_is_no_clip_is_refused_before_any_work(self):
        for name, bad in (("not a WAV", voice(b"bad")), ("stereo", voice(wav(channels=2))),
                          ("too long", voice(wav(21.0))), ("not base64", {"wav": "%%", "text": "x"}),
                          ("no words", {"wav": ""}), ("not an object", "keeper")):
            with self.subTest(name):
                self.assertEqual(self.post("/speak", {"text": "Go.", "voice": bad})[0], 400)
        self.assertEqual(self.narrator.tts.encoded, ["narrator"])

    # ---- a stray sound after the last word (#291)
    def test_only_a_short_sound_after_a_long_pause_at_the_end_is_dropped(self):
        for name, parts, kept in (
                ("a stray", (2.0, 1.4, 0.4), 3.4),
                ("a stray, then silence", (2.0, 1.4, 0.4, 0.2), 3.4),
                ("the longest stray after the shortest pause", (2.0, 1.0, 0.5), 3.0),
                ("two strays' worth of words between pauses", (2.0, 1.4, 0.3, 1.4, 0.4), 5.1),
                ("a last word after a short pause", (2.0, 0.9, 0.4), None),
                ("a longer sound after a long pause", (2.0, 1.4, 0.6), None),
                ("a short word inside the line", (2.0, 1.4, 0.3, 0.3, 1.0), None),
                ("a word said late", (0.0, 1.5, 0.4), None),
                ("a pause and no more", (2.0, 1.4), None),
                ("silence", (0.0, 3.0), None)):
            sound = line(*parts)
            for size in (len(sound), RATE, 7_680, 4_801):
                with self.subTest(name, size=size):
                    expected = sound if kept is None else sound[:round(kept * RATE)]
                    np.testing.assert_array_equal(spoken(sound, size), expected)

    def test_a_spoken_line_and_a_designed_clip_lose_their_stray(self):
        stray = line(2.0, 1.4, 0.4)
        self.narrator.tts._generate_with_prompt_cache = lambda **_: (
            (torch.from_numpy(stray[at:at + 7_680])[None], None, None) for at in range(0, len(stray), 7_680))
        self.assertEqual(len(self.post("/speak", {"text": "Go."})[1]) // 2, round(3.4 * RATE))
        self.narrator.model.generate_streaming = lambda **_: (piece for piece in [stray])
        with wave.open(io.BytesIO(self.design()[1])) as clip:
            self.assertEqual(clip.getnframes(), round(3.4 * RATE))

    # ---- any web page can reach the port
    def test_only_application_json_starts_work(self):
        body = json.dumps({"text": "Go.", "description": "A man"}).encode()
        for path in ("/speak", "/design", "/reference"):
            for kind in ("text/plain", "application/x-www-form-urlencoded", "", "text/plain; application/json"):
                with self.subTest(path=path, kind=kind):
                    self.assertEqual(self.post(path, body, content_type=kind)[0], 415)
        self.assertEqual(self.narrator.model.asked, [])
        self.assertEqual(self.post("/speak", body, content_type="application/json")[0], 200)

    def test_bodies_and_texts_are_bounded(self):
        self.assertEqual(self.post("/speak", b"x" * (server.MAX_JSON_BYTES + 1))[0], 413)
        self.assertEqual(self.post("/speak", {"text": "x" * (server.MAX_TEXT + 1)})[0], 413)
        self.assertEqual(self.post("/speak", b"{")[0], 400)
        self.assertEqual(self.post("/speak", b"[]")[0], 400)
        longest = voice(wav(engine.MAX_CLIP_S))
        self.assertEqual(self.post("/speak", {"text": "x" * 1_000, "voice": longest})[0], 200)

    # ---- /design
    def test_a_design_is_one_try_and_a_whole_wav(self):
        status, body = self.design()
        self.assertEqual(status, 200)
        with wave.open(io.BytesIO(body)) as clip:
            self.assertEqual((clip.getframerate(), clip.getnframes()), (RATE, 5 * RATE))
        [(text, options)] = self.narrator.model.asked
        self.assertEqual(text, f"(A man old){WORDS}")
        self.assertIs(options["retry_badcase"], False)

    def test_every_voice_is_as_loud_as_the_narrator(self):
        self.assertGreater(self.narrator.level, engine.SILENCE_LEVEL)  # the real reference's
        for made in (0.02, 0.1, 0.9):  # a quiet, a middling and a loud design
            with self.subTest(made):
                self.narrator.model.level = made
                status, body = self.design()
                with wave.open(io.BytesIO(body)) as clip:
                    sound = np.frombuffer(clip.readframes(clip.getnframes()), "<i2") / 32767
                self.assertEqual(status, 200)
                self.assertAlmostEqual(engine.loudness(sound, RATE), self.narrator.level, places=3)

    def test_a_peak_is_never_pushed_into_clipping(self):
        spiky = np.full(RATE, 0.02, np.float32)
        spiky[::4_000] = 0.5
        louder = engine.at_level(spiky, RATE, 0.4)
        self.assertAlmostEqual(float(np.abs(louder).max()), engine.MAX_PEAK, places=4)
        self.assertGreater(engine.loudness(louder, RATE), engine.loudness(spiky, RATE))

    def test_silence_between_words_does_not_count(self):
        spoken = np.full(RATE, 0.1, np.float32)
        paused = np.concatenate([spoken, np.zeros(RATE, np.float32), spoken])
        self.assertAlmostEqual(engine.loudness(paused, RATE), engine.loudness(spoken, RATE), places=6)

    def test_a_clip_that_runs_on_stops_early_or_is_silent_is_an_error(self):
        for name, seconds, loud in (("runs on", 300.0, 0.5), ("stops early", 0.3, 0.5), ("silent", 5.0, 0.0),
                                    ("nothing", 0.0, 0.5)):
            with self.subTest(name):
                self.narrator.model.seconds, self.narrator.model.level = seconds, loud
                self.assertEqual(self.design()[0], 422)
        self.assertLess(self.narrator.model.made, 300)  # cut at 20 s, not at 300

    def test_a_design_nobody_waits_for_lets_go_of_the_voice(self):
        self.narrator.model.seconds, self.narrator.model.pause = 19.0, 0.05
        started = time.perf_counter()
        self.assertEqual(self.design(leaves_after=0.1)[0], 499)
        self.assertLess(time.perf_counter() - started, 3.0)
        self.assertFalse(self.narrator._lock.locked())

    def test_a_park_during_a_design_does_not_hold_up_the_server(self):
        self.narrator.model.pause = 0.02

        async def both():
            designing = asyncio.create_task(call("/design", {"description": "A man", "text": WORDS}))
            await asyncio.sleep(0.1)
            parking = asyncio.create_task(call("/park"))
            await asyncio.sleep(0.1)
            status, _ = await call("/speak", {"text": ""})  # answered while the park waits
            self.assertEqual((status, parking.done()), (400, False))
            return (await designing)[0], (await parking)[0]

        self.assertEqual(asyncio.run(both()), (200, 200))
        self.assertTrue(self.narrator.parked)


if __name__ == "__main__":
    unittest.main()
