"""Thai repetition and mixed-script text are preserved without transliteration."""
from pathlib import Path
import sys
import unittest
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'windows'))
from thai_text import normalize


class Tests(unittest.TestCase):
    def test_thai_repetition(self):
        for source, expected in [('มากมาก', 'มากๆ'), ('มากมากมาก', 'มากๆ'),
            ('มาก มาก', 'มากๆ'), ('สวัสดีทุกทุกคน', 'สวัสดีทุกๆคน'),
            ('เด็กเด็กเล่นกับเพื่อนเพื่อน', 'เด็กๆเล่นกับเพื่อนๆ'),
            ('ดีๆ มากๆ', 'ดีๆ มากๆ'), ('นานาชาติ บรรยาย สองสอง 22', 'นานาชาติ บรรยาย สองสอง 22')]:
            self.assertEqual(normalize(source), expected)

    def test_mixed_script(self):
        self.assertEqual(normalize('<th-mix> ใช้ OpenAI มากมาก กับ GPU 5090'), 'ใช้ OpenAI มากๆ กับ GPU 5090')
        self.assertEqual(normalize('<th-TH> น้\u0e4d\u0e32'), 'น้ำ')
        with self.assertRaises(ValueError): normalize('ไทย <control>')


if __name__ == '__main__': unittest.main()
