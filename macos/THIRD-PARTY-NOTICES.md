# Third-party components

The macOS app uses the same pinned Typhoon, Whisper tiny and ChindaMT 0.8B weights as the Windows app. No models are downloaded at runtime.

- Typhoon ASR Streaming Nemotron 0.6B: [Typhoon](https://huggingface.co/typhoon-ai/typhoon-asr-streaming-nemotron-0.6b), [OhMeet INT8 conversion](https://huggingface.co/ohmeet-com/typhoon-asr-streaming-nemotron-0.6b-sherpa-onnx-560ms-int8). NVIDIA Open Model License and included notices; see `models/typhoon-nemotron-int8/LICENSE` and `nvidia/NOTICES.txt`.
- Whisper tiny: [OpenAI Whisper](https://github.com/openai/whisper), MIT. [CTranslate2 conversion](https://huggingface.co/Systran/faster-whisper-tiny).
- ChindaMT 0.8B: [iApp](https://huggingface.co/iapp/ChindaMT-0.8B), Apache 2.0. [GGUF conversion](https://huggingface.co/mradermacher/ChindaMT-0.8B-GGUF).
- [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx): Apache 2.0.
- [faster-whisper](https://github.com/SYSTRAN/faster-whisper), [CTranslate2](https://github.com/OpenNMT/CTranslate2), [llama.cpp](https://github.com/ggml-org/llama.cpp): MIT.
- [CPython](https://www.python.org/): Python Software Foundation License.
- [PyInstaller](https://pyinstaller.org/): GPL 2.0 with its exception permitting bundled applications.
- Other Python packages retain their own licenses, collected under `Contents/Resources/licenses`.

The CPU-only llama.cpp server is built from the pinned unslothai/llama.cpp commit in `windows/assets-lightweight.json`. It uses an authenticated private loopback port, with no external network access or runtime downloads. All inference runs on the CPU with two threads per model. Source revision and licenses ship in `tools/llama`.

This independent app is unaffiliated with Typhoon, NVIDIA, ChindaMT or Wispr Flow.
