import SwiftUI

/// Cadence's settings window. Every change applies immediately.
struct SettingsView: View {
    @Bindable var settings: AppSettings
    let store: NowPlayingStore

    var body: some View {
        Form {
            Section("Notch") {
                Toggle("Show notch player", isOn: $settings.notchEnabled)
                Toggle("Dim artwork when paused", isOn: $settings.dimArtworkWhenPaused)
                    .disabled(!settings.notchEnabled)
                LabeledContent("Open after hovering for") {
                    HStack {
                        Slider(value: $settings.notchHoverDelay, in: AppSettings.notchHoverDelayRange, step: 0.02)
                        Text("\(Int((settings.notchHoverDelay * 1000).rounded())) ms")
                            .monospacedDigit()
                            .frame(width: 56, alignment: .trailing)
                    }
                }
                .disabled(!settings.notchEnabled)
            }

            Section {
                Toggle("Lock screen player", isOn: $settings.lockScreenEnabled)
                    .disabled(!LockScreenController.isSupported)
                Toggle("Full-screen album art on tap", isOn: $settings.fullScreenArtEnabled)
                    .disabled(!settings.lockScreenEnabled || !LockScreenController.isSupported)
            } header: {
                Text("Lock screen")
            } footer: {
                Text(LockScreenController.isSupported
                    ? "Uses private macOS features. If a macOS update breaks it, turn it off here."
                    : "Not available on this version of macOS.")
                    .foregroundStyle(.secondary)
            }

            Section("General") {
                Toggle("Launch at login", isOn: $settings.launchAtLogin)
                if settings.launchAtLoginNeedsApproval {
                    LabeledContent("Login item needs your approval") {
                        Button("Open Login Items…") {
                            SystemSettings.openLoginItems()
                        }
                    }
                }
                if store.automationDenied {
                    LabeledContent("Cadence isn't allowed to control Spotify") {
                        Button("Open Automation…") {
                            SystemSettings.openAutomation()
                        }
                    }
                }
            }
        }
        .formStyle(.grouped)
        .frame(width: 460)
        .onAppear {
            settings.refreshLaunchAtLogin()
        }
    }
}
