"""Model identity, integrity and OpenThai-specific streaming adapter regressions."""
import base64
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'windows'))
from openthai import Engine, verify_model, MODEL_FILES, MODEL_ID, MODEL_VERSION


class Tests(unittest.TestCase):
    def test_manifest_prevents_old_or_corrupted_weights(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            content = b'fixture'
            lock = dict(model_id=MODEL_ID, model_version=MODEL_VERSION, language="th-mix", chunk_size_ms=560,
                        files={name: dict(bytes=len(content), sha256=hashlib.sha256(content).hexdigest()) for name in MODEL_FILES})
            for name in MODEL_FILES:
                (root / name).write_bytes(content)
            manifest = root / 'openthai.json'
            manifest.write_text(json.dumps(lock))
            verify_model(root)
            lock['model_id'] = 'typhoon-ai/typhoon-asr-streaming-nemotron-0.6b'
            manifest.write_text(json.dumps(lock))
            with self.assertRaises(ValueError):
                verify_model(root)
            lock['model_id'] = MODEL_ID
            manifest.write_text(json.dumps(lock))
            (root / MODEL_FILES[0]).write_bytes(b'changed')
            with self.assertRaises(ValueError):
                verify_model(root)

    def test_incremental_decode_flush_and_repeated_sessions_without_language_prompt(self):
        import numpy as np
        class Stream:
            finished = False
            chunks = 0
            def set_option(self, key, value):
                assert (key, value) == ("language", "th-mix")
            def accept_waveform(self, rate, audio): self.chunks += 1
            def input_finished(self): self.finished = True
        stream = Stream()
        class Recognizer:
            decoded = 0
            def create_stream(self): return stream
            def is_endpoint(self, current): return False
            def is_ready(self, current): return self.decoded < current.chunks
            def decode_stream(self, current): self.decoded += 1
            def get_result(self, current): return 'สวัสดี English 85'
        engine = Engine.__new__(Engine)
        engine.np, engine.recognizer, engine.stream = np, Recognizer(), None
        engine.start()  # The fake stream intentionally has no Typhoon set_option.
        frame = base64.b64encode((np.ones(4000, dtype='<i2') * 1000).tobytes()).decode()
        self.assertEqual(engine.feed(frame), 'สวัสดี English 85')
        self.assertEqual(engine.finish(), 'สวัสดี English 85')
        self.assertTrue(stream.finished)
        self.assertEqual(engine.recognizer.decoded, 4)
        self.assertIsNone(engine.stream)
        engine.start()
        self.assertFalse(engine.voice)
        self.assertEqual(engine.samples, 0)
        self.assertEqual(engine.finish(), '')


if __name__ == '__main__':
    unittest.main()
