using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace LocalThEn {
    internal static class WindowsTests {
        private static int passed;
        private static void Check(bool value, string message) {
            if (!value) throw new Exception(message);
            Console.WriteLine("PASS: " + message); passed++;
        }
        private static int Main() {
            string fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "paths-" + Guid.NewGuid().ToString("N"));
            try {
                var settings = new Settings();
                Check(settings.PreviewMode == "th", "preview defaults to explicit Thai");
                Check(Enum.GetValues(typeof(DictationMode)).Length == 2, "only Thai and English dictation modes exist");
                var keys = new DictationKeys();
                var changes = new System.Collections.Generic.List<string>();
                keys.Changed += (mode, down) => changes.Add(mode + ":" + down);
                Check(!keys.Handle(0x14, true, true) && !keys.Handle(0x14, false, true), "Caps Lock is not reserved by default");
                Check(keys.Handle(0xA5, true, true), "Thai key down is suppressed");
                keys.Handle(0xA5, true, true); keys.Handle(0xA3, true, true); keys.Handle(0xA3, false, true);
                Check(changes.SequenceEqual(new[] { "Thai:True" }), "repeat and overlapping shortcut do not restart or stop recording");
                Check(keys.Handle(0xA5, false, false), "owner release is suppressed even after pause");
                Check(changes.SequenceEqual(new[] { "Thai:True", "Thai:False" }), "owner release ends exactly one recording");
                Check(!keys.Handle(0xA5, true, false) && !keys.Handle(0xA5, false, false), "paused shortcut works normally");
                Check(!keys.Handle(0xA2, true, true) && !keys.Handle(0xA4, true, true), "left Ctrl and Alt remain available");
                keys.Handle(0xA5, true, true); keys.Handle(0xA5, false, true);
                keys.Handle(0xA3, true, true); keys.Handle(0xA3, false, true);
                Check(changes.Skip(2).SequenceEqual(new[] { "Thai:True", "Thai:False", "English:True", "English:False" }), "Right Alt selects Thai and Right Ctrl selects English");
                Check(settings.ThaiHotkey == 0xA5 && settings.EnglishHotkey == 0xA3, "two language hotkeys have the requested defaults");
                keys.Configure(0x77, 0x78); changes.Clear();
                Check(!keys.Handle(0xA5, true, true) && !keys.Handle(0xA5, false, true) && !keys.Handle(0x14, true, true), "old default keys are released after remapping");
                foreach (int key in new[] { 0x77, 0x78 }) { keys.Handle(key, true, true); keys.Handle(key, false, true); }
                Check(changes.SequenceEqual(new[] { "Thai:True", "Thai:False", "English:True", "English:False" }), "custom F8/F9 keys route to their assigned language modes");
                changes.Clear(); keys.Handle(0x77, true, true); keys.Configure(0x7A, 0x7B); keys.Handle(0x77, false, false);
                Check(changes.SequenceEqual(new[] { "Thai:True", "Thai:False" }), "remapping preserves ownership and suppresses release of an already held key");
                bool duplicateRejected = false;
                try { keys.Configure(0x77, 0x77); } catch (InvalidOperationException) { duplicateRejected = true; }
                Check(duplicateRejected && !Hotkeys.Valid(0x41, 0x78), "duplicate and unsupported language hotkeys are rejected");
                var preferencesJson = new System.Web.Script.Serialization.JavaScriptSerializer();
                var customSettings = new Settings { ThaiHotkey = 0x77, EnglishHotkey = 0x78 };
                var roundtrip = preferencesJson.Deserialize<Settings>(preferencesJson.Serialize(customSettings)); roundtrip.Normalize();
                Check(roundtrip.ThaiHotkey == 0x77 && roundtrip.EnglishHotkey == 0x78, "both custom keys survive preference serialization");
                var legacy = preferencesJson.Deserialize<Settings>("{\"CpuThreads\":8,\"AutoHotkey\":121,\"PreviewMode\":\"auto\",\"ThaiHotkey\":119,\"EnglishHotkey\":120}"); legacy.Normalize();
                Check(legacy.ThaiHotkey == 0x77 && legacy.EnglishHotkey == 0x78 && legacy.PreviewMode == "th" && Settings.CpuThreads == 2, "old automatic mode and thread preferences are ignored while Thai/English keys survive");
                var saved = preferencesJson.Serialize(legacy);
                Check(!saved.Contains("CpuThreads") && !saved.Contains("AutoHotkey"), "removed automatic and CPU preferences are not saved again");
                roundtrip.EnglishHotkey = roundtrip.ThaiHotkey; roundtrip.Normalize();
                Check(roundtrip.ThaiHotkey == 0xA5 && roundtrip.EnglishHotkey == 0xA3, "corrupt stored shortcuts recover to valid defaults");
                Check(Settings.CleanupApiBase == "http://127.0.0.1:18394/v1", "Qwen uses a separate local port from Local Wispr");
                var routed = new SpeechResult { segments = new[] {
                    new SpeechSegment { language = "th", text = "สวัสดีครับ" },
                    new SpeechSegment { language = "en", text = "hello hello world" },
                    new SpeechSegment { language = "th", text = "ขอบคุณครับ" }
                }};
                int cleanCalls = 0;
                string cleaned = routed.Clean(value => { cleanCalls++; return System.Threading.Tasks.Task.FromResult("Hello world."); }).GetAwaiter().GetResult();
                Check(cleanCalls == 1 && cleaned == "สวัสดีครับ Hello world. ขอบคุณครับ", "mixed cleanup preserves Thai and edits only English in speech order");
                bool cleanupFailed = false;
                try { routed.Clean(value => { throw new InvalidOperationException("fixture failure"); }).GetAwaiter().GetResult(); }
                catch (InvalidOperationException) { cleanupFailed = true; }
                Check(cleanupFailed, "failed English cleanup never returns a partially cleaned result");
                var json = new System.Web.Script.Serialization.JavaScriptSerializer();
                var completion = json.Deserialize<System.Collections.Generic.Dictionary<string, object>>("{\"choices\":[{\"finish_reason\":\"stop\",\"text\":\"\\\"Hello world.\\\"\"}]}");
                Check(LocalModel.ParseCompletion(completion) == "Hello world.", "Qwen wrapper quotes are removed before insertion");
                bool truncated = false;
                try { LocalModel.ParseCompletion(json.Deserialize<System.Collections.Generic.Dictionary<string, object>>("{\"choices\":[{\"finish_reason\":\"length\",\"text\":\"unfinished\"}]}")); }
                catch (InvalidOperationException) { truncated = true; }
                Check(truncated, "truncated Qwen output is rejected");
                Check(Settings.DataDirectory.EndsWith("\\LocalThEn"), "Thai preferences use an independent directory");
                Check(Settings.CpuThreads == 2, "CPU threads are fixed at two");

                string insertionWarning;
                var writableTarget = new TextDestination();
                Check(TextInsertion.CaptureForRecording(() => writableTarget, out insertionWarning) == writableTarget && insertionWarning == "", "writable destinations retain automatic insertion without a warning");
                Check(TextInsertion.CaptureForRecording(() => null, out insertionWarning) == null && insertionWarning == "", "recording in the app needs no insertion destination");
                foreach (Exception unavailable in new Exception[] {
                    new InvalidOperationException("Unsupported, password or read-only field"),
                    new System.Windows.Automation.ElementNotAvailableException(),
                    new COMException("The editor's automation provider is unavailable")
                }) {
                    Check(TextInsertion.CaptureForRecording(() => { throw unavailable; }, out insertionWarning) == null && insertionWarning.Contains("Recording continues"), "destination failure allows recording and prevents automatic insertion: " + unavailable.GetType().Name);
                }

                string text = "สวัสดีครับ hello 🩺"; var events = Native.UnicodeEvents(text);
                Check(events.Length == text.Length * 2 && new string(events.Where((e, i) => i % 2 == 0).Select(e => (char)e.data.keyboard.scan).ToArray()) == text, "Thai and surrogate pairs survive Unicode typing");
                Check(events.All(e => e.type == 1 && e.data.keyboard.key == 0 && (e.data.keyboard.flags == 4 || e.data.keyboard.flags == 6)), "typing emits only Unicode down/up events");
                Check(Marshal.SizeOf(typeof(Native.Input)) == (IntPtr.Size == 8 ? 40 : 28), "SendInput structure matches the native ABI");
                foreach (string invalid in new[] { "a\nb", "a\rb", "a\tb", "a\0b" }) {
                    bool rejected = false; try { Native.UnicodeEvents(invalid); } catch (InvalidOperationException) { rejected = true; }
                    Check(rejected, "control characters cannot trigger automatic typing actions");
                }
                Check(SpeechWorker.Quote(@"C:\model files\") == "\"C:\\model files\\\\\"", "Windows argument quoting preserves a trailing backslash");
                Check(SpeechWorker.Quote("a\"b") == "\"a\\\"b\"", "Windows argument quoting escapes embedded quotes");
                string application = Path.Combine(fixture, "dist", "Local TH-EN"), model = Path.Combine(fixture, "models", "typhoon-nemotron-int8");
                Directory.CreateDirectory(application); Directory.CreateDirectory(model);
                Check(!RuntimePaths.IsSpeechModel(model), "incomplete model directories are rejected");
                foreach (string name in RuntimePaths.SpeechFiles) File.WriteAllText(Path.Combine(model, name), "fixture");
                Check(RuntimePaths.FindSpeechModel(application) == model, "developer builds find all four Typhoon model files");
                string python = Path.Combine(application, "runtime", "python", "python.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(python)); File.WriteAllText(python, "fixture");
                Check(RuntimePaths.FindPython(application) == python, "bundled Python takes precedence over external installations");
                Console.WriteLine(passed + " native checks passed."); return 0;
            } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally {
                // This exact, randomly named fixture is inside this project's test output.
                if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
            }
        }
    }
}
