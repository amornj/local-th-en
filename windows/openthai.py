"""Local CPU streaming for OpenThai 2.1, explicitly prompted with th-mix."""
import base64
import hashlib
import json
from pathlib import Path
import re
import unicodedata

RATE = 16000
MAX_SAMPLES = RATE * 121
MODEL_ID = 'iapp/OpenThai2.1-ASR-Streaming-20261202'
MODEL_VERSION = '2.1'
MODEL_FILES = ('encoder.int8.onnx', 'decoder.int8.onnx', 'joiner.int8.onnx', 'tokens.txt')

# Only known reduplicated words: a generic repeated-substring regex corrupts
# ordinary words such as นานา, สรร, บรรยาย and number phrases such as สองสอง.
REPEATED_WORDS = tuple(sorted('มาก น้อย เร็ว ช้า ดี เบา ดัง ค่อย บ่อย จริง เด็ก เพื่อน ทุก ต่าง ใกล้ ไกล ใหม่ เก่า เล็ก ใหญ่ สวย ง่าย ยาก นาน สด ร้อน เย็น สูง ต่ำ ลึก ตื้น หนา บาง ห่าง แน่น เต็ม ตรง ชัด พอ เรื่อย เกือบ เฉย อยู่ ไป มา ขาว ดำ แดง เขียว'.split(), key=len, reverse=True))
_repeated = re.compile('(' + '|'.join(map(re.escape, REPEATED_WORDS)) + r')(?:\s*\1)+(?:\s*ๆ)?')


def normalize(text):
    text = re.sub(r'^\s*<(?:th-TH|th-mix)>\s*', '', text)
    if re.search(r'<[^>]+>', text):
        raise ValueError('Unexpected model control token')
    text = ' '.join(unicodedata.normalize('NFC', text).replace('\u0e4d\u0e32', '\u0e33').split())
    return _repeated.sub(lambda match: match[1] + 'ๆ', text)


def verify_model(directory):
    directory = Path(directory)
    lock = json.loads((directory / 'openthai.json').read_text(encoding='utf-8'))
    if (lock.get('model_id') != MODEL_ID or lock.get('model_version') != MODEL_VERSION
            or lock.get('chunk_size_ms') != 560 or lock.get('language') != 'th-mix'):
        raise ValueError('Basic requires the bundled OpenThai 2.1 th-mix 560 ms model')
    for name in MODEL_FILES:
        record = lock['files'][name]
        path = directory / name
        if path.stat().st_size != record['bytes']:
            raise ValueError('OpenThai model size mismatch: ' + name)
        with path.open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != record['sha256']:
                raise ValueError('OpenThai model checksum mismatch: ' + name)


class Engine:
    def __init__(self, directory, threads):
        import numpy as np
        import sherpa_onnx
        directory = Path(directory)
        self.np = np
        self.recognizer = sherpa_onnx.OnlineRecognizer.from_transducer(
            tokens=str(directory / 'tokens.txt'), encoder=str(directory / 'encoder.int8.onnx'),
            decoder=str(directory / 'decoder.int8.onnx'), joiner=str(directory / 'joiner.int8.onnx'),
            provider='cpu', num_threads=threads, sample_rate=RATE, feature_dim=128,
            decoding_method='greedy_search', enable_endpoint_detection=True,
            rule1_min_trailing_silence=2.4, rule2_min_trailing_silence=0.7,
            rule3_min_utterance_length=30.0, blank_penalty=1.0)
        self.stream = None
        self.samples = 0
        self.voice = False
        self.completed = []

    def _new_stream(self):
        self.stream = self.recognizer.create_stream()
        self.stream.set_option('language', 'th-mix')
        self.segment_voice = False

    def start(self):
        if self.stream is not None:
            raise ValueError('A recording is already active')
        self._new_stream()
        self.samples = 0
        self.voice = False
        self.completed = []

    def _text(self):
        current = self.recognizer.get_result(self.stream) if self.segment_voice else ''
        return normalize(' '.join(self.completed + [current]))

    def feed(self, pcm):
        if self.stream is None:
            raise ValueError('No active recording')
        raw = base64.b64decode(pcm, validate=True)
        if len(raw) % 2 or self.samples + len(raw) // 2 > MAX_SAMPLES:
            raise ValueError('Invalid PCM length')
        audio = self.np.frombuffer(raw, dtype='<i2').astype(self.np.float32) / 32768.0
        self.samples += len(audio)
        try:
            # Fixed 100 ms input frames also keep pause handling independent of
            # the microphone/worker transport packet size.
            for offset in range(0, len(audio), 1600):
                frame = audio[offset:offset + 1600]
                voiced = float(self.np.sqrt(self.np.mean(frame * frame))) >= 0.003
                self.voice |= voiced
                self.segment_voice |= voiced
                self.stream.accept_waveform(RATE, frame)
                self.decode()
                if self.recognizer.is_endpoint(self.stream):
                    self._flush()
                    part = normalize(self.recognizer.get_result(self.stream))
                    if self.segment_voice and part:
                        self.completed.append(part)
                    self._new_stream()
            return self._text() if self.voice else ''
        finally:
            audio.fill(0)

    def decode(self):
        while self.recognizer.is_ready(self.stream):
            self.recognizer.decode_stream(self.stream)

    def _flush(self):
        self.stream.accept_waveform(RATE, self.np.zeros(RATE, dtype=self.np.float32))
        self.stream.input_finished()
        self.decode()

    def finish(self):
        if self.stream is None:
            raise ValueError('No active recording')
        try:
            if not self.voice or self.samples < 3200:
                return ''
            self._flush()
            return self._text()
        finally:
            self.stream = None
            self.completed = []
