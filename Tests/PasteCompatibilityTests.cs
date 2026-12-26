using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LocalThEn {
    // Exercise real SendInput/clipboard insertion against a separate process.
    internal static class PasteCompatibilityTests {
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        private static void Check(bool condition, string message) {
            if (!condition) throw new Exception(message);
            Console.WriteLine("PASS: " + message);
        }
        private static T Await<T>(Task<T> task) {
            var clock = Stopwatch.StartNew();
            while (!task.IsCompleted) {
                if (clock.ElapsedMilliseconds > 5000) throw new TimeoutException("Paste test timed out.");
                Application.DoEvents(); Thread.Sleep(10);
            }
            return task.GetAwaiter().GetResult();
        }
        // A custom native focus target with no writable UIA text pattern.
        private sealed class PasteBox : Control {
            protected override void WndProc(ref Message message) {
                if (message.Msg == 0x0100 && (int)message.WParam == 0x56 && (ModifierKeys & Keys.Control) != 0) {
                    Text += Clipboard.GetText(); Console.WriteLine(Text); Console.Out.Flush(); return;
                }
                base.WndProc(ref message);
            }
        }
        private sealed class TargetForm : Form {
            public Control Other;
            protected override void WndProc(ref Message message) {
                if (message.Msg == 0x8001) { message.Result = Other.Focus() ? new IntPtr(1) : IntPtr.Zero; return; }
                base.WndProc(ref message);
            }
        }
        [STAThread]
        private static int Main(string[] args) {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length > 0 && args[0] == "--target") {
                using (var form = new TargetForm { Text = "Local TH-EN paste verification", Width = 500, Height = 180 }) {
                    var edit = new PasteBox { Dock = DockStyle.Fill, TabStop = true };
                    var other = new Button { Text = "Other control", Dock = DockStyle.Bottom };
                    form.Other = other;
                    form.Controls.Add(edit); form.Controls.Add(other);
                    form.Shown += delegate { form.Activate(); edit.Focus(); Console.WriteLine(form.Handle.ToInt64() + "," + edit.Handle.ToInt64() + "," + other.Handle.ToInt64()); Console.Out.Flush(); };
                    Application.Run(form);
                }
                return 0;
            }
            Process target = null;
            IDataObject previous = null;
            bool capturedClipboard = false;
            uint lastClipboard = Native.GetClipboardSequenceNumber();
            try {
                previous = Clipboard.GetDataObject(); capturedClipboard = true;
                target = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--target") { UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true });
                string[] handles = Await(target.StandardOutput.ReadLineAsync()).Split(',');
                IntPtr window = new IntPtr(Int64.Parse(handles[0]));
                IntPtr control = new IntPtr(Int64.Parse(handles[1]));
                IntPtr other = new IntPtr(Int64.Parse(handles[2]));
                SetForegroundWindow(window); Thread.Sleep(100);
                Check(Native.GetForegroundWindow() == window && Native.FocusedControl(window) == control, "native window and focused control captured");
                bool unsupported = false;
                try { Await(TextInsertion.CaptureAsync()); } catch (InvalidOperationException) { unsupported = true; }
                Check(unsupported, "fixture reproduces an editor without writable accessibility patterns");
                // Simulate a stuck accessibility provider. Compatibility must not
                // wait for the shared automation thread at capture/check/insert.
                using (var release = new ManualResetEventSlim(false)) {
                    var blocked = TextInsertion.Run(token => { release.Wait(); return true; });
                    try {
                        var capture = TextInsertion.CaptureAsync(true);
                        Check(capture.IsCompleted, "compatibility capture bypasses blocked accessibility worker");
                        TextDestination destination = Await(capture);
                        Check(Await(TextInsertion.StillFocusedAsync(destination)), "compatibility focus check bypasses blocked accessibility worker");
                        const string sample = "Thai \u0e44\u0e17\u0e22 English 85 ";
                        Clipboard.SetText(sample); lastClipboard = Native.GetClipboardSequenceNumber();
                        Check(!Await(TextInsertion.Insert(sample, destination, true)), "compatibility sends without requiring accessibility readback");
                        string received = Await(target.StandardOutput.ReadLineAsync());
                        Check(received == sample, "real Ctrl+V inserts exact Thai/English clipboard text once; received: " + received);
                        Clipboard.SetText("changed"); lastClipboard = Native.GetClipboardSequenceNumber();
                        bool refused = false;
                        try { Await(TextInsertion.Insert(sample, destination, true)); } catch (InvalidOperationException) { refused = true; }
                        Check(refused, "changed clipboard is rejected before sending a shortcut");
                        Check(SendMessage(window, 0x8001, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero && Native.FocusedControl(window) == other, "fixture moves focus to another native control");
                        Check(!Await(TextInsertion.StillFocusedAsync(destination)), "moving to another native control cancels insertion");
                        Clipboard.SetText(sample); lastClipboard = Native.GetClipboardSequenceNumber();
                        refused = false;
                        try { Await(TextInsertion.Insert(sample, destination, true)); } catch (InvalidOperationException) { refused = true; }
                        Check(refused, "changed destination is rejected before pasting");
                    } finally { release.Set(); Await(blocked); }
                }
                Console.WriteLine("All compatibility paste integration checks passed."); return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally {
                if (target != null) { if (!target.HasExited) { target.CloseMainWindow(); if (!target.WaitForExit(2000)) target.Kill(); } target.Dispose(); }
                if (capturedClipboard && Native.GetClipboardSequenceNumber() == lastClipboard) {
                    if (previous == null) Clipboard.Clear(); else Clipboard.SetDataObject(previous, true);
                }
            }
        }
    }
}
