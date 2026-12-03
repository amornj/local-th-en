import AppKit
import ApplicationServices

enum InsertionOutcome: Equatable {
    case confirmed
    case sent
    case failed(String)
}

struct InsertionFailure: LocalizedError {
    let message: String
    var errorDescription: String? { message }
}

/// Tag our Unicode events so the shortcut tap and input observer leave them alone.
enum InsertionEvents {
    static let tag: Int64 = 0x4C5448454E
    static func isOwn(_ event: CGEvent) -> Bool {
        event.getIntegerValueField(.eventSourceUserData) == tag
    }
    static func chunks(_ text: String) -> [[UniChar]] {
        // Preserve surrogate pairs and Thai combining marks in scalar order.
        text.unicodeScalars.map { Array(String($0).utf16) }
    }
    static func pair(_ chunk: [UniChar], source: CGEventSource) -> (CGEvent, CGEvent)? {
        guard !chunk.isEmpty,
              let down = CGEvent(keyboardEventSource: source, virtualKey: 0, keyDown: true),
              let up = CGEvent(keyboardEventSource: source, virtualKey: 0, keyDown: false) else { return nil }
        for event in [down, up] {
            event.flags = []
            event.setIntegerValueField(.eventSourceUserData, value: tag)
            chunk.withUnsafeBufferPointer {
                event.keyboardSetUnicodeString(stringLength: $0.count, unicodeString: $0.baseAddress)
            }
        }
        return (down, up)
    }
}

protocol TextInsertionAccess: AnyObject {
    var trusted: Bool { get }
    var canPostEvents: Bool { get }
    var ownPID: pid_t { get }
    var frontmostPID: pid_t? { get }
    var modifiersReleased: Bool { get }
    func prepare(_ pid: pid_t)
    func focused(_ pid: pid_t) -> AXUIElement?
    func attribute(_ element: AXUIElement, _ name: String) -> CFTypeRef?
    func settable(_ element: AXUIElement, _ name: String) -> Bool
    func set(_ element: AXUIElement, _ name: String, _ value: CFTypeRef) -> AXError
    func activate(_ pid: pid_t) -> Bool
    func observeInput(_ changed: @escaping () -> Void) -> () -> Void
    func after(_ delay: TimeInterval, _ action: @escaping () -> Void)
    func typeUnicode(_ chunk: [UniChar], to pid: pid_t) -> Bool
}

final class MacTextInsertionAccess: TextInsertionAccess {
    static let shared = MacTextInsertionAccess()
    var trusted: Bool { AXIsProcessTrusted() }
    var canPostEvents: Bool { CGPreflightPostEventAccess() }
    var ownPID: pid_t { ProcessInfo.processInfo.processIdentifier }
    var frontmostPID: pid_t? { NSWorkspace.shared.frontmostApplication?.processIdentifier }
    var modifiersReleased: Bool {
        CGEventSource.flagsState(.combinedSessionState)
            .intersection([.maskCommand, .maskControl, .maskAlternate, .maskShift]).isEmpty
    }
    private let eventSource = CGEventSource(stateID: .privateState)

    func prepare(_ pid: pid_t) {
        let app = AXUIElementCreateApplication(pid)
        AXUIElementSetMessagingTimeout(app, 0.5)
        _ = AXUIElementSetAttributeValue(app, "AXManualAccessibility" as CFString, kCFBooleanTrue)
        _ = AXUIElementSetAttributeValue(app, "AXEnhancedUserInterface" as CFString, kCFBooleanTrue)
    }
    func attribute(_ element: AXUIElement, _ name: String) -> CFTypeRef? {
        var result: CFTypeRef?
        guard AXUIElementCopyAttributeValue(element, name as CFString, &result) == .success else { return nil }
        return result
    }
    func focused(_ pid: pid_t) -> AXUIElement? {
        guard let result = attribute(AXUIElementCreateApplication(pid), kAXFocusedUIElementAttribute),
              CFGetTypeID(result) == AXUIElementGetTypeID() else { return nil }
        let element = result as! AXUIElement
        AXUIElementSetMessagingTimeout(element, 0.5)
        return element
    }
    func settable(_ element: AXUIElement, _ name: String) -> Bool {
        var result: DarwinBoolean = false
        return AXUIElementIsAttributeSettable(element, name as CFString, &result) == .success && result.boolValue
    }
    func set(_ element: AXUIElement, _ name: String, _ value: CFTypeRef) -> AXError {
        AXUIElementSetAttributeValue(element, name as CFString, value)
    }
    func activate(_ pid: pid_t) -> Bool { NSRunningApplication(processIdentifier: pid)?.activate(options: []) ?? false }
    func observeInput(_ changed: @escaping () -> Void) -> () -> Void {
        let monitor = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown]) { event in
            if let cg = event.cgEvent, InsertionEvents.isOwn(cg) { return }
            changed()
        }
        return { if let monitor { NSEvent.removeMonitor(monitor) } }
    }
    func after(_ delay: TimeInterval, _ action: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + delay, execute: action)
    }
    func typeUnicode(_ chunk: [UniChar], to pid: pid_t) -> Bool {
        guard trusted, canPostEvents, frontmostPID == pid, let eventSource,
              let (down, up) = InsertionEvents.pair(chunk, source: eventSource) else { return false }
        // Same input path as Local Wispr. No clipboard or Return is used.
        down.post(tap: .cghidEventTap)
        up.post(tap: .cghidEventTap)
        return true
    }
}

/// Confirm edits wherever the target exposes its text. A failed/partial edit
/// must never be typed twice.
final class TextDestination {
    struct Snapshot {
        let value: String?
        let selection: CFRange?
    }
    private let pid: pid_t
    private let element: AXUIElement
    private let selection: CFTypeRef?
    private let selectionAttribute: String
    private let value: CFTypeRef?
    private let access: TextInsertionAccess
    private let allowReturnFromApp: Bool
    private var invalidated = false
    private var stopObserving: (() -> Void)?

    static func capture(pid requestedPID: pid_t? = nil, allowReturnFromApp: Bool = false,
                        using access: TextInsertionAccess = MacTextInsertionAccess.shared) throws -> TextDestination {
        guard access.trusted else { throw InsertionFailure(message: "Enable Accessibility for Local TH-EN to insert text.") }
        guard let pid = requestedPID ?? access.frontmostPID, pid != access.ownPID else {
            throw InsertionFailure(message: "Click a text field in another app before recording.")
        }
        access.prepare(pid)
        guard let element = access.focused(pid) else {
            throw InsertionFailure(message: "No focused text field was exposed by the destination app. Click inside its editor and try again.")
        }
        guard usable(element, access: access) else {
            throw InsertionFailure(message: "The destination is not an editable text field. Password and read-only fields cannot receive dictation.")
        }
        return TextDestination(pid: pid, element: element, allowReturnFromApp: allowReturnFromApp, access: access)
    }

    private static func usable(_ element: AXUIElement, access: TextInsertionAccess) -> Bool {
        guard access.attribute(element, kAXEnabledAttribute) as? Bool != false,
              access.attribute(element, "AXEditable") as? Bool != false,
              access.attribute(element, "AXReadOnly") as? Bool != true else { return false }
        var ancestor: AXUIElement? = element
        for _ in 0..<8 {
            guard let current = ancestor else { break }
            let role = access.attribute(current, kAXRoleAttribute) as? String ?? ""
            let subrole = access.attribute(current, kAXSubroleAttribute) as? String ?? ""
            if role == "AXSecureTextField" || subrole == kAXSecureTextFieldSubrole { return false }
            guard let parent = access.attribute(current, kAXParentAttribute), CFGetTypeID(parent) == AXUIElementGetTypeID() else { break }
            ancestor = (parent as! AXUIElement)
        }
        let role = access.attribute(element, kAXRoleAttribute) as? String ?? ""
        return [kAXTextFieldRole, kAXTextAreaRole, kAXComboBoxRole].contains(role) ||
            access.attribute(element, "AXEditable") as? Bool == true || access.settable(element, kAXSelectedTextAttribute)
    }

    private init(pid: pid_t, element: AXUIElement, allowReturnFromApp: Bool, access: TextInsertionAccess) {
        self.pid = pid; self.element = element; self.access = access; self.allowReturnFromApp = allowReturnFromApp
        let range = access.attribute(element, kAXSelectedTextRangeAttribute)
        selectionAttribute = range != nil ? kAXSelectedTextRangeAttribute : "AXSelectedTextMarkerRange"
        selection = range ?? access.attribute(element, selectionAttribute)
        value = access.attribute(element, kAXValueAttribute)
        stopObserving = access.observeInput { [weak self] in self?.invalidated = true }
    }

    private func valid(checkSnapshot: Bool = true) -> Bool {
        guard access.trusted, !invalidated, let current = access.focused(pid),
              CFEqual(current, element), Self.usable(current, access: access) else { return false }
        guard checkSnapshot else { return true }
        let sameSelection = selection.map { old in access.attribute(current, selectionAttribute).map { CFEqual(old, $0) } ?? false } ?? true
        let sameValue = value.map { old in access.attribute(current, kAXValueAttribute).map { CFEqual(old, $0) } ?? false } ?? true
        return sameSelection && sameValue
    }

    private static let changed = "The destination, cursor or text changed. Check the field before trying again."
    private static let unconfirmed = "Could not confirm insertion in the destination. Check that field before trying again; the full text is still in Local TH-EN."

    func insert(_ text: String, completion: @escaping (InsertionOutcome) -> Void) {
        guard !text.isEmpty, valid() else { finish(.failed(Self.changed), completion); return }
        if access.frontmostPID == pid { write(text, attempts: 10, completion); return }
        guard allowReturnFromApp, access.frontmostPID == access.ownPID, access.activate(pid) else {
            finish(.failed(Self.changed), completion); return
        }
        access.after(0.15) { self.write(text, attempts: 10, completion) }
    }

    private func write(_ text: String, attempts: Int, _ completion: @escaping (InsertionOutcome) -> Void) {
        guard access.frontmostPID == pid, valid() else { finish(.failed(Self.changed), completion); return }
        guard access.modifiersReleased else {
            guard attempts > 0 else { finish(.failed("Release the modifier keys before inserting text."), completion); return }
            access.after(0.1) { self.write(text, attempts: attempts - 1, completion) }
            return
        }
        replace(text, before: snapshot(), attributes: [kAXSelectedTextAttribute, kAXValueAttribute], completion)
    }

    private func replace(_ text: String, before: Snapshot, attributes: [String], _ completion: @escaping (InsertionOutcome) -> Void) {
        guard access.frontmostPID == pid, valid() else { finish(.failed(Self.changed), completion); return }
        guard let expected = Self.expectedValue(before: before, inserting: text), let name = attributes.first else {
            type(text, before: before, completion); return
        }
        let remaining = Array(attributes.dropFirst())
        guard access.settable(element, name) else { replace(text, before: before, attributes: remaining, completion); return }
        let accepted = access.set(element, name, (name == kAXValueAttribute ? expected : text) as CFString) == .success
        confirm(text, before: before, attempts: accepted ? 20 : 1) { confirmed in
            if confirmed {
                if name == kAXValueAttribute, self.access.frontmostPID == self.pid,
                   self.valid(checkSnapshot: false), let range = before.selection {
                    var caret = CFRange(location: range.location + text.utf16.count, length: 0)
                    if let value = AXValueCreate(.cfRange, &caret) { _ = self.access.set(self.element, kAXSelectedTextRangeAttribute, value) }
                }
                self.finish(.confirmed, completion)
            } else if Self.isUnchanged(before, self.snapshot()), self.valid() {
                // A successful AX call can still be ignored by a web editor.
                self.replace(text, before: before, attributes: remaining, completion)
            } else { self.finish(.failed(Self.unconfirmed), completion) }
        }
    }

    private func type(_ text: String, before: Snapshot, _ completion: @escaping (InsertionOutcome) -> Void) {
        guard access.canPostEvents else {
            finish(.failed("macOS has not allowed text events. Use Enable Accessibility, then reopen Local TH-EN if macOS asks."), completion); return
        }
        guard !text.unicodeScalars.contains(where: { $0.value < 32 || $0.value == 127 || CharacterSet.newlines.contains($0) }) else {
            finish(.failed("This editor cannot receive multiline text directly. Use Copy text and paste the result."), completion); return
        }
        send(InsertionEvents.chunks(text), index: 0, text: text, before: before, completion)
    }

    private func send(_ chunks: [[UniChar]], index: Int, text: String, before: Snapshot,
                      _ completion: @escaping (InsertionOutcome) -> Void) {
        guard access.frontmostPID == pid, valid(checkSnapshot: index == 0), access.modifiersReleased else {
            finish(.failed(index == 0 ? Self.changed : Self.unconfirmed), completion); return
        }
        guard index < chunks.count else {
            guard Self.expectedValue(before: before, inserting: text) != nil else { finish(.sent, completion); return }
            confirm(text, before: before, attempts: 20) { self.finish($0 ? .confirmed : .failed(Self.unconfirmed), completion) }
            return
        }
        guard access.typeUnicode(chunks[index], to: pid) else { finish(.failed(Self.unconfirmed), completion); return }
        access.after(0.005) { self.send(chunks, index: index + 1, text: text, before: before, completion) }
    }

    private func confirm(_ text: String, before: Snapshot, attempts: Int, completion: @escaping (Bool) -> Void) {
        if Self.confirms(text, before: before, after: snapshot()) { completion(true); return }
        guard attempts > 1 else { completion(false); return }
        access.after(0.025) { self.confirm(text, before: before, attempts: attempts - 1, completion: completion) }
    }

    private func snapshot() -> Snapshot {
        var range: CFRange?
        if let raw = access.attribute(element, kAXSelectedTextRangeAttribute), CFGetTypeID(raw) == AXValueGetTypeID() {
            let value = raw as! AXValue
            var found = CFRange()
            if AXValueGetType(value) == .cfRange, AXValueGetValue(value, .cfRange, &found) { range = found }
        }
        return Snapshot(value: access.attribute(element, kAXValueAttribute) as? String, selection: range)
    }

    static func expectedValue(before: Snapshot, inserting text: String) -> String? {
        guard let value = before.value, let range = before.selection, range.location >= 0, range.length >= 0 else { return nil }
        let string = value as NSString
        guard range.location <= string.length, range.length <= string.length - range.location else { return nil }
        return string.replacingCharacters(in: NSRange(location: range.location, length: range.length), with: text)
    }
    private static func isUnchanged(_ before: Snapshot, _ after: Snapshot) -> Bool {
        guard let value = before.value, after.value == value else { return false }
        return before.selection.map { old in after.selection.map { old.location == $0.location && old.length == $0.length } ?? false } ?? true
    }
    private static func confirms(_ text: String, before: Snapshot, after: Snapshot) -> Bool {
        guard let expected = expectedValue(before: before, inserting: text), after.value == expected else { return false }
        if expected != before.value { return true }
        guard let old = before.selection, let new = after.selection else { return false }
        return new.length == 0 && new.location == old.location + text.utf16.count
    }
    private func finish(_ outcome: InsertionOutcome, _ completion: (InsertionOutcome) -> Void) {
        stopObserving?(); stopObserving = nil; completion(outcome)
    }
    deinit { stopObserving?() }
}
