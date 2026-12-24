import SwiftUI

struct MenuBarContent: View {
    @Bindable var settings: AppSettings
    let store: NowPlayingStore
    @Environment(\.openSettings) private var openSettings
    #if DEBUG
    @Environment(\.openWindow) private var openWindow
    #endif

    var body: some View {
        if store.automationDenied {
            // Text shows as a greyed-out line in the menu.
            Text("Cadence isn't allowed to control Spotify")
            Button("Allow in System Settings…") {
                SystemSettings.openAutomation()
            }
            Divider()
        }

        Toggle("Show notch player", isOn: $settings.notchEnabled)
        Toggle("Lock screen player", isOn: $settings.lockScreenEnabled)
            .disabled(!LockScreenController.isSupported)
        if LockScreenController.isSupported {
            Toggle("Full-screen album art", isOn: $settings.fullScreenArtEnabled)
                .disabled(!settings.lockScreenEnabled)
        } else {
            Text("Lock screen player isn't available on this macOS")
        }

        Divider()

        Toggle("Launch at login", isOn: $settings.launchAtLogin)
        if settings.launchAtLoginNeedsApproval {
            Button("Allow in Login Items…") {
                SystemSettings.openLoginItems()
            }
        }
        Button("Settings…") {
            // A menu-bar app isn't frontmost, so bring the window forward.
            NSApplication.shared.activate()
            openSettings()
        }
        .keyboardShortcut(",")

        #if DEBUG
        Divider()

        Button("Debug now playing…") {
            openWindow(id: DebugNowPlayingView.windowID)
            // A menu-bar app isn't frontmost, so bring the window forward.
            NSApplication.shared.activate()
        }
        Picker("Lock screen level", selection: $settings.lockScreenSpaceLevel) {
            ForEach(LockScreenController.spaceLevels, id: \.self) { level in
                Text("\(level)").tag(level)
            }
        }
        .pickerStyle(.menu)
        // On if clicks reach the lock screen (Brief 02); off makes the card display-only.
        Toggle("Lock screen controls", isOn: $settings.lockScreenInteractive)
        Button("Show lock screen log") {
            NSWorkspace.shared.open(LockScreenLog.shared.fileURL)
        }
        #endif

        Divider()

        Button("Quit Cadence") {
            NSApplication.shared.terminate(nil)
        }
        .keyboardShortcut("q")
    }
}
