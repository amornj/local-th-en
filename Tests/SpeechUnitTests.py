"""Explicit language selection and normalization without model dependencies."""
from pathlib import Path
from types import SimpleNamespace
import sys
import unittest
import base64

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

    def english_engine(self):
        import numpy as np
        engine = Engine.__new__(Engine)
        engine.np = np
        engine.mode = None
        engine.frames = []
        engine.thai = SimpleNamespace(stream=None)
        engine.start("en")
        return engine

    def test_english_live_draft_is_replaced_by_full_final_recognition(self):
        engine = self.english_engine()
        calls = []
        def recognize(audio):
            calls.append(len(audio))
            return "Live draft" if len(calls) == 1 else "Clean final text."
        engine.english = recognize
        frame = base64.b64encode((b"\x00\x10") * 16000).decode("ascii")
        self.assertEqual(engine.feed(frame), "")
        self.assertEqual(engine.feed(frame), "Live draft")
        self.assertEqual(engine.feed(frame), "Live draft")
        result = engine.finish()
        self.assertEqual(result["text"], "Clean final text.")
        self.assertEqual(calls, [32000, 48000])
        self.assertIsNone(engine.mode)
        self.assertEqual(engine.frames, [])

    def test_english_preview_silence_and_speculative_failure_do_not_leak_text(self):
        engine = self.english_engine()
        engine.english = lambda audio: self.fail("silence reached the model")
        self.assertEqual(engine.feed(base64.b64encode(bytes(64000)).decode("ascii")), "")
        self.assertEqual(engine.finish()["text"], "")
        engine.start("en")
        def failed(audio):
            raise RuntimeError("preview failed")
        engine.english = failed
        frame = base64.b64encode((b"\x00\x10") * 32000).decode("ascii")
        self.assertEqual(engine.feed(frame), "")
        engine.english = lambda audio: "Recovered final."
        self.assertEqual(engine.finish()["text"], "Recovered final.")

    def test_english_preview_window_is_bounded_and_cancel_drops_audio(self):
        engine = self.english_engine()
        calls = []
        engine.english = lambda audio: calls.append(len(audio)) or "Speech."
        frame = base64.b64encode((b"\x00\x10") * 3200).decode("ascii")
        for _ in range(160):
            engine.feed(frame)
        self.assertTrue(calls)
        self.assertLessEqual(max(calls), 14 * 16000)
        retained = list(engine.frames)
        engine.cancel()
        self.assertTrue(all(not audio.any() for audio in retained))
        engine.start("en")
        self.assertEqual(engine.partial, "")


if __name__ == "__main__":
    unittest.main()
