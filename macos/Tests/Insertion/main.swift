import AppKit
import ApplicationServices

func check(_ condition: @autoclosure () -> Bool, _ message: String) {
    if !condition() { fatalError(message) }
}
func range(_ location: Int, _ length: Int = 0) -> CFTypeRef {
    var value = CFRange(location: location, length: length)
    return AXValueCreate(.cfRange, &value)!
}

final class TestAccess: TextInsertionAccess {
    var trusted = true
    let ownPID: pid_t = 100
    var frontmostPID: pid_t? = 200
    var modifiersReleased = true
    let element = AXUIElementCreateApplication(200)
    let other = AXUIElementCreateApplication(300)
    var current: AXUIElement?
    var attributes: [String: CFTypeRef] = [kAXRoleAttribute: kAXTextAreaRole as CFString,
        kAXValueAttribute: "Hello " as CFString, kAXSelectedTextRangeAttribute: range(6)]
    var parentAttributes: [String: CFTypeRef] = [:]
    var directWritable = false
    var directResult = AXError.success
    var mutateDuringWrite = false
    var directWrites: [String] = []
    var pastes: [(String, pid_t, Bool)] = []
    var activations: [pid_t] = []
    var activateSucceeds = true
    var pending: [() -> Void] = []
    var input: (() -> Void)?
    var observing = false
    var prepared: [pid_t] = []
    init() { current = element }
    func prepare(_ pid: pid_t) { prepared.append(pid) }
    func focused(_ pid: pid_t) -> AXUIElement? { current }
    func attribute(_ element: AXUIElement, _ name: String) -> CFTypeRef? {
        (CFEqual(element, self.element) ? attributes : parentAttributes)[name]
    }
    func settable(_ element: AXUIElement, _ name: String) -> Bool { directWritable }
    func set(_ element: AXUIElement, _ name: String, _ value: CFTypeRef) -> AXError {
        directWrites.append(value as! String)
        if mutateDuringWrite { attributes[kAXValueAttribute] = "Hello inserted already" as CFString }
        return directResult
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
    func paste(_ text: String, to pid: pid_t, keepClipboard: Bool, completion: @escaping (Bool) -> Void) {
        pastes.append((text, pid, keepClipboard)); completion(true)
    }
    func flush() {
        var count = 0
        while !pending.isEmpty { count += 1; check(count < 30, "Retry loop is bounded"); pending.removeFirst()() }
    }
}

func insert(_ target: TextDestination?, _ access: TestAccess, keepClipboard: Bool = true) -> Bool {
    var result: Bool?
    target?.insert("สวัสดี Hello", keepClipboard: keepClipboard) { result = $0 }
    access.flush()
    return result ?? false
}

do {
    let a = TestAccess()
    let target = TextDestination.capture(using: a)
    check(target != nil, "A normal text area does not need writable AXSelectedText")
    check(insert(target, a), "Read-only selected-text attribute uses automatic paste")
    check(a.pastes.count == 1 && a.pastes[0].0 == "สวัสดี Hello" && a.pastes[0].1 == 200, "Unicode paste routes to captured PID")
    check(a.directWrites.isEmpty && !a.observing, "Fallback avoids unsupported writes and removes input observer")
}
do {
    let a = TestAccess(); a.directWritable = true
    let target = TextDestination.capture(using: a)
    check(insert(target, a) && a.directWrites.count == 1 && a.pastes.isEmpty, "A supported direct write is never pasted twice")
}
do {
    let a = TestAccess(); a.directWritable = true; a.directResult = .attributeUnsupported
    check(insert(TextDestination.capture(using: a), a) && a.pastes.count == 1, "Rejected direct write falls back to paste")
}
do {
    let a = TestAccess(); a.directWritable = true; a.directResult = .cannotComplete; a.mutateDuringWrite = true
    check(!insert(TextDestination.capture(using: a), a) && a.pastes.isEmpty, "A timed-out write that changed text cannot duplicate insertion")
}
for change in 0..<7 {
    let a = TestAccess(); let target = TextDestination.capture(using: a)
    switch change {
    case 0: a.attributes[kAXSelectedTextRangeAttribute] = range(1)
    case 1: a.attributes[kAXValueAttribute] = "Edited while recognizing" as CFString
    case 2: a.current = a.other
    case 3: a.frontmostPID = 300
    case 4: a.trusted = false
    case 5: a.attributes[kAXEnabledAttribute] = kCFBooleanFalse
    default: a.input?()
    }
    check(!insert(target, a) && a.pastes.isEmpty && a.directWrites.isEmpty, "Changed cursor, value, element, app, permission or input prevents insertion (\(change))")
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
    check(TextDestination.capture(using: a) == nil, "Secure, read-only and non-text targets excluded (\(blocked))")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    let target = TextDestination.capture(pid: 200, allowReturnFromApp: true, using: a)
    check(insert(target, a) && a.activations == [200] && a.pastes.count == 1, "Record button restores the previous editor before inserting")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    let target = TextDestination.capture(pid: 200, using: a)
    check(!insert(target, a) && a.activations.isEmpty, "A shortcut session never steals focus back")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    let target = TextDestination.capture(pid: 200, allowReturnFromApp: true, using: a)
    var completed = false
    target?.insert("Hello", keepClipboard: true) { _ in completed = true }
    a.attributes[kAXSelectedTextRangeAttribute] = range(2)
    a.flush()
    check(completed && a.pastes.isEmpty, "Cursor is checked again after app activation")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    let target = TextDestination.capture(pid: 200, allowReturnFromApp: true, using: a)
    a.frontmostPID = 300
    check(!insert(target, a) && a.activations.isEmpty, "Button recording cannot steal focus from a different app")
}
do {
    let a = TestAccess(); a.modifiersReleased = false
    let target = TextDestination.capture(using: a)
    var completed = false
    target?.insert("Hello", keepClipboard: false) { completed = $0 }
    check(!completed && a.pastes.isEmpty, "Wait until modifier keys are released")
    a.modifiersReleased = true; a.flush()
    check(completed && a.pastes.count == 1 && !a.pastes[0].2, "Copy-off paste requests clipboard restoration")
}
do {
    let a = TestAccess(); a.modifiersReleased = false
    check(!insert(TextDestination.capture(using: a), a) && a.pastes.isEmpty, "Held modifiers time out without sending a shortcut")
}
do {
    let a = TestAccess(); a.attributes.removeValue(forKey: kAXSelectedTextRangeAttribute)
    a.attributes.removeValue(forKey: kAXValueAttribute)
    check(insert(TextDestination.capture(using: a), a), "Custom text editors can use paste without a readable text value")
    let target = TextDestination.capture(using: a); a.input?()
    check(!insert(target, a), "User input protects custom editors without readable selection")
}
do {
    let a = TestAccess(); a.attributes.removeValue(forKey: kAXSelectedTextRangeAttribute)
    a.attributes["AXSelectedTextMarkerRange"] = "marker-1" as CFString
    let target = TextDestination.capture(using: a)
    a.attributes["AXSelectedTextMarkerRange"] = "marker-2" as CFString
    check(!insert(target, a), "Rich editor text-marker selection changes prevent insertion")
}
do {
    let a = TestAccess(); a.frontmostPID = a.ownPID
    check(TextDestination.capture(using: a) == nil, "Never insert into the dictation app itself")
    a.frontmostPID = 200; a.trusted = false
    check(TextDestination.capture(using: a) == nil, "Missing Accessibility permission cannot capture a target")
}

let board = NSPasteboard(name: NSPasteboard.Name("com.amornj.localthen.tests.\(UUID().uuidString)"))
do {
    let original = NSPasteboardItem()
    original.setString("Original clipboard", forType: .string)
    let rich = Data("{\\rtf1 Original clipboard}".utf8)
    original.setData(rich, forType: .rtf)
    board.clearContents(); board.writeObjects([original])
    let lease = PasteboardLease("สวัสดี Hello", keep: false, board: board)
    check(board.string(forType: .string) == "สวัสดี Hello", "Paste temporarily exposes the generated text")
    lease?.restoreIfUnchanged()
    check(board.string(forType: .string) == "Original clipboard" && board.data(forType: .rtf) == rich, "Copy-off restores text and rich clipboard formats")
}
do {
    let lease = PasteboardLease("Transcript", keep: false, board: board)
    board.clearContents(); board.setString("New user copy", forType: .string)
    lease?.restoreIfUnchanged()
    check(board.string(forType: .string) == "New user copy", "Clipboard restoration cannot overwrite a newer user copy")
}
do {
    let lease = PasteboardLease("Keep this transcript", keep: true, board: board)
    lease?.restoreIfUnchanged()
    check(board.string(forType: .string) == "Keep this transcript", "Copy-on retains completed text")
    board.clearContents()
    let emptyLease = PasteboardLease("Temporary text", keep: false, board: board)
    emptyLease?.restoreIfUnchanged()
    check(board.string(forType: .string) == nil, "Copy-off restores an originally empty clipboard")
}
board.releaseGlobally()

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
print("PASS: native insertion fallback, Unicode, button destination restoration, cursor/focus/security checks, modifier release, clipboard policy and recording pulse lifecycle")
