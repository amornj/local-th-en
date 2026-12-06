using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalThEn {
    internal static class AdvanceDownload {
        public sealed class Part { public string name; public long bytes; public string sha256; public string url; }
        public sealed class Manifest { public string version; public string zip_name; public long zip_bytes; public string zip_sha256; public Part[] parts; }
        private static int Main(string[] args) {
            Console.OutputEncoding = Encoding.UTF8;
            int result = 0;
            try { Run(args).GetAwaiter().GetResult(); }
            catch (Exception ex) { Console.Error.WriteLine("Download did not complete: " + ex.Message); result = 1; }
            if (!args.Contains("--no-pause")) { Console.WriteLine("Press Enter to close."); Console.ReadLine(); }
            return result;
        }
        private static string PathIn(string directory, string name) {
            if (String.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Invalid download filename.");
            return Path.Combine(directory, name);
        }
        private static bool Verify(string path, long size, string expected) {
            if (!File.Exists(path) || new FileInfo(path).Length != size) return false;
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return String.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
        }
        private static async Task Run(string[] args) {
            Manifest manifest;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AdvanceDownloadManifest"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                manifest = new JavaScriptSerializer().Deserialize<Manifest>(reader.ReadToEnd());
            if (args.Contains("--inspect")) { Console.WriteLine(new JavaScriptSerializer().Serialize(manifest)); return; }
            string directory = AppDomain.CurrentDomain.BaseDirectory;
            string zip = PathIn(directory, manifest.zip_name);
            Console.WriteLine("Local TH-EN Advance v" + manifest.version + " — complete Windows GPU app");
            Console.WriteLine("Downloads and assembles the ZIP in this folder. Existing verified parts are reused.");
            Console.WriteLine("The application is not installed or started automatically.\n");
            if (File.Exists(zip)) {
                if (!Verify(zip, manifest.zip_bytes, manifest.zip_sha256)) throw new IOException("A different ZIP with this name already exists. Use a new folder.");
                Console.WriteLine("The complete ZIP is already verified: " + zip); return;
            }
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var client = new HttpClient(new HttpClientHandler { UseProxy = false })) {
                client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("LocalThEn-Advance-Downloader/" + manifest.version);
                foreach (var part in manifest.parts) {
                    string target = PathIn(directory, part.name);
                    if (Verify(target, part.bytes, part.sha256)) { Console.WriteLine("Verified existing " + part.name); continue; }
                    if (File.Exists(target)) throw new IOException("A different file named " + part.name + " exists. Use a new folder.");
                    string prefix = "https://github.com/amornj/local-th-en/releases/download/advance-v" + manifest.version + "/";
                    if (!part.url.StartsWith(prefix, StringComparison.Ordinal)) throw new InvalidDataException("Unexpected download address.");
                    if (args.Contains("--assemble-only")) throw new IOException("Missing verified part: " + part.name);
                    string partial = target + ".partial";
                    Console.WriteLine("Downloading " + part.name + " (" + (part.bytes / 1000000) + " MB)");
                    using (var response = await client.GetAsync(part.url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)) {
                        response.EnsureSuccessStatusCode();
                        using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None)) {
                            byte[] buffer = new byte[1024 * 1024]; long total = 0, next = 64L * 1024 * 1024; int read;
                            while ((read = await input.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0) {
                                total += read;
                                if (total > part.bytes) throw new InvalidDataException("Download exceeded the expected size.");
                                await output.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                                if (total >= next) { Console.WriteLine("  " + (total * 100 / part.bytes) + "%"); next += 64L * 1024 * 1024; }
                            }
                        }
                    }
                    if (!Verify(partial, part.bytes, part.sha256)) throw new InvalidDataException("SHA-256 verification failed for " + part.name + ". Run the downloader again.");
                    File.Move(partial, target); Console.WriteLine("Verified " + part.name);
                }
            }
            Console.WriteLine("Assembling the complete ZIP…");
            string assembled = zip + ".partial";
            using (var output = new FileStream(assembled, FileMode.Create, FileAccess.Write, FileShare.None))
                foreach (var part in manifest.parts) using (var input = File.OpenRead(PathIn(directory, part.name))) input.CopyTo(output);
            if (!Verify(assembled, manifest.zip_bytes, manifest.zip_sha256)) throw new InvalidDataException("The assembled ZIP did not match its expected SHA-256.");
            File.Move(assembled, zip);
            Console.WriteLine("\nReady: " + zip);
            Console.WriteLine("Right-click the ZIP, choose Extract All, then open LocalThEn.exe in the extracted folder.");
            Console.WriteLine("An NVIDIA CUDA GPU with a compatible driver is required. All models and runtimes are included.");
        }
    }
}
