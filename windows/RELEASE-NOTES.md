Windows Basic v1.6.2 adds an optional **Send Ctrl+V to paste text (compatibility mode)** checkbox in Settings.

Enable it on PCs where recognition works and the text is copied, but automatic insertion does not reach the text box. Save settings and keep the destination selected until pasting finishes. The option defaults to off, preserving existing behavior on working PCs.

Basic 1.6.1 already sends Ctrl+V when auto-copy succeeds, but its accessibility checks can reject unsupported editors or time out. Compatibility mode avoids those checks and the accessibility worker entirely. It copies completed text even with auto-copy off, verifies the same native window and focused control, waits for modifier keys to be released, checks the clipboard, and sends Ctrl+V once. No readback or automatic retry is attempted. Moving the caret or changing between browser fields sharing one native control cannot be detected in this mode. Windows privilege restrictions can still block simulated input into an elevated app.

The insertion test uses the selected mode. Pruksa Stream v3.0, raw English Whisper transcripts, ChindaMT translation and Shift+Enter scratchpad behavior are retained.

Quit the old app with Tools > Quit, extract the entire ZIP into a new folder, and open LocalThEn.exe. The title shows Basic v1.6.2. Includes models, private Python runtime, native DLLs and licenses for offline Windows 10/11 x64 use.

Validation: native regression checks, real Ctrl+V into an independent process without writable accessibility patterns, clipboard/destination change rejection, blocked accessibility worker independence, pinned v1.6.1 dependency checksum, speech tests, portable model/translation verification, and verification after extracting the final ZIP. Target-PC testing remains necessary for the affected editor.
