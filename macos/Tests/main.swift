import Foundation

func check(_ condition: @autoclosure () -> Bool, _ message: String) {
    if !condition() { fatalError(message) }
}
var keys = DictationKeys()
check(!keys.handle(key: 55, down: true, enabled: true).consumed, "Left Command remains available")
check(!keys.handle(key: 58, down: true, enabled: true).consumed, "Left Option remains available")
check(!keys.handle(key: 54, down: true, enabled: false).consumed, "Paused keys pass through")
var result = keys.handle(key: 54, down: true, enabled: true)
check(result.consumed && result.change?.0 == .thai && result.change?.1 == true, "Right Command starts Thai")
check(keys.handle(key: 54, down: true, enabled: true).change == nil, "Repeated press ignored")
check(keys.handle(key: 61, down: true, enabled: true).change == nil, "Second language cannot steal recording")
check(keys.handle(key: 61, down: false, enabled: true).change == nil, "Non-owner release cannot finish recording")
result = keys.handle(key: 54, down: false, enabled: false)
check(result.consumed && result.change?.0 == .thai && result.change?.1 == false, "Release always finishes owner")
result = keys.handle(key: 61, down: true, enabled: true)
check(result.change?.0 == .english && result.change?.1 == true, "Right Option starts English")
result = keys.handle(key: 61, down: false, enabled: true)
check(result.change?.0 == .english && result.change?.1 == false, "Right Option release finishes English")
_ = keys.handle(key: 54, down: true, enabled: true)
keys.reset()
check(keys.pressed.isEmpty && keys.owner == nil, "Sleep/interruption clears ownership")
for failure in 0..<6 {
    var flags = [true, true, true, true, true, false]
    flags[failure].toggle()
    check(!InsertionPolicy.allows(sameApplication: flags[0], sameElement: flags[1], sameSelection: flags[2],
                                 sameValue: flags[3], writable: flags[4], secure: flags[5]), "Changed/secure target excluded")
}
check(InsertionPolicy.allows(sameApplication: true, sameElement: true, sameSelection: true,
                             sameValue: true, writable: true, secure: false), "Unchanged writable target allowed")
print("PASS: right-side key ownership, overlap, pause, release, interruption, insertion policy")
