using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LocalThEn {
    internal static class RuntimePaths {
        internal static readonly string[] SpeechFiles = { "encoder.onnx", "encoder.onnx.data", "decoder.onnx", "joiner.onnx", "genai_config.json", "tokens.txt" };
        private static IEnumerable<string> Directories(string applicationDirectory) {
            var directory = new DirectoryInfo(applicationDirectory);
            for (int i = 0; directory != null && i < 3; i++, directory = directory.Parent) yield return directory.FullName;
        }
        internal static string Resolve(string path, string directory) {
            return String.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) ? path : Path.Combine(directory, path);
        }
        internal static bool IsSpeechModel(string directory) {
            return !String.IsNullOrWhiteSpace(directory) && SpeechFiles.All(name => File.Exists(Path.Combine(directory, name)));
        }
        internal static string FindSpeechModel(string applicationDirectory) {
            foreach (string directory in Directories(applicationDirectory)) {
                string candidate = Path.Combine(directory, "models", "typhoon-nemotron-gpu");
                if (IsSpeechModel(candidate)) return candidate;
            }
            return "";
        }
        internal static bool IsEnglishModel(string directory) {
            return !String.IsNullOrWhiteSpace(directory) && new[] { "model.bark", "bark_loader.py", "processor/config.json", "processor/generation_config.json", "processor/processor_config.json", "processor/tokenizer.json" }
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
