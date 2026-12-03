# Third-party notices — Local TH-EN Advance

The Windows application uses Windows/.NET Framework APIs for its window, audio input, keyboard shortcuts and Unicode insertion.

## Typhoon ASR Streaming Nemotron 0.6B

Thai adaptation: Typhoon / SCB DataX / SCB 10X. Base: NVIDIA Nemotron 3.5 ASR Streaming 0.6B. License: OpenMDW-1.1.

- Original model: https://huggingface.co/typhoon-ai/typhoon-asr-streaming-nemotron-0.6b
- FP32 ONNX conversion: https://huggingface.co/wannaphong/typhoon-asr-streaming-nemotron-0.6b-fp32-onnx
- Reference streaming engine: https://github.com/codavidgarcia/nemotron-3.5-asr-streaming-onnx, commit fe19096c852a957af1362c8facb2957b8f606c57, Apache-2.0.

Advance adapts the reference engine for Typhoon's dynamic encoder, required th-TH prompt and CUDA execution. CPU work includes audio features and shape/index bookkeeping. Neural-kernel GPU placement is verified with ONNX Runtime profiling. The original model license and NVIDIA notices accompany the package.

## Bark English recognition and cleanup

Underdog Bark 3.0 Clean by Loyal.ai / Underdog (previously ConwayResearch). License: CC BY-NC 4.0. Personal, non-commercial use; commercial use requires the model owner's separate license.

https://huggingface.co/LoyalAI/Underdog-Bark-3.0-Clean

The package retains the original LICENSE, NOTICE, model card and loader with the model files. windows/bark_runtime.py derives from the pinned loader; unused online convenience helpers are removed. Advance loads its processor and generation configuration from bundled NVIDIA Parakeet TDT v3 files. NVIDIA Parakeet upstream components are CC BY 4.0; attribution is in the included Bark NOTICE.

## ChindaMT translation

ChindaMT 0.8B by iApp Technology, derived from Qwen3.5 0.8B. Apache-2.0. Q4_K_M GGUF conversion by mradermacher.

- https://huggingface.co/iapp/ChindaMT-0.8B
- https://huggingface.co/mradermacher/ChindaMT-0.8B-GGUF
- llama.cpp b12948 Vulkan runtime: MIT, https://github.com/ggml-org/llama.cpp

## Private runtime

CPython (Python Software Foundation), PyTorch and its CUDA/cuDNN runtime components, Transformers, ONNX Runtime GPU, NumPy, constriction, librosa, soundfile and soxr retain their original licenses and redistribution notices in their package/dist-info directories. runtime/python/PACKAGES.json records the exact shipped versions. runtime/python/LICENSE.txt contains CPython's license. Microsoft Visual C++ runtime DLLs are distributed app-locally under Microsoft's redistribution terms.

windows/assets-advance.json pins model sources, revisions and checksums. Package licenses accompany the download. No Whisper or Qwen2.5 model is included in this build. Typhoon, NVIDIA, Bark, Underdog, Chinda, Qwen and Wispr names remain their respective owners' trademarks; this is an independent application.
