"""Download the shared checksum-pinned models; no Windows runtime."""
import importlib.util
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def load(name, file):
    spec = importlib.util.spec_from_file_location(name, ROOT / "scripts" / file)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


if __name__ == "__main__":
    lightweight = load("assets", "download-lightweight-assets.py")
    thai = load("thai", "download-model.py")
    thai.download(ROOT / "models" / "typhoon-nemotron-int8")
    lock = json.loads((ROOT / "windows" / "assets-lightweight.json").read_text())
    chinda, speech = lock["chinda"], lock["speech"]
    lightweight.download(chinda["url"], ROOT / "models" / chinda["file"], chinda["sha256"])
    for name in speech["files"]:
        lightweight.download(f"https://huggingface.co/{speech['repo']}/resolve/{speech['revision']}/{name}",
                             ROOT / "models" / "whisper-tiny" / name,
                             speech["model_sha256"] if name == "model.bin" else None)
