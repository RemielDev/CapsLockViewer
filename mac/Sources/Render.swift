import AppKit

/// `--render DIR`: draws the settings window and the alert in light and dark to PNGs, without showing anything.
enum Render {
    static func run(to dir: String) -> Int32 {
        try? FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
        for (name, look) in [("light", NSAppearance.Name.aqua), ("dark", .darkAqua)] {
            guard let appearance = NSAppearance(named: look) else { return 1 }
            NSApp.appearance = appearance
            appearance.performAsCurrentDrawingAppearance {
                let s = SettingsWindow()
                s.window.appearance = appearance
                s.refresh(capsOn: true)
                save(s.window.contentView!, to: "\(dir)/settings-\(name).png", fill: .windowBackgroundColor)
                for on in [true, false] {
                    let view = AlertPanel().snapshotView(on: on)
                    view.appearance = appearance
                    save(view, to: "\(dir)/alert-\(on ? "on" : "off")-\(name).png",
                         fill: name == "dark" ? NSColor(white: 0.16, alpha: 0.96) : NSColor(white: 0.97, alpha: 0.96))
                }
            }
        }
        return 0
    }

    private static func save(_ view: NSView, to path: String, fill: NSColor) {
        view.layoutSubtreeIfNeeded()
        let bounds = view.bounds
        guard let rep = view.bitmapImageRepForCachingDisplay(in: bounds) else { return }
        // Visual effect views do not draw off screen, so paint their colour behind first.
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        fill.setFill()
        let radius = view.layer?.cornerRadius ?? 0
        NSBezierPath(roundedRect: bounds, xRadius: radius, yRadius: radius).fill()
        NSGraphicsContext.restoreGraphicsState()
        view.cacheDisplay(in: bounds, to: rep)
        try? rep.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: path))
    }
}
