# Installing Cadence

Cadence is a menu-bar app for your own Mac: Spotify's now playing beside the notch and on the lock screen. You can download a ready-made copy, or build it from this repository with Xcode.

## Requirements

- A Mac with macOS 26 or later (a notched MacBook for the notch player; other Macs get a pill at the top of the screen).
- Xcode 26 or later, only to build it yourself.
- The Spotify desktop app.

No Apple Developer account is needed: Cadence is signed to run locally.

## Install

### Download a ready-made copy (no Xcode)

GitHub builds Cadence on every change to the Mac app.

1. On GitHub, open the repository's **Actions** tab, then **Mac build**, then the newest run with a green tick. You need to be signed in to GitHub; each download is kept for 90 days.
2. Under **Artifacts** at the bottom, download **Cadence-macOS**.
3. The download is a zip inside a zip. Double-click until you have **Cadence.app** (Safari may already have opened the outer one), then drag it into **Applications**.
4. Open Cadence. Because it isn't notarized by Apple, macOS says it can't be opened: click **Done**. Then open **System Settings → Privacy & Security**, scroll to **Security**, click **Open Anyway** next to "Cadence was blocked", and confirm with your password. You only do this once per download.

   Or, in Terminal: `xattr -dr com.apple.quarantine /Applications/Cadence.app`, then open it normally.

A music note appears in the menu bar; there's no Dock icon. Carry on with **First run** below.

### Build it yourself

From the repository folder, in Terminal:

```sh
scripts/install.sh
```

It builds a Release copy, quits Cadence if it's running, puts the new copy in `/Applications/Cadence.app`, and opens it. A music note appears in the menu bar; there's no Dock icon.

To do the same by hand:

```sh
xcodebuild -scheme Cadence -configuration Release -destination 'platform=macOS' -derivedDataPath build build
cp -R build/Build/Products/Release/Cadence.app /Applications/
open /Applications/Cadence.app
```

## First run

1. **Allow Cadence to control Spotify.** Play something in Spotify. macOS asks whether Cadence may control Spotify: click **Allow**. If you clicked Don't Allow, the Cadence menu says "Cadence isn't allowed to control Spotify"; choose **Allow in System Settings…** and turn on Spotify under Cadence in Privacy & Security → Automation.
2. **Launch at login.** Turn on **Launch at login** in the menu or in **Settings…**. Check it appears in System Settings → General → Login Items & Extensions.
3. **Lock screen player** (optional). It's off by default because it uses private macOS features. Turn it on in the menu or in Settings, then lock with Ctrl+Cmd+Q while music plays. **Full-screen album art** opens when you tap the artwork on the lock screen card.

Every setting applies immediately; nothing needs a relaunch.

## Updating

Download the newest build again and replace the copy in Applications (quit Cadence first), or, if you build it yourself:

```sh
git pull
scripts/install.sh
```

Each build, downloaded or your own, is signed locally with its own signature, so macOS may treat the new copy as a new app:

- If Spotify control stops working, macOS will ask again the next time Cadence talks to Spotify; click Allow. If it doesn't ask, see "Re-allowing Spotify control" below.
- If Cadence no longer starts at login, turn **Launch at login** off and on again in Settings.

## After a macOS update

Rebuild with the current Xcode (`scripts/install.sh`), then check:

- **Spotify control.** If the notch player stays empty while Spotify plays, re-allow it (below).
- **Lock screen player.** It relies on private macOS features that an update can change or remove.
  - If Cadence finds they're gone, it turns the feature off itself: the menu shows "Lock screen player isn't available on this macOS".
  - If it misbehaves instead, turn off **Lock screen player** in the menu or Settings.
  - If you can't reach the menu, run `defaults write com.maxwell.cadence lockScreenEnabled -bool NO` and relaunch Cadence.
  - Unlocking never depends on Cadence: typing your password and Touch ID still work, and the card removes itself if a key press reaches it.

### Re-allowing Spotify control

Open System Settings → Privacy & Security → Automation and turn on Spotify under Cadence. If Cadence isn't listed, reset the permission and relaunch; macOS asks again when Spotify next plays:

```sh
tccutil reset AppleEvents com.maxwell.cadence
```

## Uninstall

1. Turn off **Launch at login** in Settings, then choose **Quit Cadence** from the menu.
2. Remove the app and its data:

```sh
rm -rf /Applications/Cadence.app
defaults delete com.maxwell.cadence
tccutil reset AppleEvents com.maxwell.cadence
rm -rf ~/Library/Logs/Cadence
```

## Troubleshooting

- Live log: `log stream --predicate 'subsystem == "com.maxwell.cadence"'`
- Lock screen log: `~/Library/Logs/Cadence/lockscreen.log`. Debug builds always write it; for an installed Release build, run `defaults write com.maxwell.cadence LockScreenDiagnostics -bool YES` and relaunch.
- Debug builds (run from Xcode) add debug items to the menu: a now-playing window, the lock screen level and controls, and the lock screen log. The installed Release build doesn't show them.
