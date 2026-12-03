using System;
using System.Threading;
using System.Windows.Forms;

namespace LocalThEn {
    internal static class Program {
        [STAThread]
        private static void Main() {
            bool first;
            using (var mutex = new Mutex(true, @"Local\LocalThEnAdvance", out first)) {
                if (!first) { MessageBox.Show("Local TH-EN Advance is already running. Open it from the system tray.", AppVersion.Title); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                try { Application.Run(new MainForm(Settings.Load())); }
                catch (Exception) { MessageBox.Show("Local TH-EN could not start. Check the Windows build and local model paths.", "Local TH-EN"); }
            }
        }
    }
}
