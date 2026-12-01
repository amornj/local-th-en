"""Routing and mixed-language behavior without model dependencies."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "windows"))
from speech_worker import Engine, choose_language
from typhoon import normalize


class SpeechTests(unittest.TestCase):
    def test_supported_language_comparison(self):
        self.assertEqual(choose_language([("zh", .8), ("th", .15), ("en", .05)]), "th")
        self.assertEqual(choose_language([("en", .8), ("th", .2)]), "en")

    def test_thai_normalization_preserves_english(self):
        self.assertEqual(normalize("<th-TH>  สวัสดี  Hello  world "), "สวัสดี Hello world")
        self.assertEqual(normalize("น้\u0e4d\u0e32"), "น้ำ")
        with self.assertRaises(ValueError):
            normalize("hello <control>")

    def test_automatic_mode_rechecks_language_and_preserves_order(self):
        # Model doubles test orchestration; portable/protocol tests use actual models.
        class Audio:
            def __len__(self): return 32000
            def __mul__(self, other): return self
            def __getitem__(self, key): return self
            def fill(self, value): pass
        class Numpy:
            def concatenate(self, frames): return Audio()
            def mean(self, audio): return .1
            def sqrt(self, value): return value
        class Whisper:
            def __init__(self): self.calls = 0
            def detect_language(self, audio):
                self.calls += 1
                return None, None, [("th", .9 if self.calls != 2 else .1), ("en", .9 if self.calls == 2 else .1)]
        engine = Engine.__new__(Engine)
        engine.np = Numpy(); engine.whisper = Whisper(); engine.mode = "auto"; engine.frames = [Audio()]
        engine.vad_options = None
        engine.vad = lambda audio, options: [{"start": 0, "end": 32000}] * 3
        engine.thai_clip = lambda audio: "สวัสดี"
        engine.english = lambda audio: "hello"
        engine.cancel = lambda: None
        result = engine.finish()
        self.assertEqual(engine.whisper.calls, 3)
        self.assertEqual(result["text"], "สวัสดี hello สวัสดี")
        self.assertEqual([s["language"] for s in result["segments"]], ["th", "en", "th"])


if __name__ == "__main__":
    unittest.main()
