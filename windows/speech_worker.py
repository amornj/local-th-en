"""Resident Typhoon + Bark Clean GPU speech worker. Audio stays in memory."""
import argparse
import base64
import contextlib
import json
from pathlib import Path
import sys
import time
import traceback
import os

sys.path.insert(0, str(Path(__file__).resolve().parent))
from typhoon import Engine as ThaiEngine, verify_model, RATE, MAX_SAMPLES

CPU_THREADS = 2

def emit(value):
    print(json.dumps(value, ensure_ascii=True), flush=True)


class Engine:
    def __init__(self, thai_directory, english_directory):
        import numpy as np
        import torch
        if not torch.cuda.is_available():
            raise RuntimeError("Advance requires an NVIDIA GPU with a compatible driver. CPU inference is disabled.")
        import onnxruntime as ort
        ort.preload_dlls(directory=str(Path(torch.__file__).parent / "lib"))
        from bark_gpu import Engine as BarkEngine
        verify_model(thai_directory)
        self.np = np
        self.gpu = torch.cuda.get_device_name(0)
        self.thai = ThaiEngine(thai_directory, CPU_THREADS)
        self.bark = BarkEngine(english_directory)
        self.mode = None
        self.frames = []
        self.samples = 0

    def cancel(self):
        self.thai.stream = None
        for frame in self.frames:
            frame.fill(0)
        self.frames.clear()
        self.mode = None
        self.samples = 0
        self.partial = ""
        self.preview_parts = []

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
        # Bark is an offline recognizer. Re-decode a short growing window for a
        # revisable live preview; finish() always re-runs the complete recording.
        if preview and self.samples - self.preview_samples >= RATE * 2:
            self.preview_samples = self.samples
            audio = self.np.concatenate(self.frames)
            try:
                start = self.preview_start
                if len(audio) - start >= RATE * 14:
                    # Commit at a nearby quiet frame, keeping the live working
                    # set bounded without cutting at an arbitrary word boundary.
                    cut = min(range(start + RATE * 8, start + RATE * 12, 1600),
                              key=lambda p: float(self.np.mean(audio[p:p + 1600] ** 2)))
                    text = self.preview_english(audio[start:cut])
                    if text:
                        self.preview_parts.append(text)
                    self.preview_start = start = cut
                tail = self.preview_english(audio[start:])
                self.partial = " ".join(self.preview_parts + ([tail] if tail else []))
            except Exception:
                # A speculative preview must not discard the recording. Final
                # recognition has its own error reporting and retained audio.
                pass
            finally:
                audio.fill(0)
        return self.partial

    def preview_english(self, audio):
        if len(audio) < 3200 or float(self.np.sqrt(self.np.mean(audio * audio))) < 0.003:
            return ""
        return self.english(audio)

    def english(self, audio):
        return self.bark.transcribe(audio)

    def finish(self):
        if self.mode is None:
            raise ValueError("No active recording")
        audio = None
        try:
            if self.mode == "th":
                text = self.thai.finish()
                return {"text": text, "language": "th", "segments": [{"language": "th", "text": text}] if text else []}
            audio = self.np.concatenate(self.frames) if self.frames else self.np.zeros(0, dtype=self.np.float32)
            if len(audio) < 3200 or float(self.np.sqrt(self.np.mean(audio * audio))) < 0.003:
                return {"text": "", "language": self.mode, "segments": []}
            text = self.english(audio)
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
    os.environ["HF_HUB_OFFLINE"] = "1"
    os.environ["TRANSFORMERS_OFFLINE"] = "1"
    os.environ["HF_HUB_DISABLE_TELEMETRY"] = "1"
    sys.stdin.reconfigure(encoding="utf-8-sig")
    sys.stdout.reconfigure(encoding="utf-8")
    started = time.perf_counter()
    try:
        with contextlib.redirect_stdout(sys.stderr):
            engine = Engine(args.model, args.english_model)
        emit({"ready": True, "provider": "cuda", "gpu": engine.gpu, "languages": ["th", "en"],
              "threads": CPU_THREADS,
              "load_seconds": round(time.perf_counter() - started, 3)})
    except Exception:
        if args.diagnostics:
            traceback.print_exc(file=sys.stderr)
        emit({"error": "Cannot load Typhoon and Bark on GPU. Check the NVIDIA driver and the complete Advance folder. CPU inference is disabled."})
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
                    response = {"partial": engine.feed(request["pcm"])}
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
