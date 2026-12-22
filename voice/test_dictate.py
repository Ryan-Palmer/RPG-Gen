"""Tests for dictation in play (#45). No model is loaded and the server is never started, so no GPU is used:
faster-whisper's WhisperModel is replaced by a fake.

Run: voice/.venv/Scripts/python.exe -m unittest discover -s voice -p "test_*.py"
"""

from __future__ import annotations

import asyncio
import io
import json
import sys
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest import mock

import numpy as np
import soundfile as sf

sys.path.insert(0, str(Path(__file__).parent))

import server  # noqa: E402
import stt  # noqa: E402


class FakeWhisper:
    """Stands for faster_whisper.WhisperModel: notes how it was made and asked, and answers `words`."""

    words = " We follow the tracks. "
    made: list[tuple] = []
    asked: list[dict] = []

    def __init__(self, model, **options):
        FakeWhisper.made.append((model, options))

    def transcribe(self, audio, **options):
        FakeWhisper.asked.append(options)
        return [SimpleNamespace(text=FakeWhisper.words)], None


def wav(seconds: float = 1.0) -> bytes:
    out = io.BytesIO()
    sf.write(out, np.full(int(16_000 * seconds), 0.1, dtype=np.float32), 16_000, format="WAV", subtype="PCM_16")
    return out.getvalue()


def post(handler, body: bytes):
    async def read():
        return body

    response = asyncio.run(handler(SimpleNamespace(body=read)))
    return response.status_code, json.loads(response.body)


class Dictate(unittest.TestCase):
    def setUp(self):
        FakeWhisper.words = " We follow the tracks. "
        FakeWhisper.made, FakeWhisper.asked = [], []
        patcher = mock.patch("faster_whisper.WhisperModel", FakeWhisper)
        patcher.start()
        self.addCleanup(patcher.stop)
        self.addCleanup(server.dictation.unload)
        self.addCleanup(server.transcriber.unload)

    def test_the_words_are_heard_on_the_cpu_with_silence_cut_out(self):
        status, answer = post(server.dictate, wav())
        self.assertEqual((status, answer["text"]), (200, "We follow the tracks."))
        model, options = FakeWhisper.made[0]
        self.assertEqual(model, "large-v3-turbo")
        self.assertEqual((options["device"], options["compute_type"]), ("cpu", "int8"))
        self.assertTrue(FakeWhisper.asked[0]["vad_filter"])

    def test_the_voice_evals_still_hear_on_the_gpu_unfiltered(self):
        FakeWhisper.words = "Thank you."
        status, answer = post(server.transcribe, wav())
        self.assertEqual((status, answer["text"]), (200, "Thank you."))
        self.assertEqual(FakeWhisper.made[0][1]["device"], "cuda")
        self.assertFalse(FakeWhisper.asked[0]["vad_filter"])

    def test_a_stock_line_for_noise_is_no_words_only_when_it_is_all_that_was_heard(self):
        for heard, expected in (("Thank you for watching!", ""), (" you ", ""), ("Thank you, friend.", "Thank you, friend.")):
            FakeWhisper.words = heard
            self.assertEqual(post(server.dictate, wav())[1]["text"], expected, heard)

    def test_an_empty_or_unreadable_body_is_refused_before_any_model_is_made(self):
        for body in (b"", b"not audio"):
            self.assertEqual(post(server.dictate, body)[0], 400)
        self.assertEqual(FakeWhisper.made, [])


if __name__ == "__main__":
    unittest.main()
