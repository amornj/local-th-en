# Local TH-EN for Windows and macOS

## Windows Basic v1.5.1 — Raw Whisper English

**Speak English → Transcript** now uses the final Whisper transcript directly for
the note, automatic copying and insertion. It skips ChindaMT cleanup, preserving
Whisper's wording, fillers and repetitions and avoiding the extra generation time.
The English shortcut follows the same path. Choose **Translation → TH** to translate
the raw English transcript; **Translation → EN** still translates Thai. ChindaMT's
translation completion checks, retries and cached translations are retained.

OpenThai 2.1 replaces Pathumma in this Windows Basic release. Thai mode explicitly uses **th-mix** for English words in Latin letters, with cached CPU INT8 streaming at 560 ms. This is a conversion of the actual 2.1 NeMo checkpoint, not the upstream 2.0 ONNX download. The model's original checkpoint revision, SHA-256, licenses and converted-file hashes are included.

- Common repeated Thai words are normalized: มากมาก → มากๆ, ทุกทุกคน → ทุกๆคน. Latin words and numbers are preserved.
- **Shift+Enter** in the main note adds its text at the scratchpad cursor, with Undo support.
- The scratchpad starts collapsed each launch. Adding a note expands it. Use its subtle chevron to open or close it; closing keeps the text.
- Whisper tiny, ChindaMT 0.8B, English insertion spacing and editable transcript/translation are retained.

| Windows Basic | Thai model | Complete offline download |
| --- | --- | --- |
| **v1.5.1 — new** | OpenThai 2.1 Streaming, th-mix, CPU INT8 | [Download v1.5.1](https://github.com/amornj/local-th-en/releases/download/v1.5.1/LocalThEn-Basic-v1.5.1-Windows-x64.zip) |
| **v1.5.0 — previous** | OpenThai 2.1 Streaming, th-mix, CPU INT8 | [Download v1.5.0](https://github.com/amornj/local-th-en/releases/download/v1.5.0/LocalThEn-Basic-v1.5.0-Windows-x64.zip) |
| **v1.4.1 — previous** | NECTEC Pathumma Streaming 0.6B, CPU INT8 | [Download v1.4.1](https://github.com/amornj/local-th-en/releases/download/v1.4.1/LocalThEn-Basic-v1.4.1-Windows-x64.zip) |

Quit the old app via Tools → Quit, extract the **entire ZIP into a new folder**, then open LocalThEn.exe. Title: **Basic v1.5.1**. Windows 10/11 x64 and .NET Framework 4.8; models, Python, native runtimes and DLLs included. No GPU or runtime internet connection required. Save notes and scratchpad before quitting.

OpenThai's th-mix improves Latin-script English recognition but cannot guarantee every English word or name. INT8 accuracy and speed vary by recording and CPU.

**Model license:** OpenThai Community License 1.1; free for personal use, teaching, research and testing. Operational/commercial use by larger organisations (group annual revenue or institutional budget above USD 10 million) requires an iApp Enterprise License. Full original terms and attribution are bundled. The previous Pathumma v1.4.1 release remains separately available.

Validation gates: native UI/keyboard/model-discovery checks, raw transcript and translation routing, text and speech unit tests, real Thai/English recordings, incremental mixed-script streaming, protocol recovery, portable models/translation, and extracted ZIP verification. Live microphone quality and cross-app insertion still need a check on the target PC.

Source builds: `scripts/setup.ps1` downloads the verified OpenThai INT8 asset from v1.5.0. Reproduce the model conversion with `scripts/export-openthai.py` and the dependencies in `.github/workflows/windows-openthai-release.yml`. NeMo/PyTorch are build dependencies only.

The v1.5.1 workflow `.github/workflows/windows-basic-raw-whisper.yml` reuses the
checksum-pinned v1.5.0 offline dependencies, compiles the current app, runs the full
speech/translation checks and retests the extracted ZIP before publication.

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

`scripts/setup.ps1` installs the CPU speech wheels and downloads OpenThai 2.1, Whisper,
ChindaMT and llama.cpp. `scripts/build-windows.ps1 -Test` builds the native app and
runs its checks. `scripts/package-windows.ps1` assembles the private runtime and
copies only the three approved model directories before verifying the portable ZIP.

Model provenance and conversion parameters are pinned in `windows/assets-openthai.json`.
The converted model carries `openthai.json` with source revision, checkpoint SHA-256,
export tool versions and every weight/token hash. The worker checks these before loading.
The Windows release workflow reproduces the conversion from the original checkpoint;
PyTorch and NeMo are excluded from the end-user download.

All recording and inference are local. Audio is kept in memory. Pause restores normal
shortcut behavior; closing the window keeps the app in the tray. Use Tools → Quit to exit.
The Thai button also handles English terms mixed into Thai speech. English mode remains
Whisper. Review transcripts and translations for names, numbers and meaning.

This is an independent app, unaffiliated with iApp, AIEAT, NVIDIA, ChindaMT or Wispr Flow.
