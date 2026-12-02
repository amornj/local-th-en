import AppKit
import ApplicationServices

/// The OS boundary is injectable so cursor checks and paste fallback can be tested
/// without changing another app's documents or needing microphone permission.
protocol TextInsertionAccess: AnyObject {
    var trusted: Bool { get }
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
    func paste(_ text: String, to pid: pid_t, keepClipboard: Bool, completion: @escaping (Bool) -> Void)
}

/// A temporary paste restores every available format, and never overwrites a
/// newer copy made by the user while the target app is handling the paste.
final class PasteboardLease {
    private let board: NSPasteboard
    private let previous: [NSPasteboardItem]?
    private let change: Int

    init?(_ text: String, keep: Bool, board: NSPasteboard = .general) {
        self.board = board
        previous = keep ? nil : (board.pasteboardItems ?? []).map { item in
            let saved = NSPasteboardItem()
            for type in item.types { if let data = item.data(forType: type) { saved.setData(data, forType: type) } }
            return saved
        }
        board.clearContents()
        guard board.setString(text, forType: .string) else {
            if let previous, !previous.isEmpty { board.writeObjects(previous) }
            return nil
        }
        change = board.changeCount
    }
    func restoreIfUnchanged() {
        guard let previous, board.changeCount == change else { return }
        board.clearContents()
        if !previous.isEmpty { board.writeObjects(previous) }
    }
}

final class MacTextInsertionAccess: TextInsertionAccess {
    static let shared = MacTextInsertionAccess()
    var trusted: Bool { AXIsProcessTrusted() }
    var ownPID: pid_t { ProcessInfo.processInfo.processIdentifier }
    var frontmostPID: pid_t? { NSWorkspace.shared.frontmostApplication?.processIdentifier }
    var modifiersReleased: Bool {
        CGEventSource.flagsState(.combinedSessionState)
            .intersection([.maskCommand, .maskControl, .maskAlternate, .maskShift]).isEmpty
    }

    func prepare(_ pid: pid_t) {
        let app = AXUIElementCreateApplication(pid)
        AXUIElementSetMessagingTimeout(app, 0.3)
        // Chromium/Electron expose the editor only after an assistive client asks.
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
        return (result as! AXUIElement)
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
        // A click or keystroke in another app invalidates even editors that don't
        // expose a readable cursor. Local Record/Stop button clicks are excluded.
        let monitor = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown]) { _ in changed() }
        return { if let monitor { NSEvent.removeMonitor(monitor) } }
    }
    func after(_ delay: TimeInterval, _ action: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + delay, execute: action)
    }
    func paste(_ text: String, to pid: pid_t, keepClipboard: Bool, completion: @escaping (Bool) -> Void) {
        guard frontmostPID == pid, CGPreflightPostEventAccess(),
              let source = CGEventSource(stateID: .privateState),
              let down = CGEvent(keyboardEventSource: source, virtualKey: 9, keyDown: true),
              let up = CGEvent(keyboardEventSource: source, virtualKey: 9, keyDown: false) else { completion(false); return }
        guard let lease = PasteboardLease(text, keep: keepClipboard) else { completion(false); return }
        down.flags = .maskCommand; up.flags = .maskCommand
        // Route only to the validated app. No Enter, Return or global shortcut.
        down.postToPid(pid); up.postToPid(pid)
        after(0.6) {
            lease.restoreIfUnchanged()
            completion(true)
        }
    }
}

/// Validate again after returning button recordings to their original app, and
/// immediately before sending either write method.
final class TextDestination {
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
                        using access: TextInsertionAccess = MacTextInsertionAccess.shared) -> TextDestination? {
        guard access.trusted, let pid = requestedPID ?? access.frontmostPID, pid != access.ownPID else { return nil }
        access.prepare(pid)
        guard let element = access.focused(pid), usable(element, access: access) else { return nil }
        return TextDestination(pid: pid, element: element, allowReturnFromApp: allowReturnFromApp, access: access)
    }

    private static func usable(_ element: AXUIElement, access: TextInsertionAccess) -> Bool {
        guard access.attribute(element, kAXEnabledAttribute) as? Bool != false,
              access.attribute(element, "AXEditable") as? Bool != false,
              access.attribute(element, "AXReadOnly") as? Bool != true else { return false }
        // Some browser trees put a secure text node inside a wrapper.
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

    private func unchanged() -> Bool {
        guard access.trusted, !invalidated, let current = access.focused(pid) else { return false }
        let sameSelection = selection.map { old in access.attribute(current, selectionAttribute).map { CFEqual(old, $0) } ?? false } ?? true
        let sameValue = value.map { old in access.attribute(current, kAXValueAttribute).map { CFEqual(old, $0) } ?? false } ?? true
        return InsertionPolicy.allows(sameApplication: true, sameElement: CFEqual(current, element),
            sameSelection: sameSelection, sameValue: sameValue, writable: Self.usable(current, access: access), secure: false)
    }

    func insert(_ text: String, keepClipboard: Bool, completion: @escaping (Bool) -> Void) {
        guard !text.isEmpty, unchanged() else { completion(false); return }
        if access.frontmostPID == pid { write(text, keepClipboard: keepClipboard, attempts: 10, completion: completion); return }
        // Only a button session may return from our own window. Never steal
        // focus after the user switches to an unrelated app.
        guard allowReturnFromApp, access.frontmostPID == access.ownPID, access.activate(pid) else { completion(false); return }
        access.after(0.15) { self.write(text, keepClipboard: keepClipboard, attempts: 10, completion: completion) }
    }

    private func write(_ text: String, keepClipboard: Bool, attempts: Int, completion: @escaping (Bool) -> Void) {
        guard access.frontmostPID == pid, unchanged() else { completion(false); return }
        guard access.modifiersReleased else {
            guard attempts > 0 else { completion(false); return }
            access.after(0.1) { self.write(text, keepClipboard: keepClipboard, attempts: attempts - 1, completion: completion) }
            return
        }
        if access.settable(element, kAXSelectedTextAttribute) {
            let result = access.set(element, kAXSelectedTextAttribute, text as CFString)
            if result == .success { stopObserving?(); stopObserving = nil; completion(true); return }
            // A call may time out after applying the edit. Recheck before paste
            // so a partial success cannot insert twice.
            guard unchanged(), result == .attributeUnsupported || result == .notImplemented ||
                (value != nil && selection != nil) else { completion(false); return }
        }
        stopObserving?(); stopObserving = nil
        access.paste(text, to: pid, keepClipboard: keepClipboard, completion: completion)
    }

    deinit { stopObserving?() }
}
