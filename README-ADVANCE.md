# Local TH-EN Advance v2.1.1

A portable Windows dictation app for a personal NVIDIA GPU PC. All three models and private runtimes are bundled. After extraction, it works offline without Python, Ollama, an account or an API key.

Download **Get-Advance-v2.1.1.zip** from the [Advance v2.1.1 release](https://github.com/amornj/local-th-en/releases/tag/advance-v2.1.1). Extract it, then run `Download-Advance.exe` to download the verified parts and assemble the complete app ZIP. Extract that ZIP and open `LocalThEn.exe`. The complete ZIP is about 5.6 GB; the extracted app is about 7.1 GB. GitHub's per-file limit requires the split download.

| Hold to speak | Processing |
| --- | --- |
| Right Alt | Thai: Typhoon ASR Streaming Nemotron 0.6B, followed by the existing Thai Unicode/whitespace normalization |
| Right Ctrl | English: Underdog Bark 3.0 Clean recognizes speech and removes disfluencies in the speech model |

Choose a text field, hold the corresponding key, speak and release. Completed text is shown, copied and inserted according to Settings. Closing the window keeps the app in the tray; use Tools → Quit to exit.

## Note window and scratchpad

The main window has **Speak Thai / Speak English** and **Transcript / Translation** controls, plus a microphone button to start and stop recording on screen. The output choice is remembered for each recording language and also applies to its hotkey. Thai translates to English; English translates to Thai.

English shows a revisable live draft about every two seconds of incoming audio. Thai streams through Typhoon. In Translation mode, the app periodically translates the live source into the target language. These previews can change as more speech arrives. After stopping, English recognition runs again over the complete recording for Bark's final cleaned text, followed by final translation when selected. Only completed text is automatically copied or inserted.

The note is editable after recording. Switch between **Transcript** and **Translation** at any time: returning to Transcript restores the source, and returning to Translation restores any edits made to that version. Editing the transcript causes the translation to be regenerated next time. A conversion failure keeps the source available. Successful switches also copy the displayed note when auto-copy is on. Language buttons select the next recording language; an existing note retains its original language.

Use **Add to scratchpad** to insert the current edited note at the scratchpad's cursor. Existing text and highlighted selections are preserved, adjacent notes get paragraph spacing, and **Ctrl+Z** undoes the insertion. The scratchpad remains editable while recording another note. **New note** clears only the current note. Both panes have Save and Copy actions; save composed work to a text file before quitting. Closing to the tray keeps both panes in memory.

Settings still provides independent Thai and English hotkeys, microphone selection, automatic copying, automatic insertion into another app, and per-language translation defaults. The on-screen microphone records into the note window; hotkeys capture and insert at the original cursor in another app.

With automatic copying enabled, insertion uses one `Ctrl+V` in the original focused field. With copying off, it sends Unicode typing without changing the clipboard. Field checks run on a separate background thread. Changing the destination, its text or an exposed cursor cancels insertion; the app keeps the completed result for manual copying. Tools → Test typing tests insertion with a Thai/English/emoji sample after a ten-second countdown.

English automatic insertion ends with exactly one regular space, including English transcripts and Thai-to-English translations, so the next recording starts with word spacing. Both clipboard paste and Unicode typing use that same text. The note and manual Copy action retain the clean text for editing and saving.

Settings has two independent translation checkboxes:

- **Auto translate Thai to English**: Thai dictation → ChindaMT 0.8B → English.
- **Auto translate English to Thai**: English dictation → ChindaMT 0.8B → Thai.

Both default to off and remember your choices. Both may be enabled together: only the recording's source-language option applies, and final translation comes directly from the transcript without chaining directions. The option is captured when a recording starts. Failed, incomplete or wrong-language translations keep the source text available without automatic copying or insertion.

Typhoon retains the current Thai behavior; no Thai grammar rewriting is added. Bark performs English cleanup directly, so there is no second English text-cleanup model. Chinda performs translation only.

## Requirements and GPU behavior

Windows 10/11 x64, .NET Framework 4.8, an NVIDIA CUDA GPU and a compatible installed NVIDIA driver. The first verified target is an RTX 5070 Ti with 16 GB VRAM. Typhoon's neural inference and Bark run on CUDA; Chinda's GGUF model is fully offloaded through llama.cpp Vulkan. Models stay resident while paused or in the tray. There is no automatic CPU model fallback. CPU work includes the window, microphone input, token handling, audio feature extraction and shape bookkeeping.

Keep the complete extracted folder together. The app window and title show **Advance v2.1.1**. Preferences are stored separately in `%LOCALAPPDATA%/LocalThEnAdvance`, and its translation server uses loopback port **18395**.

If an existing ZIP reports **VCRUNTIME140.dll** or **MSVCP140.dll was not found** for `llama-server.exe`, quit Advance and install or repair the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe), restarting Windows if requested. For an offline repair without installation, copy `vcruntime140.dll`, `vcruntime140_1.dll`, `msvcp140.dll` and `vcomp140.dll` from `runtime\python` into `tools\llama`, then reopen the app. New packages place the runtime DLLs beside both native executables, and the portable verifier checks that both copies are present.

## Building

Run `python -B scripts/setup-advance.py`, then run the build commands printed by that script. The build uses an isolated environment under `.build/advance/venv`; no global Python packages are changed. `windows/assets-advance.json` pins model revisions and checksums. `windows/requirements-advance.txt` records the verified build environment.

`VerifyLocalThEn.exe` in the portable folder checks dependency isolation, both GPU speech models, Chinda's complete GPU offload, silence, repeated captures and translation in both directions. Real-speech fixtures are test inputs and are not bundled as recording history.

Third-party licenses and notices accompany the package. Bark is CC BY-NC 4.0; this build is intended for personal, non-commercial use. Review names, numbers and meaning in generated text.
