# Third-party components

The macOS app uses the same pinned Typhoon, Whisper tiny and Qwen2.5 0.5B weights as the Windows app. No models are downloaded at runtime.

- Typhoon ASR Streaming Nemotron 0.6B: [Typhoon](https://huggingface.co/typhoon-ai/typhoon-asr-streaming-nemotron-0.6b), [OhMeet INT8 conversion](https://huggingface.co/ohmeet-com/typhoon-asr-streaming-nemotron-0.6b-sherpa-onnx-560ms-int8). NVIDIA Open Model License and included notices; see `models/typhoon-nemotron-int8/LICENSE` and `nvidia/NOTICES.txt`.
- Whisper tiny: [OpenAI Whisper](https://github.com/openai/whisper), MIT. [CTranslate2 conversion](https://huggingface.co/Systran/faster-whisper-tiny).
- Qwen2.5 0.5B Instruct: [Qwen](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct), Apache 2.0. [Bartowski GGUF conversion](https://huggingface.co/bartowski/Qwen2.5-0.5B-Instruct-GGUF).
- [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx): Apache 2.0.
- [faster-whisper](https://github.com/SYSTRAN/faster-whisper), [CTranslate2](https://github.com/OpenNMT/CTranslate2), [llama.cpp](https://github.com/ggml-org/llama.cpp), [llama-cpp-python](https://github.com/abetlen/llama-cpp-python): MIT.
- [CPython](https://www.python.org/): Python Software Foundation License.
- [PyInstaller](https://pyinstaller.org/): GPL 2.0 with its exception permitting bundled applications.
- Other Python packages retain their own licenses, collected under `Contents/Resources/licenses`.

`llama-cpp-python` 0.3.16 is built from its checksum-pinned PyPI source distribution with the unconditional Apple Metal CMake setting changed to OFF. All inference is on the CPU, with two threads per model. This build does not include a model server or expose a network port.

This independent app is unaffiliated with Typhoon, NVIDIA, Qwen or Wispr Flow.
