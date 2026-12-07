Windows Basic now uses **NECTEC Pathumma ASR Streaming 0.6B** for Thai and mixed Thai-English speech. Typhoon model files are removed from this Windows package.

- CPU-only INT8 ONNX conversion with cached incremental decoding and 560 ms streaming chunks.
- Live Thai/mixed speech drafts, final-word flush, and automatic migration from old Typhoon model paths.
- Whisper English recognition/previews and ChindaMT 0.8B cleanup/translation are retained.
- The workspace, scratchpad, number conversion, configurable hotkeys and English insertion spacing are retained.
- Complete ZIP includes all models, runtimes, DLLs and licenses. No separate Python/model installation, GPU or connection is needed at runtime.

Download **LocalThEn-Basic-v1.4.0-Windows-x64.zip**, extract the entire ZIP into a new folder, quit the old app using Tools → Quit, then open LocalThEn.exe. Check that the window shows v1.4.0 and Pathumma Streaming 0.6B INT8. Windows 10/11 x64 and .NET Framework 4.8 are required.

The separate Pathumma model ZIP is for source builds; ordinary users only need the complete app ZIP. SHA-256 checksum files are provided.

Validation: native Windows checks, worker protocol and error recovery, real synthetic Thai/English speech, incremental mixed speech, model identity/hashes, and extracted portable-package model load, silence, cleanup and translation. Actual latency depends on the CPU. Live microphone and insertion into other apps still need a manual check on the target PC.

Model: https://huggingface.co/nectec/Pathumma-asr-streaming-th-0.6b (revision ca3e29c73e01a1bf74c0de5edd69ccf07eaf9898). Converted to streaming ONNX INT8 by Local TH-EN; original model license, attribution and provenance are included. This is not an official NECTEC or NVIDIA release.
