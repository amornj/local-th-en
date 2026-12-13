Windows Basic v1.6.1 updates Basic 1.6 to **Pruksa-Stream v3.0 by Genius-Tree Co., Ltd.** for Thai and Thai-English mixed speech.

- Thai live drafts return with cache-aware 560 ms streaming on CPU INT8. The final tail is flushed when recording stops.
- **Shift+Enter** adds the main note at the scratchpad cursor from either editor. Repeated notes, selected-text preservation and Undo are retained. Ctrl+Enter is no longer the add-note shortcut.
- English keeps Whisper tiny live previews (approximately every 3 seconds) and the final raw transcript. Transcript mode bypasses ChindaMT rewriting; ChindaMT 0.8B remains available for translation.
- Thai number and common repetition normalization remain enabled.

Quit the previous app using **Tools → Quit**, extract the entire ZIP into a new folder, and open **LocalThEn.exe**. The title shows **Basic v1.6.1**. Models, private Python runtime, native DLLs and licenses are included. Requires Windows 10/11 x64 and .NET Framework 4.8; no GPU or internet connection is needed at runtime.

Powered by Pruksa-Stream Thai ASR by Genius-Tree Co., Ltd. (https://huggingface.co/geniustree/pruksa-stream). Derived from NECTEC Pathumma ASR Streaming. Model weights and this derivative ONNX INT8 conversion: **CC-BY-SA-4.0**, with attribution, original notices and full terms bundled. The app uses greedy streaming and does not claim the publisher's beam-search accuracy or CPU timings.

Release gates: model identity and SHA-256 checks, real Thai/English and mixed speech, incremental drafts, chunk consistency, silence and repeated sessions, Shift+Enter in both editors, raw English transcript and bidirectional translation, and verification after extracting the complete ZIP. Live microphone quality and insertion into other apps still require checking on the target PC.
