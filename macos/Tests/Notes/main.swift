import Foundation
func check(_ ok: @autoclosure () -> Bool, _ message: String) { if !ok() { fatalError(message) } }
for language in [DictationMode.thai, .english] {
    let original = language == .thai ? "ต้นฉบับ 85" : "Original 85"
    let translated = language == .thai ? "Translation 85" : "แปล 85"
    var note = NoteDocument(language: language, transcript: original)
    note.showTranslation(translated)
    check(note.text == translated, "Translation is visible")
    note.edit(translated + " edited")
    note.showOriginal()
    check(note.text == original, "Original is kept without back-translation")
    note.showTranslation()
    check(note.text == translated + " edited", "Translation edits are cached")
    note.showOriginal(); note.edit(original + " changed")
    check(note.translation == nil, "Source edit invalidates cached translation")
}
var english = NoteDocument(language: .english, transcript: "Hello.  \n")
check(english.insertionText == "Hello. ", "English insertion has exactly one trailing space")
var thai = NoteDocument(language: .thai, transcript: "สวัสดี")
check(thai.insertionText == "สวัสดี", "Thai insertion preserves text")
thai.showTranslation("Hello.")
check(thai.insertionText == "Hello. ", "Thai-to-English insertion adds a space")
check(ScratchpadInsertion.text("Note", into: "BeforeAfter", at: 6) == "\n\nNote\n\n", "Scratchpad inserts with paragraph boundaries")
check(ScratchpadInsertion.text("Note", into: "😀After", at: 2) == "\n\nNote\n\n", "Scratchpad uses UTF-16 caret positions")
check(ScratchpadInsertion.text("Note", into: "", at: 0) == "Note", "Empty scratchpad gets no extra separators")
print("PASS: original/translation retention, editing, insertion spacing and scratchpad caret boundaries")
