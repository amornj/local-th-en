Windows Basic v1.6.0 replaces OpenThai 2.1 Streaming with **OpenThai 2.1 ASR Offline (809M, Whisper large-v3-turbo adaptation)**, converted to CTranslate2 INT8 for local CPU inference.

- **Thai mode decodes after recording stops.** This is an offline model; live Thai streaming drafts are no longer shown. Audio remains in memory on the PC. Longer dictations are decoded in chunks of up to 28 seconds with voice-activity detection.
- **Ctrl+Enter works anywhere in the main window, including inside the scratchpad.** After adding one note and recording another, Ctrl+Enter still sends the newest main note at the scratchpad caret. It preserves existing selected scratchpad text and supports Ctrl+Z. The old Shift+Enter shortcut in the main note remains available.
- The scratchpad still starts collapsed and opens when a note is added. Its chevron closes it without clearing text.
- Thai number normalization and common Thai repetition cleanup remain: แปดสิบห้า → 85; มากมาก → มากๆ. English words from the Thai model remain in Latin letters when recognized that way.
- The v1.5.1 raw Whisper English behavior is preserved: English Transcript bypasses ChindaMT cleanup; English preview and optional ChindaMT translation still work.

| Windows Basic | Thai recognizer | Complete offline app |
| --- | --- | --- |
| **v1.6.0 — new** | OpenThai 2.1 Offline, CPU INT8; text after release | [Download v1.6.0](https://github.com/amornj/local-th-en/releases/download/v1.6.0/LocalThEn-Basic-v1.6.0-Windows-x64.zip) |
| v1.5.1 | OpenThai 2.1 Streaming; raw Whisper English | [Download v1.5.1](https://github.com/amornj/local-th-en/releases/download/v1.5.1/LocalThEn-Basic-v1.5.1-Windows-x64.zip) |
| v1.4.1 | NECTEC Pathumma Streaming | [Download v1.4.1](https://github.com/amornj/local-th-en/releases/download/v1.4.1/LocalThEn-Basic-v1.4.1-Windows-x64.zip) |

Quit the old app via **Tools → Quit**, extract the **entire ZIP into a new folder**, and open LocalThEn.exe. The title bar shows **Basic v1.6.0**. Models, private Python runtime, native DLLs and licenses are bundled. Windows 10/11 x64 and .NET Framework 4.8; no GPU, account, Python installation or runtime internet connection is required. Save notes before quitting. Saved paths to the previous Thai model automatically switch to the bundled offline model.

CPU speed varies with the PC and recording length. Basic uses greedy decoding (beam 1) and the model's recommended 16-token repetition guard. Names, numbers and mixed English can still be misrecognized. INT8 is a conversion, not the model publisher's full-precision benchmark.

OpenThai Community License 1.1 applies, with the original LICENSE and NOTICE bundled. Research, teaching, personal use and testing are free. Operational/commercial use by organisations above the USD 10 million group-revenue/institutional-budget threshold needs an iApp Enterprise License. Developed by iApp, launched with AIEAT; based on OpenAI Whisper and a public Thai fine-tune. Local TH-EN conversion is independent and not endorsed by them.

Release gates cover Ctrl+Enter with either editor focused and repeated recordings, Undo and selected-text preservation, model identity/checksums, offline audio lifetime and cancellation, silence rejection, real Thai/English/mixed speech, worker recovery, raw English and bidirectional translation, and the extracted portable ZIP. Live microphone quality and insertion in other apps need a check on the target PC.
