OpenThai 2.1 replaces Pathumma in this Windows Basic release. Thai mode explicitly uses **th-mix** for English words in Latin letters, with cached CPU INT8 streaming at 560 ms. This is a conversion of the actual 2.1 NeMo checkpoint, not the upstream 2.0 ONNX download. The model's original checkpoint revision, SHA-256, licenses and converted-file hashes are included.

- Common repeated Thai words are normalized: มากมาก → มากๆ, ทุกทุกคน → ทุกๆคน. Latin words and numbers are preserved.
- **Shift+Enter** in the main note adds its text at the scratchpad cursor, with Undo support.
- The scratchpad starts collapsed each launch. Adding a note expands it. Use its subtle chevron to open or close it; closing keeps the text.
- Whisper tiny, ChindaMT 0.8B, English insertion spacing and editable transcript/translation are retained.

| Windows Basic | Thai model | Complete offline download |
| --- | --- | --- |
| **v1.5.0 — new** | OpenThai 2.1 Streaming, th-mix, CPU INT8 | [Download v1.5.0](https://github.com/amornj/local-th-en/releases/download/v1.5.0/LocalThEn-Basic-v1.5.0-Windows-x64.zip) |
| **v1.4.1 — previous** | NECTEC Pathumma Streaming 0.6B, CPU INT8 | [Download v1.4.1](https://github.com/amornj/local-th-en/releases/download/v1.4.1/LocalThEn-Basic-v1.4.1-Windows-x64.zip) |

Quit the old app via Tools → Quit, extract the **entire ZIP into a new folder**, then open LocalThEn.exe. Title: **Basic v1.5.0**. Windows 10/11 x64 and .NET Framework 4.8; models, Python, native runtimes and DLLs included. No GPU or runtime internet connection required. Save notes and scratchpad before quitting.

OpenThai's th-mix improves Latin-script English recognition but cannot guarantee every English word or name. INT8 accuracy and speed vary by recording and CPU.

**Model license:** OpenThai Community License 1.1; free for personal use, teaching, research and testing. Operational/commercial use by larger organisations (group annual revenue or institutional budget above USD 10 million) requires an iApp Enterprise License. Full original terms and attribution are bundled. The previous Pathumma v1.4.1 release remains separately available.

Validation gates: native UI/keyboard/model-discovery checks, text and speech unit tests, real Thai/English recordings, incremental mixed-script streaming, protocol recovery, portable models/cleanup/translation, and extracted ZIP verification. Live microphone quality and cross-app insertion still need a check on the target PC.
