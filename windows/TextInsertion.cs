using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace LocalThEn {
    public static class Native {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [StructLayout(LayoutKind.Sequential)] private struct GuiThreadInfo {
            public uint size, flags;
            public IntPtr active, focus, capture, menuOwner, moveSize, caret;
            public int left, top, right, bottom;
        }
        public static IntPtr FocusedControl(IntPtr window) {
            uint process;
            uint thread = GetWindowThreadProcessId(window, out process);
            var info = new GuiThreadInfo { size = (uint)Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return thread != 0 && GetGUIThreadInfo(thread, ref info) ? info.focus : IntPtr.Zero;
        }
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [StructLayout(LayoutKind.Sequential)] public struct KeyboardInput {
            public ushort key, scan; public uint flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MouseInput {
            public int x, y; public uint data, flags, time; public UIntPtr extra;
        }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion {
            [FieldOffset(0)] public KeyboardInput keyboard;
            [FieldOffset(0)] public MouseInput mouse;
        }
        [StructLayout(LayoutKind.Sequential)] public struct Input { public uint type; public InputUnion data; }
        public static bool IsOwnWindow(IntPtr window) {
            uint id; GetWindowThreadProcessId(window, out id); return id == Process.GetCurrentProcess().Id;
        }
        public static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
        public static bool ModifiersDown() { return Down(0x10) || Down(0x11) || Down(0x12) || Down(0x5B) || Down(0x5C); }
        public static Input[] UnicodeEvents(string text) {
            if (text.Any(c => Char.IsControl(c))) throw new InvalidOperationException("Automatic typing accepts a single line only. Copy this formatted text manually.");
            return text.SelectMany(c => new[] {
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { scan = c, flags = 4 } } },
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { scan = c, flags = 6 } } }
            }).ToArray();
        }
        public static void SendUnicode(string text) {
            Input[] inputs = UnicodeEvents(text);
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            if (sent != inputs.Length) throw new InvalidOperationException("Windows blocked some typing events. Check the destination; automatic retry is disabled to avoid duplicate text.");
        }
        public static Input[] PasteEvents() {
            return new[] {
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { key = 0xA2 } } },
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { key = 0x56 } } },
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { key = 0x56, flags = 2 } } },
                new Input { type = 1, data = new InputUnion { keyboard = new KeyboardInput { key = 0xA2, flags = 2 } } }
            };
        }
        public static void SendPaste() {
            Input[] inputs = PasteEvents();
            if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) != inputs.Length)
                throw new InvalidOperationException("Windows blocked the paste shortcut. Use Ctrl+V in the destination. Automatic retry is disabled.");
        }
    }

    public sealed class TextDestination {
        public IntPtr Window;
        public bool PasteCompatibilityMode;
        public IntPtr FocusedControl;
        public AutomationElement Element;
        public int[] RuntimeId;
        public string Before;
        public string Selection;
        public TextPatternRange Caret;
    }
    public static class TextInsertion {
        // Keep UIA objects and their ranges on one long-lived MTA thread. Calling
        // providers from the WinForms STA can stall or re-enter the app's UI.
        private static readonly BlockingCollection<Action> work = new BlockingCollection<Action>();
        static TextInsertion() {
            var thread = new Thread(delegate() { foreach (Action action in work.GetConsumingEnumerable()) action(); });
            thread.IsBackground = true; thread.Name = "Text destination automation";
            thread.SetApartmentState(ApartmentState.MTA); thread.Start();
        }
        internal static async Task<T> Run<T>(Func<CancellationToken, T> action) {
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancel = new CancellationTokenSource();
            work.Add(delegate {
                try { cancel.Token.ThrowIfCancellationRequested(); completion.TrySetResult(action(cancel.Token)); }
                catch (Exception ex) { completion.TrySetException(ex); }
            });
            if (await Task.WhenAny(completion.Task, Task.Delay(3000)).ConfigureAwait(false) != completion.Task) {
                cancel.Cancel();
                throw new InvalidOperationException("Windows did not respond while checking the text field. Your text is ready to paste with Ctrl+V.");
            }
            return await completion.Task.ConfigureAwait(false);
        }
        public static Task<TextDestination> CaptureAsync(bool pasteCompatibilityMode = false) {
            IntPtr window = Native.GetForegroundWindow();
            if (pasteCompatibilityMode) {
                // Do not queue behind an unavailable accessibility provider.
                if (window == IntPtr.Zero || Native.IsOwnWindow(window)) return Task.FromResult<TextDestination>(null);
                IntPtr control = Native.FocusedControl(window);
                if (control == IntPtr.Zero) return Task.FromException<TextDestination>(new InvalidOperationException("Click the destination text box before recording."));
                return Task.FromResult(new TextDestination { Window = window, FocusedControl = control, PasteCompatibilityMode = true });
            }
            return Run(token => {
                if (Native.GetForegroundWindow() != window) throw new InvalidOperationException("The destination changed before recording started.");
                return Capture();
            });
        }
        public static async Task<bool> StillFocusedAsync(TextDestination destination) {
            if (destination != null && destination.PasteCompatibilityMode) return StillFocused(destination);
            try { return await Run(token => StillFocused(destination)).ConfigureAwait(false); }
            catch (Exception) { return false; }
        }
        internal static TextDestination CaptureForRecording(Func<TextDestination> capture, out string warning) {
            warning = "";
            try { return capture(); }
            catch (Exception) {
                // An unsupported destination disables insertion, not hold-to-speak recording.
                warning = "Recording continues. If text does not appear in your app, paste it with Ctrl+V.";
                return null;
            }
        }
        private static TextPatternRange Selection(AutomationElement element) {
            object pattern;
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return null;
            TextPatternRange[] ranges = ((TextPattern)pattern).GetSelection();
            return ranges.Length == 1 ? ranges[0] : null;
        }
        private static string Value(AutomationElement element) {
            object pattern;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return ((ValuePattern)pattern).Current.Value;
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern)) return ((TextPattern)pattern).DocumentRange.GetText(-1);
            return null;
        }
        internal static bool SupportsInsertion(ControlType type, bool hasValue, bool valueReadOnly, bool hasText, object textReadOnly) {
            if (hasValue) return !valueReadOnly;
            // Multiline edit controls can expose TextPattern without ValuePattern.
            // Requiring Document here incorrectly excludes browser/Electron editors.
            return hasText && (type == ControlType.Edit || type == ControlType.Document) &&
                textReadOnly is bool && !(bool)textReadOnly;
        }
        public static TextDestination Capture() {
            IntPtr window = Native.GetForegroundWindow();
            if (window == IntPtr.Zero || Native.IsOwnWindow(window)) return null;
            var element = AutomationElement.FocusedElement;
            if (element == null || element.Current.IsPassword || !element.Current.IsEnabled || !element.Current.HasKeyboardFocus)
                throw new InvalidOperationException("Click an editable text field before holding the dictation key.");
            object valueObject, textObject;
            bool hasValue = element.TryGetCurrentPattern(ValuePattern.Pattern, out valueObject);
            bool hasText = element.TryGetCurrentPattern(TextPattern.Pattern, out textObject);
            bool valueReadOnly = hasValue && ((ValuePattern)valueObject).Current.IsReadOnly;
            object textReadOnly = !hasValue && hasText ? ((TextPattern)textObject).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute) : null;
            if (!SupportsInsertion(element.Current.ControlType, hasValue, valueReadOnly, hasText, textReadOnly))
                throw new InvalidOperationException("This focused control does not expose writable text. Click inside the message's text area before holding your dictation key.");
            TextPatternRange selection = Selection(element);
            return new TextDestination { Window = window, Element = element, RuntimeId = element.GetRuntimeId(),
                Before = Value(element), Selection = selection == null ? null : selection.GetText(-1), Caret = selection == null ? null : selection.Clone() };
        }
        public static bool StillFocused(TextDestination destination) {
            if (destination == null || Native.GetForegroundWindow() != destination.Window) return false;
            if (destination.PasteCompatibilityMode)
                return destination.FocusedControl != IntPtr.Zero && Native.FocusedControl(destination.Window) == destination.FocusedControl;
            try {
                AutomationElement current = AutomationElement.FocusedElement;
                if (current == null || current.Current.IsPassword || !current.GetRuntimeId().SequenceEqual(destination.RuntimeId)) return false;
                if (destination.Before != null && Value(current) != destination.Before) return false;
                if (destination.Caret == null) return true;
                TextPatternRange selection = Selection(current);
                return selection != null && selection.CompareEndpoints(TextPatternRangeEndpoint.Start, destination.Caret, TextPatternRangeEndpoint.Start) == 0 &&
                    selection.CompareEndpoints(TextPatternRangeEndpoint.End, destination.Caret, TextPatternRangeEndpoint.End) == 0;
            } catch (Exception) { return false; }
        }
        public static async Task<bool> Insert(string text, TextDestination destination, bool useCopiedText = false) {
            for (int i = 0; Native.ModifiersDown() && i < 30; i++) await Task.Delay(30);
            if (Native.ModifiersDown()) throw new InvalidOperationException("Release modifier keys and keep the cursor in place. Your text is ready here.");
            if (destination != null && destination.PasteCompatibilityMode) {
                // The clipboard is prepared on the STA by the caller. Never fall
                // back to typing or retry after an unconfirmed paste.
                if (!useCopiedText || !Clipboard.ContainsText() || Clipboard.GetText() != text)
                    throw new InvalidOperationException("The clipboard changed before pasting. Use Copy text to copy this result again.");
                uint sequence = Native.GetClipboardSequenceNumber();
                if (!StillFocused(destination)) throw new InvalidOperationException("The destination changed. Your text is ready to paste manually with Ctrl+V.");
                if (Native.ModifiersDown() || Native.GetClipboardSequenceNumber() != sequence)
                    throw new InvalidOperationException("The keyboard or clipboard changed before pasting. Use Ctrl+V manually.");
                Native.SendPaste();
                return false; // No accessibility readback is required in this mode.
            }
            uint clipboardSequence = 0;
            if (useCopiedText) {
                if (!Clipboard.ContainsText() || Clipboard.GetText() != text) throw new InvalidOperationException("The clipboard changed before insertion. Use Copy text to copy this result again.");
                clipboardSequence = Native.GetClipboardSequenceNumber();
            }
            string expected = await Run(token => {
                if (!StillFocused(destination)) throw new InvalidOperationException("The app, text field or cursor changed. Your text is ready here; nothing was inserted.");
                string readback = ExpectedText(text, destination);
                // A timed-out/queued request must never type later. Recheck focus,
                // modifiers and clipboard immediately before this single attempt.
                token.ThrowIfCancellationRequested();
                if (Native.GetForegroundWindow() != destination.Window || Native.ModifiersDown()) throw new InvalidOperationException("The destination or modifier keys changed before insertion.");
                if (useCopiedText && Native.GetClipboardSequenceNumber() != clipboardSequence) throw new InvalidOperationException("The clipboard changed before insertion. Use Copy text to copy this result again.");
                if (useCopiedText) Native.SendPaste(); else Native.SendUnicode(text);
                return readback;
            });
            await Task.Delay(180);
            if (expected == null) return false;
            try { return await Run(token => Value(destination.Element) == expected); } catch (Exception) { return false; }
        }
        private static string ExpectedText(string text, TextDestination destination) {
            // Readback is optional. Some editors expose text/cursor ranges with
            // different newline conventions; that must not block a valid paste.
            try {
            object patternObject;
            if (destination.Caret == null || destination.Before == null || destination.Selection == null ||
                !destination.Element.TryGetCurrentPattern(TextPattern.Pattern, out patternObject)) return null;
            TextPatternRange prefix = ((TextPattern)patternObject).DocumentRange.Clone();
            prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End, destination.Caret, TextPatternRangeEndpoint.Start);
            int offset = prefix.GetText(-1).Length;
            string before = destination.Before;
            if (before == null || offset > before.Length || offset + destination.Selection.Length > before.Length)
                return null;
            return before.Substring(0, offset) + text + before.Substring(offset + destination.Selection.Length);
            } catch (Exception) { return null; }
        }
    }
}

