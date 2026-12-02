import Foundation

enum DictationMode: String {
    case thai = "th", english = "en"
    var title: String { self == .thai ? "Thai" : "English" }
}

enum DictationHotkey: UInt16, CaseIterable {
    case leftControl = 59, rightControl = 62, leftOption = 58, rightOption = 61
    case leftCommand = 55, rightCommand = 54, leftShift = 56, rightShift = 60

    var title: String {
        switch self {
        case .leftControl: return "Left Control (⌃)"
        case .rightControl: return "Right Control (⌃)"
        case .leftOption: return "Left Option (⌥)"
        case .rightOption: return "Right Option (⌥)"
        case .leftCommand: return "Left Command (⌘)"
        case .rightCommand: return "Right Command (⌘)"
        case .leftShift: return "Left Shift (⇧)"
        case .rightShift: return "Right Shift (⇧)"
        }
    }
    // Physical-side flags from IOKit/hidsystem/IOLLEvent.h.
    var deviceMask: UInt64 {
        switch self {
        case .leftControl: return 0x01
        case .rightControl: return 0x2000
        case .leftOption: return 0x20
        case .rightOption: return 0x40
        case .leftCommand: return 0x08
        case .rightCommand: return 0x10
        case .leftShift: return 0x02
        case .rightShift: return 0x04
        }
    }
}

struct HotkeyConfiguration: Equatable {
    var thai: DictationHotkey = .leftControl
    var english: DictationHotkey = .leftOption
    static let defaults = HotkeyConfiguration()
    var isValid: Bool { thai != english }

    static func load(_ defaults: UserDefaults = .standard) -> Self {
        guard let thai = defaults.object(forKey: "thaiHotkey") as? Int,
              let english = defaults.object(forKey: "englishHotkey") as? Int,
              let th = DictationHotkey(rawValue: UInt16(clamping: thai)),
              let en = DictationHotkey(rawValue: UInt16(clamping: english)), th != en else { return .defaults }
        return Self(thai: th, english: en)
    }
    func save(_ defaults: UserDefaults = .standard) {
        guard isValid else { return }
        defaults.set(Int(thai.rawValue), forKey: "thaiHotkey")
        defaults.set(Int(english.rawValue), forKey: "englishHotkey")
    }
}

/// Physical keys, independent of the keyboard's input language.
struct DictationKeys {
    var configuration = HotkeyConfiguration.defaults
    private(set) var pressed: Set<UInt16> = []
    private(set) var owner: UInt16?

    mutating func handle(key: UInt16, down: Bool, enabled: Bool) -> (consumed: Bool, change: (DictationMode, Bool)?) {
        guard key == configuration.thai.rawValue || key == configuration.english.rawValue else { return (false, nil) }
        let mode: DictationMode = key == configuration.thai.rawValue ? .thai : .english
        if down {
            if pressed.contains(key) { return (true, nil) }
            guard enabled else { return (false, nil) }
            pressed.insert(key)
            if owner == nil { owner = key; return (true, (mode, true)) }
            return (true, nil)
        }
        guard pressed.remove(key) != nil else { return (false, nil) }
        if owner == key { owner = nil; return (true, (mode, false)) }
        return (true, nil)
    }

    mutating func reset() { pressed.removeAll(); owner = nil }
}

enum InsertionPolicy {
    static func allows(sameApplication: Bool, sameElement: Bool, sameSelection: Bool,
                       sameValue: Bool, writable: Bool, secure: Bool) -> Bool {
        sameApplication && sameElement && sameSelection && sameValue && writable && !secure
    }
}
