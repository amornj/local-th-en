using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LocalThEn {
    internal static class PortableSmoke {
        private static int Main(string[] args) {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            try { Run(args).GetAwaiter().GetResult(); return 0; }
            catch (Exception ex) { Console.Error.WriteLine("Verification failed: " + ex); return 1; }
        }
        private static async Task Run(string[] args) {
            // Check the package even when a system-wide VC++ installation would
            // allow the models to load and mask an incomplete portable bundle.
            foreach (string directory in new[] { "runtime/python", "tools/llama" }) {
                foreach (string name in new[] { "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "vcomp140.dll" }) {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, directory, name);
                    if (!File.Exists(path)) throw new Exception("Portable Visual C++ runtime is missing: " + path);
                }
            }
            var settings = new Settings(); settings.Discover();
            string root = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\') + "\\";
            foreach (string path in new[] { settings.PythonPath, settings.SpeechModelPath, settings.EnglishModelPath, settings.ServerPath, settings.ModelPath }) {
                if (String.IsNullOrWhiteSpace(path) || !Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("A dependency came from outside this portable folder: " + path);
            }
            using (var speech = new SpeechWorker(true))
            using (var translation = new LocalModel(settings)) {
                ModelWeights.Validate(settings.ModelPath);
                await Task.WhenAll(speech.Load(settings), translation.EnsureReady(CancellationToken.None));
                if (!translation.GpuReady) throw new Exception("Chinda was not fully offloaded to GPU.");
                Console.WriteLine("GPU: " + speech.GpuName + "; Typhoon CUDA, Bark CUDA, Chinda Vulkan (all layers).");
                foreach (DictationMode mode in new[] { DictationMode.Thai, DictationMode.English }) {
                    if (!speech.Ready || (await speech.Transcribe(new byte[32000], mode)).text != "") throw new Exception("GPU silence check failed.");
                    speech.BeginCapture(mode);
                    for (int i = 0; i < 10; i++) speech.AddAudio(new byte[3200]);
                    if ((await speech.FinishCapture()).text != "") throw new Exception("Streaming silence check failed.");
                    speech.BeginCapture(mode); speech.AddAudio(new byte[6400]);
                    if ((await speech.FinishCapture()).text != "") throw new Exception("Second capture did not reset.");
                }
                string translated = await translation.TranslateThaiToEnglish("พรุ่งนี้ฉันมีประชุมตอนเก้าโมงเช้า", CancellationToken.None);
                if (translated.IndexOf("meeting", StringComparison.OrdinalIgnoreCase) < 0 || translated.IndexOf("tomorrow", StringComparison.OrdinalIgnoreCase) < 0 ||
                    !(translated.Contains("9") || translated.IndexOf("nine", StringComparison.OrdinalIgnoreCase) >= 0))
                    throw new Exception("Thai-to-English lost the meeting/date/time: " + translated);
                Console.WriteLine("PASS Thai -> English: " + translated);
                string thai = await translation.TranslateEnglishToThai("I have a meeting at 9 AM tomorrow.", CancellationToken.None);
                if (!thai.Contains("ประชุม") || !thai.Contains("พรุ่งนี้") || !(thai.Contains("9") || thai.Contains("เก้า")))
                    throw new Exception("English-to-Thai lost the meeting/date/time: " + thai);
                Console.WriteLine("PASS English -> Thai: " + thai);
                for (int i = 0; i < args.Length; i++) {
                    DictationMode mode = i == 0 ? DictationMode.Thai : DictationMode.English;
                    byte[] pcm = File.ReadAllBytes(args[i]);
                    SpeechResult result = await speech.Transcribe(pcm, mode);
                    if (String.IsNullOrWhiteSpace(result.text)) throw new Exception("Real speech fixture returned no text: " + mode);
                    Console.WriteLine("PASS " + mode + " speech: " + result.text);
                    int previews = 0; string previous = "";
                    Action<string> preview = text => { if (!String.IsNullOrWhiteSpace(text) && text != previous) { previous = text; previews++; } };
                    speech.Partial += preview;
                    try {
                        speech.BeginCapture(mode);
                        for (int offset = 0; offset < pcm.Length; offset += 32000) {
                            byte[] frame = new byte[Math.Min(32000, pcm.Length - offset)];
                            Array.Copy(pcm, offset, frame, 0, frame.Length); speech.AddAudio(frame);
                        }
                        SpeechResult streamed = await speech.FinishCapture();
                        if (previews == 0 || streamed.text != result.text) throw new Exception("Live preview or final full-recording recognition failed: " + mode);
                        Console.WriteLine("PASS " + mode + " live previews: " + previews + "; final text matches complete-recording recognition.");
                    } finally { speech.Partial -= preview; Array.Clear(pcm, 0, pcm.Length); }
                    string converted = await result.Complete(s => translation.TranslateThaiToEnglish(s, CancellationToken.None), s => translation.TranslateEnglishToThai(s, CancellationToken.None));
                    Console.WriteLine("PASS " + mode + " speech translated once: " + converted);
                }
                Console.WriteLine("PASS: isolated offline paths, all three GPU models, both language modes, silence, repeated captures and translation in both directions.");
            }
        }
    }
}
