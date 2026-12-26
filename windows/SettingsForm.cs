using System;
using System.Drawing;
using System.Windows.Forms;

namespace LocalThEn {
    public sealed class SettingsForm : Form {
        public bool Saved { get; private set; }
        public SettingsForm(Settings settings) {
            Text = AppVersion.Title + " " + AppVersion.Display + " · Settings"; ClientSize = new Size(660, 710); MinimumSize = new Size(640, 620);
            BackColor = Theme.Paper; ForeColor = Theme.Ink; Font = new Font("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            var table = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            Controls.Add(table);
            table.Controls.Add(new Label { Text = "Thai and English, always ready", AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold) });
            table.Controls.Add(new Label { Text = "Choose one hold-to-speak key for each language mode.\nRelease the same key to finish and insert.", AutoSize = true, Margin = new Padding(0, 12, 0, 12) });
            var hotkeyTable = new TableLayoutPanel { Width = 570, Height = 80, ColumnCount = 2, RowCount = 2 };
            hotkeyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155)); hotkeyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var selectors = new ComboBox[2];
            int[] selectedKeys = { settings.ThaiHotkey, settings.EnglishHotkey };
            string[] labels = { "Thai", "English" };
            string[] names = { "ThaiHotkey", "EnglishHotkey" };
            for (int i = 0; i < selectors.Length; i++) {
                hotkeyTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                hotkeyTable.Controls.Add(new Label { Text = labels[i], AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
                var selector = new ComboBox { Name = names[i], AccessibleName = labels[i] + " hotkey", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                foreach (int key in Hotkeys.Choices) selector.Items.Add(Hotkeys.Name(key));
                selector.SelectedIndex = Array.IndexOf(Hotkeys.Choices, selectedKeys[i]); selectors[i] = selector;
                hotkeyTable.Controls.Add(selector, 1, i);
            }
            table.Controls.Add(hotkeyTable);
            var reset = Theme.Button("Restore default keys"); reset.AutoSize = true; table.Controls.Add(reset);
            reset.Click += delegate { selectors[0].SelectedIndex = 0; selectors[1].SelectedIndex = 1; };
            var keyStatus = new Label { AutoSize = true, MaximumSize = new Size(570, 0), ForeColor = Theme.Muted }; table.Controls.Add(keyStatus);
            table.Controls.Add(new Label { Text = "Microphone", AutoSize = true });
            var microphone = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 570 };
            microphone.Items.AddRange(AudioRecorder.Devices());
            microphone.SelectedIndex = Math.Min(Math.Max(0, settings.Microphone + 1), microphone.Items.Count - 1); table.Controls.Add(microphone);
            table.Controls.Add(new Label { Text = "Default recording language (also selectable in the main window)", AutoSize = true });
            var preview = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            preview.Items.AddRange(new object[] { "Thai", "English" });
            preview.SelectedIndex = settings.PreviewMode == "en" ? 1 : 0; table.Controls.Add(preview);
            var translate = new CheckBox { Name = "AutoTranslateThaiToEnglish", Text = "Auto translate Thai to English", Checked = settings.AutoTranslateThaiToEnglish, AutoSize = true };
            table.Controls.Add(translate);
            var translateEnglish = new CheckBox { Name = "AutoTranslateEnglishToThai", Text = "Auto translate English to Thai", Checked = settings.AutoTranslateEnglishToThai, AutoSize = true };
            table.Controls.Add(translateEnglish);
            table.Controls.Add(new Label { Text = "These are defaults for each recording language.\nSwitch Transcript / Translation in the note window anytime.", AutoSize = true, ForeColor = Theme.Muted });
            var insert = new CheckBox { Text = "Insert at the cursor after shortcut recording", Checked = settings.AutoInsert, AutoSize = true };
            var copy = new CheckBox { Text = "Copy completed text to the clipboard", Checked = settings.AutoCopy, AutoSize = true };
            table.Controls.Add(insert); table.Controls.Add(copy);
            var paste = new CheckBox { Name = "PasteCompatibilityMode", Text = "Send Ctrl+V to paste text (compatibility mode)", Checked = settings.PasteCompatibilityMode, AutoSize = true };
            table.Controls.Add(paste);
            table.Controls.Add(new Label { Text = "Enable if text stays in the clipboard but does not appear in your app.\nThis mode copies the result even with auto-copy off. Keep the cursor in place\nuntil pasting finishes; text-field accessibility checks are skipped.", AutoSize = true, ForeColor = Theme.Muted });
            table.Controls.Add(new Label { Text = "CPU inference only · All three models stay loaded.\nThai: Pruksa Stream 3.0 (live drafts) · English: raw Whisper tiny transcript\nTranslation only: ChindaMT 0.8B\nPause the app to use your selected keys normally.", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 12, 0, 12) });
            var save = Theme.Button("Save settings"); save.AutoSize = true;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 66, Padding = new Padding(28, 8, 28, 8), BackColor = Theme.Paper };
            buttons.Controls.Add(save); Controls.Add(buttons); table.BringToFront(); AcceptButton = save;
            Action validate = delegate {
                bool valid = Hotkeys.Valid(Hotkeys.Choices[selectors[0].SelectedIndex], Hotkeys.Choices[selectors[1].SelectedIndex]);
                save.Enabled = valid; keyStatus.ForeColor = valid ? Theme.Muted : Theme.Accent;
                keyStatus.Text = valid ? "Selected keys are reserved while dictation is on." : "Each mode needs a different key. Change the duplicate before saving.";
            };
            foreach (var selector in selectors) selector.SelectedIndexChanged += delegate { validate(); };
            validate();
            save.Click += delegate {
                try {
                    int thai = Hotkeys.Choices[selectors[0].SelectedIndex], english = Hotkeys.Choices[selectors[1].SelectedIndex];
                    Hotkeys.Validate(thai, english);
                    settings.ThaiHotkey = thai; settings.EnglishHotkey = english;
                    settings.Microphone = microphone.SelectedIndex - 1;
                    settings.PreviewMode = preview.SelectedIndex == 1 ? "en" : "th";
                    settings.AutoInsert = insert.Checked; settings.AutoCopy = copy.Checked;
                    settings.PasteCompatibilityMode = paste.Checked;
                    settings.AutoTranslateThaiToEnglish = translate.Checked;
                    settings.AutoTranslateEnglishToThai = translateEnglish.Checked;
                    settings.Save(); Saved = true; Close();
                } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Check settings"); }
            };
        }
    }
}
