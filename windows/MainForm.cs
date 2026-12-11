using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Forms;

namespace LocalThEn {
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
        private readonly RichTextBox output;
        private readonly ScratchpadEditor scratchpad;
        private readonly TableLayoutPanel workspace, scratchLayout;
        private readonly SurfacePanel scratchPanel;
        private readonly Button scratchToggle;
        private bool scratchExpanded;
        private readonly Label scratchEmpty, scratchCount;
        private readonly Button saveButton, pushButton, scratchSave, scratchCopy;
        private readonly SoftButton thaiButton, englishButton, transcriptButton, translationButton;
        private NoteDocument note;
        private bool rendering;
        private string liveSource = "";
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

        public MainForm(Settings settings) : this(settings, true) { }
        internal MainForm(Settings settings, bool startServices) {
            this.settings = settings;
            cleanup = new LocalModel(settings);
            note = new NoteDocument(settings.PreviewMode, "");
            Text = "Local TH-EN Basic " + AppVersion.Display; BackColor = Theme.Paper; ForeColor = Theme.Ink;
            Font = new Font("Segoe UI", 10); ClientSize = new Size(1120, 810); MinimumSize = new Size(940, 720);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            idleIcon = AppIcon.Create(Theme.Accent); recordingIcon = AppIcon.Create(Color.FromArgb(232, 172, 73));
            processingIcon = AppIcon.Create(Theme.Muted); textReadyIcon = AppIcon.Create(Theme.Ready); Icon = idleIcon;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28, 18, 28, 12), ColumnCount = 1, RowCount = 9 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 48, 64, 64 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            foreach (int height in new[] { 108, 28, 28, 22 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            Controls.Add(layout);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int width in new[] { 94, 94, 76 }) header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            header.Controls.Add(new Label { Name = "appVersion", Text = "Local TH-EN  /  Basic " + AppVersion.Display,
                Font = new Font("Segoe UI", 13, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            settingsButton = Theme.Button("Settings"); settingsButton.Click += OpenSettings; header.Controls.Add(settingsButton, 1, 0);
            activate = Theme.Button("●  On"); activate.Name = "dictationToggle"; activate.Click += delegate { SetEnabled(!enabled); }; header.Controls.Add(activate, 2, 0);
            toolsButton = Theme.Button("Tools"); toolsButton.Width = 68; var diagnostics = new ContextMenuStrip();
            testTypingMenu = new ToolStripMenuItem("Test typing…", null, TestTyping);
            testSpeechMenu = new ToolStripMenuItem("Test speech worker", null, TestSpeech);
            reloadMenu = new ToolStripMenuItem("Reload models", null, async delegate { await InitializeSpeech(); });
            diagnostics.Items.AddRange(new ToolStripItem[] { testTypingMenu, testSpeechMenu, reloadMenu, new ToolStripSeparator() });
            diagnostics.Items.Add("Quit Local TH-EN", null, delegate { exiting = true; Close(); });
            toolsButton.Click += delegate { diagnostics.Show(toolsButton, new Point(0, toolsButton.Height)); }; header.Controls.Add(toolsButton, 3, 0);
            layout.Controls.Add(header, 0, 0);
            thaiButton = Choice("ก  Speak Thai", "speakThai"); englishButton = Choice("Aa  Speak English", "speakEnglish");
            thaiButton.Click += delegate { SelectLanguage("th"); }; englishButton.Click += delegate { SelectLanguage("en"); };
            layout.Controls.Add(Segments(thaiButton, englishButton), 0, 1);
            transcriptButton = Choice("Transcript", "transcriptMode"); translationButton = Choice("Translation  → EN", "translationMode");
            transcriptButton.Click += async delegate { await SelectOutput(false); }; translationButton.Click += async delegate { await SelectOutput(true); };
            layout.Controls.Add(Segments(transcriptButton, translationButton), 0, 2);
            workspace = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 14, 0, 0) };
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57)); workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            var notePanel = new SurfacePanel { Dock = DockStyle.Fill, Padding = new Padding(18, 12, 18, 16), Margin = new Padding(0, 0, 8, 0) };
            var noteLayout = EditorLayout(); notePanel.Controls.Add(noteLayout);
            outputLabel = new Label { Name = "outputLabel", Text = "Text", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, AutoEllipsis = true };
            noteLayout.Controls.Add(outputLabel, 0, 0);
            var noteTools = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
            clearButton = Theme.Button("New note"); clearButton.Name = "clearNote"; clearButton.Width = 90; clearButton.Click += delegate { NewNote(); };
            copyButton = Theme.Button("Copy"); copyButton.Name = "copyNote"; copyButton.Width = 72; copyButton.Click += delegate { CopyText(); };
            saveButton = Theme.Button("Save"); saveButton.Name = "saveNote"; saveButton.Width = 72; saveButton.Click += delegate { SaveText(output.Text, "Note"); };
            noteTools.Controls.AddRange(new Control[] { clearButton, copyButton, saveButton }); noteLayout.Controls.Add(noteTools, 0, 1);
            var editorHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 14, 2, 8) };
            output = new RichTextBox { Name = "output", AccessibleName = "Editable note", Dock = DockStyle.Fill, Multiline = true, ReadOnly = false,
                DetectUrls = false, EnableAutoDragDrop = false, ScrollBars = RichTextBoxScrollBars.Vertical, BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface, ForeColor = Theme.Ink, Font = new Font("Leelawadee UI", 16) };
            emptyState = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 15), Text = "Your text appears here…", Cursor = Cursors.IBeam };
            emptyState.Click += delegate { emptyState.Hide(); output.Focus(); };
            output.Enter += delegate { emptyState.Hide(); }; output.LostFocus += delegate { RefreshState(); };
            editorHost.Controls.Add(output); editorHost.Controls.Add(emptyState); noteLayout.Controls.Add(editorHost, 0, 2);
            pushButton = Theme.Button("Add to scratchpad  →   Shift+Enter"); pushButton.Name = "addToScratchpad"; pushButton.Dock = DockStyle.Fill; pushButton.Height = 38;
            pushButton.ForeColor = Theme.Accent; pushButton.Click += delegate { PushToScratchpad(); }; noteLayout.Controls.Add(pushButton, 0, 3);
            workspace.Controls.Add(notePanel, 0, 0);
            scratchPanel = new SurfacePanel { Dock = DockStyle.Fill, Padding = new Padding(18, 12, 18, 16), Margin = new Padding(8, 0, 0, 0) };
            scratchLayout = EditorLayout(); scratchPanel.Controls.Add(scratchLayout);
            scratchToggle = Theme.Button("‹"); scratchToggle.Name = "toggleScratchpad";
            scratchToggle.AccessibleName = "Open scratchpad"; scratchToggle.Dock = DockStyle.Top;
            scratchToggle.MinimumSize = new Size(28, 32); scratchToggle.Size = new Size(32, 32);
            scratchToggle.ForeColor = Theme.Muted; scratchToggle.Margin = Padding.Empty;
            scratchToggle.Click += delegate { SetScratchpadExpanded(!scratchExpanded); };
            var scratchHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            scratchHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scratchHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
            scratchHeader.Controls.Add(new Label { Text = "Scratchpad", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink, Font = new Font("Segoe UI", 11, FontStyle.Bold) }, 0, 0);
            scratchHeader.Controls.Add(scratchToggle, 1, 0);
            scratchLayout.RowStyles[0].Height = 36;
            scratchLayout.Controls.Add(scratchHeader, 0, 0);
            var scratchTools = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
            scratchCopy = Theme.Button("Copy all"); scratchCopy.Width = 84; scratchCopy.Click += delegate { CopyScratchpad(); };
            scratchSave = Theme.Button("Save"); scratchSave.Width = 72; scratchSave.Click += delegate { SaveText(scratchpad.Text, "Scratchpad"); };
            scratchTools.Controls.AddRange(new Control[] { scratchCopy, scratchSave }); scratchLayout.Controls.Add(scratchTools, 0, 1);
            var scratchHost = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2, 14, 2, 8) };
            scratchpad = new ScratchpadEditor { Name = "scratchpad", AccessibleName = "Editable scratchpad", Dock = DockStyle.Fill, Multiline = true,
                AcceptsTab = true, DetectUrls = false, EnableAutoDragDrop = false, BorderStyle = BorderStyle.None, BackColor = Theme.Surface,
                ForeColor = Theme.Ink, Font = new Font("Leelawadee UI", 14), HideSelection = false, ScrollBars = RichTextBoxScrollBars.Vertical };
            scratchEmpty = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 12), Text = "Bring your notes together.\n\nPlace the cursor, then add a note.", Cursor = Cursors.IBeam };
            scratchEmpty.Click += delegate { scratchEmpty.Hide(); scratchpad.Focus(); }; scratchpad.Enter += delegate { scratchEmpty.Hide(); };
            scratchpad.LostFocus += delegate { RefreshScratchpad(); }; scratchpad.TextChanged += delegate { RefreshScratchpad(); };
            scratchHost.Controls.Add(scratchpad); scratchHost.Controls.Add(scratchEmpty); scratchLayout.Controls.Add(scratchHost, 0, 2);
            scratchCount = new Label { Name = "scratchCount", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9) };
            scratchLayout.Controls.Add(scratchCount, 0, 3); workspace.Controls.Add(scratchPanel, 1, 0); layout.Controls.Add(workspace, 0, 3);
            error = new Label { Name = "error", Dock = DockStyle.Fill, AutoSize = true, ForeColor = Theme.Accent, MaximumSize = new Size(1000, 0), Padding = new Padding(0, 6, 0, 2) };
            error.TextChanged += delegate { error.Visible = error.Text.Length > 0; }; layout.Controls.Add(error, 0, 4);
            var recordingBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty };
            recordingBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); recordingBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104)); recordingBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            headline = new Label { Name = "headline", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 14), Margin = new Padding(0, 0, 14, 0) };
            mic = new MicButton { Name = "microphone", Anchor = AnchorStyles.None };
            mic.Click += delegate { if (recorder.Recording) FinishRecording(); else StartRecording(false, settings.PreviewMode == "en" ? DictationMode.English : DictationMode.Thai); };
            status = new Label { Name = "status", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Margin = new Padding(14, 0, 0, 0) };
            recordingBar.Controls.Add(headline, 0, 0); recordingBar.Controls.Add(mic, 1, 0); recordingBar.Controls.Add(status, 2, 0); layout.Controls.Add(recordingBar, 0, 5);
            hint = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9) }; layout.Controls.Add(hint, 0, 6);
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
            modelStatus = new Label { Name = "modelStatus", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 8) };
            retrySetup = Theme.Button("Retry setup"); retrySetup.Name = "retrySetup"; retrySetup.MinimumSize = new Size(90, 24); retrySetup.Height = 24; retrySetup.Margin = Padding.Empty; retrySetup.Click += async delegate { await InitializeSpeech(); };
            footer.Controls.Add(modelStatus, 0, 0); footer.Controls.Add(retrySetup, 1, 0); layout.Controls.Add(footer, 0, 7);
            detail = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 8), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true }; layout.Controls.Add(detail, 0, 8);
            var menu = new ContextMenuStrip(); menu.Items.Add("Open Local TH-EN", null, delegate { Restore(); });
            toggleMenu = new ToolStripMenuItem("Pause Local TH-EN", null, delegate { SetEnabled(!enabled); }); menu.Items.Add(toggleMenu);
            menu.Items.Add("Quit Local TH-EN", null, delegate { exiting = true; Close(); });
            tray = new NotifyIcon { Icon = idleIcon, Text = "Local TH-EN", Visible = startServices, ContextMenuStrip = menu }; tray.DoubleClick += delegate { Restore(); };
            keyboard.Configure(settings);
            keyboard.Changed += delegate(DictationMode mode, bool down) {
                if (!exiting && IsHandleCreated) BeginInvoke((Action)delegate {
                    if (down && enabled && !settingsOpen) StartRecording(true, mode);
                    else if (!down && recorder.Recording && fromShortcut && recordingMode == mode) FinishRecording();
                });
            };
            recorder.DataAvailable += speech.AddAudio;
            speech.Partial += delegate(string value) {
                if (!exiting && IsHandleCreated) BeginInvoke((Action)delegate {
                    if (exiting || !recorder.Recording) return;
                    liveSource = value;
                    SetOutput(value);
                });
            };
            if (startServices) try { keyboard.Start(); } catch (Exception ex) { keyboardError = ex.Message; }
            timer = new System.Windows.Forms.Timer { Interval = 100 }; timer.Tick += Tick; if (startServices) timer.Start();
            if (startServices) Shown += async delegate { RefreshScratchpad(); await InitializeSpeech(); }; FormClosing += HandleClosing;
            output.TextChanged += delegate { if (!rendering && !busy && !recorder.Recording) note.Edit(output.Text); RefreshState(); };
            SetScratchpadExpanded(false); RefreshScratchpad(); RefreshState();
        }
        private static SoftButton Choice(string text, string name) {
            return new SoftButton { Name = name, Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
                FlatAppearance = { BorderSize = 0 }, BackColor = Theme.Surface, ForeColor = Theme.Muted,
                Font = new Font("Segoe UI", 13, FontStyle.Bold), Cursor = Cursors.Hand, Margin = new Padding(4) };
        }
        private static Control Segments(Control left, Control right) {
            var surface = new SurfacePanel { Dock = DockStyle.Fill, Padding = new Padding(4), Margin = new Padding(0, 4, 0, 4) };
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Surface };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            table.Controls.Add(left, 0, 0); table.Controls.Add(right, 1, 0); surface.Controls.Add(table); return surface;
        }
        private static TableLayoutPanel EditorLayout() {
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty, BackColor = Theme.Surface };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); table.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); table.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); return table;
        }
        private void SetOutput(string value) {
            rendering = true;
            try { output.Text = value ?? ""; output.SelectionStart = output.TextLength; output.ScrollToCaret(); }
            finally { rendering = false; }
        }
        private void SavePreferences() {
            try { settings.Save(); } catch (Exception ex) { error.Text = "Could not save preferences: " + ex.Message; }
        }
        private void SelectLanguage(string language) {
            if (busy || recorder.Recording) return;
            settings.PreviewMode = language;
            if (String.IsNullOrWhiteSpace(note.Transcript)) note = new NoteDocument(language, output.Text);
            SavePreferences(); RefreshState();
        }
        private async Task SelectOutput(bool translation) {
            if (busy || recorder.Recording || testing) return;
            note.Edit(output.Text);
            if (translation && note.Translation == null && !String.IsNullOrWhiteSpace(note.Transcript) && !cleanupReady) { error.Text = "Translation needs setup. Choose Retry setup."; return; }
            translateRecording = translation; busy = true; error.Text = ""; RefreshState();
            try {
                await note.Show(translation, Translate);
                if (exiting) return;
                if ((String.IsNullOrWhiteSpace(note.Transcript) ? settings.PreviewMode : note.Language) == "en") settings.AutoTranslateEnglishToThai = translation;
                else settings.AutoTranslateThaiToEnglish = translation;
                SetOutput(note.Text); SavePreferences();
                if (settings.AutoCopy && output.TextLength > 0) CopyText();
            } catch (Exception ex) { if (!exiting) error.Text = ex.Message; }
            finally { busy = false; if (!exiting) RefreshState(); }
        }
        private Task<string> Translate(string text, string language) { return Translate(text, language, lifetime.Token); }
        private Task<string> Translate(string text, string language, CancellationToken token) {
            return language == "en" ? cleanup.TranslateEnglishToThai(text, token) : cleanup.TranslateThaiToEnglish(text, token);
        }
        private bool SelectedTranslation { get { return settings.PreviewMode == "en" ? settings.AutoTranslateEnglishToThai : settings.AutoTranslateThaiToEnglish; } }
        private void NewNote() {
            if (busy || recorder.Recording) return;
            note = new NoteDocument(settings.PreviewMode, ""); SetOutput(""); error.Text = ""; detail.Text = ""; destination = null; output.Focus(); RefreshState();
        }
        protected override bool ProcessCmdKey(ref Message message, Keys keyData) {
            if (keyData == (Keys.Shift | Keys.Enter) && output.ContainsFocus) {
                PushToScratchpad(); return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }
        private void SetScratchpadExpanded(bool expanded) {
            scratchExpanded = expanded;
            workspace.SuspendLayout(); scratchPanel.SuspendLayout();
            scratchToggle.Parent.Controls.Remove(scratchToggle);
            scratchLayout.Visible = expanded;
            scratchPanel.Padding = expanded ? new Padding(18, 12, 18, 16) : new Padding(8, 12, 8, 12);
            workspace.ColumnStyles[0].SizeType = SizeType.Percent;
            workspace.ColumnStyles[0].Width = expanded ? 57 : 100;
            workspace.ColumnStyles[1].SizeType = expanded ? SizeType.Percent : SizeType.Absolute;
            workspace.ColumnStyles[1].Width = expanded ? 43 : 64 * DeviceDpi / 96f;
            if (expanded) {
                ((TableLayoutPanel)scratchLayout.GetControlFromPosition(0, 0)).Controls.Add(scratchToggle, 1, 0);
            } else scratchPanel.Controls.Add(scratchToggle);
            scratchToggle.Text = expanded ? "›" : "‹";
            scratchToggle.AccessibleName = expanded ? "Close scratchpad" : "Open scratchpad";
            scratchPanel.ResumeLayout(true); workspace.ResumeLayout(true);
            if (!expanded && scratchpad.ContainsFocus) output.Focus();
        }
        private void PushToScratchpad() {
            if (busy || recorder.Recording || String.IsNullOrWhiteSpace(output.Text)) return;
            // RichTextBox retains its selection when the note or this button has focus.
            // Inserting at the caret leaves all existing scratchpad text intact and supports Undo.
            SetScratchpadExpanded(true);
            scratchpad.InsertNote(output.Text);
            scratchpad.Focus(); scratchpad.ScrollToCaret(); detail.Text = "Note added at the scratchpad cursor. Ctrl+Z to undo.";
        }
        private void RefreshScratchpad() {
            if (scratchCount == null) return;
            scratchEmpty.Visible = scratchpad.TextLength == 0 && !scratchpad.Focused;
            if (scratchEmpty.Visible) scratchEmpty.BringToFront();
            scratchCount.Text = scratchpad.TextLength.ToString("N0") + " characters  ·  Editable";
            scratchSave.Enabled = scratchCopy.Enabled = scratchpad.TextLength > 0;
        }
        private void CopyScratchpad() {
            if (scratchpad.TextLength == 0) return;
            try { Clipboard.SetText(scratchpad.Text); detail.Text = "Scratchpad copied."; }
            catch { error.Text = "Windows could not update the clipboard. Select and copy the text manually."; }
        }
        private void SaveText(string value, string title) {
            if (String.IsNullOrWhiteSpace(value)) return;
            using (var dialog = new SaveFileDialog { Title = "Save " + title.ToLowerInvariant(), Filter = "Text files (*.txt)|*.txt", DefaultExt = "txt", AddExtension = true, FileName = title + ".txt" }) {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(dialog.FileName, value, new UTF8Encoding(false)); detail.Text = title + " saved."; }
                catch (Exception ex) { error.Text = "Could not save text: " + ex.Message; }
            }
        }
        private void SetEnabled(bool value) { if (recorder.Recording && !value) FinishRecording(); enabled = value; RefreshState(); }
        private async Task InitializeSpeech() {
            if (busy || recorder.Recording || testing || exiting) return;
            loading = true; error.Text = ""; RefreshState();
            try {
                cleanupReady = false;
                await Task.WhenAll(speech.Load(settings), cleanup.EnsureReady(lifetime.Token));
                cleanupReady = true;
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
                insertionReason = !shortcut ? "" :
                    !settings.AutoInsert ? "Automatic insertion is turned off in Settings." : "";
                destination = null; destinationCancelled = false; destinationGeneration++;
                destinationWindow = Native.GetForegroundWindow();
                destinationCapture = shortcut && settings.AutoInsert ? TextInsertion.CaptureAsync() : null;
                recordingMode = mode;
                settings.PreviewMode = mode == DictationMode.Thai ? "th" : "en";
                translateRecording = mode == DictationMode.Thai ? settings.AutoTranslateThaiToEnglish : settings.AutoTranslateEnglishToThai;
                liveSource = "";
                speech.BeginCapture(mode); recorder.Start(settings.Microphone);
                fromShortcut = shortcut; recordStart = DateTime.UtcNow;
                note = new NoteDocument(mode == DictationMode.Thai ? "th" : "en", ""); SetOutput(""); outputLabel.Text = "Live preview"; detail.Text = ""; error.Text = insertionReason; RefreshState();
                if (destinationCapture != null) ObserveDestination(destinationCapture, destinationGeneration);
            } catch (Exception ex) {
                destination = null; destinationCapture = null; destinationGeneration++; busy = true; error.Text = ex.Message; RefreshState();
                failed = true;
            }
            if (failed) {
                await speech.CancelCapture();
                busy = false; if (!exiting) RefreshState();
            }
        }
        private async void FinishRecording() {
            if (!recorder.Recording || busy) return;
            byte[] pcm = recorder.Stop(); Array.Clear(pcm, 0, pcm.Length);
            busy = true;
            RefreshState(); var clock = Stopwatch.StartNew();
            try {
                // Close the audio queue immediately so a slow preview cannot
                // delay draining the last frames or final recognition.
                Task<SpeechResult> finalCapture = speech.FinishCapture();
                SpeechResult result = await finalCapture;
                if (exiting) return;
                note = new NoteDocument(recordingMode == DictationMode.Thai ? "th" : "en", result.text);
                SetOutput(note.Text);
                if (recordingMode == DictationMode.English && !String.IsNullOrWhiteSpace(note.Text)) {
                    status.Text = "Cleaning with ChindaMT…";
                    outputLabel.Text = "Whisper transcript · Cleaning…";
                    string clean = await result.Clean(s => cleanup.Clean(s, lifetime.Token));
                    if (exiting) return;
                    note = new NoteDocument(note.Language, clean); SetOutput(note.Text);
                }
                if (String.IsNullOrWhiteSpace(note.Text)) throw new InvalidOperationException("No speech detected. Try speaking closer to the microphone.");
                bool translating = translateRecording;
                await note.Show(translating, Translate);
                if (exiting) return;
                string text = note.Text; SetOutput(text);
                if (destinationCapture != null) {
                    try { TextDestination captured = await destinationCapture; if (!destinationCancelled) destination = captured; }
                    catch (Exception ex) { insertionReason = ex.Message; error.Text = insertionReason; }
                }
                string insertionText = fromShortcut && settings.AutoInsert ? note.InsertionText : text;
                bool copied = settings.AutoCopy && CopyText(insertionText);
                string clipboardWarning = settings.AutoCopy && !copied ? error.Text : "";
                textReady = true; indicatorUntil = DateTime.UtcNow.AddMilliseconds(500); RefreshState();
                detail.Text = "Finished in " + clock.Elapsed.TotalSeconds.ToString("0.00") + " s after release  ·  " + (translating ? (recordingMode == DictationMode.Thai ? "Thai → English" : "English → Thai") : result.language == "th" ? "Thai" : "English") + "  ·  CPU";
                if (destination != null) {
                    TextDestination target = destination; destination = null; destinationCapture = null;
                    try {
                        bool confirmed = await TextInsertion.Insert(insertionText, target, copied);
                        if (exiting) return;
                        error.Text = clipboardWarning;
                        detail.Text += confirmed ? "  ·  Text inserted and confirmed" : "  ·  Text sent; check the destination";
                    } catch (Exception ex) {
                        if (!exiting) error.Text = ex.Message + (copied ? " Text is copied; Ctrl+V can paste it manually." : " Use Copy text to paste manually.");
                    }
                } else if (fromShortcut) {
                    if (String.IsNullOrEmpty(insertionReason)) insertionReason = "No destination text field was captured. Click the text field before holding your dictation shortcut.";
                    error.Text = insertionReason + (copied ? " Text is copied." : " Use Copy text to copy the result.");
                }
            } catch (Exception ex) {
                if (!exiting) {
                    // A live translation is speculative; retain its original
                    // transcript if recognition or final translation fails.
                    if (String.IsNullOrWhiteSpace(note.Transcript) && !String.IsNullOrWhiteSpace(liveSource)) {
                        note = new NoteDocument(recordingMode == DictationMode.Thai ? "th" : "en", liveSource); SetOutput(note.Text);
                    }
                    error.Text = ex.Message;
                }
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
        private bool CopyText() { return CopyText(output.Text); }
        private bool CopyText(string value) {
            if (String.IsNullOrEmpty(value)) return false;
            try { Clipboard.SetText(value); detail.Text = "Note copied."; return true; }
            catch (Exception) { error.Text = "Windows could not update the clipboard. Select and copy the text manually."; return false; }
        }
        private void OpenSettings(object sender, EventArgs args) {
            if (busy || recorder.Recording || loading || testing) return;
            settingsOpen = true; keyboard.Enabled = false;
            using (var dialog = new SettingsForm(settings)) {
                dialog.ShowDialog(this); keyboard.Configure(settings); settingsOpen = false;
            }
            if (String.IsNullOrWhiteSpace(note.Transcript)) note = new NoteDocument(settings.PreviewMode, output.Text);
            RefreshState();
        }
        private async void TestSpeech(object sender, EventArgs args) {
            if (busy || recorder.Recording || testing || !speech.Ready) return;
            testing = true; error.Text = "Testing CPU speech recognition with a fixed silence fixture…"; RefreshState();
            try {
                foreach (DictationMode mode in new[] { DictationMode.Thai, DictationMode.English })
                    if ((await speech.Transcribe(new byte[32000], mode)).text != "") throw new InvalidOperationException("The model returned text for silence. Reload models.");
                if (!exiting) error.Text = "Speech worker passed: OpenThai 2.1 and Whisper ready on CPU; silence rejected.";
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
                status.Text = String.Format("●  Listening  {0:00}:{1:00}  ·  CPU recognition", (int)elapsed.TotalMinutes, elapsed.Seconds);
                
                if (elapsed.TotalSeconds >= 120) FinishRecording();
            }
            if (destinationCapture != null && !destinationCancelled && Native.GetForegroundWindow() != destinationWindow) CancelDestination();
            if (destination != null && !checkingDestination && ++focusTick % 3 == 0) CheckDestination(destination, destinationGeneration);
            if (indicatorUntil != DateTime.MinValue && DateTime.UtcNow >= indicatorUntil) { indicatorUntil = DateTime.MinValue; RefreshState(); }
        }
        private void RefreshState() {
            if (exiting || IsDisposed) return;
            bool recording = recorder.Recording, ready = speech.Ready && cleanupReady && !loading;
            headline.Text = recording ? "Listening · " + recordingMode : busy ? "Finishing your text…" : loading ? "Getting ready…" : !ready ? "Setup needed" : "Click to record";
            hint.Text = recording ? "Click stop or release your shortcut. Your final text is cleaned after recording." : busy ? "Cleaning the recording and preparing your text…" :
                "Hold " + Hotkeys.Name(settings.ThaiHotkey) + " for Thai  ·  " + Hotkeys.Name(settings.EnglishHotkey) + " for English  ·  Release to insert in another app";
            if (!recording) status.Text = loading ? "Loading local models…" : busy ? "Please wait…" : !ready ? "Check setup below" :
                (settings.AutoCopy ? "Auto-copy on" : "Auto-copy off") + "  ·  " + (settings.AutoInsert ? "Cursor insertion on" : "Cursor insertion off");
            status.ForeColor = ready && enabled && !busy ? Theme.Ready : Theme.Muted;
            keyboard.Enabled = enabled && ready && !settingsOpen && !testing && keyboardError == null;
            mic.Enabled = recording || (!busy && ready && !testing); mic.Recording = recording; mic.Invalidate();
            activate.Text = enabled ? "●  On" : "Resume"; activate.AccessibleName = enabled ? "Pause Local TH-EN" : "Resume Local TH-EN";
            activate.ForeColor = enabled ? Theme.Ready : Theme.Ink; activate.BackColor = enabled ? Theme.ReadySurface : Theme.Surface;
            toggleMenu.Text = enabled ? "Pause Local TH-EN" : "Resume Local TH-EN";
            settingsButton.Enabled = !busy && !recording && !loading && !testing;
            retrySetup.Visible = !loading && !ready; retrySetup.Enabled = !busy && !recording && !testing;
            modelStatus.Text = loading ? "OpenThai 2.1 + Whisper + ChindaMT · Loading." : ready ? "OpenThai 2.1 Streaming · th-mix · INT8 + Whisper tiny + ChindaMT 0.8B · CPU" : "CPU models need setup";
            modelStatus.ForeColor = ready ? Theme.Ready : Theme.Muted;
            bool editable = !recording && !busy;
            output.ReadOnly = !editable;
            copyButton.Enabled = saveButton.Enabled = pushButton.Enabled = !String.IsNullOrWhiteSpace(output.Text) && editable;
            clearButton.Enabled = output.TextLength > 0 && editable;
            thaiButton.Enabled = englishButton.Enabled = transcriptButton.Enabled = translationButton.Enabled = editable && !testing;
            thaiButton.Selected = (recording ? recordingMode == DictationMode.Thai : settings.PreviewMode == "th"); englishButton.Selected = !thaiButton.Selected;
            bool translated = recording || busy ? translateRecording : String.IsNullOrWhiteSpace(note.Transcript) ? SelectedTranslation : note.Translated;
            transcriptButton.Selected = !translated; translationButton.Selected = translated;
            string sourceLanguage = recording ? (recordingMode == DictationMode.Thai ? "th" : "en") : String.IsNullOrWhiteSpace(note.Transcript) ? settings.PreviewMode : note.Language;
            translationButton.Text = "Translation  → " + (sourceLanguage == "th" ? "EN" : "TH");
            outputLabel.Text = recording ? (recordingMode == DictationMode.English ? "Whisper live transcript · Draft" : "OpenThai 2.1 live transcript · Draft") :
                String.IsNullOrWhiteSpace(note.Transcript) ? "Text · Editable" : (note.Translated ? (note.Language == "th" ? "English translation" : "Thai translation") : (note.Language == "th" ? "Thai transcript" : "English transcript")) + " · Editable";
            mic.AccessibleName = recording ? "Stop recording" : "Start recording";
            emptyState.Visible = output.TextLength == 0 && !output.Focused; if (emptyState.Visible) emptyState.BringToFront(); error.Visible = error.Text.Length > 0;
            testTypingMenu.Enabled = !busy && !recording && !testing && !loading;
            testSpeechMenu.Enabled = testTypingMenu.Enabled && ready; reloadMenu.Enabled = testTypingMenu.Enabled;
            toolsButton.Enabled = !busy && !recording && !testing;
            bool indicating = indicatorUntil > DateTime.UtcNow;
            tray.Icon = recording ? recordingIcon : loading ? processingIcon : indicating ? textReadyIcon : busy && !textReady ? processingIcon : idleIcon;
            tray.Text = recording ? "Local TH-EN · Listening" : loading ? "Local TH-EN · Loading" : indicating ? "Local TH-EN · Text ready" : busy && !textReady ? "Local TH-EN · Processing" : !ready ? "Local TH-EN · Setup needed" : "Local TH-EN · " + (enabled ? "Ready" : "Paused");
            if (detail.Text.Length == 0) detail.Text = "Private & offline  ·  Audio stays in memory  ·  Save notes and scratchpad before quitting";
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
