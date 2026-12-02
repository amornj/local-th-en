"""Install pinned macOS build dependencies and a CPU-only llama.cpp binding."""
import hashlib
import shutil
import subprocess
import sys
import tarfile
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERSION = "0.3.16"
# PyPI source distribution, with the upstream Apple FORCE-Metal setting disabled.
SOURCE = "https://files.pythonhosted.org/packages/"


def main():
    import json
    metadata = json.load(urllib.request.urlopen(f"https://pypi.org/pypi/llama-cpp-python/{VERSION}/json", timeout=60))
    record = next(item for item in metadata["urls"] if item["packagetype"] == "sdist")
    expected = "34ed0f9bd9431af045bb63d9324ae620ad0536653740e9bb163a2e1fcb973be6"
    if record["digests"]["sha256"] != expected or not record["url"].startswith(SOURCE):
        raise RuntimeError("Unexpected llama.cpp source distribution")
    directory = ROOT / ".build" / "macos-dependencies"
    directory.mkdir(parents=True, exist_ok=True)
    archive = directory / "llama-cpp-python.tar.gz"
    if not archive.is_file() or hashlib.sha256(archive.read_bytes()).hexdigest() != expected:
        with urllib.request.urlopen(record["url"], timeout=120) as response, archive.open("wb") as output:
            shutil.copyfileobj(response, output)
    if hashlib.sha256(archive.read_bytes()).hexdigest() != expected:
        raise RuntimeError("llama.cpp source checksum mismatch")
    source = directory / f"llama_cpp_python-{VERSION}"
    with tarfile.open(archive) as compressed:
        compressed.extractall(directory, filter="data")
    cmake = source / "CMakeLists.txt"
    original = 'set(GGML_METAL "ON" CACHE BOOL "ggml: enable Metal" FORCE)'
    text = cmake.read_text()
    if text.count(original) != 1:
        raise RuntimeError("Upstream CMake changed; review the CPU-only patch")
    cmake.write_text(text.replace(original, 'set(GGML_METAL "OFF" CACHE BOOL "ggml: enable Metal" FORCE)'))
    import os
    sdk = subprocess.check_output(["xcrun", "--show-sdk-path"], text=True).strip()
    environment = {**os.environ, "CMAKE_BUILD_PARALLEL_LEVEL": "4",
                   "CPLUS_INCLUDE_PATH": str(Path(sdk) / "usr/include/c++/v1"),
                   "CMAKE_ARGS": "-DGGML_NATIVE=OFF -DGGML_BMI2=OFF -DCMAKE_OSX_DEPLOYMENT_TARGET=13.0"}
    # uv avoids depending on pip being present in the private build venv.
    subprocess.run(["uv", "pip", "install", "--python", sys.executable, str(source)], env=environment, check=True)


if __name__ == "__main__":
    main()
