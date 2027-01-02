"""Tests for /flac and /wav, a page's saved audio packed without loss. No model is loaded and the server is never
started, so no GPU is used: the app is asked through Starlette's test client, with no lifespan.

Run: voice/.venv/Scripts/python.exe -m unittest discover -s voice -p "test_*.py"
"""

from __future__ import annotations

import io
import struct
import sys
import threading
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest import mock

import numpy as np
import soundfile as sf
from starlette.testclient import TestClient

sys.path.insert(0, str(Path(__file__).parent))

import server  # noqa: E402


def noise() -> np.ndarray:
    """A second of noise over the whole 16-bit range, both ends included."""
    samples = np.random.default_rng(7).integers(-32768, 32768, 48_000).astype(np.int16)
    samples[:4] = [-32768, 32767, 0, -1]
    return samples


def audio(samples: np.ndarray, container: str = "WAV", subtype: str = "PCM_16", rate: int = 48_000) -> bytes:
    out = io.BytesIO()
    sf.write(out, samples, rate, format=container, subtype=subtype)
    return out.getvalue()


def post(path: str, body: bytes, content_type: str = "audio/wav"):
    # Not `with`: that would run the lifespan, which loads the voice.
    return TestClient(server.app).post(path, content=body, headers={"content-type": content_type})


class Flac(unittest.TestCase):
    def test_every_sample_comes_back_and_the_file_is_no_bigger_than_it_need_be(self):
        samples = noise()
        packed = post("/flac", audio(samples))
        self.assertEqual((packed.status_code, packed.headers["content-type"]), (200, "audio/flac"))
        self.assertEqual(packed.content[:4], b"fLaC")
        read, rate = sf.read(io.BytesIO(packed.content), dtype="int16")
        self.assertEqual(rate, 48_000)
        np.testing.assert_array_equal(read, samples)
        back = post("/wav", packed.content, "audio/flac")
        self.assertEqual((back.status_code, back.headers["content-type"]), (200, "audio/wav"))
        self.assertEqual(back.content, audio(samples))
        quiet = audio(np.zeros(48_000, np.int16))
        self.assertLess(len(post("/flac", quiet).content), len(quiet) // 10)

    def test_the_wav_as_the_server_writes_it_is_taken(self):
        # Speech.wavHeader's 44 bytes, then the samples.
        data = noise().astype("<i2").tobytes()
        header = struct.pack("<4sI8sIHHIIHH4sI", b"RIFF", 36 + len(data), b"WAVEfmt ", 16, 1, 1, 48_000, 96_000, 2,
                             16, b"data", len(data))
        packed = post("/flac", header + data)
        self.assertEqual(packed.status_code, 200)
        np.testing.assert_array_equal(sf.read(io.BytesIO(packed.content), dtype="int16")[0], noise())

    def test_it_needs_no_voice_and_waits_for_none(self):
        # A narrator whose lock a sentence holds, parked besides: nothing here may ask it anything.
        lock = threading.Lock()
        lock.acquire()
        speaking = SimpleNamespace(parked=True, _lock=lock)
        for narrator in (None, speaking):
            with mock.patch.object(server, "narrator", narrator):
                self.assertEqual(post("/flac", audio(noise())).status_code, 200)

    def test_a_bad_or_too_large_body_is_refused(self):
        stereo = audio(np.zeros((100, 2), np.int16))
        for body, content_type, expected in (
            (audio(noise()), "text/plain", 415),
            (b"", "audio/wav", 400),
            (b"not audio", "audio/wav", 400),
            (audio(np.zeros(0, np.int16)), "audio/wav", 400),
            (stereo, "audio/wav", 400),
            (audio(noise(), subtype="PCM_24"), "audio/wav", 400),
            (audio(noise(), "FLAC"), "audio/wav", 400),
        ):
            self.assertEqual(post("/flac", body, content_type).status_code, expected, (expected, body[:12]))
        self.assertEqual(post("/wav", audio(noise()), "audio/flac").status_code, 400)
        with mock.patch.object(server, "MAX_AUDIO_BYTES", 1_000):
            self.assertEqual(post("/flac", audio(noise())).status_code, 413)


if __name__ == "__main__":
    unittest.main()
