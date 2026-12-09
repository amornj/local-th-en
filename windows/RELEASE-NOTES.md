Fixes the **"Parameter is not valid"** exception in `Theme.Rounded` / `SurfacePanel.OnPaintBackground` and the red error boxes left over the workspace after clicking Continue.

During startup or resizing, Windows layout can briefly make a panel or button smaller than its drawing inset. The rounded-border code now skips empty drawing areas and handles square corners without passing invalid arc dimensions to GDI+.

**Download [LocalThEn-Basic-v1.4.1-Windows-x64.zip](https://github.com/amornj/local-th-en/releases/download/v1.4.1/LocalThEn-Basic-v1.4.1-Windows-x64.zip).** Quit the old app using **Tools → Quit**, extract the entire ZIP into a new folder, and open `LocalThEn.exe`. The title bar should show **Basic v1.4.1**.

The complete Windows x64 ZIP includes Pathumma Streaming INT8, Whisper tiny, ChindaMT 0.8B, private runtimes, DLLs and licenses from the checksum-verified v1.4.0 bundle. No separate model download, Python installation or GPU is needed. Windows 10/11 x64 and .NET Framework 4.8 are required.

Validation includes the original exception reproduced before the fix; collapsed/one-, two- and three-pixel control painting and recovery after resize; native checks; speech/Pathumma unit tests; real Thai/English speech fixtures and incremental streaming; worker recovery; and portable model load, cleanup and bidirectional translation before and after ZIP extraction. Live microphone and cross-app insertion require a check on the target PC.

The separate Pathumma model asset for source builds remains available in [v1.4.0](https://github.com/amornj/local-th-en/releases/tag/v1.4.0). SHA-256 checksums accompany the new app ZIP.
