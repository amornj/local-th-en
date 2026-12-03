using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;

namespace LocalThEn {
    public static class Theme {
        public static readonly Color Paper = Color.FromArgb(246, 245, 240);
        public static readonly Color Ink = Color.FromArgb(35, 55, 51);
        public static readonly Color Muted = Color.FromArgb(109, 121, 116);
        public static readonly Color Accent = Color.FromArgb(180, 74, 42);
        public static readonly Color Line = Color.FromArgb(219, 223, 215);
        public static readonly Color Ready = Color.FromArgb(36, 113, 88);
        public static readonly Color ReadySurface = Color.FromArgb(229, 242, 233);
        public static Button Button(string text) {
            return new Button { Text = text, AutoSize = true, MinimumSize = new Size(96, 34), FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, ForeColor = Ink, Cursor = Cursors.Hand,
                FlatAppearance = { BorderColor = Line, BorderSize = 1 }, Padding = new Padding(8, 3, 8, 3) };
        }
    }
    public sealed class MicButton : Button {
        public bool Recording;
        public float Level;
        public MicButton() {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Size = new Size(116, 116);
            Cursor = Cursors.Hand; AccessibleName = "Start or stop preview recording";
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.Clear(Theme.Paper);
            int outer = Recording ? (int)(103 + 10 * Level) : 103;
            if (Recording) using (var halo = new SolidBrush(Color.FromArgb(239, 218, 205)))
                e.Graphics.FillEllipse(halo, (Width - outer) / 2, (Height - outer) / 2, outer, outer);
            using (var brush = new SolidBrush(Enabled ? (Recording ? Theme.Accent : Theme.Ink) : Theme.Muted))
                e.Graphics.FillEllipse(brush, 13, 13, 90, 90);
            using (var pen = new Pen(Color.White, 3)) {
                if (Recording) e.Graphics.FillRectangle(Brushes.White, 47, 47, 22, 22);
                else {
                    e.Graphics.DrawEllipse(pen, 51, 37, 14, 28);
                    e.Graphics.DrawArc(pen, 43, 45, 30, 29, 0, 180);
                    e.Graphics.DrawLine(pen, 58, 74, 58, 81); e.Graphics.DrawLine(pen, 49, 81, 67, 81);
                }
            }
        }
    }
    public sealed class MainForm : Form {
        private readonly Settings settings;
        private readonly SpeechWorker speech = new SpeechWorker();
        private readonly LocalModel cleanup;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool cleanupReady;
        private bool translateRecording;
        private DictationMode recordingMode;
        private readonly AudioRecorder recorder = new AudioRecorder();
        private readonly KeyboardMonitor keyboard = new KeyboardMonitor();
        private readonly Label headline, hint, status, error, detail, outputLabel, emptyState, modelStatus;
        private readonly TextBox output;
        private readonly Button activate, retrySetup, settingsButton, clearButton, copyButton, toolsButton;
        private readonly ToolStripMenuItem toggleMenu, testTypingMenu, testSpeechMenu, reloadMenu;
        private readonly MicButton mic;
        private readonly NotifyIcon tray;
        private readonly Icon idleIcon, recordingIcon, processingIcon, textReadyIcon;
        private readonly System.Windows.Forms.Timer timer;
        private bool enabled = true, loading = true, busy, fromShortcut, exiting, settingsOpen, testing, balloonShown;
        private string keyboardError;
        private DateTime recordStart, indicatorUntil;
        private bool textReady;
        private TextDestination destination;
        private Task<TextDestination> destinationCapture;
        private IntPtr destinationWindow;
        private int destinationGeneration;
        private bool destinationCancelled, checkingDestination;
        private string insertionReason;
        private int focusTick;

        public MainForm(Settings settings) {
            this.settings = settings;
            cleanup = new LocalModel(settings);
            Text = AppVersion.Title + " " + AppVersion.Display; BackColor = Theme.Paper; ForeColor = Theme.Ink;
            Font = new Font("Segoe UI", 10); ClientSize = new Size(920, 660); MinimumSize = new Size(800, 600);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            idleIcon = AppIcon.Create(Theme.Ink); recordingIcon = AppIcon.Create(Color.FromArgb(199, 150, 51));
            processingIcon = AppIcon.Create(Color.FromArgb(199, 150, 51)); textReadyIcon = AppIcon.Create(Theme.Ready);
            Icon = idleIcon;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(40, 28, 40, 22), ColumnCount = 1, RowCount = 8 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 56, 190, 1, 56 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); Controls.Add(layout);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4 };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
            header.Controls.Add(new Label { Name = "appVersion", Text = "Advance " + AppVersion.Display, Font = new Font("Segoe UI", 23, FontStyle.Bold), AutoSize = true }, 0, 0);
            header.Controls.Add(new Label { Name = "gpuMode", Text = "●  GPU · Offline", ForeColor = Theme.Muted, AutoSize = true, Anchor = AnchorStyles.Right }, 1, 0);
            settingsButton = Theme.Button("Settings"); settingsButton.MinimumSize = new Size(85, 34); settingsButton.Click += OpenSettings;
            header.Controls.Add(settingsButton, 2, 0);
            activate = Theme.Button("●  On"); activate.Name = "dictationToggle"; activate.Click += delegate { SetEnabled(!enabled); };
            header.Controls.Add(activate, 3, 0); layout.Controls.Add(header, 0, 0);
            var control = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 18, 0, 14) };
            control.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142)); control.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mic = new MicButton { Name = "microphone" };
            mic.Click += delegate { if (recorder.Recording) FinishRecording(); else StartRecording(false, settings.PreviewMode == "en" ? DictationMode.English : DictationMode.Thai); }; control.Controls.Add(mic, 0, 0);
            var controlText = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 12, 0, 0) };
            headline = new Label { Name = "headline", AutoSize = true, Font = new Font("Segoe UI", 24), Margin = new Padding(0, 0, 0, 10) };
            hint = new Label { AutoSize = true, ForeColor = Theme.Muted, MaximumSize = new Size(620, 0), Margin = new Padding(0, 0, 0, 8) };
            status = new Label { Name = "status", AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9) };
            controlText.Controls.AddRange(new Control[] { headline, hint, status }); control.Controls.Add(controlText, 1, 0);
            layout.Controls.Add(control, 0, 1); layout.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.Line }, 0, 2);
            var tools = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(0, 8, 0, 0) };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106)); tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
            outputLabel = new Label { Text = "CLEANED TEXT", AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9, FontStyle.Bold), Anchor = AnchorStyles.Left };
            tools.Controls.Add(outputLabel, 0, 0);
            clearButton = Theme.Button("Clear"); clearButton.Click += delegate {
                if (!busy && !recorder.Recording) { output.Clear(); outputLabel.Text = "CLEANED TEXT"; destination = null; error.Text = ""; }
            }; tools.Controls.Add(clearButton, 1, 0);
            copyButton = Theme.Button("Copy text"); copyButton.Click += delegate { CopyText(); }; tools.Controls.Add(copyButton, 2, 0); layout.Controls.Add(tools, 0, 3);
            var workspace = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(24), Margin = new Padding(0, 0, 0, 12) };
            output = new TextBox { Name = "output", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.Ink, Font = new Font("Leelawadee UI", 19) };
            emptyState = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted,
                Font = new Font("Leelawadee UI", 14), Text = "ข้อความของคุณจะแสดงที่นี่\n\nHold your shortcut in another app,\nor click the microphone for a preview." };
            workspace.Controls.Add(output); workspace.Controls.Add(emptyState); layout.Controls.Add(workspace, 0, 4);
            error = new Label { Name = "error", Dock = DockStyle.Fill, AutoSize = true, ForeColor = Theme.Accent, MaximumSize = new Size(840, 0), Padding = new Padding(0, 4, 0, 12) };
            error.TextChanged += delegate { error.Visible = error.Text.Length > 0; }; layout.Controls.Add(error, 0, 5);
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modelStatus = new Label { Name = "modelStatus", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Muted };
            retrySetup = Theme.Button("Retry setup"); retrySetup.Name = "retrySetup"; retrySetup.Click += async delegate { await InitializeSpeech(); };
            toolsButton = Theme.Button("Tools"); var diagnostics = new ContextMenuStrip();
            testTypingMenu = new ToolStripMenuItem("Test typing…", null, TestTyping);
            testSpeechMenu = new ToolStripMenuItem("Test speech worker", null, TestSpeech);
            reloadMenu = new ToolStripMenuItem("Reload models", null, async delegate { await InitializeSpeech(); });
            diagnostics.Items.AddRange(new ToolStripItem[] { testTypingMenu, testSpeechMenu, reloadMenu, new ToolStripSeparator() });
            diagnostics.Items.Add("Quit Local TH-EN", null, delegate { exiting = true; Close(); });
            toolsButton.Click += delegate { diagnostics.Show(toolsButton, new Point(0, toolsButton.Height)); };
            footer.Controls.Add(modelStatus, 0, 0); footer.Controls.Add(retrySetup, 1, 0); footer.Controls.Add(toolsButton, 2, 0); layout.Controls.Add(footer, 0, 6);
            detail = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9), Padding = new Padding(0, 7, 0, 0), AutoEllipsis = true };
            layout.Controls.Add(detail, 0, 7);
            var menu = new ContextMenuStrip(); menu.Items.Add("Open Local TH-EN", null, delegate { Restore(); });
            toggleMenu = new ToolStripMenuItem("Pause Local TH-EN", null, delegate { SetEnabled(!enabled); }); menu.Items.Add(toggleMenu);
            menu.Items.Add("Quit Local TH-EN", null, delegate { exiting = true; Close(); });
            tray = new NotifyIcon { Icon = idleIcon, Text = "Local TH-EN", Visible = true, ContextMenuStrip = menu }; tray.DoubleClick += delegate { Restore(); };
            keyboard.Configure(settings);
            keyboard.Changed += delegate(DictationMode mode, bool down) {
                if (!exiting && IsHandleCreated) BeginInvoke((Action)delegate {
                    if (down && enabled && !settingsOpen) StartRecording(true, mode);
                    else if (!down && recorder.Recording && fromShortcut && recordingMode == mode) FinishRecording();
                });
            };
            recorder.DataAvailable += speech.AddAudio;
            speech.Partial += delegate(string text) {
                if (!exiting && IsHandleCreated) BeginInvoke((Action)delegate {
                    if (!exiting && recorder.Recording && output.Text != text) { output.Text = text; outputLabel.Text = "LIVE PREVIEW"; }
                });
            };
            try { keyboard.Start(); } catch (Exception ex) { keyboardError = ex.Message; }
            timer = new System.Windows.Forms.Timer { Interval = 100 }; timer.Tick += Tick; timer.Start();
            Shown += async delegate { await InitializeSpeech(); }; FormClosing += HandleClosing;
            output.TextChanged += delegate { RefreshState(); }; RefreshState();
        }
        private void SetEnabled(bool value) { if (recorder.Recording && !value) FinishRecording(); enabled = value; RefreshState(); }
        private async Task InitializeSpeech() {
            if (busy || recorder.Recording || testing || exiting) return;
            loading = true; error.Text = ""; RefreshState();
            try {
                cleanupReady = false;
                await Task.WhenAll(speech.Load(settings), cleanup.EnsureReady(lifetime.Token));
                cleanupReady = cleanup.GpuReady;
            }
            catch (Exception ex) { if (!exiting) error.Text = ex.Message; }
            finally { loading = false; if (!exiting) { if (keyboardError != null) error.Text = keyboardError; RefreshState(); } }
        }
        private async void StartRecording(bool shortcut, DictationMode mode) {
            if (busy || loading || recorder.Recording || testing || settingsOpen || exiting) return;
            if (!speech.Ready || !cleanupReady) { error.Text = "Models need setup. Check Settings, then choose Retry setup."; return; }
            textReady = false; indicatorUntil = DateTime.MinValue;
            bool failed = false;
            try {
                insertionReason = !shortcut ? "Microphone preview only. To insert in another app, click its text field and hold your Thai or English shortcut." :
                    !settings.AutoInsert ? "Automatic insertion is turned off in Settings." : "";
                destination = null; destinationCancelled = false; destinationGeneration++;
                destinationWindow = Native.GetForegroundWindow();
                destinationCapture = shortcut && settings.AutoInsert ? TextInsertion.CaptureAsync() : null;
                recordingMode = mode;
                translateRecording = mode == DictationMode.Thai ? settings.AutoTranslateThaiToEnglish : settings.AutoTranslateEnglishToThai;
                speech.BeginCapture(mode); recorder.Start(settings.Microphone);
                fromShortcut = shortcut; recordStart = DateTime.UtcNow;
                output.Clear(); outputLabel.Text = "LIVE PREVIEW"; detail.Text = ""; error.Text = insertionReason; RefreshState();
                if (destinationCapture != null) ObserveDestination(destinationCapture, destinationGeneration);
            } catch (Exception ex) {
                destination = null; destinationCapture = null; destinationGeneration++; busy = true; error.Text = ex.Message; RefreshState();
                failed = true;
            }
            if (failed) { await speech.CancelCapture(); busy = false; if (!exiting) RefreshState(); }
        }
        private async void FinishRecording() {
            if (!recorder.Recording || busy) return;
            byte[] pcm = recorder.Stop(); Array.Clear(pcm, 0, pcm.Length);
            busy = true; RefreshState(); var clock = Stopwatch.StartNew();
            try {
                SpeechResult result = await speech.FinishCapture();
                if (exiting) return;
                output.Text = result.text;
                outputLabel.Text = "SOURCE TRANSCRIPT";
                bool translating = translateRecording;
                string text;
                try { text = await result.Complete(
                    translating && recordingMode == DictationMode.Thai ? (Func<string, Task<string>>)(s => cleanup.TranslateThaiToEnglish(s, lifetime.Token)) : null,
                    translating && recordingMode == DictationMode.English ? (Func<string, Task<string>>)(s => cleanup.TranslateEnglishToThai(s, lifetime.Token)) : null); }
                catch { cleanupReady = cleanup.GpuReady; throw; }
                if (exiting) return;
                if (String.IsNullOrWhiteSpace(text)) { output.Clear(); outputLabel.Text = "CLEANED TEXT"; throw new InvalidOperationException("No speech detected. Try speaking closer to the microphone."); }
                output.Text = text; outputLabel.Text = translating ? (recordingMode == DictationMode.Thai ? "ENGLISH TRANSLATION" : "THAI TRANSLATION") : "CLEANED TEXT";
                if (destinationCapture != null) {
                    try { TextDestination captured = await destinationCapture; if (!destinationCancelled) destination = captured; }
                    catch (Exception ex) { insertionReason = ex.Message; error.Text = insertionReason; }
                }
                bool copied = settings.AutoCopy && CopyText();
                string clipboardWarning = settings.AutoCopy && !copied ? error.Text : "";
                textReady = true; indicatorUntil = DateTime.UtcNow.AddMilliseconds(500); RefreshState();
                detail.Text = "Finished in " + clock.Elapsed.TotalSeconds.ToString("0.00") + " s after release  ·  " + (translating ? (recordingMode == DictationMode.Thai ? "Thai → English" : "English → Thai") : result.language == "th" ? "Thai" : "English") + "  ·  GPU";
                if (destination != null) {
                    TextDestination target = destination; destination = null; destinationCapture = null;
                    try {
                        bool confirmed = await TextInsertion.Insert(text, target, copied);
                        if (exiting) return;
                        error.Text = clipboardWarning;
                        detail.Text += confirmed ? "  ·  Text inserted and confirmed" : "  ·  Text sent; check the destination";
                    } catch (Exception ex) {
                        if (!exiting) error.Text = ex.Message + (copied ? " Text is copied; Ctrl+V can paste it manually." : " Use Copy text to paste manually.");
                    }
                } else {
                    if (String.IsNullOrEmpty(insertionReason)) insertionReason = "No destination text field was captured. Click the text field before holding your dictation shortcut.";
                    error.Text = insertionReason + (copied ? " Text is copied." : " Use Copy text to copy the result.");
                }
            } catch (Exception ex) {
                if (!exiting) { error.Text = ex.Message; if (output.TextLength > 0) outputLabel.Text = "SOURCE TRANSCRIPT · Copy or record again"; }
            } finally {
                destination = null; destinationCapture = null; destinationGeneration++; busy = false;
                if (!exiting) RefreshState();
            }
        }
        private async void ObserveDestination(Task<TextDestination> capture, int generation) {
            try {
                TextDestination target = await capture;
                if (!exiting && generation == destinationGeneration && !destinationCancelled && capture == destinationCapture) {
                    destination = target;
                    if (target == null) { insertionReason = "No destination text field was captured. Click a text field in another app before holding your dictation shortcut."; error.Text = insertionReason; }
                }
            } catch (Exception ex) {
                if (!exiting && generation == destinationGeneration) { insertionReason = ex.Message; error.Text = insertionReason; }
            }
        }
        private void CancelDestination() {
            destination = null; destinationCancelled = true;
            insertionReason = "The destination changed. The result will stay here for you to copy.";
            error.Text = insertionReason;
        }
        private async void CheckDestination(TextDestination target, int generation) {
            checkingDestination = true;
            try {
                bool focused = await TextInsertion.StillFocusedAsync(target);
                if (!exiting && generation == destinationGeneration && destination == target && !focused) CancelDestination();
            } finally { checkingDestination = false; }
        }
        private bool CopyText() {
            if (output.TextLength == 0) return false;
            try { Clipboard.SetText(output.Text); outputLabel.Text = outputLabel.Text.StartsWith("SOURCE") ? "SOURCE TRANSCRIPT  ·  COPIED" : outputLabel.Text.Contains("TRANSLATION") ? (outputLabel.Text.StartsWith("THAI") ? "THAI TRANSLATION  ·  COPIED" : "ENGLISH TRANSLATION  ·  COPIED") : "CLEANED TEXT  ·  COPIED"; return true; }
            catch (Exception) { error.Text = "Windows could not update the clipboard. Select and copy the text manually."; return false; }
        }
        private void OpenSettings(object sender, EventArgs args) {
            if (busy || recorder.Recording || loading || testing) return;
            settingsOpen = true; keyboard.Enabled = false;
            using (var dialog = new SettingsForm(settings)) {
                dialog.ShowDialog(this); keyboard.Configure(settings); settingsOpen = false;
            }
            RefreshState();
        }
        private async void TestSpeech(object sender, EventArgs args) {
            if (busy || recorder.Recording || testing || !speech.Ready) return;
            testing = true; error.Text = "Testing GPU speech recognition with a fixed silence fixture…"; RefreshState();
            try {
                foreach (DictationMode mode in new[] { DictationMode.Thai, DictationMode.English })
                    if ((await speech.Transcribe(new byte[32000], mode)).text != "") throw new InvalidOperationException("The model returned text for silence. Reload models.");
                if (!exiting) error.Text = "Speech worker passed: Typhoon and Bark ready on GPU; silence rejected.";
            } catch (Exception ex) { if (!exiting) error.Text = ex.Message; }
            finally { testing = false; if (!exiting) RefreshState(); }
        }
        private async void TestTyping(object sender, EventArgs args) {
            if (busy || recorder.Recording || testing) return;
            testing = true; RefreshState();
            try {
                for (int i = 10; i > 0; i--) { error.Text = "Insertion test in " + i + " s. Click a text field in another app. The Thai/English sample uses your copy setting."; await Task.Delay(1000); if (exiting) return; }
                var target = await TextInsertion.CaptureAsync();
                if (target == null) throw new InvalidOperationException("Click an editable text field before the test ends.");
                const string sample = "ทดสอบภาษาไทย English 🩺";
                if (settings.AutoCopy) Clipboard.SetText(sample);
                bool result = await TextInsertion.Insert(sample, target, settings.AutoCopy);
                if (!exiting) error.Text = result ? "Thai/English insertion confirmed in the destination field." : "Test sent. Check the destination field.";
            } catch (Exception ex) { if (!exiting) error.Text = ex.Message; }
            finally { testing = false; if (!exiting) RefreshState(); }
        }
        private void Tick(object sender, EventArgs args) {
            if (recorder.Recording) {
                mic.Level = recorder.Level; mic.Invalidate(); TimeSpan elapsed = DateTime.UtcNow - recordStart;
                status.Text = String.Format("●  Listening  {0:00}:{1:00}  ·  GPU recognition", (int)elapsed.TotalMinutes, elapsed.Seconds);
                if (elapsed.TotalSeconds >= 120) FinishRecording();
            }
            if (destinationCapture != null && !destinationCancelled && Native.GetForegroundWindow() != destinationWindow) CancelDestination();
            if (destination != null && !checkingDestination && ++focusTick % 3 == 0) CheckDestination(destination, destinationGeneration);
            if (indicatorUntil != DateTime.MinValue && DateTime.UtcNow >= indicatorUntil) { indicatorUntil = DateTime.MinValue; RefreshState(); }
        }
        private void RefreshState() {
            if (exiting || IsDisposed) return;
            bool recording = recorder.Recording, ready = speech.Ready && cleanupReady && !loading;
            headline.Text = recording ? "Listening · " + recordingMode : busy ? "Finishing your words…" : loading ? "Getting ready…" : !ready ? "Let's finish setup" : enabled ? "Speak Thai or English" : "Local TH-EN is paused";
            hint.Text = recording ? "Release your shortcut key, or click stop, when finished." : busy ? (translateRecording ? (recordingMode == DictationMode.Thai ? "Translating Thai to English on your GPU." : "Translating English to Thai on your GPU.") : "Recognizing and cleaning your words on your GPU.") : loading ? "Loading Typhoon, Bark Clean and ChindaMT onto your GPU." : !ready ? "Advance requires a compatible NVIDIA GPU and the complete extracted folder." : !enabled ? "Resume to use your shortcuts, or click the microphone for a preview." : "Hold " + Hotkeys.Name(settings.ThaiHotkey) + (settings.AutoTranslateThaiToEnglish ? ": Thai → English · " : ": Thai · ") + Hotkeys.Name(settings.EnglishHotkey) + (settings.AutoTranslateEnglishToThai ? ": English → Thai" : ": English") + "\nRelease to insert. Change shortcuts in Settings.";
            if (!recording) status.Text = loading ? "Loading all three models on GPU…" : busy ? "Finalizing transcript…" : !ready ? "GPU setup needs attention" : enabled ? "●  Ready when you are  ·  ไทย + English" : "Shortcuts paused  ·  Models stay ready";
            status.ForeColor = ready && enabled && !busy ? Theme.Ready : Theme.Muted;
            keyboard.Enabled = enabled && ready && !settingsOpen && !testing && keyboardError == null;
            mic.Enabled = recording || (!busy && ready && !testing); mic.Recording = recording; mic.Invalidate();
            activate.Text = enabled ? "●  On" : "Resume"; activate.AccessibleName = enabled ? "Pause Local TH-EN" : "Resume Local TH-EN";
            activate.ForeColor = enabled ? Theme.Ready : Theme.Ink; activate.BackColor = enabled ? Theme.ReadySurface : Color.White;
            toggleMenu.Text = enabled ? "Pause Local TH-EN" : "Resume Local TH-EN";
            settingsButton.Enabled = !busy && !recording && !loading && !testing;
            retrySetup.Visible = !loading && !ready; retrySetup.Enabled = !busy && !recording && !testing;
            modelStatus.Text = loading ? "Typhoon + Bark Clean + ChindaMT · Loading…" : ready ? "Typhoon + Bark Clean + ChindaMT 0.8B · " + speech.GpuName + " · GPU" : "GPU models need setup";
            modelStatus.ForeColor = ready ? Theme.Ready : Theme.Muted;
            copyButton.Enabled = output.TextLength > 0 && !recording && !busy;
            clearButton.Enabled = output.TextLength > 0 && !recording && !busy;
            emptyState.Visible = output.TextLength == 0; if (emptyState.Visible) emptyState.BringToFront(); error.Visible = error.Text.Length > 0;
            testTypingMenu.Enabled = !busy && !recording && !testing && !loading;
            testSpeechMenu.Enabled = testTypingMenu.Enabled && ready; reloadMenu.Enabled = testTypingMenu.Enabled;
            toolsButton.Enabled = !busy && !recording && !testing;
            bool indicating = indicatorUntil > DateTime.UtcNow;
            tray.Icon = recording ? recordingIcon : loading ? processingIcon : indicating ? textReadyIcon : busy && !textReady ? processingIcon : idleIcon;
            tray.Text = recording ? "Local TH-EN · Listening" : loading ? "Local TH-EN · Loading" : indicating ? "Local TH-EN · Text ready" : busy && !textReady ? "Local TH-EN · Processing" : !ready ? "Local TH-EN · Setup needed" : "Local TH-EN · " + (enabled ? "Ready" : "Paused");
            if (!busy && !recording && !detail.Text.StartsWith("Finished")) detail.Text = "On this PC  ·  Audio stays in memory  ·  Close to keep Local TH-EN in the tray";
        }
        private void Restore() { Show(); WindowState = FormWindowState.Normal; Activate(); }
        private void HandleClosing(object sender, FormClosingEventArgs args) {
            if (!exiting && args.CloseReason == CloseReason.UserClosing) {
                args.Cancel = true; Hide();
                if (!balloonShown) { tray.ShowBalloonTip(2500, "Local TH-EN is in the tray", "Your shortcut stays available. Right-click the tray icon to quit.", ToolTipIcon.Info); balloonShown = true; }
                return;
            }
            exiting = true; lifetime.Cancel(); keyboard.Dispose(); timer.Dispose(); recorder.Dispose(); speech.Dispose(); cleanup.Dispose();
            tray.Visible = false; tray.Dispose(); idleIcon.Dispose(); recordingIcon.Dispose(); processingIcon.Dispose(); textReadyIcon.Dispose();
        }
    }
}
