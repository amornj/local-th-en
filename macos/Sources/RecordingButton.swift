import AppKit
import QuartzCore

/// The active language pulses until capture ends, for clicks and global hotkeys.
final class RecordingButton: NSButton {
    private(set) var recording = false
    private var pulseLayer: CALayer?
    private let idleTitle: String
    private let activeTitle: String

    init(language: String) {
        idleTitle = "Record \(language)"; activeTitle = "● Stop \(language)"
        super.init(frame: .zero)
        title = idleTitle; bezelStyle = .rounded
        setButtonType(.momentaryPushIn)
        wantsLayer = true
        setAccessibilityLabel(idleTitle)
    }
    required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

    func setRecording(_ active: Bool) {
        guard recording != active else { return }
        recording = active; title = active ? activeTitle : idleTitle
        setAccessibilityLabel(title)
        setAccessibilityValue(active ? "Recording" : "Idle")
        if active {
            let glow = CALayer()
            glow.backgroundColor = NSColor.systemRed.withAlphaComponent(0.6).cgColor
            glow.cornerRadius = 6; glow.borderWidth = 2; glow.borderColor = NSColor.systemRed.cgColor
            glow.frame = bounds.insetBy(dx: 1, dy: 1)
            layer?.addSublayer(glow); pulseLayer = glow
            if !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
                let pulse = CABasicAnimation(keyPath: "opacity")
                pulse.fromValue = 0.25; pulse.toValue = 0.85; pulse.duration = 0.65
                pulse.autoreverses = true; pulse.repeatCount = .infinity
                pulse.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
                glow.add(pulse, forKey: "recordingPulse")
            }
        } else {
            pulseLayer?.removeAllAnimations(); pulseLayer?.removeFromSuperlayer(); pulseLayer = nil
        }
        needsDisplay = true
    }

    override func layout() {
        super.layout()
        CATransaction.begin(); CATransaction.setDisableActions(true)
        pulseLayer?.frame = bounds.insetBy(dx: 1, dy: 1)
        CATransaction.commit()
    }
}
