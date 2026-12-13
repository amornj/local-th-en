"""CPU streaming adapter for Genius-Tree Pruksa Stream v3.0."""
import base64
import hashlib
import json
from pathlib import Path
import re
import unicodedata
from thai_text import normalize as normalize_thai

RATE = 16000
MAX_SAMPLES = RATE * 121
MODEL_ID = "geniustree/pruksa-stream"
MODEL_REVISION = "c696e871dceaecdb7c15f6565459ae790d7de588"
MODEL_FILES = ("encoder.int8.onnx", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt")


def normalize(text):
    text = re.sub(r"^\s*<th-TH>\s*", "", text)
    if re.search(r"<[^>]+>", text):
        raise ValueError("Unexpected model control token")
    return normalize_thai(text)


def verify_model(directory):
    directory = Path(directory)
    lock = json.loads((directory / "pruksa.json").read_text(encoding="utf-8"))
    if (lock.get("model_id") != MODEL_ID or lock.get("revision") != MODEL_REVISION
            or lock.get("chunk_size_ms") != 560):
        raise ValueError("Basic requires the bundled Pruksa ASR Streaming 0.6B 560 ms model")
    for name in MODEL_FILES:
        record = lock["files"][name]
        path = directory / name
        if path.stat().st_size != record["bytes"]:
            raise ValueError("Pruksa model size mismatch: " + name)
        with path.open("rb") as stream:
            if hashlib.file_digest(stream, "sha256").hexdigest() != record["sha256"]:
                raise ValueError("Pruksa model checksum mismatch: " + name)


class Engine:
    def __init__(self, directory, threads):
        import numpy as np
        import sherpa_onnx
        directory = Path(directory)
        self.np = np
        self.recognizer = sherpa_onnx.OnlineRecognizer.from_transducer(
            tokens=str(directory / "tokens.txt"),
            encoder=str(directory / "encoder.int8.onnx"),
            decoder=str(directory / "decoder.int8.onnx"),
            joiner=str(directory / "joiner.int8.onnx"),
            provider="cpu", num_threads=threads, sample_rate=RATE, feature_dim=128,
            decoding_method="greedy_search", enable_endpoint_detection=False,
            blank_penalty=0.0,
        )
        self.stream = None
        self.samples = 0
        self.voice = False

    def start(self):
        if self.stream is not None:
            raise ValueError("A recording is already active")
        # Pruksa uses a Thai-English BPE vocabulary without a language prompt.
        # Do not carry over Typhoon/Nemotron 3.5's th-TH stream option.
        self.stream = self.recognizer.create_stream()
        self.stream.accept_waveform(RATE, self.np.zeros(2560, dtype=self.np.float32))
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
        try:
            if len(audio):
                self.voice |= float(self.np.sqrt(self.np.mean(audio * audio))) >= 0.003
                self.stream.accept_waveform(RATE, audio)
                self.decode()
            return normalize(self.recognizer.get_result(self.stream)) if self.voice else ""
        finally:
            audio.fill(0)

    def decode(self):
        while self.recognizer.is_ready(self.stream):
            self.recognizer.decode_stream(self.stream)

    def finish(self):
        if self.stream is None:
            raise ValueError("No active recording")
        try:
            if not self.voice or self.samples < 3200:
                return ""
            # Flush the last 560 ms chunk and its feature window.
            self.stream.accept_waveform(RATE, self.np.zeros(RATE, dtype=self.np.float32))
            self.stream.input_finished()
            self.decode()
            return normalize(self.recognizer.get_result(self.stream))
        finally:
            self.stream = None

    def cancel(self):
        self.stream = None
        self.samples = 0
        self.voice = False
