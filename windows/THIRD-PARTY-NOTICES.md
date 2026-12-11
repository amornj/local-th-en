# Third-party notices

Local TH-EN adapts the native Windows dictation application in the user's `local-wispr` project. It uses Windows/.NET Framework APIs for the window, audio input, keyboard hook and Unicode insertion.

## OpenThai 2.1 ASR Streaming

Developed by iApp, launched with AIEAT. Based on NVIDIA Nemotron 3.5 ASR Streaming 0.6B.
Source: https://huggingface.co/iapp/OpenThai2.1-ASR-Streaming-20261202
OpenThai Community License 1.1. See `models/openthai-2.1-streaming-int8/LICENSE`.
The original NOTICE, OpenMDW-1.1 license and NVIDIA model notices are preserved alongside it.
Free for personal use, teaching, research and testing; commercial/operational use above
the license's USD 10 million group revenue or institutional budget threshold needs an iApp Enterprise License.

Local TH-EN changes: NeMo checkpoint converted to cache-aware streaming ONNX INT8,
560 ms chunks, th-mix prompt, pause segmentation and common Thai repetition cleanup.
Checkpoint revision/SHA-256 and converted-file hashes are recorded in openthai.json.
Not endorsed by iApp, AIEAT or NVIDIA.

Prompted streaming export helpers adapted from k2-fsa/sherpa-onnx,
copyright 2026 Julian Pscheid, Apache-2.0; see `licenses/OpenThai-exporter-Apache-2.0.txt`.

## Speech runtime

- sherpa-onnx / sherpa-onnx-core 2.0.3: Apache-2.0, k2-fsa contributors. Includes ONNX Runtime and native dependencies; upstream license notices are preserved in the wheels' package and dist-info folders.
- NumPy 2.5.1: BSD-3-Clause with bundled numerical-library notices.
- CPython: Python Software Foundation license. `runtime/python/LICENSE.txt` contains the CPython notices.
- Microsoft Visual C++ runtime DLLs are distributed app-locally under Microsoft's redistribution terms.

`runtime/python/PACKAGES.json` lists bundled wheel versions. Original package notices are retained. The bundled faster-whisper audio module imports optional PyAV lazily inside its unused file decoder; in-memory NumPy PCM needs no PyAV/FFmpeg. See `runtime/python/PATCHES.txt`.

## English recognition and translation

- OpenAI Whisper tiny / SYSTRAN faster-whisper conversion: MIT. See `licenses/Whisper-MIT.txt`.
- faster-whisper, CTranslate2, Silero VAD and ONNX Runtime: upstream license notices in the bundled wheel distribution directories.
- ChindaMT 0.8B for translation only, Q4_K_M conversion by mradermacher: Apache-2.0. See `licenses/Chinda-Apache-2.0.txt`.
- llama.cpp CPU runtime, pinned unsloth build: MIT. See `licenses/llama.cpp-MIT.txt` and `licenses/jsonhpp-MIT.txt`.
- English/runtime pins and checksums: `assets-lightweight.json`.

No PyTorch, NeMo or CUDA is bundled.

OpenThai, iApp, NVIDIA, Nemotron and Wispr names remain their respective owners' trademarks.
