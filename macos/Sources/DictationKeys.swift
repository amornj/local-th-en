import Foundation

enum DictationMode: String {
    case thai = "th", english = "en"
    var title: String { self == .thai ? "Thai" : "English" }
}

/// Physical right-side keys, independent of the keyboard's input language.
struct DictationKeys {
    static let rightCommand: UInt16 = 54
    static let rightOption: UInt16 = 61
    private(set) var pressed: Set<UInt16> = []
    private(set) var owner: UInt16?

    mutating func handle(key: UInt16, down: Bool, enabled: Bool) -> (consumed: Bool, change: (DictationMode, Bool)?) {
        guard key == Self.rightCommand || key == Self.rightOption else { return (false, nil) }
        let mode: DictationMode = key == Self.rightCommand ? .thai : .english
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
