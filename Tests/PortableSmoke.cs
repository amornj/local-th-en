using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LocalThEn {
    internal static class PortableSmoke {
        private static int Main(string[] args) {
            try { Run(args).GetAwaiter().GetResult(); return 0; }
            catch (Exception ex) { Console.Error.WriteLine("Verification failed: " + ex); return 1; }
        }
        private static async Task Run(string[] args) {
            var settings = new Settings(); settings.Discover();
            string root = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\') + "\\";
            foreach (string path in new[] { settings.PythonPath, settings.SpeechModelPath, settings.EnglishModelPath, settings.ServerPath, settings.ModelPath }) {
                if (String.IsNullOrWhiteSpace(path) || !Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("A dependency came from outside this portable folder.");
            }
            foreach (string directory in new[] { "runtime/python", "tools/llama" }) {
                foreach (string name in new[] { "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "msvcp140_1.dll", "vcomp140.dll" }) {
                    string path = Path.Combine(root, directory, name);
                    if (!File.Exists(path)) throw new Exception("Missing app-local Visual C++ runtime: " + path);
                }
            }
            using (var speech = new SpeechWorker(true))
            using (var cleanup = new LocalModel(settings)) {
                ModelWeights.Validate(settings.ModelPath);
                bool reuse = args.Contains("--reuse-chinda");
                await Task.WhenAll(speech.Load(settings), reuse ? cleanup.Check(System.Threading.CancellationToken.None) : cleanup.EnsureReady(System.Threading.CancellationToken.None));
                foreach (DictationMode mode in new[] { DictationMode.Thai, DictationMode.English }) {
                if (!speech.Ready || (await speech.Transcribe(new byte[32000], mode)).text != "") throw new Exception("CPU load/silence check failed.");
                speech.BeginCapture(mode);
                for (int i = 0; i < 10; i++) speech.AddAudio(new byte[3200]);
                if ((await speech.FinishCapture()).text != "") throw new Exception("Streaming silence check failed.");
                // A second session must start without carrying the first session's state.
                speech.BeginCapture(mode); speech.AddAudio(new byte[6400]);
                if ((await speech.FinishCapture()).text != "") throw new Exception("Second capture did not reset.");
                }
                string edited = await cleanup.Clean("um hello hello this is a test", System.Threading.CancellationToken.None);
                if (String.IsNullOrWhiteSpace(edited) || edited.Any(c => c >= '\u0e00' && c <= '\u0e7f') || edited.IndexOf("test", StringComparison.OrdinalIgnoreCase) < 0) throw new Exception("ChindaMT English cleanup returned unexpected text: " + edited);
                Console.WriteLine("PASS: resident ChindaMT cleanup: " + edited);
                var thai = new SpeechResult { text = "พรุ่งนี้ฉันมีประชุมตอนเก้าโมงเช้า", language = "th", segments = new[] {
                    new SpeechSegment { language = "th", text = "พรุ่งนี้ฉันมีประชุมตอนเก้าโมงเช้า" }
                }};
                string translated = await thai.Clean(s => cleanup.Clean(s, System.Threading.CancellationToken.None),
                    s => cleanup.TranslateThaiToEnglish(s, System.Threading.CancellationToken.None));
                if (String.IsNullOrWhiteSpace(translated) || translated.Any(c => c >= '\u0e00' && c <= '\u0e7f') ||
                    translated.IndexOf("meeting", StringComparison.OrdinalIgnoreCase) < 0 || translated.IndexOf("tomorrow", StringComparison.OrdinalIgnoreCase) < 0 ||
                    !(translated.Contains("9") || translated.IndexOf("nine", StringComparison.OrdinalIgnoreCase) >= 0))
                    throw new Exception("ChindaMT did not translate the Thai meeting sentence into English: " + translated);
                Console.WriteLine("PASS: resident ChindaMT Thai-to-English translation: " + translated);
                string translatedThai = await cleanup.TranslateEnglishToThai("The meeting is scheduled for Friday morning.", System.Threading.CancellationToken.None);
                if (!translatedThai.Any(c => c >= '\u0e00' && c <= '\u0e7f')) throw new Exception("ChindaMT failed English-to-Thai translation: " + translatedThai);
                Console.WriteLine("PASS: resident ChindaMT English-to-Thai translation.");
                string fixture = args.FirstOrDefault(a => a != "--reuse-chinda");
                if (fixture != null) {
                    byte[] pcm = File.ReadAllBytes(fixture);
                    SpeechResult fixtureResult = await speech.Transcribe(pcm, DictationMode.English);
                    string text = await fixtureResult.Clean(s => cleanup.Clean(s, System.Threading.CancellationToken.None));
                    Array.Clear(pcm, 0, pcm.Length);
                    if (String.IsNullOrWhiteSpace(text)) throw new Exception("Speech fixture returned no text.");
                    Console.WriteLine("FIXTURE: " + text);
                }
                Console.WriteLine("PASS: isolated portable paths, Thai + English CPU model load (" + speech.LoadSeconds.ToString("0.00") + " s), both explicit modes, silence, streaming, repeated captures, ChindaMT cleanup and Thai-to-English translation.");
            }
        }
    }
}
