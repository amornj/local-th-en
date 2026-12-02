import Foundation

func check(_ condition: @autoclosure () -> Bool, _ message: String) {
    if !condition() { fatalError(message) }
}
var keys = DictationKeys()
check(!keys.handle(key: 55, down: true, enabled: true).consumed, "Left Command remains available")
check(!keys.handle(key: 61, down: true, enabled: true).consumed, "Unassigned Right Option remains available")
check(!keys.handle(key: 59, down: true, enabled: false).consumed, "Paused keys pass through")
var result = keys.handle(key: 59, down: true, enabled: true)
check(result.consumed && result.change?.0 == .thai && result.change?.1 == true, "Left Control starts Thai")
check(keys.handle(key: 59, down: true, enabled: true).change == nil, "Repeated press ignored")
check(keys.handle(key: 58, down: true, enabled: true).change == nil, "Second language cannot steal recording")
check(keys.handle(key: 58, down: false, enabled: true).change == nil, "Non-owner release cannot finish recording")
result = keys.handle(key: 59, down: false, enabled: false)
check(result.consumed && result.change?.0 == .thai && result.change?.1 == false, "Release always finishes owner")
result = keys.handle(key: 58, down: true, enabled: true)
check(result.change?.0 == .english && result.change?.1 == true, "Left Option starts English")
result = keys.handle(key: 58, down: false, enabled: true)
check(result.change?.0 == .english && result.change?.1 == false, "Left Option release finishes English")
_ = keys.handle(key: 59, down: true, enabled: true)
keys.reset()
check(keys.pressed.isEmpty && keys.owner == nil, "Sleep/interruption clears ownership")
for hotkey in DictationHotkey.allCases {
    let other: DictationHotkey = hotkey == .leftOption ? .leftControl : .leftOption
    keys.configuration = HotkeyConfiguration(thai: hotkey, english: other)
    check(keys.handle(key: hotkey.rawValue, down: true, enabled: true).change?.0 == .thai, "Each selectable key starts Thai")
    check(keys.handle(key: hotkey.rawValue, down: false, enabled: true).change?.1 == false, "Each selectable key releases")
}
let suite = "com.amornj.localthen.tests.\(UUID().uuidString)"
let preferences = UserDefaults(suiteName: suite)!
check(HotkeyConfiguration.load(preferences) == .defaults, "Fresh settings use Left Control and Left Option")
let custom = HotkeyConfiguration(thai: .rightControl, english: .rightOption)
custom.save(preferences)
check(HotkeyConfiguration.load(preferences) == custom, "Custom keys persist")
preferences.set(Int(DictationHotkey.rightControl.rawValue), forKey: "englishHotkey")
check(HotkeyConfiguration.load(preferences) == .defaults, "Duplicate saved keys recover to defaults")
preferences.removePersistentDomain(forName: suite)
for failure in 0..<6 {
    var flags = [true, true, true, true, true, false]
    flags[failure].toggle()
    check(!InsertionPolicy.allows(sameApplication: flags[0], sameElement: flags[1], sameSelection: flags[2],
                                 sameValue: flags[3], writable: flags[4], secure: flags[5]), "Changed/secure target excluded")
}
check(InsertionPolicy.allows(sameApplication: true, sameElement: true, sameSelection: true,
                             sameValue: true, writable: true, secure: false), "Unchanged writable target allowed")
print("PASS: configurable hotkeys, Left Control/Option defaults, persistence, overlap, pause, release and insertion policy")
