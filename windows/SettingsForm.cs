using System;
using System.Drawing;
using System.Windows.Forms;

namespace LocalThEn {
    public sealed class SettingsForm : Form {
        public bool Saved { get; private set; }
        public SettingsForm(Settings settings) {
            Text = "Local TH-EN · Settings"; ClientSize = new Size(660, 560);
            BackColor = Theme.Paper; Font = new Font("Segoe UI", 10); AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            var table = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(28), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            Controls.Add(table);
            table.Controls.Add(new Label { Text = "Thai and English, always ready", AutoSize = true, Font = new Font("Segoe UI", 17, FontStyle.Bold) });
            table.Controls.Add(new Label { Text = "Hold Right Alt: Thai · Hold Right Ctrl: English\nHold Caps Lock: automatic Thai + English\nRelease the same key to finish and insert.", AutoSize = true, Margin = new Padding(0, 12, 0, 12) });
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
            table.Controls.Add(new Label { Text = "All models stay loaded while paused or in the tray.\nPause the app to use Caps Lock or AltGr normally.\nAutomatic detection works best with a short pause when switching languages.", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 12, 0, 12) });
            var save = Theme.Button("Save settings"); table.Controls.Add(save);
            save.Click += delegate {
                try {
                    settings.Microphone = microphone.SelectedIndex - 1; settings.CpuThreads = (int)threads.Value;
                    settings.PreviewMode = preview.SelectedIndex == 1 ? "th" : preview.SelectedIndex == 2 ? "en" : "auto";
                    settings.AutoInsert = insert.Checked; settings.AutoCopy = copy.Checked;
                    settings.Save(); Saved = true; Close();
                } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Check settings"); }
            };
        }
    }
}
