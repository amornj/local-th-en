Mac version of the Windows Basic workspace, based on main v1.3.1.

- Dark two-pane workspace with editable note and scratchpad; add notes at the scratchpad cursor, undo, copy and save UTF-8 text.
- Live revisable Whisper English previews while speaking, with the final Whisper transcript shown before cleanup.
- ChindaMT 0.8B Q4_K_M replaces Qwen2.5 for English cleanup and Thai ↔ English translation. Original transcripts and edited translations are kept separately.
- English automatic insertion adds exactly one trailing space. Thai spoken cardinal numbers use the same digit conversion as Windows Basic.
- Native CPU-only packages for Apple Silicon (arm64) and Intel (x86_64), macOS 14 or later. Models, runtimes and licenses are included; no Python, Ollama or model installation required.

Download the ZIP for your Mac, extract it, and drag Local TH-EN.app to Applications. Quit the previous version before replacing it. Enable Microphone and Accessibility; use Input Monitoring if shortcuts need access.

The app is ad-hoc signed and not Apple-notarized. If macOS blocks first launch, use System Settings → Privacy & Security → Open Anyway after trying to open this downloaded app.

Both packages are tested with real synthetic Thai/English speech fixtures, cleanup, bidirectional translation, silence, cancellation and error recovery. The ZIP is extracted and the shipped app retested before publication. SHA-256 checksums are provided.

Live microphone recording and insertion into other applications still need a manual check on an unlocked Mac.
