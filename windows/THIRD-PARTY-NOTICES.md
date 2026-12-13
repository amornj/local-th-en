# Third-party notices

Local TH-EN adapts the native Windows dictation application in the user's `local-wispr` project. It uses Windows/.NET Framework APIs for the window, audio input, keyboard hook and Unicode insertion.

## Pruksa-Stream v3.0

Powered by Pruksa-Stream Thai ASR by Genius-Tree Co., Ltd.
https://huggingface.co/geniustree/pruksa-stream

Derived from NECTEC Pathumma ASR Streaming (https://huggingface.co/nectec/Pathumma-asr-streaming-th-0.6b), built on NVIDIA NeMo FastConformer-RNNT. Model weights: CC-BY-SA-4.0; framework: Apache-2.0. Original NOTICE, model card and full model license are bundled in models/pruksa-stream-v3-int8.

Local TH-EN changes: separate decoder/joiner ONNX export, cache-aware 560 ms streaming, dynamic INT8 CPU quantization, greedy decoding, onset padding and end-of-stream flush. The derivative model weights remain CC-BY-SA-4.0. Original checkpoint revision/checksum and converted-file hashes are in pruksa.json. No endorsement by Genius-Tree, NECTEC or NVIDIA is implied.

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
