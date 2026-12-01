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
                Check(settings.PreviewMode == "auto", "preview defaults to automatic Thai + English");
                var keys = new DictationKeys();
                var changes = new System.Collections.Generic.List<string>();
                keys.Changed += (mode, down) => changes.Add(mode + ":" + down);
                Check(keys.Handle(0x14, true, true), "Caps Lock down is suppressed");
                keys.Handle(0x14, true, true); keys.Handle(0xA5, true, true); keys.Handle(0xA5, false, true);
                Check(changes.SequenceEqual(new[] { "Auto:True" }), "repeat and overlapping shortcut do not restart or stop recording");
                Check(keys.Handle(0x14, false, false), "Caps Lock release is suppressed even after pause");
                Check(changes.SequenceEqual(new[] { "Auto:True", "Auto:False" }), "owner release ends exactly one recording");
                Check(!keys.Handle(0x14, true, false) && !keys.Handle(0x14, false, false), "paused Caps Lock works normally");
                Check(!keys.Handle(0xA2, true, true) && !keys.Handle(0xA4, true, true), "left Ctrl and Alt remain available");
                keys.Handle(0xA5, true, true); keys.Handle(0xA5, false, true);
                keys.Handle(0xA3, true, true); keys.Handle(0xA3, false, true);
                Check(changes.Skip(2).SequenceEqual(new[] { "Thai:True", "Thai:False", "English:True", "English:False" }), "Right Alt selects Thai and Right Ctrl selects English");
                Check(settings.ThaiHotkey == 0xA5 && settings.EnglishHotkey == 0xA3 && settings.AutoHotkey == 0x14, "three language hotkeys have the requested defaults");
                keys.Configure(0x77, 0x78, 0x79); changes.Clear();
                Check(!keys.Handle(0xA5, true, true) && !keys.Handle(0xA5, false, true) && !keys.Handle(0x14, true, true), "old default keys are released after remapping");
                foreach (int key in new[] { 0x77, 0x78, 0x79 }) { keys.Handle(key, true, true); keys.Handle(key, false, true); }
                Check(changes.SequenceEqual(new[] { "Thai:True", "Thai:False", "English:True", "English:False", "Auto:True", "Auto:False" }), "custom F8/F9/F10 keys route to their assigned language modes");
                changes.Clear(); keys.Handle(0x77, true, true); keys.Configure(0x7A, 0x7B, 0x7C); keys.Handle(0x77, false, false);
                Check(changes.SequenceEqual(new[] { "Thai:True", "Thai:False" }), "remapping preserves ownership and suppresses release of an already held key");
                bool duplicateRejected = false;
                try { keys.Configure(0x77, 0x77, 0x79); } catch (InvalidOperationException) { duplicateRejected = true; }
                Check(duplicateRejected && !Hotkeys.Valid(0x41, 0x78, 0x79), "duplicate and unsupported language hotkeys are rejected");
                var preferencesJson = new System.Web.Script.Serialization.JavaScriptSerializer();
                var customSettings = new Settings { ThaiHotkey = 0x77, EnglishHotkey = 0x78, AutoHotkey = 0x79 };
                var roundtrip = preferencesJson.Deserialize<Settings>(preferencesJson.Serialize(customSettings)); roundtrip.Normalize();
                Check(roundtrip.ThaiHotkey == 0x77 && roundtrip.EnglishHotkey == 0x78 && roundtrip.AutoHotkey == 0x79, "all three custom keys survive preference serialization");
                var legacy = preferencesJson.Deserialize<Settings>("{\"CpuThreads\":4}"); legacy.Normalize();
                Check(legacy.ThaiHotkey == 0xA5 && legacy.EnglishHotkey == 0xA3 && legacy.AutoHotkey == 0x14, "existing preferences without hotkeys retain the defaults");
                roundtrip.EnglishHotkey = roundtrip.ThaiHotkey; roundtrip.Normalize();
                Check(roundtrip.ThaiHotkey == 0xA5 && roundtrip.EnglishHotkey == 0xA3 && roundtrip.AutoHotkey == 0x14, "corrupt stored shortcuts recover to a valid default mapping");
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
                Check(settings.CpuThreads == 2, "two CPU threads by default");
                settings.CpuThreads = 100; settings.Normalize(); Check(settings.CpuThreads == 8, "CPU thread count is bounded");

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
