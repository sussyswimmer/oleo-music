import AppKit
import ServiceManagement

/// Opens the System Settings panes Cadence sends people to.
enum SystemSettings {
    /// Privacy & Security → Automation, where Cadence's permission to control Spotify lives.
    static func openAutomation() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Automation") {
            NSWorkspace.shared.open(url)
        }
    }

    /// General → Login Items & Extensions.
    static func openLoginItems() {
        SMAppService.openSystemSettingsLoginItems()
    }
}
