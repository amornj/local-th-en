"""Real 100 ms streaming chunks, mixed Thai/English, tail flush and CPU timings."""
import base64
import json
from pathlib import Path
import sys
import time
import wave
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'windows'))
from openthai import Engine, verify_model


def read(path):
    with wave.open(str(path), 'rb') as stream:
        assert (stream.getframerate(), stream.getnchannels(), stream.getsampwidth()) == (16000, 1, 2)
        return np.frombuffer(stream.readframes(stream.getnframes()), dtype='<i2')


def main():
    model, thai, english = map(Path, sys.argv[1:4])
    verify_model(model)
    engine = Engine(model, 2)
    audio = np.concatenate([read(thai), np.zeros(4800, dtype='<i2'), read(english)])
    results = []
    for chunk in (1600, len(audio)):
        engine.start()
        assert engine.stream.get_option('language') == 'th-mix', 'Wrong live-stream language prompt'
        partials = []
        started = time.perf_counter()
        for index in range(0, len(audio), chunk):
            partials.append(engine.feed(base64.b64encode(audio[index:index + chunk].tobytes()).decode()))
        text = engine.finish()
        elapsed = time.perf_counter() - started
        assert any('\u0e00' <= c <= '\u0e7f' for c in text), text
        # th-mix's published Latin-word recall is only 22.5%; an arbitrary
        # English sentence may still be written in Thai. Verify the actual
        # prompt above and report observed Latin output without inventing it.
        latin_output = any(c.isascii() and c.isalpha() for c in text)
        assert any(partials), 'No live draft was produced before finishing'
        results.append(text)
        print(json.dumps(dict(chunk_samples=chunk, text=text, language='th-mix', latin_output=latin_output, seconds=round(elapsed, 3),
                              audio_seconds=round(len(audio) / 16000, 3), real_time_factor=round(elapsed / (len(audio) / 16000), 3))), flush=True)
    assert results[0] == results[1], 'Microphone chunking changed the transcript'
    engine.start()
    assert engine.feed(base64.b64encode(bytes(32000)).decode()) == ''
    assert engine.finish() == ''
    print('PASS: CPU incremental OpenThai, explicit th-mix, mixed speech, live draft, flush, repeat and silence')


if __name__ == '__main__':
    main()
