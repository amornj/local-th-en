"""Fetch pinned public model assets on the build computer, never at app startup."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import urllib.request

ROOT = Path(__file__).resolve().parents[1]


def verify(path, record):
    if not path.is_file() or path.stat().st_size != record["bytes"]:
        return False
    if "sha256" in record:
        with path.open("rb") as stream:
            return hashlib.file_digest(stream, "sha256").hexdigest() == record["sha256"]
    data = path.read_bytes()
    return hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest() == record["git_blob"]


def download(destination):
    lock = json.loads((ROOT / "windows" / "assets.json").read_text())
    destination = Path(destination)
    destination.mkdir(parents=True, exist_ok=True)

    def fetch(item):
        name, record = item
        target = destination / name
        if verify(target, record):
            print(f"Verified {name}", flush=True)
            return
        target.parent.mkdir(parents=True, exist_ok=True)
        temporary = target.with_name(target.name + ".partial")
        url = f"https://huggingface.co/{lock['repo']}/resolve/{lock['revision']}/{name}"
        print(f"Downloading {name} ({record['bytes'] / 1e6:.1f} MB)", flush=True)
        with urllib.request.urlopen(url, timeout=120) as response, temporary.open("wb") as output:
            while block := response.read(1024 * 1024):
                output.write(block)
        if not verify(temporary, record):
            raise RuntimeError(f"Checksum/size mismatch for {name}; the original file was kept.")
        temporary.replace(target)
        print(f"Verified {name}", flush=True)

    with ThreadPoolExecutor(max_workers=3) as executor:
        list(executor.map(fetch, lock["files"].items()))
    (destination / "assets.json").write_text(json.dumps(lock, indent=2) + "\n", encoding="utf-8")
    print(f"Model ready: {destination.resolve()}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", nargs="?", default=ROOT / "models" / "typhoon-nemotron-int8")
    download(parser.parse_args().destination)
