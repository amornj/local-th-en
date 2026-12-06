import AppKit

enum WorkspaceTheme {
    static let paper = NSColor(srgbRed: 16/255, green: 18/255, blue: 22/255, alpha: 1)
    static let surface = NSColor(srgbRed: 24/255, green: 26/255, blue: 32/255, alpha: 1)
    static let ink = NSColor(srgbRed: 235/255, green: 232/255, blue: 245/255, alpha: 1)
    static let muted = NSColor(srgbRed: 156/255, green: 154/255, blue: 172/255, alpha: 1)
    static let accent = NSColor(srgbRed: 193/255, green: 163/255, blue: 255/255, alpha: 1)
    static let line = NSColor(srgbRed: 48/255, green: 47/255, blue: 61/255, alpha: 1)
}

final class WorkspacePanel: NSView {
    override init(frame: NSRect) {
        super.init(frame: frame)
        wantsLayer = true; layer?.backgroundColor = WorkspaceTheme.surface.cgColor
        layer?.cornerRadius = 18; layer?.borderWidth = 1; layer?.borderColor = WorkspaceTheme.line.cgColor
    }
    required init?(coder: NSCoder) { fatalError("Not supported") }
}

final class MicrophoneButton: NSButton {
    var recording = false { didSet { needsDisplay = true; setAccessibilityLabel(recording ? "Stop recording" : "Start recording") } }
    override init(frame: NSRect) {
        super.init(frame: frame); isBordered = false; title = ""; setAccessibilityLabel("Start recording")
    }
    required init?(coder: NSCoder) { fatalError("Not supported") }
    override var intrinsicContentSize: NSSize { NSSize(width: 82, height: 82) }
    override func draw(_ dirtyRect: NSRect) {
        let circle = bounds.insetBy(dx: 5, dy: 5)
        (isEnabled ? WorkspaceTheme.accent : WorkspaceTheme.line).setFill()
        NSBezierPath(ovalIn: circle).fill()
        let icon = NSImage(systemSymbolName: recording ? "stop.fill" : "mic.fill", accessibilityDescription: nil)
        let configuration = NSImage.SymbolConfiguration(pointSize: 28, weight: .medium)
            .applying(NSImage.SymbolConfiguration(paletteColors: [WorkspaceTheme.paper]))
        let configured = icon?.withSymbolConfiguration(configuration)
        configured?.draw(in: NSRect(x: bounds.midX - 15, y: bounds.midY - 18, width: 30, height: 36))
        if window?.firstResponder === self {
            WorkspaceTheme.ink.setStroke(); let ring = NSBezierPath(ovalIn: bounds.insetBy(dx: 1, dy: 1)); ring.lineWidth = 2; ring.stroke()
        }
    }
}
