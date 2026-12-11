using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LocalThEn {
    public sealed class SpeechSegment {
        public string language { get; set; }
        public string text { get; set; }
    }
    public sealed class SpeechResult {
        public string text { get; set; }
        public string language { get; set; }
        public SpeechSegment[] segments { get; set; }
        internal async Task<string> Clean(Func<string, Task<string>> englishCleanup, Func<string, Task<string>> thaiTranslation = null) {
            if (segments == null) throw new InvalidOperationException("Missing speech segments. Reload models.");
            var result = new List<string>();
            foreach (var segment in segments) {
                if (String.IsNullOrWhiteSpace(segment.text)) continue;
                if (segment.language != "th" && segment.language != "en") throw new InvalidOperationException("Unsupported language in speech result.");
                // Keep OpenThai 2.1's normalized Thai unless English translation was explicitly enabled.
                result.Add(segment.language == "en" ? await englishCleanup(segment.text) :
                    thaiTranslation != null ? await thaiTranslation(segment.text) : segment.text);
            }
            return String.Join(" ", result);
        }
    }
}
