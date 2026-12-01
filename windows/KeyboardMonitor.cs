using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LocalThEn {
    public enum DictationMode { Thai, English, Auto }
    internal sealed class DictationKeys {
        private readonly HashSet<int> pressed = new HashSet<int>();
        private int owner;
        internal event Action<DictationMode, bool> Changed;
        internal static bool IsShortcut(int key) { return key == 0xA5 || key == 0xA3 || key == 0x14; }
        internal static DictationMode Mode(int key) { return key == 0xA5 ? DictationMode.Thai : key == 0xA3 ? DictationMode.English : DictationMode.Auto; }
        internal bool Handle(int key, bool down, bool enabled) {
            if (!IsShortcut(key)) return false;
            if (down) {
                if (pressed.Contains(key)) return true;
                if (!enabled) return false;
                pressed.Add(key);
                if (owner == 0) { owner = key; if (Changed != null) Changed(Mode(key), true); }
                return true;
            }
            if (!pressed.Remove(key)) return false;
            if (owner == key) { owner = 0; if (Changed != null) Changed(Mode(key), false); }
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
