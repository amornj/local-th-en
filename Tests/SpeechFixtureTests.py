"""Optional real-audio checks: explicit Thai and English.

Usage: python SpeechFixtureTests.py THAI_MODEL WHISPER_MODEL WORKER THAI.wav ENGLISH.wav
Fixtures are supplied separately and never shipped as user recordings.
"""
import base64
import json
from pathlib import Path
import subprocess
import sys
import wave


def main():
    import numpy as np
    thai_model, whisper_model, worker, thai_wav, english_wav = map(Path, sys.argv[1:6])

    def read(path):
        with wave.open(str(path), "rb") as stream:
            assert stream.getsampwidth() == 2
            rate, channels = stream.getframerate(), stream.getnchannels()
            audio = np.frombuffer(stream.readframes(stream.getnframes()), dtype="<i2").reshape(-1, channels).mean(axis=1)
        if rate != 16000:
            audio = np.interp(np.arange(0, len(audio), rate / 16000), np.arange(len(audio)), audio)
        return audio.astype("<i2")

    thai, english = read(thai_wav), read(english_wav)
    requests = []
    cases = [("th", thai), ("en", english), ("th", thai), ("en", english)]
    for mode, audio in cases:
        requests.append({"mode": mode, "pcm": base64.b64encode(audio.tobytes()).decode("ascii")})
    result = subprocess.run([sys.executable, "-B", str(worker), str(thai_model), str(whisper_model), "--diagnostics"],
                            input="\n".join(map(json.dumps, requests)) + "\n", capture_output=True, encoding="utf-8", timeout=300)
    assert result.returncode == 0, result.stderr
    responses = [json.loads(line) for line in result.stdout.splitlines()]
    assert len(responses) == len(cases) + 1, (responses, result.stderr)
    for (mode, _), response in zip(cases, responses[1:]):
        assert response.get("text"), (mode, response, result.stderr)
        print(json.dumps({"mode": mode, **response}, ensure_ascii=True), flush=True)
    assert responses[1]["language"] == "th" and responses[2]["language"] == "en"
    assert any("\u0e00" <= c <= "\u0e7f" for c in responses[1]["text"])
    assert responses[3]["language"] == "th" and responses[4]["language"] == "en"
    print("PASS: real Thai/English speech through explicit language modes and repeated captures.")


if __name__ == "__main__":
    main()
