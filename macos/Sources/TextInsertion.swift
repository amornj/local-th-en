import AppKit
import ApplicationServices

/// A capture-time snapshot. Never insert into a changed destination or secure field.
final class TextDestination {
    private let pid: pid_t
    private let element: AXUIElement
    private let selection: CFTypeRef
    private let value: String

    private static func attribute(_ element: AXUIElement, _ name: String) -> CFTypeRef? {
        var result: CFTypeRef?
        guard AXUIElementCopyAttributeValue(element, name as CFString, &result) == .success else { return nil }
        return result
    }

    private static func focused(_ pid: pid_t) -> AXUIElement? {
        guard let result = attribute(AXUIElementCreateApplication(pid), kAXFocusedUIElementAttribute),
              CFGetTypeID(result) == AXUIElementGetTypeID() else { return nil }
        return (result as! AXUIElement)
    }

    private static func usable(_ element: AXUIElement) -> Bool {
        let role = attribute(element, kAXRoleAttribute) as? String ?? ""
        let subrole = attribute(element, kAXSubroleAttribute) as? String ?? ""
        var settable: DarwinBoolean = false
        return role != "AXSecureTextField" && subrole != kAXSecureTextFieldSubrole &&
            AXUIElementIsAttributeSettable(element, kAXSelectedTextAttribute as CFString, &settable) == .success &&
            settable.boolValue && (attribute(element, kAXEnabledAttribute) as? Bool ?? true)
    }

    static func capture() -> TextDestination? {
        guard AXIsProcessTrusted(), let app = NSWorkspace.shared.frontmostApplication,
              app.processIdentifier != ProcessInfo.processInfo.processIdentifier,
              let element = focused(app.processIdentifier), usable(element),
              let selection = attribute(element, kAXSelectedTextRangeAttribute),
              let value = attribute(element, kAXValueAttribute) as? String else { return nil }
        return TextDestination(pid: app.processIdentifier, element: element, selection: selection, value: value)
    }

    private init(pid: pid_t, element: AXUIElement, selection: CFTypeRef, value: String) {
        self.pid = pid; self.element = element; self.selection = selection; self.value = value
    }

    func insert(_ text: String) -> Bool {
        guard let current = Self.focused(pid), let range = Self.attribute(current, kAXSelectedTextRangeAttribute) else { return false }
        let allowed = InsertionPolicy.allows(
            sameApplication: NSWorkspace.shared.frontmostApplication?.processIdentifier == pid,
            sameElement: CFEqual(current, element), sameSelection: CFEqual(range, selection),
            sameValue: Self.attribute(current, kAXValueAttribute) as? String == value,
            writable: Self.usable(current), secure: false)
        guard allowed else { return false }
        return AXUIElementSetAttributeValue(current, kAXSelectedTextAttribute as CFString, text as CFString) == .success
    }
}
