import AppKit

let directory = URL(fileURLWithPath: CommandLine.arguments[1])
try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
for size in [16, 32, 128, 256, 512] {
    for scale in [1, 2] {
        let pixels = size * scale
        let image = NSImage(size: NSSize(width: pixels, height: pixels))
        image.lockFocus()
        let p = CGFloat(pixels)
        NSColor(calibratedRed: 0.08, green: 0.18, blue: 0.28, alpha: 1).setFill()
        NSBezierPath(roundedRect: NSRect(x: p * 0.06, y: p * 0.06, width: p * 0.88, height: p * 0.88),
                     xRadius: p * 0.20, yRadius: p * 0.20).fill()
        NSColor(calibratedRed: 0.38, green: 0.90, blue: 0.77, alpha: 1).setFill()
        NSBezierPath(roundedRect: NSRect(x: p * 0.39, y: p * 0.40, width: p * 0.22, height: p * 0.38),
                     xRadius: p * 0.11, yRadius: p * 0.11).fill()
        let stem = NSBezierPath(); stem.lineWidth = p * 0.045; stem.lineCapStyle = .round
        stem.move(to: NSPoint(x: p * 0.30, y: p * 0.53))
        stem.curve(to: NSPoint(x: p * 0.70, y: p * 0.53),
                   controlPoint1: NSPoint(x: p * 0.30, y: p * 0.20), controlPoint2: NSPoint(x: p * 0.70, y: p * 0.20))
        stem.move(to: NSPoint(x: p * 0.50, y: p * 0.29)); stem.line(to: NSPoint(x: p * 0.50, y: p * 0.20))
        stem.move(to: NSPoint(x: p * 0.39, y: p * 0.20)); stem.line(to: NSPoint(x: p * 0.61, y: p * 0.20))
        NSColor.white.setStroke(); stem.stroke()
        image.unlockFocus()
        let representation = NSBitmapImageRep(data: image.tiffRepresentation!)!
        let name = "icon_\(size)x\(size)\(scale == 2 ? "@2x" : "").png"
        try representation.representation(using: .png, properties: [:])!.write(to: directory.appendingPathComponent(name))
    }
}
