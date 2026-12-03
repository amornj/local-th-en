import Foundation

// Verify the native app's live pipe transport, including short handshake replies.
let service = SpeechService()
var completed = false
var failure: String?
var responses = 0
let modes: [DictationMode] = [.thai, .english, .thai]

func recordSilence(_ mode: DictationMode) {
    service.begin(mode, translateThai: responses == 0)
    service.audio(Data(repeating: 0, count: 32000))
    service.finish()
}

service.onReady = { recordSilence(modes[0]) }
service.onError = { failure = $0; completed = true }
service.onResult = { response in
    guard response["translation_requested"] as? Bool == (responses == 0) else {
        failure = "Translation option was lost or leaked into another recording: \(response)"; completed = true; return
    }
    guard response["text"] as? String == "" else {
        failure = "Silence returned unexpected text: \(response)"; completed = true; return
    }
    responses += 1
    if responses == modes.count { completed = true }
    else { recordSilence(modes[responses]) }
}
guard CommandLine.arguments.count == 2 else { fatalError("Pass the app's Resources directory") }
service.load(resources: URL(fileURLWithPath: CommandLine.arguments[1]))
let deadline = Date().addingTimeInterval(90)
while !completed && Date() < deadline { RunLoop.main.run(until: Date().addingTimeInterval(0.05)) }
service.stop()
guard completed, failure == nil else {
    fputs("FAIL: native speech transport: \(failure ?? "timed out")\n", stderr)
    exit(1)
}
print("PASS: native speech transport, Thai/English streaming and per-recording translation option")
