import AppKit
import CoreText

enum Brand {
    /// The same cyan as the Windows tray icon.
    static let cyan = NSColor(srgbRed: 0, green: 168 / 255, blue: 1, alpha: 1)
}

/// Every icon is drawn in code, so there are no image files to load and each one is sharp at any scale.
enum Icons {
    /// Menu bar glyph. On: filled cyan with a white A. Off: a template outline that macOS tints for the menu bar.
    static func menuBar(on: Bool) -> NSImage {
        let image = NSImage(size: NSSize(width: 17, height: 17), flipped: false) { rect in
            draw(in: rect, on: on, ink: .black)
            return true
        }
        image.isTemplate = !on
        return image
    }

    /// Glyph for windows and the alert, drawn in the current appearance's label colour when off.
    static func glyph(on: Bool, size: CGFloat) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: false) { rect in
            draw(in: rect, on: on, ink: .labelColor)
            return true
        }
    }

    static func draw(in rect: NSRect, on: Bool, ink: NSColor) {
        let size = min(rect.width, rect.height)
        let pad = max(1, size * 0.06)
        let box = rect.insetBy(dx: pad, dy: pad)
        let radius = size * 0.22
        if on {
            Brand.cyan.setFill()
            NSBezierPath(roundedRect: box, xRadius: radius, yRadius: radius).fill()
        } else {
            let stroke = max(1.25, size * 0.08)
            let inset = box.insetBy(dx: stroke / 2, dy: stroke / 2)
            let path = NSBezierPath(roundedRect: inset, xRadius: radius - stroke / 2, yRadius: radius - stroke / 2)
            path.lineWidth = stroke
            ink.setStroke()
            path.stroke()
        }
        fillLetter("A", in: box, capHeight: size * 0.52, color: on ? .white : ink)
    }

    /// Fills a letter centred on its real outline, not the font's line box.
    static func fillLetter(_ text: String, in box: NSRect, capHeight: CGFloat, color: NSColor) {
        guard let ctx = NSGraphicsContext.current?.cgContext,
              let path = letterPath(text) else { return }
        let b = path.boundingBoxOfPath
        let scale = capHeight / b.height
        var t = CGAffineTransform(translationX: box.midX, y: box.midY)
            .scaledBy(x: scale, y: scale)
            .translatedBy(x: -b.midX, y: -b.midY)
        guard let placed = path.copy(using: &t) else { return }
        ctx.saveGState()
        ctx.setFillColor(color.cgColor)
        ctx.addPath(placed)
        ctx.fillPath()
        ctx.restoreGState()
    }

    private static var letterCache: [String: CGPath] = [:]

    private static func letterPath(_ text: String) -> CGPath? {
        if let cached = letterCache[text] { return cached }
        let font = CTFontCreateWithName("SF Pro Rounded Bold" as CFString, 100, nil)
        let base = NSFont.systemFont(ofSize: 100, weight: .bold) as CTFont
        let use = CTFontCopyPostScriptName(font) as String == "SFProRounded-Bold" ? font : base
        var chars = Array(text.utf16)
        var glyphs = [CGGlyph](repeating: 0, count: chars.count)
        guard CTFontGetGlyphsForCharacters(use, &chars, &glyphs, chars.count),
              let path = CTFontCreatePathForGlyph(use, glyphs[0], nil) else { return nil }
        letterCache[text] = path
        return path
    }

    // MARK: App icon

    /// The Dock and Finder icon: a cyan squircle on the macOS icon grid with a large white A.
    static func appIcon(pixels: CGFloat) -> NSBitmapImageRep? {
        guard let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(pixels), pixelsHigh: Int(pixels),
                                         bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                         colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0) else { return nil }
        rep.size = NSSize(width: pixels, height: pixels)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        let s = pixels / 1024
        let body = NSRect(x: 100 * s, y: 100 * s, width: 824 * s, height: 824 * s)
        let shape = NSBezierPath(roundedRect: body, xRadius: 185 * s, yRadius: 185 * s)

        let shadow = NSShadow()
        shadow.shadowColor = NSColor.black.withAlphaComponent(0.28)
        shadow.shadowBlurRadius = 24 * s
        shadow.shadowOffset = NSSize(width: 0, height: -10 * s)
        NSGraphicsContext.saveGraphicsState()
        shadow.set()
        NSColor(srgbRed: 0, green: 0.55, blue: 0.86, alpha: 1).setFill()
        shape.fill()
        NSGraphicsContext.restoreGraphicsState()

        let gradient = NSGradient(starting: NSColor(srgbRed: 0.22, green: 0.78, blue: 1, alpha: 1),
                                  ending: NSColor(srgbRed: 0, green: 0.5, blue: 0.86, alpha: 1))
        gradient?.draw(in: shape, angle: -90)
        fillLetter("A", in: body, capHeight: 430 * s, color: .white)
        NSGraphicsContext.restoreGraphicsState()
        return rep
    }

    /// `--export-icon DIR` writes the iconset PNGs that iconutil turns into AppIcon.icns.
    static func exportIconset(to dir: String) -> Int32 {
        try? FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
        for base in [16, 32, 128, 256, 512] {
            for scale in [1, 2] {
                let px = CGFloat(base * scale)
                let name = scale == 1 ? "icon_\(base)x\(base).png" : "icon_\(base)x\(base)@2x.png"
                guard let rep = appIcon(pixels: px), let data = rep.representation(using: .png, properties: [:]) else { return 1 }
                try? data.write(to: URL(fileURLWithPath: dir).appendingPathComponent(name))
            }
        }
        return 0
    }
}
