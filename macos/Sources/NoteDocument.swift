import Foundation

/// Keep original dictation and edited translation separately; never back-translate.
struct NoteDocument {
    let language: DictationMode
    private(set) var transcript: String
    private(set) var translation: String?
    private(set) var translated = false
    var text: String { translated ? translation ?? "" : transcript }
    var outputIsEnglish: Bool { translated ? language == .thai : language == .english }
    var insertionText: String {
        outputIsEnglish && !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            ? text.replacingOccurrences(of: "\\s+$", with: "", options: .regularExpression) + " " : text
    }
    init(language: DictationMode = .thai, transcript: String = "") {
        self.language = language; self.transcript = transcript
    }
    mutating func edit(_ value: String) {
        if translated { translation = value }
        else if transcript != value { transcript = value; translation = nil }
    }
    mutating func showOriginal() { translated = false }
    mutating func showTranslation(_ value: String? = nil) {
        if let value { translation = value }
        if translation != nil { translated = true }
    }
}

enum ScratchpadInsertion {
    /// Insert at the caret without deleting an existing selection.
    static func text(_ note: String, into text: String, at location: Int) -> String {
        let source = text as NSString
        let caret = min(max(0, location), source.length)
        let before = source.substring(to: caret), after = source.substring(from: caret)
        let prefix = before.last.map { !$0.isWhitespace } == true && note.first.map { !$0.isWhitespace } == true ? "\n\n" : ""
        let suffix = after.first.map { !$0.isWhitespace } == true && note.last.map { !$0.isWhitespace } == true ? "\n\n" : ""
        return prefix + note + suffix
    }
}
