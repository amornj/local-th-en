"""Resident Thai + English CPU speech worker. Audio stays in memory."""
import argparse
import base64
import contextlib
import json
from pathlib import Path
import sys
import time
import traceback

sys.path.insert(0, str(Path(__file__).resolve().parent))
from typhoon import Engine as ThaiEngine, verify_model, RATE, MAX_SAMPLES


def emit(value):
    print(json.dumps(value, ensure_ascii=True), flush=True)


def choose_language(probabilities):
    """Compare only the two supported languages, separately for each speech span."""
    scores = dict(probabilities)
    return "th" if scores.get("th", 0) > scores.get("en", 0) else "en"


class Engine:
    def __init__(self, thai_directory, english_directory, threads):
        import numpy as np
        from faster_whisper import WhisperModel
        from faster_whisper.vad import get_speech_timestamps, VadOptions, get_vad_model
        verify_model(thai_directory)
        self.np = np
        self.thai = ThaiEngine(thai_directory, threads)
        self.whisper = WhisperModel(str(english_directory), device="cpu", compute_type="int8",
                                   cpu_threads=threads, local_files_only=True)
        self.vad = get_speech_timestamps
        self.vad_options = VadOptions(min_silence_duration_ms=300, speech_pad_ms=120,
                                      min_speech_duration_ms=200, max_speech_duration_s=5)
        get_vad_model()  # Warm the language-splitting runtime before advertising readiness.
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

    def start(self, mode="auto"):
        if self.mode is not None:
            raise ValueError("A recording is already active")
        if mode not in ("th", "en", "auto"):
            raise ValueError("Unsupported dictation mode")
        self.mode = mode
        self.samples = 0
        if mode == "th":
            self.thai.start()

    def feed(self, pcm):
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
        return ""

    def english(self, audio):
        segments, _ = self.whisper.transcribe(audio, language="en", task="transcribe", beam_size=3,
                                             vad_filter=False, condition_on_previous_text=False)
        return " ".join(s.text.strip() for s in segments
                        if s.no_speech_prob < 0.7 and s.avg_logprob > -1.5).strip()

    def thai_clip(self, audio):
        self.thai.start()
        self.thai.samples = len(audio)
        self.thai.voice = True
        self.thai.stream.accept_waveform(RATE, audio)
        self.thai.decode()
        return self.thai.finish()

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
            chunks = self.vad(audio, self.vad_options)
            result = []
            # Explicit English keeps full context; automatic mode detects EVERY span.
            if self.mode == "en":
                if chunks:
                    text = self.english(audio)
                    if text:
                        result.append({"language": "en", "text": text})
            else:
                for chunk in chunks:
                    clip = audio[chunk["start"]:chunk["end"]]
                    if len(clip) < 3200:
                        continue
                    _, _, probabilities = self.whisper.detect_language(audio=clip)
                    language = choose_language(probabilities)
                    text = self.thai_clip(clip) if language == "th" else self.english(clip)
                    if text:
                        if result and result[-1]["language"] == language:
                            result[-1]["text"] += " " + text
                        else:
                            result.append({"language": language, "text": text})
            languages = {s["language"] for s in result}
            return {"text": " ".join(s["text"] for s in result),
                    "language": next(iter(languages)) if len(languages) == 1 else "auto", "segments": result}
        finally:
            if audio is not None:
                audio.fill(0)
            self.cancel()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("english_model", type=Path)
    parser.add_argument("--threads", type=int, default=2, choices=range(1, 9))
    parser.add_argument("--diagnostics", action="store_true")
    args = parser.parse_args()
    sys.stdin.reconfigure(encoding="utf-8-sig")
    sys.stdout.reconfigure(encoding="utf-8")
    started = time.perf_counter()
    try:
        with contextlib.redirect_stdout(sys.stderr):
            engine = Engine(args.model, args.english_model, args.threads)
        emit({"ready": True, "provider": "cpu", "languages": ["th", "en"],
              "load_seconds": round(time.perf_counter() - started, 3)})
    except Exception:
        if args.diagnostics:
            traceback.print_exc(file=sys.stderr)
        emit({"error": "Cannot load Thai and English speech on CPU. Re-extract the complete app or run scripts/setup.ps1."})
        return 1
    for line in sys.stdin:
        try:
            request = json.loads(line.lstrip("\ufeff"))
            with contextlib.redirect_stdout(sys.stderr):
                op = request.get("op", "transcribe")
                if op == "start":
                    engine.start(request.get("mode", "auto"))
                    response = {"started": True}
                elif op == "audio":
                    response = {"partial": engine.feed(request["pcm"])}
                elif op == "finish":
                    response = engine.finish()
                elif op == "cancel":
                    engine.cancel()
                    response = {"cancelled": True}
                elif op == "transcribe":
                    engine.start(request.get("mode", "auto"))
                    engine.feed(request["pcm"])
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
