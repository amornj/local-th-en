# Local TH-EN for Windows and macOS

One offline app for Thai and English dictation. Adapted from [Local Thai](https://github.com/amornj/local-thai) and [Local Wispr Windows](https://github.com/amornj/local-wispr-window).

## macOS

Complete offline app downloads (v1.2.4, macOS 14 or later):

- **[Apple Silicon — M1 or newer](https://github.com/amornj/local-th-en/releases/download/v1.2.4-macos/LocalThEn-macOS-arm64.zip)**
- **[Intel Mac](https://github.com/amornj/local-th-en/releases/download/v1.2.4-macos/LocalThEn-macOS-x86_64.zip)**

The main window shows the installed version and build number beside the heading. The offline speech/translation pipeline and native transport are tested in the packaged apps. Live window interaction and cross-app insertion have not been re-tested on the locked development Mac.

Extract the ZIP, drag **Local TH-EN.app** into Applications, and open it. Enable **Microphone** and **Accessibility** using the app's buttons, then wait for **Ready when you are**. The window reports each permission, shortcut availability and text-event access separately. **Input Monitoring…** requests keyboard-listening access if shortcuts are unavailable; Accessibility provides control for insertion. All speech models, English cleanup and private runtimes are inside the app; no Python, Ollama, account, API key or internet connection is needed to run it.

| Hold to speak on macOS | Language |
| --- | --- |
| **Left Control (⌃)** | **Thai**, Typhoon Nemotron INT8 and Thai Unicode normalization |
| **Left Option (⌥)** | **English**, Whisper tiny INT8 followed by Qwen2.5 0.5B cleanup |

Click a text field, hold the corresponding key, speak, and release the same key. Open **Settings…** in the window, app menu (**⌘,**) or menu bar menu to choose a different left/right Control, Option, Command or Shift key for each language. **Save settings** applies and remembers the keys immediately, without reloading models; duplicate keys are rejected. **Restore defaults** selects Left Control for Thai and Left Option for English. The window and menu show the current keys. Selected keys are reserved while dictation is enabled; Pause restores their normal use and keeps models resident. Overlapping keys cannot switch an active recording's language. The visible **Record Thai** and **Record English** buttons start and stop recording; the active language button **pulses red** and reads **Stop Thai / Stop English**, including during shortcut recordings. With Reduce Motion enabled, it stays red without pulsing. Recordings stop after two minutes.

Completed text is copied by default. Automatic insertion follows [Local Wispr's macOS implementation](https://github.com/amornj/local-wispr): try Accessibility's selected text, then replace the selected range through the field's value, then type Unicode through the macOS input stream for browser/custom editors. Ignored Accessibility writes are detected before trying another method. For Record-button sessions, click the destination field before opening Local TH-EN; after you click Stop, the app returns to that field and inserts. Without Accessibility permission the buttons still record a preview.

Enable **Auto translate Thai to English** in the main window to send completed Thai transcripts from Typhoon to the bundled Qwen2.5 0.5B model. The final English translation is displayed, copied and inserted according to your preferences. The option defaults to off, remembers your choice, and is fixed for each recording; English dictation keeps its usual cleanup. Translation runs entirely offline and adds processing time. Review the small model's translations, especially names, numbers and meaning. If translation fails or returns incomplete/Thai text, the original Thai transcript stays visible for manual copying; it is not automatically copied or inserted, and the indicator does not flash green.

Insertion checks the original app and text field, plus its text and cursor wherever exposed. Typing or clicking in another app while recording or processing cancels insertion; changing to an unrelated app never steals focus back. Password and explicitly read-only fields are excluded. Insertion does not use the clipboard or send Return. Unicode events preserve Thai combining marks and emoji; multiline/control characters require a writable Accessibility field. **Text inserted and confirmed** means the result was read back from the field. Editors without readable text report **Text sent**; failed or partial edits report a reason without retrying an edit that might duplicate text. If insertion is unavailable, press **⌘V** or use **Copy text**. Incomplete English cleanup keeps the raw transcript for review and never inserts it automatically. Copying and insertion can be disabled independently.

Use **Test text insertion…** in the window or menu bar to test permissions and the destination without microphone/model recognition. It gives you **10 seconds** to click a text field, then inserts a short Thai/English/emoji sample and reports whether it could confirm the text. Click **Cancel test** during the countdown to stop it. This test does not copy the sample to your clipboard.

The menu bar indicator is **yellow with TH or EN while recording**, **orange with … while processing**, and flashes **green with ✓ for 0.5 seconds when completed text is ready**, even when the window is hidden. Closing the window keeps the app in the menu bar. Choose **Quit Local TH-EN** to exit and unload models. Audio and transcripts stay in memory with no history; only hotkeys, translation and copying/insertion preferences are saved in macOS defaults. CPU inference uses two threads per model and private pipes, with no listening port.

The download is ad-hoc signed and **not Apple-notarized**. If macOS blocks first launch, attempt to open the app, then use **System Settings → Privacy & Security → Open Anyway** for this app. When updating, quit the previous version and replace it in Applications. If Accessibility shows enabled but shortcuts/insertion stop working after replacement, remove the old Local TH-EN entry and add the updated app again in **System Settings → Privacy & Security → Accessibility**. No system-wide security changes are needed. Release assets include SHA-256 checksums. See [macOS installation details](macos/START-HERE.txt).

Build on a native Intel or Apple Silicon Mac with Apple Command Line Tools and [uv](https://docs.astral.sh/uv/):

```sh
uv python install 3.12.12
uv venv --managed-python --python 3.12.12 .venv-macos
uv pip install --python .venv-macos/bin/python -r macos/requirements.txt
.venv-macos/bin/python scripts/setup-macos.py
.venv-macos/bin/python scripts/package-macos.py
```

The package script compiles the AppKit app, freezes a private Python worker, bundles checksum-pinned weights and third-party licenses, and verifies the shipped worker with both synthetic speech fixtures, Thai-to-English speech translation, per-recording translation settings, silence, cleanup, cancellation and malformed-request recovery. Local builds use an available Apple signing identity, matching Local Wispr, to keep permission identity stable across rebuilds; `MACOS_SIGNING_IDENTITY` can select one explicitly. CI without a certificate signs ad hoc. Output: `dist/LocalThEn-macOS-<arch>.zip` and `.zip.sha256`. The manual **Build macOS offline apps** GitHub Actions workflow builds and verifies both architectures on native runners; it can upload to an existing draft release. Publishing that release is a separate step after both builds pass.

## Windows

**[Download the complete Windows app ZIP](https://github.com/amornj/local-th-en/releases/download/v1.2.3/LocalThEn-Windows-x64.zip)**

One download includes the application, Typhoon Nemotron 0.6B INT8, Qwen2.5 0.5B Instruct, Whisper tiny for English recognition, and all required runtimes. Extract **all** files, then double-click `LocalThEn.exe`. No separate model, Python or Ollama installation is needed. The app runs offline after extraction; keep the complete folder together. Use the ZIP above from Releases; GitHub's source-code ZIP is for developers.

If an existing ZIP shows **VCRUNTIME140.dll** or **MSVCP140.dll was not found** for `llama-server.exe`, close Local TH-EN and install or repair the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe), restarting Windows if requested. For an offline repair without installation, copy `vcruntime140.dll`, `vcruntime140_1.dll`, `msvcp140.dll` and `vcomp140.dll` from the app's `runtime\python` folder into its `tools\llama` folder, then reopen the app. The v1.2.2 package also includes MSVCP140_1.dll, required by CPU speech ONNX Runtime. Startup failures now show the underlying error. If a complete fresh extraction still fails, install or repair the Microsoft Visual C++ x64 Redistributable.

Open `LocalThEn.exe` in the complete portable folder and wait for **Ready when you are**. Click a text field in another app, hold a shortcut, speak, and release the same key to insert.

The main window's heading and title bar show the app version, also included in the EXE's file properties. Quit the older app from the tray before opening an updated copy.

| Hold to speak | Recognition and cleanup |
| --- | --- |
| **Right Alt** | Thai: Typhoon ASR Streaming Nemotron 0.6B INT8, with the same Thai Unicode normalization as Local Thai |
| **Right Ctrl** | English: Whisper tiny INT8 recognition followed by Qwen2.5 0.5B Instruct Q4_K_M cleanup |

All three models load automatically on startup and stay resident while paused or in the tray. Qwen handles text, so English also needs Whisper to recognize audio. Thai mode now converts common spoken cardinal numbers into Arabic digits (for example, แปดสิบห้า → 85) before optional translation by Qwen. Ambiguous Thai words and unsupported number formats may remain unchanged.

Enable **Settings → Auto translate Thai to English**, then save, to receive English text when dictating with the Thai shortcut or the Thai microphone preview. Typhoon recognizes the Thai speech and passes its transcript to the local Qwen model for translation. The English result is shown in the app and used for clipboard copying and automatic insertion according to your settings. This option is off by default and remembered across launches. Review translations, especially names, numbers, and meaning; the bundled Qwen model is small. If translation fails, the original transcript stays visible without automatic copying or insertion.

Change each shortcut independently in **Settings → Thai / English hotkey**. Choose left/right Alt, Ctrl or Shift, Caps Lock, F1–F24, Pause, Scroll Lock or Insert. These are single hold-to-speak keys. Save applies them immediately and remembers them for the next launch, without reloading models. Each mode must use a different key; **Restore default keys** restores the table above. The main window always shows your current shortcuts. Selected keys are reserved while enabled; pause the app to use them normally.

Choose the Thai or English hotkey for each recording. Language detection is not used. Caps Lock works normally unless you assign it to one of the two languages. Thai text goes through Qwen only when English translation is enabled. Review names, numbers, and meaning.

The microphone button records a preview in the app; Settings chooses its language. Completed, cleaned text is **copied to the clipboard by default**, even when automatic insertion is unavailable. Settings can turn copying off; an existing saved preference is retained. **Copy text** copies manually. **Clear** removes the current text. Closing keeps the app in the tray; **Tools → Quit Local TH-EN** exits and stops its own workers. Pause keeps all models loaded and restores normal use of your selected keys. Recordings stop after two minutes.

The tray icon stays **yellow while recording**, whether the window is open, minimized, or closed to the tray. It flashes **green for 0.5 seconds as soon as the completed, cleaned text is ready**. Green means text has been generated, regardless of automatic insertion. If you do not see the text in your app, press **Ctrl+V**. If automatic copying is disabled, open Local TH-EN and use **Copy text** first. Silence or failed cleanup does not flash green.

Automatic insertion supports writable Windows UI Automation text fields, including multiline editors. With automatic copying enabled, it pastes once at the focused cursor using Ctrl+V. With copying off, it types Unicode without changing the clipboard. Editor checks run in the background so they do not stall recording or shortcut release. Changing the destination, its text or an exposed cursor cancels insertion and keeps the result available for copying. Password and read-only fields are excluded. Elevated apps may require manual copying. Failed or truncated cleanup is never inserted automatically; the raw transcript remains visible. **Tools → Test typing…** tests the same insertion path with a Thai/English/emoji sample after a ten-second countdown.

**Word for the web:** its custom browser editor can appear as a container rather than a writable text field with a verifiable cursor. This version cannot automatically insert unless Windows exposes the text and selection required by the checks above. This is a limitation of the app's current insertion method; ordinary paste is supported by Word for the web. Keep Word in **Editing** mode, click the document body, and press **Ctrl+V** after recording. See [Microsoft's copy and paste guidance](https://support.microsoft.com/en-us/word/copy-and-paste-in-office-for-the-web).

## Local processing

Windows 10/11 x64 with .NET Framework 4.8. CPU inference uses a fixed **2 threads per model**, with no thread setting to adjust. CPU only; no GPU, account, API key, Ollama, or background downloads. Models and the private Python runtime are bundled. Audio and text pass through memory and private pipes, with no recording or transcript history. Preferences use `%LOCALAPPDATA%/LocalThEn`, independently of the reference apps. Qwen uses the app's dedicated loopback port **18394**, with idle unloading disabled.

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

`VerifyLocalThEn.exe` in the portable folder checks local dependency paths, loads both speech models and Qwen, tests both explicit language modes with silence/repeated captures, and exercises real English cleanup and Thai-to-English translation without recording the microphone. `Tests/SpeechProtocolTests.py` checks worker framing, invalid requests, recovery, cancellation, and repeated modes.

This is an independent app, unaffiliated with Typhoon, NVIDIA, Qwen, or Wispr Flow.
