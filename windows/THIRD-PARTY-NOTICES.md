# Third-party notices

Local TH-EN adapts the native Windows dictation application in the user's `local-wispr` project. It uses Windows/.NET Framework APIs for the window, audio input, keyboard hook and Unicode insertion.

## OpenThai 2.1 ASR Offline

Developed by iApp, launched with AIEAT. Source: https://huggingface.co/iapp/OpenThai2.1-ASR-Offline-20261212
OpenThai Community License 1.1; original LICENSE, NOTICE and source model card are retained in `models/openthai-2.1-offline-int8`.
The model is based on OpenAI Whisper large-v3-turbo (MIT) and a public Thai fine-tune; see the original NOTICE for all third-party credits.
Local TH-EN changes: CTranslate2 INT8 CPU conversion, greedy Thai transcription with VAD/28-second chunks, the 16-token repetition guard, Unicode normalization and Thai repetition/number cleanup. Source and converted-model hashes and converter versions are in `openthai-offline.json`.
Not endorsed by iApp, AIEAT or OpenAI. The licence's organisational revenue/budget conditions still apply to operational/commercial use; see the included licence.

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
- llama.cpp Vulkan GPU runtime, pinned ggml-org build: MIT. See `licenses/llama.cpp-MIT.txt` and `licenses/jsonhpp-MIT.txt`.
- English/runtime pins and checksums: `assets-lightweight.json`.

No PyTorch or NeMo is bundled. NVIDIA CUDA 12 runtime, cuBLAS and cuDNN 9 Windows DLLs are redistributed from pinned official NVIDIA PyPI wheels. Original notices and license texts are in `licenses/NVIDIA`; wheel checksums, versions and DLL hashes are in `runtime/cuda/CUDA-RUNTIME.json`. The model INT8 weights are loaded with CUDA INT8/FP16 computation. The tiny Silero voice activity detector runs on CPU. Translation uses the Vulkan backend with all model layers on GPU.

OpenThai, iApp, NVIDIA, Nemotron and Wispr names remain their respective owners' trademarks.
