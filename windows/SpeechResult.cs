namespace LocalThEn {
    public sealed class SpeechSegment {
        public string language { get; set; }
        public string text { get; set; }
    }
    public sealed class SpeechResult {
        public string text { get; set; }
        public string language { get; set; }
        public SpeechSegment[] segments { get; set; }
    }
}
