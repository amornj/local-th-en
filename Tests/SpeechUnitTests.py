"""Explicit language selection and normalization without model dependencies."""
from pathlib import Path
from types import SimpleNamespace
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "windows"))
from speech_worker import Engine, CPU_THREADS
from typhoon import normalize
from thai_numbers import normalize_numbers


class SpeechTests(unittest.TestCase):
    def test_thai_cardinal_numbers(self):
        for source, expected in [
            ("แปดสิบห้า", "85"),
            ("อายุแปดสิบห้าปี", "อายุ85ปี"),
            ("ความดันหนึ่งร้อยยี่สิบ", "ความดัน120"),
            ("ความดันร้อยยี่สิบกับแปดสิบห้า", "ความดัน120กับ85"),
            ("ยี่สิบเอ็ด", "21"),
            ("หนึ่งพันสองร้อยสามสิบสี่", "1234"),
            ("สองล้านห้าแสน", "2500000"),
            ("สามจุดหนึ่งสี่", "3.14"),
            ("แปดสิบห้าจุด", "85จุด"),
            ("แปด สิบ ห้า mg", "85 mg"),
            ("ห้า", "5"),
            ("มีสามคน", "มี3คน"),
            ("BP 120/85", "BP 120/85"),
            ("เก้าอี้ สี่เหลี่ยม สามัญ พันธุ์ แสนดี", "เก้าอี้ สี่เหลี่ยม สามัญ พันธุ์ แสนดี"),
            ("หนึ่งสองสาม", "หนึ่งสองสาม"),
        ]:
            with self.subTest(source=source):
                self.assertEqual(normalize_numbers(source), expected)

    def test_final_thai_output_is_normalized(self):
        engine = Engine.__new__(Engine)
        engine.mode = "th"
        engine.frames = []
        engine.thai = SimpleNamespace(finish=lambda: "แปดสิบห้า", stream=None)
        result = engine.finish()
        self.assertEqual(result["text"], "85")
        self.assertEqual(result["segments"], [{"language": "th", "text": "85"}])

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

    def test_english_always_uses_explicit_language(self):
        class Whisper:
            def transcribe(self, audio, **kwargs):
                self.options = kwargs
                return iter([SimpleNamespace(text=" Hello world. ", no_speech_prob=.1, avg_logprob=-.2)]), None
        engine = Engine.__new__(Engine)
        engine.whisper = Whisper()
        self.assertEqual(engine.english(b"fixture"), "Hello world.")
        self.assertEqual(engine.whisper.options["language"], "en")
        self.assertEqual(engine.whisper.options["task"], "transcribe")


if __name__ == "__main__":
    unittest.main()
