# Third-party notices

Local TH-EN adapts the native Windows dictation application in the user's `local-wispr` project. It uses Windows/.NET Framework APIs for the window, audio input, keyboard hook and Unicode insertion.

## Pathumma ASR Streaming 0.6B

Thai-English adaptation: NECTEC, Pattara Tipaksorn and Siwakorn Kaewwichai.
Source: https://huggingface.co/nectec/Pathumma-asr-streaming-th-0.6b
Base: NVIDIA Nemotron Speech Streaming EN 0.6B.
Licensed by NVIDIA Corporation under the NVIDIA Open Model License.
License: https://www.nvidia.com/en-us/agreements/enterprise-software/nvidia-open-model-license/
Trustworthy AI terms: https://www.nvidia.com/en-us/agreements/trustworthy-ai/terms/

Local TH-EN exports the pinned NeMo checkpoint to streaming ONNX and dynamically
quantizes weights to INT8 for CPU inference at a 560 ms chunk size. It does not
retrain the weights. The original model card, license agreement, attribution,
source checkpoint SHA-256 and hashes of the converted files are included in
`models/pathumma-streaming-int8`. This is not an official NVIDIA or NECTEC release.
The exporter is adapted from k2-fsa/sherpa-onnx, copyright 2026 Xiaomi Corp.,
Fangjun Kuang, Apache-2.0 (see `licenses/Pathumma-exporter-Apache-2.0.txt`).

## Speech runtime

- sherpa-onnx / sherpa-onnx-core 2.0.3: Apache-2.0, k2-fsa contributors. Includes ONNX Runtime and native dependencies; upstream license notices are preserved in the wheels' package and dist-info folders.
- NumPy 2.5.1: BSD-3-Clause with bundled numerical-library notices.
- CPython: Python Software Foundation license. `runtime/python/LICENSE.txt` contains the CPython notices.
- Microsoft Visual C++ runtime DLLs are distributed app-locally under Microsoft's redistribution terms.

`runtime/python/PACKAGES.json` lists bundled wheel versions. Original package notices are retained. The bundled faster-whisper audio module imports optional PyAV lazily inside its unused file decoder; in-memory NumPy PCM needs no PyAV/FFmpeg. See `runtime/python/PATCHES.txt`.

## English recognition and cleanup

- OpenAI Whisper tiny / SYSTRAN faster-whisper conversion: MIT. See `licenses/Whisper-MIT.txt`.
- faster-whisper, CTranslate2, Silero VAD and ONNX Runtime: upstream license notices in the bundled wheel distribution directories.
- ChindaMT 0.8B, Q4_K_M conversion by mradermacher: Apache-2.0. See `licenses/Chinda-Apache-2.0.txt`.
- llama.cpp CPU runtime, pinned unsloth build: MIT. See `licenses/llama.cpp-MIT.txt` and `licenses/jsonhpp-MIT.txt`.
- English/runtime pins and checksums: `assets-lightweight.json`.

No PyTorch, NeMo or CUDA is bundled.

Pathumma, NVIDIA, Nemotron and Wispr names remain their respective owners' trademarks.
