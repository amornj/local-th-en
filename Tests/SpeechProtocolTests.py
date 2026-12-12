"""Exercise the real resident worker with UTF-8 pipes, all modes and error recovery."""
import base64
import json
from pathlib import Path
import subprocess
import sys


def main():
    thai, english, worker = map(Path, sys.argv[1:4])
    silence = base64.b64encode(bytes(32000)).decode("ascii")
    frame = base64.b64encode(bytes(3200)).decode("ascii")
    requests = []
    expected = []

    def add(request, key, value=None):
        requests.append(request)
        expected.append((key, value))

    for mode in ("th", "en", "th", "en"):
        add({"op": "transcribe", "mode": mode, "pcm": silence}, "text", "")
        add({"op": "start", "mode": mode}, "started", True)
        add({"op": "audio", "pcm": frame}, "partial", "")
        add({"op": "finish"}, "text", "")
    for request in ({"op": "finish"}, {"op": "audio", "pcm": frame}, {"op": "unknown"},
                    {"op": "start", "mode": "unsupported"}, {"op": "start", "mode": "auto"},
                    {"op": "transcribe", "mode": "auto", "pcm": silence}, {"pcm": "not PCM!"},
                    {"pcm": base64.b64encode(b"x").decode("ascii")}):
        add(request, "error")
        add({"pcm": silence}, "text", "")
    add({"op": "start", "mode": "th"}, "started", True)
    add({"op": "cancel"}, "cancelled", True)
    add({"op": "transcribe", "mode": "en", "pcm": silence}, "text", "")
    payload = "\ufeff" + "\n".join(json.dumps(value) for value in requests) + "\n"
    process = subprocess.run([sys.executable, "-B", str(worker), str(thai), str(english), "--diagnostics"],
                             input=payload, capture_output=True, encoding="utf-8", timeout=240)
    if process.returncode:
        raise RuntimeError(process.stderr + process.stdout)
    messages = [json.loads(line) for line in process.stdout.splitlines()]
    assert len(messages) == len(requests) + 1, (messages, process.stderr)
    assert messages[0]["ready"] and messages[0]["provider"] == "cuda" and messages[0]["languages"] == ["th", "en"] and messages[0]["threads"] == 2
    for response, (key, value) in zip(messages[1:], expected):
        assert key in response and (value is None or response[key] == value), (key, value, response, process.stderr)
    print(f"PASS: {len(requests)} real worker requests; CUDA Thai + English load, UTF-8 BOM, explicit modes, removed automatic mode rejected, two fixed threads, streaming, silence, malformed input, cancellation, recovery.")


if __name__ == "__main__":
    main()
