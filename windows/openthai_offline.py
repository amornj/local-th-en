"""Recorded Thai/mixed speech using OpenThai 2.1 Offline on local NVIDIA CUDA INT8/FP16."""
import base64
import hashlib
import json
from pathlib import Path
from thai_text import normalize

RATE = 16000
MAX_SAMPLES = RATE * 121
MODEL_ID = 'iapp/OpenThai2.1-ASR-Offline-20261212'
MODEL_FILES = ('model.bin', 'config.json', 'tokenizer.json', 'preprocessor_config.json')


def verify_model(directory):
    directory = Path(directory)
    lock = json.loads((directory / 'openthai-offline.json').read_text(encoding='utf-8'))
    if (lock.get('model_id') != MODEL_ID or lock.get('model_version') != '2.1'
            or lock.get('format') != 'ctranslate2' or lock.get('quantization') != 'int8'):
        raise ValueError('Advance requires the bundled OpenThai 2.1 Offline INT8 model')
    for name in MODEL_FILES:
        record = lock['files'][name]
        path = directory / name
        if path.stat().st_size != record['bytes']:
            raise ValueError('OpenThai Offline model size mismatch: ' + name)
        with path.open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != record['sha256']:
                raise ValueError('OpenThai Offline model checksum mismatch: ' + name)


class Engine:
    def __init__(self, directory, threads):
        import numpy as np
        from faster_whisper import WhisperModel
        from faster_whisper.vad import get_speech_timestamps, VadOptions, get_vad_model
        self.np = np
        from gpu_runtime import prepare_gpu_runtime
        prepare_gpu_runtime()
        self.model = WhisperModel(str(directory), device='cuda', device_index=0, compute_type='int8_float16',
                                 cpu_threads=threads, local_files_only=True)
        if self.model.model.device != 'cuda' or self.model.model.compute_type != 'int8_float16':
            raise RuntimeError('OpenThai did not load on CUDA with INT8/FP16')
        if self.model.model.n_mels != 128 or not self.model.model.is_multilingual:
            raise ValueError('Unexpected OpenThai Offline architecture')
        self.vad = get_speech_timestamps
        self.vad_options = VadOptions(min_silence_duration_ms=500, speech_pad_ms=200,
                                      min_speech_duration_ms=200)
        get_vad_model()
        self.frames = []
        self.samples = 0
        self.active = False

    def cancel(self):
        for frame in self.frames:
            frame.fill(0)
        self.frames.clear()
        self.samples = 0
        self.active = False

    def start(self):
        if self.active:
            raise ValueError('A recording is already active')
        self.cancel()
        self.active = True

    def feed(self, pcm):
        if not self.active:
            raise ValueError('No active recording')
        raw = base64.b64decode(pcm, validate=True)
        if len(raw) % 2 or self.samples + len(raw) // 2 > MAX_SAMPLES:
            raise ValueError('Invalid PCM length')
        if raw:
            self.frames.append(self.np.frombuffer(raw, dtype='<i2').astype(self.np.float32) / 32768.0)
            self.samples += len(raw) // 2
        # This model decodes recorded audio after release; no simulated live text.
        return ''

    def finish(self):
        if not self.active:
            raise ValueError('No active recording')
        audio = None
        try:
            if self.samples < 3200:
                return ''
            audio = self.np.concatenate(self.frames)
            if float(self.np.sqrt(self.np.mean(audio * audio))) < 0.003 or not self.vad(audio, self.vad_options):
                return ''
            # Greedy decoding preserves Basic 1.6's recognition policy on CUDA. Retain the upstream
            # 16-token repetition guard and split long recordings at quiet gaps.
            segments, _ = self.model.transcribe(audio, language='th', task='transcribe',
                beam_size=1, best_of=1, temperature=0.0, no_repeat_ngram_size=16,
                condition_on_previous_text=False, without_timestamps=True, chunk_length=28,
                vad_filter=True, vad_parameters=dict(min_silence_duration_ms=500,
                    speech_pad_ms=200, min_speech_duration_ms=200, max_speech_duration_s=28))
            return normalize(' '.join(segment.text.strip() for segment in segments
                if segment.no_speech_prob < 0.7 and segment.avg_logprob > -1.5))
        finally:
            if audio is not None:
                audio.fill(0)
            self.cancel()
