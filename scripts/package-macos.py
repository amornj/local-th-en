"""Build a complete, architecture-native, offline macOS app ZIP."""
import argparse
import hashlib
import importlib.metadata
import os
from pathlib import Path
import platform
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def run(*args, **kwargs):
    print("+", " ".join(map(str, args)), flush=True)
    subprocess.run(list(map(str, args)), cwd=ROOT, check=True, **kwargs)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reuse-worker", action="store_true", help="Reuse the previously frozen runtime for UI-only rebuilds")
    parser.add_argument("--no-zip", action="store_true")
    args = parser.parse_args()
    arch = platform.machine()
    if sys.platform != "darwin" or arch not in ("arm64", "x86_64"):
        parser.error("Build on a native Intel or Apple Silicon Mac")
    build = ROOT / ".build" / "macos"
    build.mkdir(parents=True, exist_ok=True)
    run("swiftc", "-swift-version", "5", ROOT / "macos/Sources/DictationKeys.swift", ROOT / "macos/Tests/main.swift", "-o", build / "test-keys")
    run(build / "test-keys")
    run("swiftc", "-swift-version", "5", ROOT / "macos/Sources/DictationKeys.swift",
        ROOT / "macos/Sources/TextInsertion.swift", ROOT / "macos/Sources/RecordingButton.swift",
        ROOT / "macos/Tests/Insertion/main.swift", "-o", build / "test-insertion")
    run(build / "test-insertion")
    run("swiftc", "-swift-version", "5", ROOT / "macos/Sources/DictationKeys.swift",
        ROOT / "macos/Sources/NoteDocument.swift", ROOT / "macos/Tests/Notes/main.swift", "-o", build / "test-notes")
    run(build / "test-notes")
    run("swiftc", "-swift-version", "5", ROOT / "macos/Sources/DictationKeys.swift",
        ROOT / "macos/Sources/SpeechService.swift", ROOT / "macos/Tests/Transport/main.swift", "-o", build / "test-transport")
    run(build / "test-transport")
    run(sys.executable, "-B", ROOT / "macos/Tests/test_worker.py")
    run(sys.executable, "-B", ROOT / "Tests/SpeechUnitTests.py")
    if not (build / "tools/llama/llama-server").is_file():
        raise RuntimeError("Build the ChindaMT engine first with scripts/setup-macos.py")
    run(sys.executable, ROOT / "scripts/download-macos-assets.py")
    runtime = build / "runtime" / "local-th-en-worker"
    if not args.reuse_worker:
        command = [sys.executable, "-m", "PyInstaller", "--noconfirm", "--clean", "--onedir",
                   "--name", "local-th-en-worker", "--distpath", str(build / "runtime"),
                   "--workpath", str(build / "pyinstaller"), "--specpath", str(build),
                   "--paths", str(ROOT / "windows"), "--add-data", f"{ROOT / 'windows/assets.json'}:.",
                   "--exclude-module", "tkinter", "--exclude-module", "torch", "--exclude-module", "transformers"]
        for package in ("faster_whisper", "sherpa_onnx", "sherpa_onnx_core"):
            command.extend(["--collect-all", package])
        command.append(str(ROOT / "macos/worker.py"))
        run(*command, env={**os.environ, "PYINSTALLER_CONFIG_DIR": str(build / "pyinstaller-cache")})
    if not (runtime / "local-th-en-worker").is_file():
        raise RuntimeError("Frozen speech runtime is missing")
    package = ROOT / "dist" / f"LocalThEn-macOS-{arch}"
    app = package / "Local TH-EN.app"
    if package.exists():
        shutil.rmtree(package)
    executable = app / "Contents/MacOS"
    resources = app / "Contents/Resources"
    executable.mkdir(parents=True)
    resources.mkdir(parents=True)
    shutil.copy2(ROOT / "macos/Info.plist", app / "Contents/Info.plist")
    run("swiftc", "-swift-version", "5", "-O", "-target", f"{arch}-apple-macosx14.0",
        *sorted((ROOT / "macos/Sources").glob("*.swift")), "-o", executable / "LocalThEn")
    iconset = build / "AppIcon.iconset"
    run("swift", ROOT / "macos/CreateIcon.swift", iconset)
    run("iconutil", "-c", "icns", iconset, "-o", resources / "AppIcon.icns")
    shutil.copytree(runtime, resources / "speech", symlinks=True)
    # Copy only the three required models; never ship an obsolete Qwen model.
    for name in ("typhoon-nemotron-int8", "whisper-tiny", "chinda"):
        shutil.copytree(ROOT / "models" / name, resources / "models" / name,
                        ignore=shutil.ignore_patterns("*.part", "*.partial"))
    shutil.copytree(build / "tools", resources / "tools")
    notices = resources / "licenses"
    shutil.copytree(ROOT / "licenses", notices)
    shutil.copy2(ROOT / "macos/THIRD-PARTY-NOTICES.md", resources / "THIRD-PARTY-NOTICES.md")
    for distribution in importlib.metadata.distributions():
        name = distribution.metadata["Name"]
        for file in distribution.files or []:
            if file.name.lower().startswith(("license", "copying", "notice")):
                path = Path(distribution.locate_file(file))
                if path.is_file():
                    target = notices / name / str(file).replace("/", "_")
                    target.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(path, target)
    shutil.copy2(ROOT / "macos/START-HERE.txt", package / "START-HERE.txt")
    # Match Local Wispr's local signing: a stable Apple identity lets macOS
    # recognize this app across rebuilds. CI without a certificate uses ad hoc.
    identity = os.environ.get("MACOS_SIGNING_IDENTITY")
    if identity is None:
        identities = subprocess.run(["security", "find-identity", "-v", "-p", "codesigning"],
                                    text=True, capture_output=True, check=True).stdout
        match = re.search(r'([A-Fa-f0-9]{40}) "(?:Developer ID Application|Apple Development):', identities)
        identity = match[1] if match else "-"
    run("codesign", "--force", "--deep", "--sign", identity, app)
    run("codesign", "--verify", "--deep", "--strict", app)
    run("swiftc", "-swift-version", "5", ROOT / "macos/Sources/DictationKeys.swift",
        ROOT / "macos/Sources/SpeechService.swift", ROOT / "macos/Tests/Service/main.swift",
        "-o", build / "test-service")
    run(build / "test-service", resources, timeout=120)
    run(sys.executable, ROOT / "macos/Tests/verify_bundle.py", app)
    if not args.no_zip:
        archive = package.with_suffix(".zip")
        if archive.exists():
            archive.unlink()
        run("ditto", "-c", "-k", "--sequesterRsrc", "--keepParent", package, archive)
        if archive.stat().st_size >= 2 * 1024**3:
            raise RuntimeError("Archive exceeds the GitHub release asset limit")
        # Verify the actual distributed archive after extraction.
        extracted = build / "extracted"
        if extracted.exists(): shutil.rmtree(extracted)
        run("ditto", "-x", "-k", archive, extracted)
        extracted_app = extracted / package.name / app.name
        run("codesign", "--verify", "--deep", "--strict", extracted_app)
        run(sys.executable, ROOT / "macos/Tests/verify_bundle.py", extracted_app)
        with archive.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        archive.with_suffix(".zip.sha256").write_text(f"{digest}  {archive.name}\n")
        print(f"Ready: {archive} ({archive.stat().st_size / 1024**2:.0f} MiB)", flush=True)


if __name__ == "__main__":
    main()
