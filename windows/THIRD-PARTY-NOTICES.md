# Third-party notices

Local TH-EN adapts the native Windows dictation application in the user's `local-wispr` project. It uses Windows/.NET Framework APIs for the window, audio input, keyboard hook and Unicode insertion.

## Typhoon ASR Streaming Nemotron 0.6B

Original weights and Thai adaptation: Typhoon / SCB DataX / SCB 10X. Base: NVIDIA Nemotron 3.5 ASR Streaming 0.6B. License: **OpenMDW-1.1**. The community INT8 ONNX export is by OhMeet. Conversion changes the file format and quantizes the weights; it is not endorsed by the original model authors.

Original model: https://huggingface.co/typhoon-ai/typhoon-asr-streaming-nemotron-0.6b

Conversion: https://huggingface.co/ohmeet-com/typhoon-asr-streaming-nemotron-0.6b-sherpa-onnx-560ms-int8

The unchanged model license, NVIDIA notices, and conversion README are bundled at `models/typhoon-nemotron-int8/LICENSE`, `models/typhoon-nemotron-int8/nvidia/NOTICES.txt`, and `models/typhoon-nemotron-int8/README.md`. Asset revisions/checksums are in `assets.json`.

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

Typhoon, NVIDIA, Nemotron and Wispr names remain their respective owners' trademarks.
