Local TH-EN Basic v1.5.1 uses **raw Whisper output** for English Transcript mode.

- **Speak English → Transcript**, including the English shortcut, skips ChindaMT cleanup. The final Whisper text goes directly to the editable note, copying and insertion.
- Whisper's wording, fillers, repetitions and number formatting are preserved. The extra cleanup generation time is removed.
- ChindaMT 0.8B is used only for **Translation**: English → Thai or Thai → English. Translation completion checks, retry on truncated output, cached translations and source recovery remain enabled.
- OpenThai 2.1 th-mix, the collapsible scratchpad, Shift+Enter and English insertion spacing are retained.

Download **LocalThEn-Basic-v1.5.1-Windows-x64.zip**. Quit the old app via Tools → Quit, save your notes, and extract the **entire ZIP into a new folder** before opening LocalThEn.exe. The title shows **Basic v1.5.1**.

Complete offline CPU app for Windows 10/11 x64 with .NET Framework 4.8. Models, Python, native runtimes and licenses are included. SHA-256 checksum accompanies the download.

Verified with native regression tests, real Thai/English speech fixtures, raw transcript routing, bidirectional translation, speech protocol recovery, incremental OpenThai streaming, and an extracted-package smoke check. Live microphone quality and cross-app insertion require checking on the target PC.
