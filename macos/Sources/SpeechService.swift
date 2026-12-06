import Foundation
import Darwin

enum AppError: LocalizedError {
    case message(String)
    var errorDescription: String? { if case .message(let text) = self { return text }; return nil }
}

final class SpeechService {
    var onReady: (() -> Void)?
    var onPartial: ((String) -> Void)?
    var onPhase: ((String) -> Void)?
    var onResult: (([String: Any]) -> Void)?
    var onError: ((String) -> Void)?
    private let queue = DispatchQueue(label: "local-th-en.speech", qos: .userInitiated)
    private let lock = NSLock()
    private var process: Process?
    private var input: FileHandle?
    private var output: FileHandle?
    private var buffer = Data()
    private var queuedBytes = 0
    private var generation = UUID()
    private var watchdog: DispatchWorkItem?

    func load(resources resourceURL: URL? = nil) {
        stop()
        let token = generation
        armTimeout(token, seconds: 240)
        queue.async { [weak self] in
            guard let self, self.isCurrent(token) else { return }
            do {
                guard let resources = resourceURL ?? Bundle.main.resourceURL else { throw AppError.message("App resources are missing.") }
                let worker = resources.appendingPathComponent("speech/local-th-en-worker")
                let process = Process(), stdin = Pipe(), stdout = Pipe()
                process.executableURL = worker
                process.arguments = [resources.appendingPathComponent("models/typhoon-nemotron-int8").path,
                                     resources.appendingPathComponent("models/whisper-tiny").path,
                                     resources.appendingPathComponent("models/chinda/ChindaMT-0.8B.Q4_K_M.gguf").path,
                                     "--server", resources.appendingPathComponent("tools/llama/llama-server").path]
                process.standardInput = stdin; process.standardOutput = stdout
                process.standardError = FileHandle.nullDevice
                process.environment = ["PATH": "/usr/bin:/bin", "HF_HUB_OFFLINE": "1", "TRANSFORMERS_OFFLINE": "1",
                                       "DO_NOT_TRACK": "1", "OMP_NUM_THREADS": "2", "PYTHONDONTWRITEBYTECODE": "1"]
                self.lock.lock()
                guard self.generation == token else { self.lock.unlock(); return }
                do { try process.run() } catch { self.lock.unlock(); throw error }
                self.process = process; self.input = stdin.fileHandleForWriting; self.output = stdout.fileHandleForReading
                self.lock.unlock()
                self.buffer.removeAll()
                let response = try self.read()
                guard response["ready"] as? Bool == true else { throw AppError.message(response["error"] as? String ?? "Cannot load bundled models.") }
                DispatchQueue.main.async { [weak self] in
                    guard let self, self.isCurrent(token) else { return }
                    self.watchdog?.cancel(); self.onReady?()
                }
            } catch { self.fail(error, token: token) }
        }
    }

    private func isCurrent(_ token: UUID) -> Bool { lock.lock(); defer { lock.unlock() }; return generation == token }

    private func read() throws -> [String: Any] {
        while true {
            if let end = buffer.firstIndex(of: 10) {
                let line = buffer.prefix(upTo: end)
                let response = try JSONSerialization.jsonObject(with: line) as? [String: Any]
                buffer.removeSubrange(...end)
                guard let response else { throw AppError.message("Invalid speech worker response.") }
                if let error = response["error"] as? String { throw AppError.message(error) }
                return response
            }
            guard let output else {
                throw AppError.message("The speech worker stopped. Choose Reload models.")
            }
            // Foundation's read(upToCount:) can wait for the entire count on a pipe.
            // A worker response is a short JSON line; POSIX read returns it immediately.
            var bytes = [UInt8](repeating: 0, count: 65536)
            let count = Darwin.read(output.fileDescriptor, &bytes, bytes.count)
            if count < 0 && errno == EINTR { continue }
            guard count > 0 else { throw AppError.message("The speech worker stopped. Choose Reload models.") }
            buffer.append(contentsOf: bytes.prefix(count))
            if buffer.count > 8_000_000 { throw AppError.message("Speech response exceeded the limit.") }
        }
    }

    private func request(_ request: [String: Any]) throws -> [String: Any] {
        guard let input else { throw AppError.message("Reload the speech models first.") }
        var data = try JSONSerialization.data(withJSONObject: request); data.append(10)
        try input.write(contentsOf: data)
        while true {
            let response = try read()
            guard response["event"] as? String != nil else { return response }
            let token = generation
            DispatchQueue.main.async { [weak self] in
                guard let self, self.isCurrent(token) else { return }
                if let partial = response["partial"] as? String { self.onPartial?(partial) }
                if let phase = response["phase"] as? String { self.onPhase?(phase) }
            }
        }
    }

    private func armTimeout(_ token: UUID, seconds: Double) {
        watchdog?.cancel()
        let work = DispatchWorkItem { [weak self] in
            guard let self, self.isCurrent(token) else { return }
            self.stop(); self.onError?("Speech processing timed out. Choose Reload models.")
        }
        watchdog = work
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds, execute: work)
    }

    private func enqueue(_ request: [String: Any], result: Bool = false, bytes: Int = 0) {
        lock.lock()
        let token = generation
        queuedBytes += bytes
        let overflow = queuedBytes > 4_000_000
        lock.unlock()
        if overflow {
            DispatchQueue.main.async { [weak self] in
                guard let self, self.isCurrent(token) else { return }
                self.stop(); self.onError?("Speech could not keep up. Reload models and try a shorter recording.")
            }
            return
        }
        queue.async { [weak self] in
            guard let self else { return }
            defer {
                self.lock.lock()
                if self.generation == token { self.queuedBytes = max(0, self.queuedBytes - bytes) }
                self.lock.unlock()
            }
            guard self.isCurrent(token) else { return }
            do {
                let response = try self.request(request)
                DispatchQueue.main.async { [weak self] in
                    guard let self, self.isCurrent(token) else { return }
                    if result { self.watchdog?.cancel(); self.onResult?(response) }
                    else if let partial = response["partial"] as? String, !partial.isEmpty { self.onPartial?(partial) }
                }
            } catch { self.fail(error, token: token) }
        }
    }

    func begin(_ mode: DictationMode, translateThai: Bool = false, translateOutput: Bool = false) {
        enqueue(["op": "start", "mode": mode.rawValue,
                 "translate_output": translateOutput || (translateThai && mode == .thai)])
    }
    func translate(_ text: String, source: DictationMode) {
        armTimeout(generation, seconds: 180)
        enqueue(["op": "translate", "text": text, "source_language": source.rawValue], result: true)
    }
    func audio(_ pcm: Data) { enqueue(["op": "audio", "pcm": pcm.base64EncodedString()], bytes: pcm.count) }
    func finish() { armTimeout(generation, seconds: 180); enqueue(["op": "finish"], result: true) }
    func cancel() { enqueue(["op": "cancel"]) }

    private func fail(_ error: Error, token: UUID) {
        DispatchQueue.main.async { [weak self] in
            guard let self, self.isCurrent(token) else { return }
            self.stop(); self.onError?(error.localizedDescription)
        }
    }

    func stop() {
        watchdog?.cancel()
        lock.lock()
        generation = UUID(); queuedBytes = 0
        let oldProcess = process; process = nil
        // Closing stdin lets an idle worker exit; terminate interrupts model inference.
        try? input?.close(); input = nil
        lock.unlock()
        if let oldProcess, oldProcess.isRunning { oldProcess.terminate() }
    }
    deinit { stop() }
}
