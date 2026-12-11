import AppKit

/// Runs the app: polls Caps Lock, keeps the menu bar icon, fires the alert and sound, and owns the window.
final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var statusItem: NSStatusItem!
    private let menu = NSMenu()
    private let stateItem = NSMenuItem(title: "", action: nil, keyEquivalent: "")
    private let alertItem = NSMenuItem(title: "On-screen Alert", action: #selector(toggleAlert), keyEquivalent: "")
    private let loginItem = NSMenuItem(title: "Open at Login", action: #selector(toggleLogin), keyEquivalent: "")
    private var timer: Timer?
    private var lastOn = false
    private var iconOn: NSImage!
    private var iconOff: NSImage!
    private let alert = AlertPanel()
    private var settings: SettingsWindow?

    func applicationDidFinishLaunching(_ note: Notification) {
        iconOn = Icons.menuBar(on: true)
        iconOff = Icons.menuBar(on: false)
        lastOn = CapsLock.isOn

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem.autosaveName = "CapsLockViewer"
        statusItem.behavior = []
        buildMenu()
        updateIcon()

        // Polling the modifier flags is a single cheap call. Timer tolerance lets macOS batch the wakeups.
        let t = Timer(timeInterval: 0.15, repeats: true) { [weak self] _ in self?.poll() }
        t.tolerance = 0.05
        RunLoop.main.add(t, forMode: .common)
        timer = t

        if let n = soakCount() { soak(n); return }

        if !Prefs.seenWelcome {
            Prefs.seenWelcome = true
            showSettings()
        }
    }

    /// Opening the app again while it runs shows the window instead of doing nothing.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showSettings()
        return false
    }

    private func poll() {
        let on = CapsLock.isOn
        guard on != lastOn else { return }
        lastOn = on
        changed(on)
    }

    private func changed(_ on: Bool) {
        updateIcon()
        if Prefs.alert { alert.show(on: on, position: Prefs.position) }
        if Prefs.sound { NSSound(named: on ? "Tink" : "Pop")?.play() }
        settings?.refresh(capsOn: on)
    }

    private func updateIcon() {
        statusItem.button?.image = lastOn ? iconOn : iconOff
        statusItem.button?.toolTip = lastOn ? "Caps Lock is on" : "Caps Lock is off"
        statusItem.button?.setAccessibilityLabel(statusItem.button?.toolTip)
        statusItem.isVisible = lastOn || !Prefs.hideWhenOff
    }

    // MARK: Menu

    private func buildMenu() {
        menu.delegate = self
        stateItem.isEnabled = false
        menu.addItem(stateItem)
        menu.addItem(.separator())
        let open = NSMenuItem(title: "Settings…", action: #selector(showSettings), keyEquivalent: ",")
        open.target = self
        menu.addItem(open)
        alertItem.target = self
        loginItem.target = self
        menu.addItem(alertItem)
        menu.addItem(loginItem)
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Quit Caps Lock Viewer", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        statusItem.menu = menu
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        stateItem.title = lastOn ? "Caps Lock is On" : "Caps Lock is Off"
        alertItem.state = Prefs.alert ? .on : .off
        loginItem.state = LoginItem.enabled ? .on : .off
    }

    @objc private func toggleAlert() { Prefs.alert.toggle() }
    @objc private func toggleLogin() { LoginItem.set(!LoginItem.enabled) }

    // MARK: Window

    @objc func showSettings() {
        if settings == nil {
            let s = SettingsWindow()
            s.onChange = { [weak self] in self?.updateIcon() }
            s.onPreview = { [weak self] in
                guard let self else { return }
                self.alert.show(on: self.lastOn, position: Prefs.position)
            }
            s.isIconHidden = { [weak self] in self?.iconHidden() ?? false }
            s.onClose = { [weak self] in
                // Release the window on the next turn of the run loop, after AppKit is done with it.
                DispatchQueue.main.async {
                    self?.settings = nil
                    Memory.giveBack(after: 1)
                }
            }
            settings = s
        }
        settings?.show()
    }

    /// True when the icon should show but macOS keeps it off screen (turned off in Menu Bar settings, or behind the notch).
    private func iconHidden() -> Bool {
        guard statusItem.isVisible else { return false }
        guard let window = statusItem.button?.window else { return true }
        guard let screen = window.screen else { return true }
        if !window.occlusionState.contains(.visible) { return true }
        return !screen.frame.intersects(window.frame)
    }

    // MARK: Soak test

    private func soakCount() -> Int? {
        guard let i = CommandLine.arguments.firstIndex(of: "--soak"), i + 1 < CommandLine.arguments.count else { return nil }
        return Int(CommandLine.arguments[i + 1])
    }

    /// `--soak N`: flips the shown state N times through the real code paths (icon, alert, window refresh) and
    /// opens and closes the window every 25 flips, so `leaks` and `footprint` can be read afterwards.
    private func soak(_ n: Int) {
        Soak.quiet = true
        var i = 0
        Timer.scheduledTimer(withTimeInterval: 0.03, repeats: true) { [weak self] t in
            guard let self else { t.invalidate(); return }
            if i >= n {
                t.invalidate()
                self.settings?.window.close()
                Memory.giveBack(after: 2)
                print("soak done \(n)")
                fflush(stdout)
                return
            }
            i += 1
            self.lastOn.toggle()
            self.changed(self.lastOn)
            if i % 25 == 0 {
                if self.settings == nil { self.showSettings() } else { self.settings?.window.close() }
            }
        }
    }
}

/// Hands freed memory back to macOS. The allocator keeps freed pages for reuse, which would leave the
/// window's memory counted against us long after it closed.
enum Memory {
    private static var pending: DispatchWorkItem?
    static func giveBack(after seconds: Double) {
        pending?.cancel()
        let work = DispatchWorkItem { malloc_zone_pressure_relief(nil, 0) }
        pending = work
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds, execute: work)
    }
}

/// Set by --soak so the test runs off screen and never takes focus.
enum Soak {
    static var quiet = false
    static var rendering = false
}

if let i = CommandLine.arguments.firstIndex(of: "--export-icon") {
    let dir = i + 1 < CommandLine.arguments.count ? CommandLine.arguments[i + 1] : "AppIcon.iconset"
    exit(Icons.exportIconset(to: dir))
}

if let i = CommandLine.arguments.firstIndex(of: "--render") {
    _ = NSApplication.shared
    NSApp.setActivationPolicy(.prohibited)
    Soak.rendering = true
    exit(Render.run(to: i + 1 < CommandLine.arguments.count ? CommandLine.arguments[i + 1] : "render"))
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
