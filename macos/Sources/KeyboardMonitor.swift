import AppKit
import ApplicationServices

final class KeyboardMonitor {
    var enabled = false
    var changed: ((DictationMode, Bool) -> Void)?
    var interrupted: (() -> Void)?
    private var tap: CFMachPort?
    private var source: CFRunLoopSource?
    private var keys = DictationKeys()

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
        let key = UInt16(event.getIntegerValueField(.keyboardEventKeycode))
        if type == .flagsChanged {
            // NX_DEVICERCMDKEYMASK / NX_DEVICERALTKEYMASK. Aggregate flags cannot
            // distinguish releasing the right key while the left one stays down.
            let deviceMask: UInt64 = key == DictationKeys.rightCommand ? 0x10 : 0x40
            let result = keys.handle(key: key, down: event.flags.rawValue & deviceMask != 0, enabled: enabled)
            if let (mode, down) = result.change { changed?(mode, down) }
            if result.consumed { return nil }
        }
        // Clear the reserved modifier on subsequent events, preserving physical left modifiers.
        var flags = event.flags
        if keys.pressed.contains(DictationKeys.rightCommand), flags.rawValue & 0x08 == 0 {
            flags.remove(.maskCommand)
        }
        if keys.pressed.contains(DictationKeys.rightOption), flags.rawValue & 0x20 == 0 {
            flags.remove(.maskAlternate)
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
