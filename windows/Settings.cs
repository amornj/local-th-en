using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace LocalThEn {
    public sealed class Settings {
        public const string CleanupModelId = "local-th-en-basic-chindamt-0.8b";
        public const string CleanupApiBase = "http://127.0.0.1:18394/v1";
        public string PythonPath = "";
        public string SpeechModelPath = "";
        public string EnglishModelPath = "";
        public string ServerPath = "";
        public string ModelPath = "";
        public string ApiBase { get { return CleanupApiBase; } }
        public string ModelId { get { return CleanupModelId; } set { } }
        public string GetApiKey() { return ""; }
        public void SetApiKey(string value) { }
        public const int CpuThreads = 2;
        public int ThaiHotkey = 0xA5;
        public int EnglishHotkey = 0xA3;
        public string PreviewMode = "th";
        public bool AutoInsert = true;
        public bool AutoCopy = true;
        public bool AutoTranslateThaiToEnglish = false;
        public bool AutoTranslateEnglishToThai = false;
        public int Microphone = -1;

        public static string DataDirectory {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LocalThEn"); }
        }
        public static Settings Load() {
            var result = new Settings();
            string path = Path.Combine(DataDirectory, "settings.json");
            if (File.Exists(path)) {
                try { result = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path)) ?? result; }
                catch (Exception) { /* Invalid preferences must not prevent startup. */ }
            }
            result.Normalize(); result.Discover();
            return result;
        }
        internal void Normalize() {
            if (PreviewMode != "en") PreviewMode = "th";
            if (!Hotkeys.Valid(ThaiHotkey, EnglishHotkey)) { ThaiHotkey = 0xA5; EnglishHotkey = 0xA3; }
        }
        public void Discover() { Discover(AppDomain.CurrentDomain.BaseDirectory); }
        internal void Discover(string directory) {
            PythonPath = RuntimePaths.Resolve(PythonPath, directory);
            SpeechModelPath = RuntimePaths.Resolve(SpeechModelPath, directory);
            EnglishModelPath = RuntimePaths.Resolve(EnglishModelPath, directory);
            ServerPath = RuntimePaths.Resolve(ServerPath, directory);
            ModelPath = RuntimePaths.Resolve(ModelPath, directory);
            if (!File.Exists(PythonPath)) PythonPath = RuntimePaths.FindPython(directory);
            if (!RuntimePaths.IsSpeechModel(SpeechModelPath)) SpeechModelPath = RuntimePaths.FindSpeechModel(directory);
            if (!RuntimePaths.IsEnglishModel(EnglishModelPath)) EnglishModelPath = RuntimePaths.FindAsset(directory, "models/whisper-tiny", true);
            if (!File.Exists(ServerPath)) ServerPath = RuntimePaths.FindAsset(directory, "tools/llama/llama-server.exe", false);
            if (!File.Exists(ModelPath) || !String.Equals(Path.GetFileName(ModelPath), "ChindaMT-0.8B.Q4_K_M.gguf", StringComparison.OrdinalIgnoreCase)) ModelPath = RuntimePaths.FindAsset(directory, "models/chinda/ChindaMT-0.8B.Q4_K_M.gguf", false);
        }
        public void Save() {
            Hotkeys.Validate(ThaiHotkey, EnglishHotkey);
            Normalize();
            Directory.CreateDirectory(DataDirectory);
            var serializer = new JavaScriptSerializer();
            var data = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(this));
            string directory = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\') + "\\";
            foreach (string key in new[] { "PythonPath", "SpeechModelPath", "EnglishModelPath", "ServerPath", "ModelPath" }) {
                string value = Convert.ToString(data[key]);
                if (!String.IsNullOrEmpty(value) && value.StartsWith(directory, StringComparison.OrdinalIgnoreCase))
                    data[key] = value.Substring(directory.Length);
            }
            string path = Path.Combine(DataDirectory, "settings.json"), temporary = path + ".tmp";
            File.WriteAllText(temporary, serializer.Serialize(data), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
        }
    }
}
