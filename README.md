# Local TH-EN for Windows

One offline app for Thai and English dictation. Adapted from [Local Thai](https://github.com/amornj/local-thai) and [Local Wispr Windows](https://github.com/amornj/local-wispr-window).

**[Download the complete Windows app ZIP](https://github.com/amornj/local-th-en/releases/latest/download/LocalThEn-Windows-x64.zip)**

One download includes the application, Typhoon Nemotron 0.6B INT8, Qwen2.5 0.5B Instruct, Whisper tiny for English recognition, and all required runtimes. Extract **all** files, then double-click `LocalThEn.exe`. No separate model, Python or Ollama installation is needed. The app runs offline after extraction; keep the complete folder together. Use the ZIP above from Releases; GitHub's source-code ZIP is for developers.

Open `LocalThEn.exe` in the complete portable folder and wait for **Ready when you are**. Click a text field in another app, hold a shortcut, speak, and release the same key to insert.

| Hold to speak | Recognition and cleanup |
| --- | --- |
| **Right Alt** | Thai: Typhoon ASR Streaming Nemotron 0.6B INT8, with the same Thai Unicode normalization as Local Thai |
| **Right Ctrl** | English: Whisper tiny INT8 recognition followed by Qwen2.5 0.5B Instruct Q4_K_M cleanup |

All three models load automatically on startup and stay resident while paused or in the tray. Qwen is a text editor, so English also needs Whisper to recognize audio. Typhoon is a speech model: Thai mode follows Local Thai's normalization, with no separate Thai generative editor.

Change each shortcut independently in **Settings → Thai / English hotkey**. Choose left/right Alt, Ctrl or Shift, Caps Lock, F1–F24, Pause, Scroll Lock or Insert. These are single hold-to-speak keys. Save applies them immediately and remembers them for the next launch, without reloading models. Each mode must use a different key; **Restore default keys** restores the table above. The main window always shows your current shortcuts. Selected keys are reserved while enabled; pause the app to use them normally.

Choose the Thai or English hotkey for each recording. Language detection is not used. Caps Lock works normally unless you assign it to one of the two languages. Thai text never goes through the small English cleanup model. Review names, numbers, and meaning.

The microphone button records a preview in the app; Settings chooses its language. Completed, cleaned text is **copied to the clipboard by default**, even when automatic insertion is unavailable. Settings can turn copying off; an existing saved preference is retained. **Copy text** copies manually. **Clear** removes the current text. Closing keeps the app in the tray; **Tools → Quit Local TH-EN** exits and stops its own workers. Pause keeps all models loaded and restores normal use of your selected keys. Recordings stop after two minutes.

The tray icon stays **yellow while recording**, whether the window is open, minimized, or closed to the tray. Completed text flashes **green for 0.5 seconds** when automatic insertion is confirmed, or **blue for 0.5 seconds** when it was not inserted or could not be confirmed. Blue also covers previews, disabled insertion, unsupported editors, and changed destinations. Paste the completed text with **Ctrl+V**, or open Local TH-EN and use **Copy text** if automatic copying is disabled. If insertion was unconfirmed, check the destination first to avoid pasting the same text twice.

Automatic insertion uses writable Windows UI Automation text fields. Changing the destination, selection, or cursor cancels insertion and keeps text for copying. Password and read-only fields are excluded. Custom editors or elevated apps may require copying. The app inserts Unicode without using the clipboard or pressing Enter. Failed or truncated cleanup is never inserted automatically; the raw transcript remains visible.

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

`VerifyLocalThEn.exe` in the portable folder checks local dependency paths, loads both speech models and Qwen, tests both explicit language modes with silence/repeated captures, and exercises real English cleanup without recording the microphone. `Tests/SpeechProtocolTests.py` checks worker framing, invalid requests, recovery, cancellation, and repeated modes.

This is an independent app, unaffiliated with Typhoon, NVIDIA, Qwen, or Wispr Flow.
