import Foundation
let resources = FileManager.default.temporaryDirectory.appendingPathComponent("local-th-en-transport-\(UUID().uuidString)")
let directory = resources.appendingPathComponent("speech")
try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
defer { try? FileManager.default.removeItem(at: resources) }
let worker = directory.appendingPathComponent("local-th-en-worker")
let script = """
#!/bin/sh
printf '%s\\n' '{"ready":true}'
while IFS= read -r line; do
  case "$line" in
    *'"finish"'*)
      printf '%s\\n' '{"event":"recognized","partial":"raw Whisper text","phase":"Cleaning…"}'
      printf '%s\\n' '{"text":"Clean text.","cleaned":true}' ;;
    *'"start"'*) printf '%s\\n' '{"started":true}' ;;
    *) printf '%s\\n' '{"partial":"draft text"}' ;;
  esac
done
"""
try script.write(to: worker, atomically: true, encoding: .utf8)
try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: worker.path)
let service = SpeechService()
var events: [String] = []
var finished = false
var failure: String?
service.onReady = { service.begin(.english); service.audio(Data([0,0])); service.finish() }
service.onPartial = { events.append($0) }
service.onPhase = { events.append($0) }
service.onResult = { response in
    guard response["text"] as? String == "Clean text." else { failure = "Unexpected completion"; finished = true; return }
    if events != ["draft text", "raw Whisper text", "Cleaning…"] { failure = "Preview order lost: \(events)" }
    finished = true
}
service.onError = { failure = $0; finished = true }
service.load(resources: resources)
let deadline = Date().addingTimeInterval(10)
while !finished && Date() < deadline { RunLoop.main.run(until: Date().addingTimeInterval(0.02)) }
service.stop()
guard finished, failure == nil else { fatalError(failure ?? "Transport timed out") }
print("PASS: native pipe delivers live preview and final recognition before cleanup completion")
