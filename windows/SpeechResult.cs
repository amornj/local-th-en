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
        internal async Task<string> Clean(Func<string, Task<string>> englishCleanup) {
            if (segments == null) throw new InvalidOperationException("Missing speech segments. Reload models.");
            var result = new List<string>();
            foreach (var segment in segments) {
                if (String.IsNullOrWhiteSpace(segment.text)) continue;
                if (segment.language != "th" && segment.language != "en") throw new InvalidOperationException("Unsupported language in speech result.");
                // Thai follows Local Thai's Typhoon normalization. Never pass Thai spans to Qwen.
                result.Add(segment.language == "en" ? await englishCleanup(segment.text) : segment.text);
            }
            return String.Join(" ", result);
        }
    }
}
