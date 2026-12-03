import AppKit
import ApplicationServices

func check(_ condition: @autoclosure () -> Bool, _ message: String) {
    if !condition() { fatalError(message) }
}
func range(_ location: Int, _ length: Int = 0) -> CFTypeRef {
    var value = CFRange(location: location, length: length)
    return AXValueCreate(.cfRange, &value)!
}
func readRange(_ raw: CFTypeRef?) -> CFRange? {
    guard let raw, CFGetTypeID(raw) == AXValueGetTypeID() else { return nil }
    var result = CFRange()
    return AXValueGetValue(raw as! AXValue, .cfRange, &result) ? result : nil
}

final class TestAccess: TextInsertionAccess {
    enum Behavior { case apply, ignore, reject, partial, applyWithError }
    var trusted = true
    var canPostEvents = true
    let ownPID: pid_t = 100
    var frontmostPID: pid_t? = 200
    var modifiersReleased = true
    let element = AXUIElementCreateApplication(200)
    let other = AXUIElementCreateApplication(300)
    var current: AXUIElement?
    var attributes: [String: CFTypeRef] = [kAXRoleAttribute: kAXTextAreaRole as CFString,
        kAXValueAttribute: "Hello " as CFString, kAXSelectedTextRangeAttribute: range(6)]
    var parentAttributes: [String: CFTypeRef] = [:]
    var writable: Set<String> = []
    var behavior: [String: Behavior] = [:]
    var writes: [(String, CFTypeRef)] = []
    var typed: [[UniChar]] = []
    var typingSucceeds = true
    var dropEvents = false
    var onChunk: (() -> Void)?
    var activations: [pid_t] = []
    var activateSucceeds = true
    var pending: [() -> Void] = []
    var input: (() -> Void)?
    var observing = false
    init() { current = element }
    func prepare(_ pid: pid_t) {}
    func focused(_ pid: pid_t) -> AXUIElement? { current }
    func attribute(_ element: AXUIElement, _ name: String) -> CFTypeRef? {
        (CFEqual(element, self.element) ? attributes : parentAttributes)[name]
    }
    func settable(_ element: AXUIElement, _ name: String) -> Bool { writable.contains(name) }
    func applyText(_ text: String) {
        guard let value = attributes[kAXValueAttribute] as? String,
              let selection = readRange(attributes[kAXSelectedTextRangeAttribute]),
              let replacement = TextDestination.expectedValue(before: .init(value: value, selection: selection), inserting: text) else { return }
        attributes[kAXValueAttribute] = replacement as CFString
        attributes[kAXSelectedTextRangeAttribute] = range(selection.location + text.utf16.count)
    }
    func set(_ element: AXUIElement, _ name: String, _ value: CFTypeRef) -> AXError {
        writes.append((name, value))
        switch behavior[name] ?? .apply {
        case .ignore: return .success
        case .reject: return .attributeUnsupported
        case .partial:
            applyText("partial"); return .cannotComplete
        case .apply, .applyWithError:
            if name == kAXSelectedTextAttribute { applyText(value as! String) }
            else { attributes[name] = value }
            return behavior[name] == .applyWithError ? .cannotComplete : .success
        }
    }
    func activate(_ pid: pid_t) -> Bool {
        activations.append(pid)
        if activateSucceeds { frontmostPID = pid }
        return activateSucceeds
    }
    func observeInput(_ changed: @escaping () -> Void) -> () -> Void {
        input = changed; observing = true
        return { [weak self] in self?.observing = false }
    }
    func after(_ delay: TimeInterval, _ action: @escaping () -> Void) { pending.append(action) }
    func typeUnicode(_ chunk: [UniChar], to pid: pid_t) -> Bool {
        guard typingSucceeds, pid == frontmostPID else { return false }
        typed.append(chunk)
        if !dropEvents { applyText(String(decoding: chunk, as: UTF16.self)) }
        onChunk?()
        return true
    }
    func flush() {
        var count = 0
        while !pending.isEmpty { count += 1; check(count < 2000, "Retries are bounded"); pending.removeFirst()() }
    }
}

let sample = "สวัสดี Hello 😀"
func capture(_ access: TestAccess, pid: pid_t? = nil, allowReturn: Bool = false) -> TextDestination? {
    try? TextDestination.capture(pid: pid, allowReturnFromApp: allowReturn, using: access)
}
func insert(_ target: TextDestination?, _ access: TestAccess, text: String = sample) -> InsertionOutcome? {
    var result: InsertionOutcome?
    target?.insert(text) { result = $0 }
    access.flush()
    return result
}
func failed(_ outcome: InsertionOutcome?) -> Bool {
    if case .failed = outcome { return true }; return false
}

do {
    let a = TestAccess()
    check(insert(capture(a), a) == .confirmed, "Read-only AX attributes fall back to Unicode and confirm the edit")
    check(a.typed == InsertionEvents.chunks(sample), "Thai, English and emoji retain scalar order")
    check(a.writes.isEmpty && !a.observing, "Typing does not need AXSelectedText to be writable")
}
for name in [kAXSelectedTextAttribute, kAXValueAttribute] {
    let a = TestAccess(); a.writable = [name]
    a.attributes[kAXValueAttribute] = "Before old after" as CFString
    a.attributes[kAXSelectedTextRangeAttribute] = range(7, 3)
    check(insert(capture(a), a) == .confirmed && a.typed.isEmpty, "Supported AX replacement is confirmed without typing")
    check(a.attributes[kAXValueAttribute] as? String == "Before \(sample) after", "AX replacement preserves surrounding text")
    let caret = readRange(a.attributes[kAXSelectedTextRangeAttribute])
    check(caret?.location == 7 + sample.utf16.count && caret?.length == 0, "UTF-16 caret follows the replacement")
}
do {
    let a = TestAccess(); a.writable = [kAXSelectedTextAttribute, kAXValueAttribute]
    a.behavior[kAXSelectedTextAttribute] = .ignore
    check(insert(capture(a), a) == .confirmed && a.typed.isEmpty, "Silently ignored SelectedText falls back to AXValue")
    check(a.writes.contains { $0.0 == kAXValueAttribute }, "AXValue fallback was exercised")
}
for behavior in [TestAccess.Behavior.ignore, .reject] {
    let a = TestAccess(); a.writable = [kAXSelectedTextAttribute, kAXValueAttribute]
    a.behavior = [kAXSelectedTextAttribute: behavior, kAXValueAttribute: behavior]
    check(insert(capture(a), a) == .confirmed && !a.typed.isEmpty, "Ignored/rejected AX writes fall back only while unchanged")
}
do {
    let a = TestAccess(); a.writable = [kAXSelectedTextAttribute]; a.behavior[kAXSelectedTextAttribute] = .partial
    check(failed(insert(capture(a), a)) && a.typed.isEmpty, "A partial AX edit is never duplicated")
}
do {
    let a = TestAccess(); a.writable = [kAXSelectedTextAttribute]; a.behavior[kAXSelectedTextAttribute] = .applyWithError
    check(insert(capture(a), a) == .confirmed && a.typed.isEmpty, "A completed AX edit is recognized even if its call reports an error")
}
do {
    let a = TestAccess(); a.dropEvents = true
    check(failed(insert(capture(a), a)), "Posting events alone must never report confirmed insertion")
}
do {
    let a = TestAccess(); a.canPostEvents = false
    check(failed(insert(capture(a), a)) && a.typed.isEmpty, "Missing text-event permission is reported before typing")
    let b = TestAccess(); b.canPostEvents = false; b.writable = [kAXValueAttribute]
    check(insert(capture(b), b) == .confirmed, "AXValue insertion does not depend on event-posting permission")
}
for change in 0..<7 {
    let a = TestAccess(); let target = capture(a)
    switch change {
    case 0: a.attributes[kAXSelectedTextRangeAttribute] = range(1)
    case 1: a.attributes[kAXValueAttribute] = "Changed" as CFString
    case 2: a.current = a.other
    case 3: a.frontmostPID = 300
    case 4: a.trusted = false
    case 5: a.attributes[kAXEnabledAttribute] = kCFBooleanFalse
    default: a.input?()
    }
    check(failed(insert(target, a)) && a.typed.isEmpty && a.writes.isEmpty, "Destination changes prevent insertion (\(change))")
}
for change in 0..<3 {
    let a = TestAccess()
    a.onChunk = {
        if change == 0 { a.frontmostPID = 300 }
        else if change == 1 { a.input?() }
        else { a.modifiersReleased = false }
    }
    check(failed(insert(capture(a), a)) && a.typed.count == 1, "Input or focus changes stop in-progress typing (\(change))")
}
for blocked in 0..<6 {
    let a = TestAccess()
    switch blocked {
    case 0: a.attributes[kAXSubroleAttribute] = kAXSecureTextFieldSubrole as CFString
    case 1: a.attributes[kAXRoleAttribute] = "AXSecureTextField" as CFString
    case 2: a.attributes["AXEditable"] = kCFBooleanFalse
    case 3: a.attributes["AXReadOnly"] = kCFBooleanTrue
    case 4: a.attributes[kAXRoleAttribute] = kAXButtonRole as CFString
    default:
        a.attributes[kAXParentAttribute] = a.other
        a.parentAttributes[kAXSubroleAttribute] = kAXSecureTextFieldSubrole as CFString
    }
    check(capture(a) == nil, "Secure, read-only and non-text targets excluded (\(blocked))")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    check(insert(capture(a, pid: 200, allowReturn: true), a) == .confirmed && a.activations == [200], "Record button returns to its captured app")
    let b = TestAccess(); b.frontmostPID = b.ownPID
    check(failed(insert(capture(b, pid: 200), b)) && b.activations.isEmpty, "Shortcut sessions do not steal focus")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    let target = capture(a, pid: 200, allowReturn: true)
    var result: InsertionOutcome?
    target?.insert(sample) { result = $0 }
    a.attributes[kAXSelectedTextRangeAttribute] = range(2); a.flush()
    check(failed(result) && a.typed.isEmpty, "Recheck the cursor after app activation")
}
do {
    let a = TestAccess(); a.modifiersReleased = false
    let target = capture(a)
    var result: InsertionOutcome?
    target?.insert(sample) { result = $0 }
    check(result == nil && a.typed.isEmpty, "Wait until physical modifier keys are released")
    a.modifiersReleased = true; a.flush()
    check(result == .confirmed, "Typing resumes after modifier release")
    let b = TestAccess(); b.modifiersReleased = false
    check(failed(insert(capture(b), b)) && b.typed.isEmpty, "Held modifiers time out")
}
do {
    let a = TestAccess(); a.attributes.removeValue(forKey: kAXSelectedTextRangeAttribute)
    a.attributes.removeValue(forKey: kAXValueAttribute)
    check(insert(capture(a), a) == .sent, "Unreadable editors report sent, never confirmed")
    let b = TestAccess(); b.attributes.removeValue(forKey: kAXSelectedTextRangeAttribute)
    b.attributes["AXSelectedTextMarkerRange"] = "marker-1" as CFString
    let target = capture(b); b.attributes["AXSelectedTextMarkerRange"] = "marker-2" as CFString
    check(failed(insert(target, b)), "Rich editor selection changes prevent typing")
}
for text in ["Line one\nLine two", "Tab\there", "Return\rhere", "Unicode\u{2028}separator"] {
    let a = TestAccess()
    check(failed(insert(capture(a), a, text: text)) && a.typed.isEmpty, "Typing never sends newline/control events")
    let b = TestAccess(); b.writable = [kAXValueAttribute]
    check(insert(capture(b), b, text: text) == .confirmed, "AX can insert literal multiline text without Return events")
}
do {
    let a = TestAccess(); a.attributes[kAXValueAttribute] = sample as CFString
    a.attributes[kAXSelectedTextRangeAttribute] = range(0, sample.utf16.count); a.writable = [kAXSelectedTextAttribute]
    check(insert(capture(a), a) == .confirmed, "Identical selected text is confirmed by caret movement")
    let b = TestAccess(); b.frontmostPID = b.ownPID
    check(capture(b) == nil, "Do not target Local TH-EN itself")
    b.frontmostPID = 200; b.trusted = false
    check(capture(b) == nil, "Capture requires Accessibility")
}

// Real CGEvent packets, without posting to the user's desktop.
let source = CGEventSource(stateID: .privateState)!
var decoded: [UniChar] = []
for chunk in InsertionEvents.chunks(sample) {
    let (down, up) = InsertionEvents.pair(chunk, source: source)!
    check(InsertionEvents.isOwn(down) && InsertionEvents.isOwn(up), "Synthetic events carry their bypass tag")
    check(down.flags.isEmpty && up.flags.isEmpty && down.type == .keyDown && up.type == .keyUp, "Typing has no modifier shortcut")
    var length = 0
    var units = [UniChar](repeating: 0, count: 8)
    down.keyboardGetUnicodeString(maxStringLength: units.count, actualStringLength: &length, unicodeString: &units)
    decoded.append(contentsOf: units.prefix(length))
}
check(String(decoding: decoded, as: UTF16.self) == sample, "Native event packets preserve Thai and surrogate pairs")

_ = NSApplication.shared
let thai = RecordingButton(language: "Thai")
let english = RecordingButton(language: "English")
thai.frame = NSRect(x: 0, y: 0, width: 120, height: 32)
for _ in 0..<3 {
    thai.setRecording(true); thai.setRecording(true)
    check(thai.recording && thai.title.contains("Stop Thai") && !english.recording, "Only the active language button changes")
    let layers = thai.layer?.sublayers?.filter { $0.backgroundColor != nil } ?? []
    check(!layers.isEmpty, "Recording button has a colored recording layer")
    if !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
        check(layers.contains { $0.animation(forKey: "recordingPulse") != nil }, "Active recording has a repeating color pulse")
    }
    thai.setRecording(false)
    check(!thai.recording && thai.title == "Record Thai", "Stop restores idle button title")
    check(!(thai.layer?.sublayers ?? []).contains { $0.animation(forKey: "recordingPulse") != nil }, "Stop removes pulse animation")
}
english.setRecording(true)
check(english.recording && !thai.recording && english.title.contains("Stop English"), "English has its own recording state")
english.setRecording(false)
print("PASS: AXSelectedText/AXValue replacement, ignored and partial edits, Unicode event packets, confirmation, permissions, focus/cursor/input guards, modifier release and recording feedback")
