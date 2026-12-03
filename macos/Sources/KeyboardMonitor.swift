import AppKit
import ApplicationServices

final class KeyboardMonitor {
    var enabled = false
    var changed: ((DictationMode, Bool) -> Void)?
    var interrupted: (() -> Void)?
    private var tap: CFMachPort?
    private var source: CFRunLoopSource?
    private var keys = DictationKeys()

    func configure(_ configuration: HotkeyConfiguration) {
        keys.reset(); keys.configuration = configuration
    }

    @discardableResult func start() -> Bool {
        if tap != nil { return true }
        let types: [CGEventType] = [.flagsChanged, .keyDown, .keyUp, .leftMouseDown, .leftMouseUp,
                                    .rightMouseDown, .rightMouseUp, .otherMouseDown, .otherMouseUp, .scrollWheel]
        let mask = types.reduce(CGEventMask(0)) { $0 | (CGEventMask(1) << $1.rawValue) }
        tap = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap,
                               options: .defaultTap, eventsOfInterest: mask, callback: { _, type, event, context in
            guard let context else { return Unmanaged.passUnretained(event) }
            return Unmanaged<KeyboardMonitor>.fromOpaque(context).takeUnretainedValue().receive(type, event)
        }, userInfo: Unmanaged.passUnretained(self).toOpaque())
        guard let tap else { return false }
        source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        return true
    }

    private func receive(_ type: CGEventType, _ event: CGEvent) -> Unmanaged<CGEvent>? {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            keys.reset()
            interrupted?()
            if let tap { CGEvent.tapEnable(tap: tap, enable: true) }
            return Unmanaged.passUnretained(event)
        }
        if InsertionEvents.isOwn(event) { return Unmanaged.passUnretained(event) }
        let key = UInt16(event.getIntegerValueField(.keyboardEventKeycode))
        if type == .flagsChanged, let hotkey = DictationHotkey(rawValue: key) {
            let result = keys.handle(key: key, down: event.flags.rawValue & hotkey.deviceMask != 0, enabled: enabled)
            if let (mode, down) = result.change { changed?(mode, down) }
            if result.consumed { return nil }
        }
        // Clear reserved modifiers while preserving an unreserved opposite-side key.
        var flags = event.flags
        let pairs: [(DictationHotkey, DictationHotkey, CGEventFlags)] = [
            (.leftControl, .rightControl, .maskControl), (.leftOption, .rightOption, .maskAlternate),
            (.leftCommand, .rightCommand, .maskCommand), (.leftShift, .rightShift, .maskShift)]
        for (left, right, aggregate) in pairs {
            let reservedLeft = keys.pressed.contains(left.rawValue)
            let reservedRight = keys.pressed.contains(right.rawValue)
            let freeLeftDown = !reservedLeft && flags.rawValue & left.deviceMask != 0
            let freeRightDown = !reservedRight && flags.rawValue & right.deviceMask != 0
            if (reservedLeft || reservedRight) && !freeLeftDown && !freeRightDown { flags.remove(aggregate) }
        }
        event.flags = flags
        return Unmanaged.passUnretained(event)
    }

    func stop() {
        enabled = false
        keys.reset()
        if let tap { CGEvent.tapEnable(tap: tap, enable: false); CFMachPortInvalidate(tap) }
        if let source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        tap = nil; source = nil
    }
    deinit { stop() }
}
