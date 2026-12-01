using System;
using System.Drawing;
using System.Windows.Forms;

namespace LocalThEn {
    public sealed class SettingsForm : Form {
        public bool Saved { get; private set; }
        public SettingsForm(Settings settings) {
            Text = "Local TH-EN · Settings"; ClientSize = new Size(660, 720); MinimumSize = new Size(640, 560);
            BackColor = Theme.Paper; Font = new Font("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            var table = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            Controls.Add(table);
            table.Controls.Add(new Label { Text = "Thai and English, always ready", AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold) });
            table.Controls.Add(new Label { Text = "Choose one hold-to-speak key for each language mode.\nRelease the same key to finish and insert.", AutoSize = true, Margin = new Padding(0, 12, 0, 12) });
            var hotkeyTable = new TableLayoutPanel { Width = 570, Height = 120, ColumnCount = 2, RowCount = 3 };
            hotkeyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155)); hotkeyTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var selectors = new ComboBox[3];
            int[] selectedKeys = { settings.ThaiHotkey, settings.EnglishHotkey, settings.AutoHotkey };
            string[] labels = { "Thai", "English", "Automatic Thai + English" };
            string[] names = { "ThaiHotkey", "EnglishHotkey", "AutoHotkey" };
            for (int i = 0; i < selectors.Length; i++) {
                hotkeyTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                hotkeyTable.Controls.Add(new Label { Text = labels[i], AutoSize = true, Anchor = AnchorStyles.Left }, 0, i);
                var selector = new ComboBox { Name = names[i], AccessibleName = labels[i] + " hotkey", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                foreach (int key in Hotkeys.Choices) selector.Items.Add(Hotkeys.Name(key));
                selector.SelectedIndex = Array.IndexOf(Hotkeys.Choices, selectedKeys[i]); selectors[i] = selector;
                hotkeyTable.Controls.Add(selector, 1, i);
            }
            table.Controls.Add(hotkeyTable);
            var reset = Theme.Button("Restore default keys"); table.Controls.Add(reset);
            reset.Click += delegate { selectors[0].SelectedIndex = 0; selectors[1].SelectedIndex = 1; selectors[2].SelectedIndex = 6; };
            var keyStatus = new Label { AutoSize = true, MaximumSize = new Size(570, 0), ForeColor = Theme.Muted }; table.Controls.Add(keyStatus);
            table.Controls.Add(new Label { Text = "Microphone", AutoSize = true });
            var microphone = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 570 };
            microphone.Items.AddRange(AudioRecorder.Devices());
            microphone.SelectedIndex = Math.Min(Math.Max(0, settings.Microphone + 1), microphone.Items.Count - 1); table.Controls.Add(microphone);
            table.Controls.Add(new Label { Text = "CPU threads per speech model (1–8)", AutoSize = true });
            var threads = new NumericUpDown { Minimum = 1, Maximum = 8, Value = settings.CpuThreads, Width = 80 }; table.Controls.Add(threads);
            table.Controls.Add(new Label { Text = "Microphone button preview language", AutoSize = true });
            var preview = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            preview.Items.AddRange(new object[] { "Automatic Thai + English", "Thai", "English" });
            preview.SelectedIndex = settings.PreviewMode == "th" ? 1 : settings.PreviewMode == "en" ? 2 : 0; table.Controls.Add(preview);
            var insert = new CheckBox { Text = "Insert at the cursor after shortcut recording", Checked = settings.AutoInsert, AutoSize = true };
            var copy = new CheckBox { Text = "Also copy completed text to the clipboard", Checked = settings.AutoCopy, AutoSize = true };
            table.Controls.Add(insert); table.Controls.Add(copy);
            table.Controls.Add(new Label { Text = "All models stay loaded while paused or in the tray.\nPause the app to use your selected keys normally.\nAutomatic detection works best with a short pause when switching languages.", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 12, 0, 12) });
            var save = Theme.Button("Save settings");
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 66, Padding = new Padding(28, 8, 28, 8), BackColor = Theme.Paper };
            buttons.Controls.Add(save); Controls.Add(buttons); table.BringToFront(); AcceptButton = save;
            Action validate = delegate {
                bool valid = Hotkeys.Valid(Hotkeys.Choices[selectors[0].SelectedIndex], Hotkeys.Choices[selectors[1].SelectedIndex], Hotkeys.Choices[selectors[2].SelectedIndex]);
                save.Enabled = valid; keyStatus.ForeColor = valid ? Theme.Muted : Theme.Accent;
                keyStatus.Text = valid ? "Selected keys are reserved while dictation is on." : "Each mode needs a different key. Change the duplicate before saving.";
            };
            foreach (var selector in selectors) selector.SelectedIndexChanged += delegate { validate(); };
            validate();
            save.Click += delegate {
                try {
                    int thai = Hotkeys.Choices[selectors[0].SelectedIndex], english = Hotkeys.Choices[selectors[1].SelectedIndex], automatic = Hotkeys.Choices[selectors[2].SelectedIndex];
                    Hotkeys.Validate(thai, english, automatic);
                    settings.ThaiHotkey = thai; settings.EnglishHotkey = english; settings.AutoHotkey = automatic;
                    settings.Microphone = microphone.SelectedIndex - 1; settings.CpuThreads = (int)threads.Value;
                    settings.PreviewMode = preview.SelectedIndex == 1 ? "th" : preview.SelectedIndex == 2 ? "en" : "auto";
                    settings.AutoInsert = insert.Checked; settings.AutoCopy = copy.Checked;
                    settings.Save(); Saved = true; Close();
                } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Check settings"); }
            };
        }
    }
}
