import AppKit

/// The on-screen alert: a pill that fades in on the screen under the pointer, holds, then fades out.
/// It never takes focus, clicks pass through it, and it is released between alerts so idle memory stays low.
final class AlertPanel {
    private var panel: NSPanel?
    private var icon: NSImageView?
    private var chip: NSView?
    private var chipLabel: NSTextField?
    private var generation = 0

    private let size = NSSize(width: 236, height: 56)

    func show(on: Bool, position: AlertPosition) {
        let panel = self.panel ?? make()
        generation += 1
        let mine = generation

        icon?.image = Icons.glyph(on: on, size: 30)
        chipLabel?.stringValue = on ? "ON" : "OFF"
        chipLabel?.textColor = on ? .white : .secondaryLabelColor
        chip?.layer?.backgroundColor = on ? Brand.cyan.cgColor : NSColor.labelColor.withAlphaComponent(0.12).cgColor

        let screen = NSScreen.screens.first { NSMouseInRect(NSEvent.mouseLocation, $0.frame, false) } ?? NSScreen.main
        if let visible = screen?.visibleFrame {
            let x = visible.midX - size.width / 2
            let y: CGFloat
            switch position {
            case .top: y = visible.maxY - size.height - 40
            case .center: y = visible.midY - size.height / 2
            case .bottom: y = visible.minY + 72
            }
            let origin = Soak.quiet ? NSPoint(x: -20000, y: -20000) : NSPoint(x: x.rounded(), y: y.rounded())
            panel.setFrame(NSRect(origin: origin, size: size), display: true)
        }

        if !panel.isVisible { panel.alphaValue = 0 }
        panel.orderFrontRegardless()
        NSAnimationContext.runAnimationGroup { ctx in
            ctx.duration = 0.12
            panel.animator().alphaValue = 1
        }

        DispatchQueue.main.asyncAfter(deadline: .now() + 1.45) { [weak self] in
            guard let self, self.generation == mine, let panel = self.panel else { return }
            NSAnimationContext.runAnimationGroup({ ctx in
                ctx.duration = 0.25
                panel.animator().alphaValue = 0
            }, completionHandler: { [weak self] in
                guard let self, self.generation == mine else { return }
                self.release()
            })
        }
    }

    /// The alert's content, laid out for a snapshot. Used by --render.
    func snapshotView(on: Bool) -> NSView {
        let panel = make()
        icon?.image = Icons.glyph(on: on, size: 30)
        chipLabel?.stringValue = on ? "ON" : "OFF"
        chipLabel?.textColor = on ? .white : .secondaryLabelColor
        chip?.layer?.backgroundColor = on ? Brand.cyan.cgColor : NSColor.labelColor.withAlphaComponent(0.12).cgColor
        return panel.contentView!
    }

    private func release() {
        panel?.orderOut(nil)
        panel?.contentView = nil
        panel = nil
        icon = nil
        chip = nil
        chipLabel = nil
        Memory.giveBack(after: 2)
    }

    private func make() -> NSPanel {
        let panel = NSPanel(contentRect: NSRect(origin: .zero, size: size),
                            styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: true)
        panel.isReleasedWhenClosed = false
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.ignoresMouseEvents = true
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = true
        panel.hidesOnDeactivate = false

        let blur = NSVisualEffectView(frame: NSRect(origin: .zero, size: size))
        blur.material = .hudWindow
        blur.blendingMode = .behindWindow
        blur.state = .active
        blur.wantsLayer = true
        blur.layer?.cornerRadius = size.height / 2
        blur.layer?.masksToBounds = true
        blur.layer?.borderWidth = 0.5
        blur.layer?.borderColor = NSColor.white.withAlphaComponent(0.12).cgColor

        let icon = NSImageView(frame: NSRect(x: 13, y: 13, width: 30, height: 30))
        icon.imageScaling = .scaleProportionallyUpOrDown

        let name = NSTextField(labelWithString: "Caps Lock")
        name.font = .systemFont(ofSize: 15, weight: .semibold)
        name.textColor = .labelColor
        name.sizeToFit()
        name.frame.origin = NSPoint(x: 55, y: (size.height - name.frame.height) / 2)

        let chip = NSView(frame: NSRect(x: size.width - 14 - 50, y: (size.height - 24) / 2, width: 50, height: 24))
        chip.wantsLayer = true
        chip.layer?.cornerRadius = 12
        let chipLabel = NSTextField(labelWithString: "OFF")
        chipLabel.font = .systemFont(ofSize: 12, weight: .bold)
        chipLabel.alignment = .center
        chipLabel.frame = NSRect(x: 0, y: 4, width: 50, height: 16)
        chip.addSubview(chipLabel)

        blur.addSubview(icon)
        blur.addSubview(name)
        blur.addSubview(chip)
        panel.contentView = blur

        self.panel = panel
        self.icon = icon
        self.chip = chip
        self.chipLabel = chipLabel
        return panel
    }
}
