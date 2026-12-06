using System;
using System.Threading.Tasks;

namespace LocalThEn {
    // Keep the source and edited translation independently. Switching back never back-translates.
    internal sealed class NoteDocument {
        internal string Language { get; private set; }
        internal string Transcript { get; private set; }
        internal string Translation { get; private set; }
        internal bool Translated { get; private set; }
        internal string Text { get { return Translated ? Translation ?? "" : Transcript; } }
        internal bool OutputIsEnglish { get { return Translated ? Language == "th" : Language == "en"; } }
        // A single ordinary space separates successive English dictations in the destination.
        internal string InsertionText {
            get { return OutputIsEnglish && !String.IsNullOrWhiteSpace(Text) ? Text.TrimEnd() + " " : Text; }
        }
        internal NoteDocument(string language, string transcript) {
            Language = language == "en" ? "en" : "th"; Transcript = transcript ?? "";
        }
        internal void Edit(string value) {
            value = value ?? "";
            if (Translated) Translation = value;
            else if (Transcript != value) { Transcript = value; Translation = null; }
        }
        internal async Task Show(bool translation, Func<string, string, Task<string>> translate) {
            if (!translation) { Translated = false; return; }
            if (Translation == null) {
                if (String.IsNullOrWhiteSpace(Transcript)) return;
                string result = await translate(Transcript, Language);
                if (String.IsNullOrWhiteSpace(result)) throw new InvalidOperationException("Translation returned no text. Your transcript is kept.");
                Translation = result;
            }
            Translated = true;
        }
    }
}
