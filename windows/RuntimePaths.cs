using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LocalThEn {
    internal static class RuntimePaths {
        internal static readonly string[] SpeechFiles = { "encoder.int8.onnx", "decoder.int8.onnx", "joiner.int8.onnx", "tokens.txt", "pruksa.json" };
        private static IEnumerable<string> Directories(string applicationDirectory) {
            var directory = new DirectoryInfo(applicationDirectory);
            for (int i = 0; directory != null && i < 3; i++, directory = directory.Parent) yield return directory.FullName;
        }
        internal static string Resolve(string path, string directory) {
            return String.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) ? path : Path.Combine(directory, path);
        }
        internal static bool IsSpeechModel(string directory) {
            return !String.IsNullOrWhiteSpace(directory) && SpeechFiles.All(name => File.Exists(Path.Combine(directory, name))) && IsPruksa(directory);
        }
        private static bool IsPruksa(string directory) {
            try {
                var data = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(
                    File.ReadAllText(Path.Combine(directory, "pruksa.json")));
                return data != null && data.ContainsKey("model_id") &&
                    Convert.ToString(data["model_id"]) == "geniustree/pruksa-stream" &&
                    data.ContainsKey("revision") && Convert.ToString(data["revision"]) == "c696e871dceaecdb7c15f6565459ae790d7de588";
            } catch (Exception) { return false; }
        }
        internal static string FindSpeechModel(string applicationDirectory) {
            foreach (string directory in Directories(applicationDirectory)) {
                string candidate = Path.Combine(directory, "models", "pruksa-stream-v3-int8");
                if (IsSpeechModel(candidate)) return candidate;
            }
            return "";
        }
        internal static bool IsEnglishModel(string directory) {
            return !String.IsNullOrWhiteSpace(directory) && new[] { "model.bin", "config.json", "tokenizer.json", "vocabulary.txt" }
                .All(name => File.Exists(Path.Combine(directory, name)));
        }
        internal static string FindAsset(string applicationDirectory, string relative, bool englishModel) {
            foreach (string directory in Directories(applicationDirectory)) {
                string candidate = Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar));
                if (englishModel ? IsEnglishModel(candidate) : File.Exists(candidate)) return candidate;
            }
            return "";
        }
        internal static string FindPython(string applicationDirectory) {
            string bundled = Path.Combine(applicationDirectory, "runtime", "python", "python.exe");
            if (File.Exists(bundled)) return bundled;
            foreach (string directory in Directories(applicationDirectory)) {
                string candidate = Path.Combine(directory, ".venv", "Scripts", "python.exe");
                if (File.Exists(candidate)) return candidate;
            }
            return "";
        }
    }
}
