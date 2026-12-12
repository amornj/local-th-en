"""Thai streaming recognizer and normalization, adapted from Local Thai."""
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
    lock = json.loads(Path(__file__).with_name("assets.json").read_text(encoding="utf-8"))
    for name in ("encoder.int8.onnx", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt"):
        path = directory / name
        record = lock["files"][name]
        if path.stat().st_size != record["bytes"]:
            raise ValueError("Model size mismatch")
        with path.open("rb") as stream:
            if hashlib.file_digest(stream, "sha256").hexdigest() != record["sha256"]:
                raise ValueError("Model checksum mismatch")


class Engine:
    def __init__(self, directory, threads):
        import numpy as np
        import sherpa_onnx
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
        self.stream = self.recognizer.create_stream()
        # Required for this Thai-adapted multilingual Nemotron. Auto is untrained.
        self.stream.set_option("language", "th-TH")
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
            self.stream.accept_waveform(RATE, audio)
            self.decode()
        return normalize(self.recognizer.get_result(self.stream)) if self.voice else ""

    def decode(self):
        while self.recognizer.is_ready(self.stream):
            self.recognizer.decode_stream(self.stream)

    def finish(self):
        if self.stream is None:
            raise ValueError("No active recording")
        try:
            if not self.voice or self.samples < 3200:
                return ""
            # Flush the final 560 ms encoder chunk, including the last spoken word.
            self.stream.accept_waveform(RATE, self.np.zeros(RATE, dtype=self.np.float32))
            self.stream.input_finished()
            self.decode()
            return normalize(self.recognizer.get_result(self.stream))
        finally:
            self.stream = None
