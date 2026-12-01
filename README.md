# Local TH-EN for Windows

One offline app for Thai and English dictation. Adapted from [Local Thai](https://github.com/amornj/local-thai) and [Local Wispr Windows](https://github.com/amornj/local-wispr-window).

**[Download the complete Windows app ZIP](https://github.com/amornj/local-th-en/releases/latest/download/LocalThEn-Windows-x64.zip)**

One download includes the application, Typhoon Nemotron 0.6B INT8, Qwen2.5 0.5B Instruct, Whisper tiny for English recognition, and all required runtimes. Extract **all** files, then double-click `LocalThEn.exe`. No separate model, Python or Ollama installation is needed. The app runs offline after extraction; keep the complete folder together. Use the ZIP above from Releases; GitHub's source-code ZIP is for developers.

Open `LocalThEn.exe` in the complete portable folder and wait for **Ready when you are**. Click a text field in another app, hold a shortcut, speak, and release the same key to insert.

| Hold to speak | Recognition and cleanup |
| --- | --- |
| **Right Alt** | Thai: Typhoon ASR Streaming Nemotron 0.6B INT8, with the same Thai Unicode normalization as Local Thai |
| **Right Ctrl** | English: Whisper tiny INT8 recognition followed by Qwen2.5 0.5B Instruct Q4_K_M cleanup |
| **Caps Lock** | Automatic Thai + English: detect language for each short speech span, use Typhoon for Thai and Whisper + Qwen for English, then join in spoken order |

All three models load automatically on startup and stay resident while paused or in the tray. Qwen is a text editor, so English also needs Whisper to recognize audio. Typhoon is a speech model: Thai mode follows Local Thai's normalization, with no separate Thai generative editor.

Change each shortcut independently in **Settings → Thai / English / Automatic Thai + English hotkey**. Choose left/right Alt, Ctrl or Shift, Caps Lock, F1–F24, Pause, Scroll Lock or Insert. These are single hold-to-speak keys. Save applies them immediately and remembers them for the next launch, without reloading models. Each mode must use a different key; **Restore default keys** restores the table above. The main window always shows your current shortcuts. Selected keys are reserved while enabled; pause the app to use them normally.

Automatic mode compares Whisper's Thai/English language probabilities separately for speech spans split at pauses (up to five seconds each). A short pause when switching languages gives the best results. Rapid code switching within a span, short phrases, accents, and specialist vocabulary can still be misidentified; this is a heuristic, not a guaranteed best transcript. Thai text never goes through the small English cleanup model. Names, numbers, and meaning should be reviewed.

The microphone button records a preview in the app; Settings chooses its language. **Copy text** copies manually. **Clear** removes the current text. Closing keeps the app in the tray; **Tools → Quit Local TH-EN** exits and stops its own workers. Pause keeps all models loaded and restores normal use of your selected keys. Recordings stop after two minutes.

Automatic insertion uses writable Windows UI Automation text fields. Changing the destination, selection, or cursor cancels insertion and keeps text for copying. Password and read-only fields are excluded. Custom editors or elevated apps may require copying. The app inserts Unicode without using the clipboard or pressing Enter. Failed or truncated cleanup is never inserted automatically; the raw transcript remains visible.

## Local processing

Windows 10/11 x64 with .NET Framework 4.8. CPU only; no GPU, account, API key, Ollama, or background downloads. Models and the private Python runtime are bundled. Audio and text pass through memory and private pipes, with no recording or transcript history. Preferences use `%LOCALAPPDATA%/LocalThEn`, independently of the reference apps. Qwen uses the app's dedicated loopback port **18394**, with idle unloading disabled.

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

`VerifyLocalThEn.exe` in the portable folder checks local dependency paths, loads both speech models and Qwen, tests all three modes with silence/repeated captures, and exercises real English cleanup without recording the microphone. `Tests/SpeechProtocolTests.py` checks worker framing, invalid requests, recovery, cancellation, and repeated modes.

This is an independent app, unaffiliated with Typhoon, NVIDIA, Qwen, or Wispr Flow.
