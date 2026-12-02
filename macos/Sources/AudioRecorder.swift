import AVFoundation

final class AudioRecorder {
    private var engine: AVAudioEngine?
    private let captureLock = NSLock()
    private var capturing = false
    var onAudio: ((Data) -> Void)?
    var onError: ((String) -> Void)?

    func start() throws {
        let engine = AVAudioEngine()
        let input = engine.inputNode
        let format = input.outputFormat(forBus: 0)
        guard format.sampleRate > 0, format.channelCount > 0,
              let output = AVAudioFormat(commonFormat: .pcmFormatInt16, sampleRate: 16000,
                                         channels: 1, interleaved: true),
              let converter = AVAudioConverter(from: format, to: output) else {
            throw AppError.message("No microphone is available. Check System Settings → Sound → Input.")
        }
        input.installTap(onBus: 0, bufferSize: 4096, format: format) { [weak self] buffer, _ in
            let capacity = AVAudioFrameCount(ceil(Double(buffer.frameLength) * 16000 / format.sampleRate) + 64)
            guard let converted = AVAudioPCMBuffer(pcmFormat: output, frameCapacity: capacity) else { return }
            var supplied = false
            var error: NSError?
            converter.convert(to: converted, error: &error) { _, status in
                if supplied { status.pointee = .noDataNow; return nil }
                supplied = true; status.pointee = .haveData; return buffer
            }
            if let error {
                DispatchQueue.main.async { self?.onError?("Microphone conversion failed: \(error.localizedDescription)") }
                return
            }
            if converted.frameLength > 0, let samples = converted.int16ChannelData {
                guard let self else { return }
                self.captureLock.lock()
                if self.capturing { self.onAudio?(Data(bytes: samples[0], count: Int(converted.frameLength) * 2)) }
                self.captureLock.unlock()
            }
        }
        self.engine = engine
        captureLock.lock(); capturing = true; captureLock.unlock()
        do { engine.prepare(); try engine.start() }
        catch { stop(); throw error }
    }

    func stop() {
        // Fence delivery before the controller queues finish/cancel in the worker.
        captureLock.lock(); capturing = false; captureLock.unlock()
        if let engine { engine.stop(); engine.inputNode.removeTap(onBus: 0) }
        engine = nil
    }
    deinit { stop() }
}
