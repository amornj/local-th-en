# Local TH-EN Advance v2.2.0

Windows GPU edition based on **Basic v1.6.0**, published on the `advance` branch.

- Thai and mixed speech: **OpenThai 2.1 ASR Offline (809M)**, CTranslate2 CUDA INT8/FP16. Thai text appears after recording stops; this is the offline model.
- English: **Whisper tiny on CUDA**, live draft previews and the raw final transcript. ChindaMT runs only when translation is selected.
- Translation: **ChindaMT 0.8B on the GPU** using the bundled llama.cpp Vulkan backend. All model layers must offload successfully.
- **Shift+Enter** adds the current main note at the scratchpad caret from either editor or elsewhere in the main window. It keeps working after another recording, preserves existing selected scratchpad text, and supports Ctrl+Z. Ctrl+Enter is no longer the send shortcut.
- Scratchpad starts collapsed; adding a note opens it. The small chevron opens or closes it without discarding text.
- Thai numbers become digits; common repetitions such as มากมาก become มากๆ. Mixed English stays in Latin letters when recognized that way.

## Download

[Advance v2.2.0 GPU release](https://github.com/amornj/local-th-en/releases/tag/advance-v2.2.0) · [Previous Advance v2.1.1](https://github.com/amornj/local-th-en/releases/tag/advance-v2.1.1) · [Basic v1.6.0 CPU](https://github.com/amornj/local-th-en/releases/tag/v1.6.0) · [Basic v1.4.1 Pathumma](https://github.com/amornj/local-th-en/releases/tag/v1.4.1).

Extract the complete application ZIP into a new folder and open LocalThEn.exe. If the release has split ZIP parts, use its Get-Advance downloader to verify and join them before extraction. Save notes and quit the older app before starting this one.

Requires Windows 10/11 x64, .NET Framework 4.8 and a modern NVIDIA CUDA-capable GPU with a current driver; 8 GB VRAM recommended. CUDA 12/cuDNN 9 runtime DLLs, model weights, Python and licenses are bundled. No separate CUDA Toolkit, Python, account or internet connection is needed after extraction. Advance refuses CPU fallback. Settings are separate from Basic under `%LOCALAPPDATA%/LocalThEnAdvance`; translation listens only on loopback port 18395.

Audio stays in memory. Review model output, especially names, numbers and translations. OpenThai Community License 1.1 and bundled third-party notices apply. The original OpenThai checkpoint and conversion checksums are retained from Basic v1.6.0.

## Build

Run `scripts/release-advance-offline.ps1` on an internet-connected Windows build host with Python and GitHub CLI. This downloads the checksum-pinned Basic v1.6.0 package, adds pinned NVIDIA CUDA wheels and the pinned Advance Vulkan translator, and builds and runs native and Python unit checks. A CPU-only runner cannot verify real GPU inference. On an NVIDIA PC, run `VerifyLocalThEn.exe`, `Tests/SpeechProtocolTests.py`, `Tests/SpeechFixtureTests.py`, and `Tests/OpenThaiOfflineFixtureTests.py` against the complete extracted app; successful readiness requires CUDA for both speech models and full GPU translation offload.

Validation: native UI/shortcut tests and model-independent Python tests pass on Windows. Packaging checks verify model and DLL provenance. Real GPU speech, microphone quality and cross-app insertion have not been tested for this release on a target GPU PC; the bundled verifier is available for that check.
