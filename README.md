# Local TH-EN Basic v1.6.2

[Download complete Windows x64 ZIP](https://github.com/amornj/local-th-en/releases/download/v1.6.2/LocalThEn-Basic-v1.6.2-Windows-x64.zip)

Pruksa Stream v3.0 provides Thai/mixed speech live drafts using CPU INT8. English uses raw Whisper tiny with live previews; ChindaMT 0.8B is used for translation. Shift+Enter adds the main note to the scratchpad from either editor. Extract the complete ZIP into a new folder and open LocalThEn.exe.

Powered by Pruksa-Stream Thai ASR by Genius-Tree Co., Ltd. — https://huggingface.co/geniustree/pruksa-stream. Model weights and the derivative conversion are CC-BY-SA-4.0. See windows/THIRD-PARTY-NOTICES.md for attribution and bundled terms. Build and release: .github/workflows/windows-pruksa-release.yml; source setup: scripts/setup.ps1.

If dictation stays in the clipboard but does not appear in your text box, enable **Settings > Send Ctrl+V to paste text (compatibility mode)** and save. This setting defaults to off and is saved per PC. Compatibility mode copies the result even when auto-copy is off, bypasses text-field accessibility checks, and sends Ctrl+V once. Keep the same text box and cursor selected until pasting finishes. It checks the native window/control, but cannot detect moving between web fields that share one native control or moving the caret. It does not confirm insertion or retry automatically. Tools > Test insertion uses this setting too.

The following older release notes document previous versions.

# Local TH-EN for Windows and macOS

## Windows Basic v1.6.0 — OpenThai Offline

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

## macOS

Complete offline Basic app downloads (v1.3.2, macOS 14 or later):

- **[Apple Silicon — M1 or newer](https://github.com/amornj/local-th-en/releases/download/v1.3.2-macos/LocalThEn-macOS-arm64.zip)**
- **[Intel Mac](https://github.com/amornj/local-th-en/releases/download/v1.3.2-macos/LocalThEn-macOS-x86_64.zip)**

The native macOS app follows Windows Basic v1.3.1 on main: dark two-pane workspace, editable note and scratchpad, live Whisper English draft previews, and ChindaMT 0.8B for English cleanup and Thai ↔ English translation. The complete final Whisper transcript is shown before cleanup. Transcript and translation are kept separately, so switching back never back-translates. Editing the source invalidates the cached translation; translation edits remain while switching views.

Extract the ZIP, drag **Local TH-EN.app** to Applications, and open it. Enable **Microphone** and **Accessibility**; use **Input Monitoring…** if shortcuts need access. All three models and private CPU runtimes are bundled. No Python, Ollama, account or internet connection is needed to run.

| Hold to speak | Recognition and processing |
| --- | --- |
| **Left Control (⌃)** | Thai: Typhoon Nemotron INT8, Unicode normalization and spoken cardinal numbers to digits |
| **Left Option (⌥)** | English: Whisper tiny INT8 preview and final recognition, followed by ChindaMT cleanup |

Choose **Speak Thai / Speak English** for the microphone button and **Transcript / Translation** for output. These controls also work after recording. English translates to Thai and Thai translates to English. Whisper draft previews refresh about every three seconds; final recognition always uses the complete recording. Recordings stop after two minutes. **Settings… (⌘,)** changes either hold-to-speak key. Pause restores normal use of selected keys and keeps the models resident.

**Add to scratchpad →** inserts the current note at the scratchpad cursor without deleting existing text, including a selection. **⌘Z** undoes it. Both editors support Copy and Save as UTF-8 text. **Save notes and scratchpad before quitting**; text is held in memory with no automatic history.

Click a destination field before using a shortcut or bringing the app forward for button recording. Completed text is copied by default; automatic insertion uses Accessibility replacement and then Unicode events when needed. It checks the original field, cursor and text where exposed. Changing the destination cancels insertion. English output adds exactly one trailing space between dictations; manual Copy preserves the note text. Failed cleanup or translation keeps the source for review without automatic insertion. Preferences disable copying or insertion independently. **Test text insertion…** gives 10 seconds to click an editor, then sends a Thai/English sample without microphone recognition.

Closing the window keeps the app in the menu bar. Quit unloads the models. Audio stays in memory. CPU inference uses two threads per model. ChindaMT runs as a private child on an authenticated loopback port, never exposed to other computers. Review names, numbers and translations before use.

The download is **ad-hoc signed and not Apple-notarized**. If macOS blocks first launch, try opening it, then use **System Settings → Privacy & Security → Open Anyway** for this app. Quit the previous version before replacing it. If Accessibility stops working after updating, remove the old entry and add the updated app again. SHA-256 checksums accompany each ZIP. See [installation details](macos/START-HERE.txt) and [release notes](macos/RELEASE-NOTES.md).

Build on a native Intel or Apple Silicon Mac with Apple Command Line Tools, CMake and [uv](https://docs.astral.sh/uv/):

```sh
uv python install 3.12.12
uv venv --managed-python --python 3.12.12 .venv-macos
uv pip install --python .venv-macos/bin/python -r macos/requirements.txt
.venv-macos/bin/python scripts/setup-macos.py
.venv-macos/bin/python scripts/package-macos.py
```

The build compiles a pinned, static CPU llama.cpp engine capable of running ChindaMT, freezes the speech worker, and includes only the three required models and their licenses. It checks native hotkeys, insertion, note state, both speech languages, bidirectional translation, silence, cancellation, preview events and malformed-request recovery. The ZIP is extracted and the shipped worker retested before publication. The GitHub Actions workflow builds Intel and Apple Silicon on native runners, and publishes the release only after both verified ZIPs and checksums are uploaded. CI signs ad hoc; local builds use an available Apple signing identity or `MACOS_SIGNING_IDENTITY`.

## Build Windows Basic

Run `scripts/setup.ps1`, then `scripts/build-windows.ps1 -Test`. Source setup downloads the converted offline model from v1.6.0. `scripts/package-windows.ps1` assembles the CPU app. `scripts/export-openthai-offline.py` reproduces the CTranslate2 INT8 conversion; the release workflow is `.github/workflows/windows-basic-offline.yml`. Source revision, source hashes, converter versions and converted-file hashes accompany the model in `openthai-offline.json`. PyTorch and Transformers are conversion tools and are not required by the portable app.
