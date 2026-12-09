# Local TH-EN for Windows and macOS

## Windows Basic v1.4.1 — Paint error fix

[Download the complete Windows x64 ZIP](https://github.com/amornj/local-th-en/releases/download/v1.4.1/LocalThEn-Basic-v1.4.1-Windows-x64.zip).
Extract the entire ZIP, quit the previous app from Tools → Quit, then open LocalThEn.exe.

Fixes the "Parameter is not valid" startup/layout error and red error boxes over panels and buttons. Rounded controls now handle temporarily collapsed drawing areas safely and repaint normally when layout expands them.

- Thai and mixed Thai-English speech: **NECTEC Pathumma ASR Streaming 0.6B**, CPU INT8 ONNX, 560 ms streaming chunks.
- English mode: Whisper tiny with live previews, followed by ChindaMT 0.8B cleanup.
- ChindaMT Thai ↔ English translation, editable transcript, scratchpad, configurable shortcuts, and English insertion spacing are retained.
- Typhoon weights are excluded from the Windows Basic package. Saved paths to the old model are migrated to the bundled Pathumma directory.
- All models, private runtimes, DLLs and licenses are included. Windows 10/11 x64, .NET Framework 4.8; no GPU, Python installation or connection is required at runtime.

Default shortcuts: hold Right Alt for Thai/mixed speech or Right Ctrl for English. Switch between Transcript and Translation after recording.
Pathumma uses incremental cached decoding while audio arrives; the final encoder chunk is flushed on release. Actual CPU speed depends on the computer.

Source builds: `scripts/setup.ps1` downloads the converted Pathumma model asset from v1.4.0. To reproduce the conversion, use `scripts/export-pathumma.py` with the build dependencies in `.github/workflows/windows-pathumma.yml` (Python 3.11, PyTorch, NeMo). NeMo/PyTorch are build-time dependencies only.

The release pipeline validates model provenance/checksums, compiles the native app, exercises real Thai/English speech and incremental streaming, tests cancellation and malformed requests, then extracts and retests the portable ZIP before publication. Live microphone and cross-app insertion still require a manual check on the target PC.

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

`scripts/setup.ps1` installs the CPU speech wheels and downloads Pathumma, Whisper,
ChindaMT and llama.cpp. `scripts/build-windows.ps1 -Test` builds the native app and
runs its checks. `scripts/package-windows.ps1` assembles the private runtime and
copies only the three approved model directories before verifying the portable ZIP.

Model provenance and conversion parameters are pinned in `windows/assets-pathumma.json`.
The converted model carries `pathumma.json` with source revision, checkpoint SHA-256,
export tool versions and every weight/token hash. The worker checks these before loading.
The Windows release workflow reproduces the conversion from the original checkpoint;
PyTorch and NeMo are excluded from the end-user download.

All recording and inference are local. Audio is kept in memory. Pause restores normal
shortcut behavior; closing the window keeps the app in the tray. Use Tools → Quit to exit.
The Thai button also handles English terms mixed into Thai speech. English mode remains
Whisper. Review transcripts and translations for names, numbers and meaning.

This is an independent app, unaffiliated with NECTEC, NVIDIA, ChindaMT or Wispr Flow.
