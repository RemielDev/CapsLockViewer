import AppKit

/// The app's one window: live status, menu bar and alert options, and Open at login.
/// Built only when opened and released when closed.
final class SettingsWindow: NSObject, NSWindowDelegate {
    var onClose: (() -> Void)?
    var onChange: (() -> Void)?
    var onPreview: (() -> Void)?
    var isIconHidden: (() -> Bool)?

    private(set) var window: NSWindow!
    private let statusIcon = NSImageView()
    private let statusText = NSTextField(labelWithString: "")
    private var banner: NSView!
    private var loginSwitch: NSSwitch!
    private var loginDetail: NSTextField!
    private var bannerTimer: Timer?

    override init() {
        super.init()
        build()
    }

    func show() {
        refresh(capsOn: CapsLock.isOn)
        refreshBanner()
        if Soak.quiet {
            window.setFrameOrigin(NSPoint(x: -20000, y: -20000))
            window.orderBack(nil)
        } else {
            NSApp.activate(ignoringOtherApps: true)
            window.makeKeyAndOrderFront(nil)
        }
        bannerTimer?.invalidate()
        bannerTimer = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in self?.refreshBanner() }
        bannerTimer?.tolerance = 0.5
    }

    func refresh(capsOn: Bool) {
        statusIcon.image = Icons.glyph(on: capsOn, size: 44)
        statusText.stringValue = capsOn ? "Caps Lock is on." : "Caps Lock is off."
    }

    func windowWillClose(_ notification: Notification) {
        bannerTimer?.invalidate()
        bannerTimer = nil
        onClose?()
    }

    private func refreshBanner() {
        let hidden = isIconHidden?() ?? false
        if banner.isHidden == !hidden { return }
        banner.isHidden = !hidden
        window.layoutIfNeeded()
        resizeToFit()
    }

    private func resizeToFit() {
        guard let content = window.contentView else { return }
        let fitting = content.fittingSize
        var frame = window.frame
        let newHeight = window.frameRect(forContentRect: NSRect(origin: .zero, size: fitting)).height
        frame.origin.y += frame.height - newHeight
        frame.size.height = newHeight
        window.setFrame(frame, display: true, animate: window.isVisible)
    }

    // MARK: Layout

    private func build() {
        let windowClass: NSWindow.Type = Soak.rendering ? KeyLookingWindow.self : NSWindow.self
        window = windowClass.init(contentRect: NSRect(x: 0, y: 0, width: 460, height: 560),
                          styleMask: [.titled, .closable, .miniaturizable, .fullSizeContentView],
                          backing: .buffered, defer: true)
        window.title = "Caps Lock Viewer"
        window.titlebarAppearsTransparent = true
        window.isReleasedWhenClosed = false
        window.delegate = self

        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 10
        stack.edgeInsets = NSEdgeInsets(top: 44, left: 24, bottom: 20, right: 24)
        stack.translatesAutoresizingMaskIntoConstraints = false

        // Header
        statusIcon.imageScaling = .scaleProportionallyUpOrDown
        statusIcon.widthAnchor.constraint(equalToConstant: 44).isActive = true
        statusIcon.heightAnchor.constraint(equalToConstant: 44).isActive = true
        let title = NSTextField(labelWithString: "Caps Lock Viewer")
        title.font = .systemFont(ofSize: 20, weight: .semibold)
        statusText.font = .systemFont(ofSize: 13)
        statusText.textColor = .secondaryLabelColor
        let titles = NSStackView(views: [title, statusText])
        titles.orientation = .vertical
        titles.alignment = .leading
        titles.spacing = 2
        let header = NSStackView(views: [statusIcon, titles])
        header.spacing = 14
        stack.addArrangedSubview(header)
        stack.setCustomSpacing(16, after: header)

        // Hidden-icon banner
        banner = makeBanner()
        banner.isHidden = true
        stack.addArrangedSubview(banner)

        // Menu bar
        stack.addArrangedSubview(sectionLabel("Menu bar"))
        let hideSwitch = makeSwitch(Prefs.hideWhenOff) { [weak self] on in Prefs.hideWhenOff = on; self?.onChange?() }
        stack.addArrangedSubview(card([
            row("Only show while Caps Lock is on", "Hide the icon while Caps Lock is off", hideSwitch),
        ]))

        // Alert
        stack.addArrangedSubview(sectionLabel("On-screen alert"))
        let alertSwitch = makeSwitch(Prefs.alert) { [weak self] on in
            Prefs.alert = on
            if on { self?.onPreview?() }
        }
        let position = NSSegmentedControl(labels: ["Bottom", "Center", "Top"], trackingMode: .selectOne,
                                          target: self, action: #selector(positionChanged(_:)))
        position.selectedSegment = Prefs.position.rawValue
        let soundSwitch = makeSwitch(Prefs.sound) { on in
            Prefs.sound = on
            if on { NSSound(named: "Tink")?.play() }
        }
        stack.addArrangedSubview(card([
            row("Show an alert when Caps Lock changes", "A short popup on the screen you're using", alertSwitch),
            row("Position", "Changing it shows a preview", position),
            row("Play a sound", "A soft tick on each change", soundSwitch),
        ]))

        // General
        stack.addArrangedSubview(sectionLabel("General"))
        loginSwitch = makeSwitch(LoginItem.enabled) { [weak self] on in
            LoginItem.set(on)
            self?.syncLogin()
        }
        let loginRow = rowWithDetail("Open at login", "Starts quietly in the menu bar when you log in", loginSwitch)
        loginDetail = loginRow.detail
        stack.addArrangedSubview(card([loginRow.view]))
        syncLogin()

        // Footer
        let report = NSButton(title: "Report a problem", target: self, action: #selector(report))
        report.isBordered = false
        report.contentTintColor = .linkColor
        let quit = NSButton(title: "Quit", target: NSApp, action: #selector(NSApplication.terminate(_:)))
        let done = NSButton(title: "Done", target: self, action: #selector(done))
        done.keyEquivalent = "\r"
        let spacer = NSView()
        spacer.setContentHuggingPriority(.defaultLow, for: .horizontal)
        let footer = NSStackView(views: [report, spacer, quit, done])
        footer.spacing = 8
        stack.setCustomSpacing(18, after: stack.arrangedSubviews.last!)
        stack.addArrangedSubview(footer)

        for view in stack.arrangedSubviews where view !== header {
            view.widthAnchor.constraint(equalTo: stack.widthAnchor, constant: -48).isActive = true
        }

        let content = NSView()
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.topAnchor.constraint(equalTo: content.topAnchor),
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor),
            stack.bottomAnchor.constraint(equalTo: content.bottomAnchor),
            stack.widthAnchor.constraint(equalToConstant: 460),
        ])
        window.contentView = content
        window.setContentSize(content.fittingSize)
        window.center()
    }

    private func syncLogin() {
        loginSwitch.state = LoginItem.enabled ? .on : .off
        loginDetail.stringValue = LoginItem.needsApproval
            ? "Allow it in System Settings › General › Login Items"
            : "Starts quietly in the menu bar when you log in"
    }

    @objc private func positionChanged(_ sender: NSSegmentedControl) {
        Prefs.position = AlertPosition(rawValue: sender.selectedSegment) ?? .bottom
        onPreview?()
    }

    @objc private func report() {
        NSWorkspace.shared.open(URL(string: "https://github.com/RemielDev/CapsLockViewer/issues")!)
    }

    @objc private func done() { window.close() }

    @objc private func openMenuBarSettings() {
        let url = URL(string: "x-apple.systempreferences:com.apple.ControlCenter-Settings.extension")!
        NSWorkspace.shared.open(url)
    }

    // MARK: Pieces

    private func sectionLabel(_ text: String) -> NSTextField {
        let label = NSTextField(labelWithString: text)
        label.font = .systemFont(ofSize: 13, weight: .semibold)
        return label
    }

    private final class SwitchTarget: NSObject {
        let action: (Bool) -> Void
        init(_ action: @escaping (Bool) -> Void) { self.action = action }
        @objc func fire(_ sender: NSSwitch) { action(sender.state == .on) }
    }

    private var targets: [SwitchTarget] = []

    private func makeSwitch(_ on: Bool, _ action: @escaping (Bool) -> Void) -> NSSwitch {
        let target = SwitchTarget(action)
        targets.append(target)
        let s = NSSwitch()
        s.state = on ? .on : .off
        s.target = target
        s.action = #selector(SwitchTarget.fire(_:))
        s.controlSize = .small
        return s
    }

    private func rowWithDetail(_ title: String, _ detail: String, _ control: NSView) -> (view: NSView, detail: NSTextField) {
        let t = NSTextField(labelWithString: title)
        t.font = .systemFont(ofSize: 13)
        let d = NSTextField(labelWithString: detail)
        d.font = .systemFont(ofSize: 11)
        d.textColor = .secondaryLabelColor
        let texts = NSStackView(views: [t, d])
        texts.orientation = .vertical
        texts.alignment = .leading
        texts.spacing = 1
        texts.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        let spacer = NSView()
        spacer.setContentHuggingPriority(.defaultLow, for: .horizontal)
        let row = NSStackView(views: [texts, spacer, control])
        row.alignment = .centerY
        row.edgeInsets = NSEdgeInsets(top: 10, left: 12, bottom: 10, right: 12)
        return (row, d)
    }

    private func row(_ title: String, _ detail: String, _ control: NSView) -> NSView {
        rowWithDetail(title, detail, control).view
    }

    /// A grouped card like System Settings: rows separated by hairlines.
    private func card(_ rows: [NSView]) -> NSView {
        let box = NSBox()
        box.boxType = .custom
        box.cornerRadius = 8
        box.borderWidth = 0.5
        box.borderColor = NSColor.separatorColor
        box.fillColor = NSColor.labelColor.withAlphaComponent(0.04)
        box.contentViewMargins = .zero
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.spacing = 0
        for (i, r) in rows.enumerated() {
            if i > 0 {
                let line = NSBox()
                line.boxType = .separator
                stack.addArrangedSubview(line)
                line.widthAnchor.constraint(equalTo: stack.widthAnchor, constant: -24).isActive = true
            }
            stack.addArrangedSubview(r)
            r.widthAnchor.constraint(equalTo: stack.widthAnchor).isActive = true
        }
        box.contentView = stack
        return box
    }

    private func makeBanner() -> NSView {
        let box = NSBox()
        box.boxType = .custom
        box.cornerRadius = 8
        box.borderWidth = 0.5
        box.borderColor = NSColor.systemYellow.withAlphaComponent(0.5)
        box.fillColor = NSColor.systemYellow.withAlphaComponent(0.14)
        box.contentViewMargins = NSSize(width: 12, height: 10)
        let title = NSTextField(labelWithString: "Your Mac is hiding the menu bar icon")
        title.font = .systemFont(ofSize: 13, weight: .semibold)
        let body = NSTextField(wrappingLabelWithString:
            "It may be turned off in Menu Bar settings, or pushed behind the notch by other icons. Turn on Caps Lock Viewer under \"Allow in the Menu Bar\", or hold ⌘ and drag it to the right.")
        body.font = .systemFont(ofSize: 12)
        body.preferredMaxLayoutWidth = 380
        let button = NSButton(title: "Open Menu Bar Settings", target: self, action: #selector(openMenuBarSettings))
        button.bezelColor = .controlAccentColor
        let stack = NSStackView(views: [title, body, button])
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 6
        box.contentView = stack
        return box
    }
}

/// Used only by --render: draws its controls as if it were the active window.
final class KeyLookingWindow: NSWindow {
    override var isKeyWindow: Bool { true }
    override var isMainWindow: Bool { true }
}
