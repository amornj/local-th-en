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
    english_translation_index = len(requests)
    add({"op": "translate", "text": "Please send me the report by Friday.", "source_language": "en"}, "translated", True)
    translation_index = len(requests)
    add({"op": "translate", "text": "ช่วยส่งรายงานให้ฉันภายในวันศุกร์"}, "translated", True)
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
        with wave.open(str(Path(__file__).with_name("fixtures") / "thai.wav"), "rb") as stream:
            thai_pcm = base64.b64encode(stream.readframes(stream.getnframes())).decode()
        translated_speech_index = len(requests)
        add({"op": "transcribe", "mode": "th", "translate_thai": True, "pcm": thai_pcm}, "translated", True)
        reset_index = len(requests)
        add({"op": "transcribe", "mode": "th", "pcm": thai_pcm}, "translated", False)
        add({"op": "start", "mode": "th", "translate_thai": True}, "started", True)
        add({"op": "cancel"}, "cancelled", True)
        add({"op": "transcribe", "mode": "th", "pcm": silence}, "translation_requested", False)
        command = [str(worker), str(resources / "models/typhoon-nemotron-int8"),
                   str(resources / "models/whisper-tiny"),
                   str(resources / "models/chinda/ChindaMT-0.8B.Q4_K_M.gguf"), "--server", str(resources / "tools/llama/llama-server"), "--diagnostics"]
        environment = {"PATH": "/usr/bin:/bin", "HOME": str(temporary), "HF_HUB_OFFLINE": "1",
                       "TRANSFORMERS_OFFLINE": "1", "DO_NOT_TRACK": "1", "OMP_NUM_THREADS": "2"}
        process = subprocess.run(command, input="\n".join(map(json.dumps, requests)) + "\n", capture_output=True,
                                 encoding="utf-8", env=environment, cwd=temporary, timeout=600)
    assert process.returncode == 0, process.stderr + process.stdout
    all_messages = [json.loads(line) for line in process.stdout.splitlines()]
    events = [m for m in all_messages if "event" in m]
    assert any(m.get("event") == "recognized" and m.get("partial") for m in events), events
    messages = [m for m in all_messages if "event" not in m]
    assert len(messages) == len(requests) + 1, (messages, process.stderr)
    ready = messages.pop(0)
    assert ready["ready"] and ready["provider"] == "cpu" and ready["threads"] == 2
    assert ready["translation"] == "th-en", ready
    for response, (key, value) in zip(messages, expected):
        assert key in response and (value is None or response[key] == value), (response, key, value, process.stderr)
    assert ready["cleanup"] == "chindamt-0.8b", ready
    english_translated = messages[english_translation_index]["text"]
    assert any("\u0e00" <= c <= "\u0e7f" for c in english_translated), english_translated
    assert not list((resources / "models").rglob("*qwen*")), "Obsolete Qwen model was bundled"
    assert (resources / "licenses/Chinda-Apache-2.0.txt").is_file()
    cleaned = messages[cleanup_index]["text"]
    assert "report" in cleaned.lower() and "friday" in cleaned.lower(), cleaned
    print("English cleanup:", cleaned)
    translated = messages[translation_index]["text"]
    assert "report" in translated.lower() and "friday" in translated.lower(), translated
    print("Thai transcript → ChindaMT → English:", translated)
    for index, (mode, _) in zip(fixture_indexes, fixtures):
        response = messages[index]
        assert response["text"] and response["cleaned"], response
        if mode == "th":
            assert any("\u0e00" <= c <= "\u0e7f" for c in response["text"]), response
        else:
            assert "friday" in response["text"].lower(), response
        print(mode, "speech:", response["text"])
    translated = messages[translated_speech_index]
    assert translated["source_language"] == "th" and translated["language"] == "en" and translated["cleaned"], translated
    assert any("\u0e00" <= c <= "\u0e7f" for c in translated["raw_text"]), translated
    assert not any("\u0e00" <= c <= "\u0e7f" for c in translated["text"]), translated
    assert "weather" in translated["text"].lower() and "today" in translated["text"].lower(), translated
    assert any(word in translated["text"].lower() for word in ("nice", "good")) and "?" not in translated["text"], translated
    assert messages[reset_index]["text"] == translated["raw_text"], messages[reset_index]
    print("Thai speech → Typhoon → ChindaMT → English:", translated["text"])
    print(f"PASS: frozen offline bundle; {len(requests)} requests; both languages, speech translation, option reset, silence, cleanup, cancellation and recovery")


if __name__ == "__main__":
    main()
