using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalThEn {
    public sealed class SpeechWorker : IDisposable {
        private Process worker;
        private readonly bool diagnostics;
        private readonly object sync = new object();
        private BlockingCollection<byte[]> queue;
        private Task<SpeechResult> capture;
        private bool overflow;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8000000 };
        public bool Ready { get; private set; }
        public double LoadSeconds { get; private set; }
        public event Action<string> Partial;
        public SpeechWorker() : this(false) { }
        internal SpeechWorker(bool diagnostics) { this.diagnostics = diagnostics; }
        internal static string Quote(string value) {
            var result = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value) {
                if (c == '\\') { slashes++; continue; }
                result.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c); slashes = 0;
            }
            return result.Append('\\', slashes * 2).Append('"').ToString();
        }
        private async Task<Dictionary<string, object>> Read(TimeSpan timeout) {
            Process process = worker;
            if (process == null) throw new InvalidOperationException("Reload the speech model first.");
            Task<string> read = process.StandardOutput.ReadLineAsync();
            if (await Task.WhenAny(read, Task.Delay(timeout)).ConfigureAwait(false) != read) {
                Dispose(); throw new InvalidOperationException("Speech recognition timed out. Choose Reload model in Tools.");
            }
            string line = await read.ConfigureAwait(false);
            if (line == null) { Ready = false; throw new InvalidOperationException("The speech worker stopped. Choose Reload model in Tools."); }
            var data = json.Deserialize<Dictionary<string, object>>(line);
            if (data.ContainsKey("error")) throw new InvalidOperationException(Convert.ToString(data["error"]));
            return data;
        }
        private async Task<Dictionary<string, object>> Send(object request) {
            Process process = worker;
            if (!Ready || process == null || process.HasExited) throw new InvalidOperationException("Reload the speech model first.");
            await process.StandardInput.WriteLineAsync(json.Serialize(request)).ConfigureAwait(false);
            await process.StandardInput.FlushAsync().ConfigureAwait(false);
            return await Read(TimeSpan.FromSeconds(90)).ConfigureAwait(false);
        }
        public async Task Load(Settings settings) {
            Dispose();
            if (!File.Exists(settings.PythonPath) || !RuntimePaths.IsSpeechModel(settings.SpeechModelPath) || !RuntimePaths.IsEnglishModel(settings.EnglishModelPath))
                throw new InvalidOperationException("Speech files are missing. Re-extract the complete app, or run scripts/setup.ps1 in the source folder.");
            string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "speech_worker.py");
            bool isolated = Directory.GetFiles(Path.GetDirectoryName(settings.PythonPath), "python*._pth").Length > 0;
            var start = new ProcessStartInfo(settings.PythonPath,
                (isolated ? "-I -B -u " : "-B -u ") + Quote(script) + " " + Quote(settings.SpeechModelPath) + " " + Quote(settings.EnglishModelPath) +
                (diagnostics ? " --diagnostics" : ""));
            start.UseShellExecute = false; start.CreateNoWindow = true;
            start.RedirectStandardInput = true; start.RedirectStandardOutput = true; start.RedirectStandardError = true;
            start.StandardOutputEncoding = Encoding.UTF8; start.StandardErrorEncoding = Encoding.UTF8;
            start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            start.EnvironmentVariables["HF_HUB_OFFLINE"] = "1";
            start.EnvironmentVariables["DO_NOT_TRACK"] = "1";
            worker = new Process { StartInfo = start };
            worker.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs args) {
                if (diagnostics && !String.IsNullOrEmpty(args.Data)) Console.Error.WriteLine(args.Data);
            };
            worker.Start(); worker.BeginErrorReadLine();
            try {
                var data = await Read(TimeSpan.FromSeconds(120)).ConfigureAwait(false);
                Ready = data.ContainsKey("ready") && Convert.ToBoolean(data["ready"]) && Convert.ToString(data["provider"]) == "cpu";
                if (!Ready) throw new InvalidOperationException("The CPU speech worker did not become ready.");
                LoadSeconds = Convert.ToDouble(data["load_seconds"]);
            } catch { Dispose(); throw; }
        }
        private SpeechResult Result(Dictionary<string, object> data) { return json.Deserialize<SpeechResult>(json.Serialize(data)); }
        private static string ModeName(DictationMode mode) {
            switch (mode) {
                case DictationMode.Thai: return "th";
                case DictationMode.English: return "en";
                default: throw new ArgumentOutOfRangeException("mode");
            }
        }
        public void BeginCapture(DictationMode mode) {
            lock (sync) {
                if (!Ready || capture != null) throw new InvalidOperationException("Speech is still processing. Try again in a moment.");
                queue = new BlockingCollection<byte[]>(128); overflow = false;
                BlockingCollection<byte[]> current = queue;
                capture = Task.Run(async delegate {
                    Exception failure = null;
                    SpeechResult text = null;
                    try {
                        await Send(new { op = "start", mode = ModeName(mode) }).ConfigureAwait(false);
                        foreach (byte[] pcm in current.GetConsumingEnumerable()) {
                            try {
                                var response = await Send(new { op = "audio", pcm = Convert.ToBase64String(pcm), preview = !current.IsAddingCompleted && current.Count < 5 }).ConfigureAwait(false);
                                var handler = Partial;
                                if (handler != null) handler(Convert.ToString(response["partial"]));
                            } finally { Array.Clear(pcm, 0, pcm.Length); }
                        }
                        if (overflow) {
                            await Send(new { op = "cancel" }).ConfigureAwait(false);
                            throw new InvalidOperationException("Speech could not keep up with the microphone. Close other demanding apps and record again.");
                        }
                        var result = await Send(new { op = "finish" }).ConfigureAwait(false);
                        text = Result(result);
                    } catch (Exception ex) {
                        failure = ex;
                    } finally {
                        byte[] remaining;
                        while (current.TryTake(out remaining)) Array.Clear(remaining, 0, remaining.Length);
                    }
                    if (failure != null) {
                        if (Ready) {
                            try { await Send(new { op = "cancel" }).ConfigureAwait(false); } catch { Ready = false; }
                        }
                        throw failure;
                    }
                    return text;
                });
            }
        }
        public void AddAudio(byte[] pcm) {
            lock (sync) {
                if (queue == null || queue.IsAddingCompleted || capture == null || capture.IsCompleted || !queue.TryAdd(pcm)) {
                    overflow = true; Array.Clear(pcm, 0, pcm.Length);
                }
            }
        }
        public async Task<SpeechResult> FinishCapture() {
            Task<SpeechResult> pending;
            BlockingCollection<byte[]> current;
            lock (sync) {
                pending = capture; current = queue;
                if (pending == null) throw new InvalidOperationException("No recording is active.");
                current.CompleteAdding();
            }
            try { return await pending.ConfigureAwait(false); }
            finally {
                lock (sync) {
                    if (queue == current) { capture = null; queue = null; }
                    current.Dispose();
                }
            }
        }
        public async Task CancelCapture() {
            lock (sync) { if (capture == null) return; }
            try { await FinishCapture().ConfigureAwait(false); } catch { }
        }
        public async Task<SpeechResult> Transcribe(byte[] pcm, DictationMode mode) {
            lock (sync) { if (capture != null) throw new InvalidOperationException("A recording is active."); }
            var result = await Send(new { op = "transcribe", mode = ModeName(mode), pcm = Convert.ToBase64String(pcm) }).ConfigureAwait(false);
            return Result(result);
        }
        public void Dispose() {
            Ready = false;
            lock (sync) { if (queue != null && !queue.IsAddingCompleted) queue.CompleteAdding(); }
            if (worker != null) {
                try { if (!worker.HasExited) worker.Kill(); } catch (InvalidOperationException) { }
                worker.Dispose(); worker = null;
            }
        }
    }
}
