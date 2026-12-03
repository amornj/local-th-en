"""Thai CUDA streaming recognizer with the existing Local Thai normalization."""
import base64
import hashlib
import json
from pathlib import Path
import re
import unicodedata

RATE = 16000
MAX_SAMPLES = RATE * 121


def normalize(text):
    text = re.sub(r"^\s*<th-TH>\s*", "", text)
    if re.search(r"<[^>]+>", text):
        raise ValueError("Unexpected model control token")
    return " ".join(unicodedata.normalize("NFC", text).replace("\u0e4d\u0e32", "\u0e33").split())


def verify_model(directory):
    lock = json.loads(Path(__file__).with_name("assets-advance.json").read_text(encoding="utf-8"))["typhoon"]
    for name, record in lock["files"].items():
        path = directory / name
        if path.stat().st_size != record["bytes"]:
            raise ValueError("Model size mismatch")
        with path.open("rb") as stream:
            if hashlib.file_digest(stream, "sha256").hexdigest() != record["sha256"]:
                raise ValueError("Model checksum mismatch")


class Engine:
    def __init__(self, directory, threads):
        import numpy as np
        from nemotron_gpu import NemotronOnnxStreaming
        self.np = np
        self.recognizer = NemotronOnnxStreaming(directory, language="th-TH", chunk_ms=560, num_threads=threads)
        self.stream = None
        self.samples = 0
        self.voice = False

    def start(self):
        if self.stream is not None:
            raise ValueError("A recording is already active")
        self.recognizer.reset()
        self.stream = True
        self.samples = 0
        self.voice = False

    def feed(self, pcm):
        if self.stream is None:
            raise ValueError("No active recording")
        raw = base64.b64decode(pcm, validate=True)
        if len(raw) % 2 or self.samples + len(raw) // 2 > MAX_SAMPLES:
            raise ValueError("Invalid PCM length")
        audio = self.np.frombuffer(raw, dtype="<i2").astype(self.np.float32) / 32768.0
        self.samples += len(audio)
        if len(audio):
            self.voice |= float(self.np.sqrt(self.np.mean(audio * audio))) >= 0.003
            self.recognizer.accept_waveform(audio)
        return normalize(self.recognizer.get_partial()) if self.voice else ""

    def finish(self):
        if self.stream is None:
            raise ValueError("No active recording")
        try:
            if not self.voice or self.samples < 3200:
                return ""
            return normalize(self.recognizer.finish())
        finally:
            self.stream = None
