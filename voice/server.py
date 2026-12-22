"""Voice sidecar for RPGGen: http://127.0.0.1:8766

GET  /health            {"ok", "sample_rate", "has_reference", "vram_mb"}
POST /speak             {"text", "trim_lead"?, "voice"?}  -> streamed 16-bit LE mono PCM (audio/L16); voice
                        {"text", "wav" (base64)} is another person's clip and its words (#46), else the narrator
POST /design            {"description", "text"}  -> a new voice saying the text (audio/wav), made from the
                        description alone; the caller keeps it and sends it back as a voice
POST /reference         {"wav", "text"}         -> switch narrator voice (paths under voice/data)
POST /transcribe        <WAV bytes>             -> {"text", "audio_seconds", "seconds"} (faster-whisper large-v3-turbo,
                                                   loaded on first use; for the voice evals, never in play)
POST /dictate           <WAV bytes>             -> the same answer, for the reader's push-to-talk (#45): on the CPU
                                                   (no VRAM), silence gives empty text; nothing is stored
POST /park                                      -> move the voice to system RAM (frees ~5.3 GB VRAM) and drop the
                                                   speech-to-text model if it was loaded (~1.6 GB)
POST /unpark                                    -> bring the voice back (/speak also unparks on demand; the
                                                   speech-to-text model reloads on its next /transcribe)

Run: voice/.venv/Scripts/python.exe -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port 8766
"""

from __future__ import annotations

import base64
import io
import time
import wave
from contextlib import asynccontextmanager
from pathlib import Path

import torch
from starlette.applications import Starlette
from starlette.concurrency import run_in_threadpool
from starlette.requests import Request
from starlette.responses import JSONResponse, Response, StreamingResponse
from starlette.routing import Route

from engine import Narrator, to_pcm16
from stt import (DICTATION_MAX_BYTES, PLAY_COMPUTE_TYPE, PLAY_CPU_THREADS, PLAY_DEVICE, Transcriber, decode_wav,
                 is_dictation_wav)

HERE = Path(__file__).parent
NARRATOR_DIR = HERE / "data" / "narrator"

narrator: Narrator | None = None
transcriber = Transcriber()  # loads nothing until the first /transcribe
# Dictation (#45): its own model on the CPU, kept when the voice is parked (it holds no VRAM).
dictation = Transcriber(PLAY_DEVICE, PLAY_COMPUTE_TYPE, PLAY_CPU_THREADS, filtered=True)


def startup() -> None:
    global narrator
    t = time.perf_counter()
    narrator = Narrator()
    wav, txt = NARRATOR_DIR / "reference.wav", NARRATOR_DIR / "reference.txt"
    if wav.exists() and txt.exists():
        narrator.set_reference(wav, txt.read_text(encoding="utf-8").strip())
    print(f"voice ready in {time.perf_counter() - t:.1f}s; reference={narrator.has_reference}", flush=True)


async def health(_: Request) -> JSONResponse:
    return JSONResponse({
        "ok": narrator is not None,
        "sample_rate": narrator.sample_rate if narrator else None,
        "has_reference": bool(narrator and narrator.has_reference),
        "parked": bool(narrator and narrator.parked),
        "stt_loaded": transcriber.loaded,
        "vram_mb": int(torch.cuda.memory_reserved() / 2**20),
    })


async def speak(request: Request):
    body = await request.json()
    text = str(body.get("text", "")).strip()
    if not text:
        return JSONResponse({"error": "text is empty"}, status_code=400)
    if narrator is None or not narrator.has_reference:
        return JSONResponse({"error": "no narrator voice set; POST /reference first"}, status_code=503)
    clip = None
    if voice := body.get("voice"):
        try:
            clip = (base64.b64decode(voice["wav"], validate=True), str(voice["text"]))
            await run_in_threadpool(narrator.learn, clip)
        except Exception as error:  # noqa: BLE001 - the caller falls back to the narrator
            return JSONResponse({"error": f"that voice cannot be used: {error}"}, status_code=400)

    async def pcm():
        async for chunk in narrator.stream(text, trim_lead=bool(body.get("trim_lead", False)), clip=clip):
            yield to_pcm16(chunk)

    return StreamingResponse(pcm(), media_type=f"audio/L16; rate={narrator.sample_rate}; channels=1",
                             headers={"X-Sample-Rate": str(narrator.sample_rate)})


async def design(request: Request) -> Response:
    body = await request.json()
    description, text = str(body.get("description", "")).strip(), str(body.get("text", "")).strip()
    if not description or not text:
        return JSONResponse({"error": "send a description and a text"}, status_code=400)
    if narrator is None:
        return JSONResponse({"error": "the voice is not loaded"}, status_code=503)
    # Parentheses mark the description for VoxCPM2, so it may hold none of its own.
    audio = await run_in_threadpool(narrator.design, description.replace("(", "").replace(")", ""), text)
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(narrator.sample_rate)
        out.writeframes(to_pcm16(audio))
    return Response(buffer.getvalue(), media_type="audio/wav")


async def hear(data: bytes, by: Transcriber) -> JSONResponse:
    if not data:
        return JSONResponse({"error": "send the WAV bytes as the request body"}, status_code=400)
    try:
        audio = decode_wav(data)
    except ValueError as error:
        return JSONResponse({"error": str(error)}, status_code=400)
    # Blocking GPU work (and a ~1.6 GB model load the first time): off the event loop, so /health still answers.
    result = await run_in_threadpool(by.transcribe, audio)
    result["vram_mb"] = int(torch.cuda.memory_reserved() / 2**20)
    return JSONResponse(result)


async def transcribe(request: Request) -> JSONResponse:
    return await hear(await request.body(), transcriber)


async def dictate(request: Request) -> JSONResponse:
    # Checked here too: any web page can reach this port. The type cannot be sent cross-site without asking first, and
    # the size and header bound the work a recording can ask for.
    if request.headers.get("content-type", "").lower() != "audio/wav":
        return JSONResponse({"error": "send the recording as audio/wav"}, status_code=415)
    data = bytearray()
    async for chunk in request.stream():
        data += chunk
        if len(data) > DICTATION_MAX_BYTES:
            return JSONResponse({"error": "too long: at most 31 s"}, status_code=413)
    if not is_dictation_wav(data):
        return JSONResponse({"error": "not a 16 kHz mono 16-bit WAV"}, status_code=400)
    return await hear(bytes(data), dictation)


async def reference(request: Request) -> JSONResponse:
    body = await request.json()
    wav = (HERE / "data" / body["wav"]).resolve()
    if HERE / "data" not in wav.parents or not wav.exists():
        return JSONResponse({"error": "wav must be an existing file under voice/data"}, status_code=400)
    narrator.set_reference(wav, str(body["text"]).strip())
    return JSONResponse({"ok": True})


@asynccontextmanager
async def lifespan(_app):
    startup()
    yield


async def park(_: Request) -> JSONResponse:
    t = time.perf_counter()
    narrator.park()
    await run_in_threadpool(transcriber.unload)  # waits for a transcription in progress
    return JSONResponse({"ok": True, "seconds": round(time.perf_counter() - t, 3),
                         "vram_mb": int(torch.cuda.memory_reserved() / 2**20)})


async def unpark(_: Request) -> JSONResponse:
    t = time.perf_counter()
    narrator.unpark()
    return JSONResponse({"ok": True, "seconds": round(time.perf_counter() - t, 3),
                         "vram_mb": int(torch.cuda.memory_reserved() / 2**20)})


app = Starlette(routes=[
    Route("/health", health),
    Route("/speak", speak, methods=["POST"]),
    Route("/design", design, methods=["POST"]),
    Route("/transcribe", transcribe, methods=["POST"]),
    Route("/dictate", dictate, methods=["POST"]),
    Route("/reference", reference, methods=["POST"]),
    Route("/park", park, methods=["POST"]),
    Route("/unpark", unpark, methods=["POST"]),
], lifespan=lifespan)
