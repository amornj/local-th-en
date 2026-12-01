using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Windows.Forms;

namespace LocalThEn {
    public enum DictationMode { Thai, English, Auto }
    internal static class Hotkeys {
        internal static readonly int[] Choices = new[] { 0xA5, 0xA3, 0xA1, 0xA4, 0xA2, 0xA0, 0x14 }
            .Concat(Enumerable.Range(0x70, 24)).Concat(new[] { 0x13, 0x91, 0x2D }).ToArray();
        internal static string Name(int key) {
            switch (key) {
                case 0xA5: return "Right Alt"; case 0xA3: return "Right Ctrl"; case 0xA1: return "Right Shift";
                case 0xA4: return "Left Alt"; case 0xA2: return "Left Ctrl"; case 0xA0: return "Left Shift";
                case 0x14: return "Caps Lock"; case 0x91: return "Scroll Lock";
                default: return ((Keys)key).ToString();
            }
        }
        internal static bool Valid(int thai, int english, int automatic) {
            return Choices.Contains(thai) && Choices.Contains(english) && Choices.Contains(automatic) &&
                thai != english && thai != automatic && english != automatic;
        }
        internal static void Validate(int thai, int english, int automatic) {
            if (!Valid(thai, english, automatic)) throw new InvalidOperationException("Choose a different supported key for Thai, English and automatic mode.");
        }
    }
    internal sealed class DictationKeys {
        private readonly Dictionary<int, DictationMode> pressed = new Dictionary<int, DictationMode>();
        private Dictionary<int, DictationMode> bindings;
        private int owner;
        internal event Action<DictationMode, bool> Changed;
        internal DictationKeys() { Configure(0xA5, 0xA3, 0x14); }
        internal void Configure(int thai, int english, int automatic) {
            Hotkeys.Validate(thai, english, automatic);
            bindings = new Dictionary<int, DictationMode> { { thai, DictationMode.Thai }, { english, DictationMode.English }, { automatic, DictationMode.Auto } };
        }
        internal bool Handle(int key, bool down, bool enabled) {
            DictationMode mode;
            if (down) {
                if (pressed.ContainsKey(key)) return true;
                if (!enabled || !bindings.TryGetValue(key, out mode)) return false;
                pressed.Add(key, mode);
                if (owner == 0) { owner = key; if (Changed != null) Changed(mode, true); }
                return true;
            }
            if (!pressed.TryGetValue(key, out mode)) return false;
            pressed.Remove(key);
            if (owner == key) { owner = 0; if (Changed != null) Changed(mode, false); }
            return true;
        }
    }
    public sealed class KeyboardMonitor : IDisposable {
        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] private struct KeyData { public uint key, scan, flags, time; public UIntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int type, HookProc callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string module);
        private IntPtr hook;
        private readonly HookProc callback;
        private readonly DictationKeys keys = new DictationKeys();
        public bool Enabled { get; set; }
        public event Action<DictationMode, bool> Changed;
        public KeyboardMonitor() {
            callback = OnKey;
            keys.Changed += delegate(DictationMode mode, bool down) { if (Changed != null) Changed(mode, down); };
        }
        public void Configure(Settings settings) { keys.Configure(settings.ThaiHotkey, settings.EnglishHotkey, settings.AutoHotkey); }
        public void Start() {
            if (hook != IntPtr.Zero) return;
            using (Process process = Process.GetCurrentProcess())
            using (ProcessModule module = process.MainModule) hook = SetWindowsHookEx(13, callback, GetModuleHandle(module.ModuleName), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not register the dictation keys.");
        }
        private IntPtr OnKey(int code, IntPtr message, IntPtr pointer) {
            if (code >= 0) {
                KeyData data = (KeyData)Marshal.PtrToStructure(pointer, typeof(KeyData));
                if ((data.flags & 0x10) == 0) {
                    long msg = message.ToInt64();
                    if ((msg == 0x100 || msg == 0x104 || msg == 0x101 || msg == 0x105) &&
                        keys.Handle((int)data.key, msg == 0x100 || msg == 0x104, Enabled)) return new IntPtr(1);
                }
            }
            return CallNextHookEx(hook, code, message, pointer);
        }
        public void Dispose() { Enabled = false; if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
    }
}
