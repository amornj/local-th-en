"""Exercise the shipped executable, not the build computer's Python environment."""
import base64
import json
from pathlib import Path
import plistlib
import subprocess
import sys
import tempfile
import wave


def main():
    app = Path(sys.argv[1]).resolve()
    resources = app / "Contents/Resources"
    worker = resources / "speech/local-th-en-worker"
    with (app / "Contents/Info.plist").open("rb") as stream:
        info = plistlib.load(stream)
    assert info["NSMicrophoneUsageDescription"] and info["CFBundleIdentifier"] == "com.amornj.localthen"
    assert (app / "Contents/MacOS/LocalThEn").is_file()
    requests, expected = [], []

    def add(request, key, value=None):
        requests.append(request); expected.append((key, value))

    silence = base64.b64encode(bytes(32000)).decode()
    for mode in ("th", "en", "th", "en"):
        add({"op": "start", "mode": mode}, "started", True)
        add({"op": "audio", "pcm": silence}, "partial", "")
        add({"op": "finish"}, "text", "")
    for request in ({"op": "finish"}, {"op": "audio", "pcm": silence}, {"op": "unknown"},
                    {"op": "start", "mode": "auto"}, {"op": "transcribe", "mode": "en", "pcm": "bad pcm!"}):
        add(request, "error")
        add({"op": "transcribe", "mode": "en", "pcm": silence}, "text", "")
    add({"op": "start", "mode": "th"}, "started", True)
    add({"op": "cancel"}, "cancelled", True)
    cleanup_index = len(requests)
    add({"op": "clean", "text": "um i i need the report by friday"}, "cleaned", True)
    # Synthetic speech fixtures never contain a user's microphone recording.
    fixtures = [("th", "thai.wav"), ("en", "english.wav")]
    fixture_indexes = []
    with tempfile.TemporaryDirectory(prefix="local-th-en-verify-") as temporary:
        temporary = Path(temporary)
        for mode, filename in fixtures:
            wav = Path(__file__).with_name("fixtures") / filename
            with wave.open(str(wav), "rb") as stream:
                pcm = stream.readframes(stream.getnframes())
            fixture_indexes.append(len(requests))
            add({"op": "transcribe", "mode": mode, "pcm": base64.b64encode(pcm).decode()}, "language", mode)
        command = [str(worker), str(resources / "models/typhoon-nemotron-int8"),
                   str(resources / "models/whisper-tiny"),
                   str(resources / "models/qwen2.5-0.5b-instruct-q4_k_m.gguf"), "--diagnostics"]
        environment = {"PATH": "/usr/bin:/bin", "HOME": str(temporary), "HF_HUB_OFFLINE": "1",
                       "TRANSFORMERS_OFFLINE": "1", "DO_NOT_TRACK": "1", "OMP_NUM_THREADS": "2"}
        process = subprocess.run(command, input="\n".join(map(json.dumps, requests)) + "\n", capture_output=True,
                                 encoding="utf-8", env=environment, cwd=temporary, timeout=300)
    assert process.returncode == 0, process.stderr + process.stdout
    messages = [json.loads(line) for line in process.stdout.splitlines()]
    assert len(messages) == len(requests) + 1, (messages, process.stderr)
    ready = messages.pop(0)
    assert ready["ready"] and ready["provider"] == "cpu" and ready["threads"] == 2
    for response, (key, value) in zip(messages, expected):
        assert key in response and (value is None or response[key] == value), (response, key, value, process.stderr)
    cleaned = messages[cleanup_index]["text"]
    assert "report" in cleaned.lower() and "friday" in cleaned.lower(), cleaned
    print("English cleanup:", cleaned)
    for index, (mode, _) in zip(fixture_indexes, fixtures):
        response = messages[index]
        assert response["text"] and response["cleaned"], response
        if mode == "th":
            assert any("\u0e00" <= c <= "\u0e7f" for c in response["text"]), response
        else:
            assert "friday" in response["text"].lower(), response
        print(mode, "speech:", response["text"])
    print(f"PASS: frozen offline bundle; {len(requests)} requests; both languages, real speech, silence, cleanup, cancellation and recovery")


if __name__ == "__main__":
    main()
