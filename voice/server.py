"""Voice sidecar for RPGGen: http://127.0.0.1:8766

GET  /health            {"ok", "sample_rate", "has_reference", "vram_mb"}
POST /speak             {"text", "trim_lead"?}  -> streamed 16-bit LE mono PCM (audio/L16)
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

import time
from contextlib import asynccontextmanager
from pathlib import Path

import torch
from starlette.applications import Starlette
from starlette.concurrency import run_in_threadpool
from starlette.requests import Request
from starlette.responses import JSONResponse, StreamingResponse
from starlette.routing import Route

from engine import Narrator, to_pcm16
from stt import PLAY_COMPUTE_TYPE, PLAY_CPU_THREADS, PLAY_DEVICE, Transcriber, decode_wav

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

    async def pcm():
        async for chunk in narrator.stream(text, trim_lead=bool(body.get("trim_lead", False))):
            yield to_pcm16(chunk)

    return StreamingResponse(pcm(), media_type=f"audio/L16; rate={narrator.sample_rate}; channels=1",
                             headers={"X-Sample-Rate": str(narrator.sample_rate)})


async def heard(request: Request, by: Transcriber) -> JSONResponse:
    data = await request.body()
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
    return await heard(request, transcriber)


async def dictate(request: Request) -> JSONResponse:
    return await heard(request, dictation)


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
    Route("/transcribe", transcribe, methods=["POST"]),
    Route("/dictate", dictate, methods=["POST"]),
    Route("/reference", reference, methods=["POST"]),
    Route("/park", park, methods=["POST"]),
    Route("/unpark", unpark, methods=["POST"]),
], lifespan=lifespan)
