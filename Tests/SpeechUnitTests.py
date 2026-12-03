"""Explicit language selection and normalization without model dependencies."""
from pathlib import Path
from types import SimpleNamespace
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "windows"))
from speech_worker import Engine, CPU_THREADS
from typhoon import normalize


class SpeechTests(unittest.TestCase):
    def test_cpu_threads_are_fixed(self):
        self.assertEqual(CPU_THREADS, 2)

    def test_removed_automatic_mode_is_rejected(self):
        engine = Engine.__new__(Engine)
        engine.mode = None
        for mode in ("auto", "automatic", "fr", ""):
            with self.assertRaises(ValueError):
                engine.start(mode)
            self.assertIsNone(engine.mode)

    def test_thai_normalization_preserves_english(self):
        self.assertEqual(normalize("<th-TH>  สวัสดี  Hello  world "), "สวัสดี Hello world")
        self.assertEqual(normalize("น้\u0e4d\u0e32"), "น้ำ")
        with self.assertRaises(ValueError):
            normalize("hello <control>")

    def test_english_uses_the_resident_bark_model(self):
        class Bark:
            def transcribe(self, audio):
                self.audio = audio
                return "Hello world."
        engine = Engine.__new__(Engine)
        engine.bark = Bark()
        self.assertEqual(engine.english(b"fixture"), "Hello world.")
        self.assertEqual(engine.bark.audio, b"fixture")


if __name__ == "__main__":
    unittest.main()
