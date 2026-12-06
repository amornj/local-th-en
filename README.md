# Local TH-EN for Windows and macOS

One offline app for Thai and English dictation. Adapted from [Local Thai](https://github.com/amornj/local-thai) and [Local Wispr Windows](https://github.com/amornj/local-wispr-window).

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

## Windows

**[Download Local TH-EN Basic v1.3.1 (complete Windows ZIP)](https://github.com/amornj/local-th-en/releases/download/v1.3.1/LocalThEn-Basic-v1.3.1-Windows-x64.zip)**

The updated Basic v1.3.1 build includes the application, Typhoon Nemotron 0.6B INT8, ChindaMT 0.8B, Whisper tiny for English recognition, and all required runtimes. Extract **all** files, then double-click `LocalThEn.exe`. No separate model, Python or Ollama installation is needed. The app runs offline after extraction; keep the complete folder together.

Open `LocalThEn.exe` in the complete portable folder and wait for **Click to record**. Click a text field in another app, hold a shortcut, speak, and release the same key to insert.

The main window's heading and title bar show the app version, also included in the EXE's file properties. Quit the older app from the tray before opening an updated copy.

| Hold to speak | Recognition and cleanup |
| --- | --- |
| **Right Alt** | Thai: Typhoon ASR Streaming Nemotron 0.6B INT8, with the same Thai Unicode normalization as Local Thai |
| **Right Ctrl** | English: Whisper tiny INT8 recognition followed by ChindaMT 0.8B Q4_K_M cleanup |

All three models load automatically on startup and stay resident while paused or in the tray. ChindaMT handles text, so English also needs Whisper to recognize audio. Thai mode now converts common spoken cardinal numbers into Arabic digits (for example, แปดสิบห้า → 85) before optional translation by ChindaMT. Ambiguous Thai words and unsupported number formats may remain unchanged.

Enable **Settings → Auto translate Thai to English**, then save, to receive English text when dictating with the Thai shortcut or the Thai microphone preview. Typhoon recognizes the Thai speech and passes its transcript to the local ChindaMT model for translation. The English result is shown in the app and used for clipboard copying and automatic insertion according to your settings. This option is off by default and remembered across launches. Review translations, especially names, numbers, and meaning; the bundled ChindaMT model is small. If translation fails, the original transcript stays visible without automatic copying or insertion.

Change each shortcut independently in **Settings → Thai / English hotkey**. Choose left/right Alt, Ctrl or Shift, Caps Lock, F1–F24, Pause, Scroll Lock or Insert. These are single hold-to-speak keys. Save applies them immediately and remembers them for the next launch, without reloading models. Each mode must use a different key; **Restore default keys** restores the table above. The main window always shows your current shortcuts. Selected keys are reserved while enabled; pause the app to use them normally.

Choose the Thai or English hotkey for each recording. Language detection is not used. Caps Lock works normally unless you assign it to one of the two languages. Thai text goes through ChindaMT only when English translation is enabled. Review names, numbers, and meaning.

The microphone button records a preview in the app; Settings chooses its language. Completed, cleaned text is **copied to the clipboard by default**, even when automatic insertion is unavailable. Settings can turn copying off; an existing saved preference is retained. **Copy text** copies manually. **Clear** removes the current text. Closing keeps the app in the tray; **Tools → Quit Local TH-EN** exits and stops its own workers. Pause keeps all models loaded and restores normal use of your selected keys. Recordings stop after two minutes.

The tray icon stays **yellow while recording**, whether the window is open, minimized, or closed to the tray. It flashes **green for 0.5 seconds as soon as the completed, cleaned text is ready**. Green means text has been generated, regardless of automatic insertion. If you do not see the text in your app, press **Ctrl+V**. If automatic copying is disabled, open Local TH-EN and use **Copy text** first. Silence or failed cleanup does not flash green.

Automatic insertion uses writable Windows UI Automation text fields. Changing the destination, selection, or cursor cancels insertion and keeps text for copying. Password and read-only fields are excluded. Custom editors or elevated apps may require copying. With automatic copying enabled, the app pastes once at the cursor; with copying disabled it types Unicode without changing the clipboard. Failed or truncated cleanup is never inserted automatically; the raw transcript remains visible.

**Word for the web:** its custom browser editor can appear as a container rather than a writable text field with a verifiable cursor. This version cannot automatically insert unless Windows exposes the text and selection required by the checks above. This is a limitation of the app's current insertion method; ordinary paste is supported by Word for the web. Keep Word in **Editing** mode, click the document body, and press **Ctrl+V** after recording. See [Microsoft's copy and paste guidance](https://support.microsoft.com/en-us/word/copy-and-paste-in-office-for-the-web).

## Local processing

Windows 10/11 x64 with .NET Framework 4.8. CPU inference uses a fixed **2 threads per model**, with no thread setting to adjust. CPU only; no GPU, account, API key, Ollama, or background downloads. Models and the private Python runtime are bundled. Audio and text pass through memory and private pipes, with no recording or transcript history. Preferences use `%LOCALAPPDATA%/LocalThEn`, independently of the reference apps. ChindaMT uses the app's dedicated loopback port **18394**, with idle unloading disabled.

Typhoon weights are the checksum-pinned [OhMeet INT8 conversion](https://huggingface.co/ohmeet-com/typhoon-asr-streaming-nemotron-0.6b-sherpa-onnx-560ms-int8), using the required `th-TH` prompt, 128-dimensional features, and CPU streaming. English assets and llama.cpp are pinned in `windows/assets-lightweight.json`. Licenses and notices ship in the package.

## Build and package

On an internet-connected Windows x64 build computer with **Python 3.14**:

```powershell
.\scripts\setup.ps1
.\scripts\package-windows.ps1
```

Setup installs the pinned CPU dependencies, fetches/verifies assets, compiles, and runs native tests. Downloads happen only during setup. Output: `dist/LocalThEn-Windows-x64/LocalThEn.exe` and the complete `.zip` with its `.sha256` file. Distribute the whole ZIP, not just the EXE. Generated weights and runtimes are excluded from Git.

Compile and run native tests without downloading:

```powershell
.\scripts\build-windows.ps1 -Test
python -B Tests\SpeechUnitTests.py
```

`VerifyLocalThEn.exe` in the portable folder checks local dependency paths, loads both speech models and ChindaMT, tests both explicit language modes with silence/repeated captures, and exercises real English cleanup and Thai-to-English translation without recording the microphone. `Tests/SpeechProtocolTests.py` checks worker framing, invalid requests, recovery, cancellation, and repeated modes.

This is an independent app, unaffiliated with Typhoon, NVIDIA, ChindaMT, or Wispr Flow.

### Windows Basic v1.3.1
Advance-style dark note workspace, bilingual transcript/translation views, scratchpad, and live revisable Whisper English previews. The full final recording is recognized before ChindaMT cleanup. CPU-only, with existing bundled models.

English automatic insertion (including Thai-to-English output) adds one trailing space between consecutive dictations. Notes and manual copy retain the original text.
