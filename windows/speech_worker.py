"""Resident Thai + English NVIDIA CUDA speech worker. Audio stays in memory."""
import argparse
import base64
import contextlib
import json
import os
from pathlib import Path
import sys
import time
import traceback

sys.path.insert(0, str(Path(__file__).resolve().parent))
from thai_numbers import normalize_numbers
from openthai_offline import Engine as ThaiEngine, verify_model, RATE, MAX_SAMPLES

CPU_THREADS = 2

# Keep the private DLL search directory registered for the life of the worker.
_dll_directory = None

def prepare_gpu_worker_runtime():
    global _dll_directory
    runtime = Path(sys.executable).resolve().parent
    if sys.platform == "win32" and list(runtime.glob("python*._pth")):
        import ctypes
        _dll_directory = os.add_dll_directory(str(runtime))
        for name in ("vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "msvcp140_1.dll", "vcomp140.dll"):
            path = runtime / name
            if not path.is_file():
                raise RuntimeError("Missing bundled runtime: " + name)
            ctypes.WinDLL(str(path))

def emit(value):
    print(json.dumps(value, ensure_ascii=True), flush=True)


class Engine:
    def __init__(self, thai_directory, english_directory):
        from gpu_runtime import prepare_gpu_runtime
        prepare_gpu_runtime()
        import numpy as np
        from faster_whisper import WhisperModel
        from faster_whisper.vad import get_speech_timestamps, VadOptions, get_vad_model
        verify_model(thai_directory)
        self.np = np
        self.thai = ThaiEngine(thai_directory, CPU_THREADS)
        self.whisper = WhisperModel(str(english_directory), device="cuda", device_index=0, compute_type="int8_float16",
                                   cpu_threads=CPU_THREADS, local_files_only=True)
        if self.whisper.model.device != "cuda" or self.whisper.model.compute_type != "int8_float16":
            raise RuntimeError("English Whisper did not load on CUDA with INT8/FP16")
        self.vad = get_speech_timestamps
        self.vad_options = VadOptions(min_silence_duration_ms=300, speech_pad_ms=120,
                                      min_speech_duration_ms=200)
        get_vad_model()  # Warm English speech/silence detection before advertising readiness.
        self.mode = None
        self.frames = []
        self.samples = 0

    def cancel(self):
        self.thai.cancel()
        for frame in self.frames:
            frame.fill(0)
        self.frames.clear()
        self.mode = None
        self.samples = 0

    def start(self, mode="th"):
        if self.mode is not None:
            raise ValueError("A recording is already active")
        if mode not in ("th", "en"):
            raise ValueError("Unsupported dictation mode")
        self.mode = mode
        self.samples = 0
        self.preview_samples = 0
        self.preview_start = 0
        self.preview_parts = []
        self.partial = ""
        if mode == "th":
            self.thai.start()

    def feed(self, pcm, preview=True):
        if self.mode is None:
            raise ValueError("No active recording")
        raw = base64.b64decode(pcm, validate=True)
        if len(raw) % 2 or self.samples + len(raw) // 2 > MAX_SAMPLES:
            raise ValueError("Invalid PCM length")
        self.samples += len(raw) // 2
        if self.mode == "th":
            return self.thai.feed(pcm)
        if raw:
            self.frames.append(self.np.frombuffer(raw, dtype="<i2").astype(self.np.float32) / 32768.0)
        # Whisper is not a streaming decoder. Re-decode a bounded, growing
        # window every three seconds. Final recognition always uses all audio.
        if preview and self.samples - self.preview_samples >= RATE * 3:
            self.preview_samples = self.samples
            audio = self.np.concatenate(self.frames)
            try:
                start = self.preview_start
                if len(audio) - start >= RATE * 14:
                    cut = min(range(start + RATE * 8, start + RATE * 12, 1600),
                              key=lambda p: float(self.np.mean(audio[p:p + 1600] ** 2)))
                    head = self.preview_english(audio[start:cut])
                    if head:
                        self.preview_parts.append(head)
                    self.preview_start = start = cut
                tail = self.preview_english(audio[start:])
                self.partial = " ".join(self.preview_parts + ([tail] if tail else []))
            except Exception:
                # A partial failure must not lose audio or the final decode.
                pass
            finally:
                audio.fill(0)
        return self.partial

    def preview_english(self, audio):
        if len(audio) < 3200 or not self.vad(audio, self.vad_options):
            return ""
        return self.english(audio, beam_size=1)

    def english(self, audio, beam_size=3):
        segments, _ = self.whisper.transcribe(audio, language="en", task="transcribe", beam_size=beam_size,
                                             vad_filter=False, condition_on_previous_text=False)
        return " ".join(s.text.strip() for s in segments
                        if s.no_speech_prob < 0.7 and s.avg_logprob > -1.5).strip()

    def finish(self):
        if self.mode is None:
            raise ValueError("No active recording")
        audio = None
        try:
            if self.mode == "th":
                text = normalize_numbers(self.thai.finish())
                return {"text": text, "language": "th", "segments": [{"language": "th", "text": text}] if text else []}
            audio = self.np.concatenate(self.frames) if self.frames else self.np.zeros(0, dtype=self.np.float32)
            if len(audio) < 3200 or float(self.np.sqrt(self.np.mean(audio * audio))) < 0.003:
                return {"text": "", "language": self.mode, "segments": []}
            text = self.english(audio) if self.vad(audio, self.vad_options) else ""
            return {"text": text, "language": "en", "segments": [{"language": "en", "text": text}] if text else []}
        finally:
            if audio is not None:
                audio.fill(0)
            self.cancel()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("english_model", type=Path)
    parser.add_argument("--diagnostics", action="store_true")
    args = parser.parse_args()
    sys.stdin.reconfigure(encoding="utf-8-sig")
    sys.stdout.reconfigure(encoding="utf-8")
    started = time.perf_counter()
    try:
        with contextlib.redirect_stdout(sys.stderr):
            prepare_gpu_worker_runtime()
            engine = Engine(args.model, args.english_model)
        emit({"ready": True, "provider": "cuda", "compute_type": "int8_float16", "languages": ["th", "en"],
              "threads": CPU_THREADS,
              "load_seconds": round(time.perf_counter() - started, 3)})
    except Exception as exc:
        if args.diagnostics:
            traceback.print_exc(file=sys.stderr)
        detail = " ".join(str(exc).split())[:350]
        emit({"error": "NVIDIA GPU speech startup failed (" + type(exc).__name__ + "): " + detail +
              ". Extract the complete ZIP to a new folder. If this persists, update the NVIDIA driver and repair Microsoft Visual C++ x64 Redistributable. Advance requires an NVIDIA CUDA GPU."})
        return 1
    for line in sys.stdin:
        try:
            request = json.loads(line.lstrip("\ufeff"))
            with contextlib.redirect_stdout(sys.stderr):
                op = request.get("op", "transcribe")
                if op == "start":
                    engine.start(request.get("mode", "th"))
                    response = {"started": True}
                elif op == "audio":
                    response = {"partial": engine.feed(request["pcm"], preview=request.get("preview", True))}
                elif op == "finish":
                    response = engine.finish()
                elif op == "cancel":
                    engine.cancel()
                    response = {"cancelled": True}
                elif op == "transcribe":
                    engine.start(request.get("mode", "th"))
                    engine.feed(request["pcm"], preview=False)
                    response = engine.finish()
                else:
                    raise ValueError("Unknown operation")
            emit(response)
        except Exception:
            engine.cancel()
            if args.diagnostics:
                traceback.print_exc(file=sys.stderr)
            emit({"error": "Speech recognition failed. Record again or choose Reload models in Tools."})
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
