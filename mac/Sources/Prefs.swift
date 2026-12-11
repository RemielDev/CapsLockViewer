import AppKit
import CoreGraphics
import ServiceManagement

enum AlertPosition: Int { case bottom = 0, center = 1, top = 2 }

/// Settings, kept in UserDefaults.
enum Prefs {
    private static let d = UserDefaults.standard

    private static func bool(_ key: String, _ fallback: Bool) -> Bool { d.object(forKey: key) as? Bool ?? fallback }

    static var alert: Bool { get { bool("alert", true) } set { d.set(newValue, forKey: "alert") } }
    static var sound: Bool { get { bool("sound", false) } set { d.set(newValue, forKey: "sound") } }
    static var hideWhenOff: Bool { get { bool("hideWhenOff", false) } set { d.set(newValue, forKey: "hideWhenOff") } }
    static var seenWelcome: Bool { get { bool("seenWelcome", false) } set { d.set(newValue, forKey: "seenWelcome") } }
    static var position: AlertPosition {
        get { AlertPosition(rawValue: d.integer(forKey: "position")) ?? .bottom }
        set { d.set(newValue.rawValue, forKey: "position") }
    }
}

/// Open at login, through the system's login items. Off until the user turns it on, as the App Store requires.
enum LoginItem {
    static var enabled: Bool { SMAppService.mainApp.status == .enabled }
    static var needsApproval: Bool { SMAppService.mainApp.status == .requiresApproval }

    @discardableResult
    static func set(_ on: Bool) -> Bool {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            NSLog("Caps Lock Viewer: login item change failed: \(error.localizedDescription)")
        }
        return enabled
    }
}

/// Caps Lock state. Read from the HID system's modifier flags: no keyboard monitoring and no permission prompt.
enum CapsLock {
    static var isOn: Bool { CGEventSource.flagsState(.hidSystemState).contains(.maskAlphaShift) }
}
