# Cadence for Windows

Cadence's Windows version: Spotify's now playing in a player bar at the top of the screen, plus full-screen album art with a big clock. It's a tray app for your own PC, built from the same design as the Mac app (see the main `README.md`).

- **Player bar.** A small pill at the top centre of your main display shows the album art (and the song title) while Spotify plays. Hover over it to open a player with artwork, title, artist, a progress bar you can drag, and previous / play-pause / next.
- **Full-screen album art.** Click the artwork in the player bar, or choose **Full-screen album art** in the tray menu. You get a huge cover on a slowly moving background in the cover's colours, with the date and a big clock.
- **Tray icon.** Everything else lives in the notification-area menu: controls, settings, start with Windows, troubleshooting, quit.

## Requirements

- Windows 10 (version 1809 or later) or Windows 11, 64-bit (x64).
- The Spotify desktop app, from spotify.com or the Microsoft Store. The Spotify web player in a browser isn't followed.

You don't need to install anything else: `Cadence.exe` is a single self-contained file.

## Install

1. Open the repository's **Actions** tab on GitHub and choose the **Windows build** workflow. You need to be signed in to GitHub to download files from it.
2. Open the latest run with a green tick. Under **Artifacts**, download **Cadence-Windows-x64**. GitHub keeps each run's files for 90 days; if they've expired, open the workflow and choose **Run workflow** to make a fresh build.
3. Unzip it. Make a folder for Cadence, for example `%LOCALAPPDATA%\Programs\Cadence` (paste that into File Explorer's address bar), and move `Cadence.exe` there. Keep it in one place: **Start when you sign in** remembers where it is.
4. Double-click `Cadence.exe`. Because the app isn't signed with a paid certificate, Windows SmartScreen says "Windows protected your PC". Click **More info**, then **Run anyway**. Windows only asks once per copy.

There's no window: Cadence's icon appears in the notification area by the clock. If you can't see it, click the **^** arrow; drag the icon onto the taskbar to keep it visible.

## First run

1. Play something in Spotify. The player bar appears at the top of the screen within about a second, and the tray icon's tooltip shows the song.
2. Right-click the tray icon. To start Cadence automatically, choose **Settings…** and turn on **Start Cadence when you sign in to Windows**.

Cadence needs no permissions. It reads what Spotify tells Windows' media controls: the media panel you see when you press a volume or media key.

## Check it works (test checklist)

Please go through these and note anything that doesn't match. Screenshots help (Win+Shift+S). When something's wrong, also send:

- the log: tray menu → **Troubleshooting** → **Open log folder** → `cadence.log`;
- **Troubleshooting** → **Now playing details…** → **Copy**, pasted into your message.

**Tray and Spotify**

1. With Spotify closed, start Cadence. The tray icon appears; the menu's top line says "Spotify isn't playing". Starting `Cadence.exe` a second time does nothing.
2. Play a song in Spotify. Within about a second the player bar appears and the menu's top line shows the song and artist.
3. Pause, skip and go back in Spotify itself. The bar and the menu follow within about a second.
4. Play/Pause, Next and Previous in the tray menu control Spotify.
5. Quit Spotify. The bar disappears and the menu says "Spotify isn't playing". Click **Play** in the menu: **Spotify must not start.** Check in Task Manager that it stays closed.
6. Songs with commas, quotes, emoji or non-Latin titles show correctly.

**Player bar**

7. Hover over the pill: it opens smoothly. Move away: it closes a moment later. Clicking the closed pill opens it at once.
8. The progress bar matches Spotify's to within a second. Drag along it to jump to another part of the song. If dragging does nothing, say so: Spotify may not allow seeking from Windows' media controls.
9. Previous, play/pause and next work, and the play/pause icon follows the state.
10. While the player is open, click beside it, a few pixels clear of its edge (for example on a browser tab). The click reaches the app underneath. Only its thin shadow, a few pixels wide, catches clicks.
11. Type in another app, then click the bar's buttons. Your typing app keeps the focus.
12. Pause: the small artwork dims after about two seconds. Play again: it brightens straight away.
13. Watch a video full screen (YouTube in full screen, or F11 in a browser) or start a game. The bar hides, and comes back when you leave full screen.
14. Change the display scale (Settings → Display), plug in or unplug a monitor, or move the taskbar. The bar stays at the top centre of the main display.
15. **Show player bar** in the tray menu hides it and brings it back.
16. Does the pill get in the way of tabs or title bars at the top of the screen in your normal use? Tell me what it covers.

**Full-screen album art**

17. Click the artwork in the open player bar (or **Full-screen album art** in the tray menu). The whole main display shows the date and clock, the cover, title, artist and a progress line.
18. The background's colours match the cover. On the next song they cross-fade. A black-and-white cover gets a calm blue-violet background.
19. Move the mouse: controls and a close button (top right) appear. Keep still for three seconds: they hide, and so does the pointer.
20. **Esc** closes it. **Space** plays and pauses. **←** and **→** skip.
21. Alt+Tab to another app and back. That works, and the player bar doesn't sit on top of the album art.
22. The clock is right. With **Show seconds on the clock** in Settings, it ticks every second.
23. How sharp is the cover? Windows only gets a small copy of the artwork from Spotify, so it may look soft on a big screen. Tell me if it bothers you.
24. With nothing playing, it's just the clock and date on the fallback background.

**Settings and startup**

25. Each option in **Settings…** applies the moment you change it: title in the closed pill, dimming, hiding over full-screen apps, hover delay, clock seconds.
26. Turn on **Start Cadence when you sign in to Windows**, then sign out and back in (or restart). Cadence starts by itself.
27. In Windows Settings → Apps → Startup, switch Cadence off. Cadence's Settings window then shows a notice with an **Open Startup apps…** button. Turn it back on.
28. Quit and restart Cadence. Your settings are kept.

**Cost and stability**

29. In Task Manager, Cadence uses about 0% CPU while Spotify is paused or the bar is closed, a little while the bar is open and playing, and a few percent at most in full-screen album art.
30. Leave it running through an hour of normal use, including sleep and wake and lock and unlock. It doesn't crash, no windows get stuck, and its memory doesn't keep growing.

## Troubleshooting

- **The bar never appears.** Press a volume key while Spotify plays. If Windows' media panel doesn't show Spotify's song, Cadence can't see it either. In Spotify, open Settings → Display and turn on **Show desktop overlay when using media keys**. Some Spotify versions only report to Windows with it on. Then restart Spotify. Also check **Show player bar** is ticked in the tray menu.
- **The bar is there but nothing in full screen hides it.** Turn on **Hide over full-screen apps, games and videos** in Settings.
- **It doesn't start with Windows.** Open Settings → Apps → Startup and switch Cadence on. If you moved `Cadence.exe`, start it once from its new place; it updates the startup entry itself.
- **Something else.** Send the log and the **Now playing details** text (see above).

## Update

1. Download the latest **Cadence-Windows-x64** as in Install.
2. Right-click the tray icon → **Quit Cadence**.
3. Replace `Cadence.exe` in your Cadence folder with the new one, and start it. SmartScreen asks once more for the new copy.

Your settings and startup choice carry over.

## Uninstall

1. In **Settings…**, turn off **Start Cadence when you sign in to Windows**.
2. Right-click the tray icon → **Quit Cadence**.
3. Delete `Cadence.exe`, plus the folders `%APPDATA%\Cadence` (settings) and `%LOCALAPPDATA%\Cadence` (logs).

## How it differs from the Mac app

| Mac | Windows |
|---|---|
| Player beside the notch | Player bar hanging from the top centre of the main display |
| Player on the lock screen | Not possible: Windows doesn't let apps draw on the lock screen |
| Full-screen album art from the lock screen | Full-screen album art from the player bar or the tray menu, as a normal window |
| Talks to Spotify through AppleScript, after you allow it | Reads Windows' media controls; no permission needed |
| Full-size artwork from Spotify | The thumbnail Spotify gives Windows, which is smaller |

## Where things are

| What | Where |
|---|---|
| Settings | `%APPDATA%\Cadence\settings.json` |
| Log | `%LOCALAPPDATA%\Cadence\Logs\cadence.log` (rolls over to `cadence.old.log` at 1 MB) |
| Start with Windows | Registry value `Cadence` in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |

## Building from source

You need the .NET 10 SDK. On Windows:

```bat
dotnet run --project windows\Cadence
```

To make the single-file `Cadence.exe` the way CI does:

```bat
dotnet publish windows\Cadence\Cadence.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The project also builds on macOS and Linux (`EnableWindowsTargeting`), but only runs on Windows. The platform-independent logic has checks that run anywhere .NET does:

```sh
dotnet run --project windows/Cadence.Checks
```

GitHub Actions (`.github/workflows/windows.yml`) runs the checks and publishes `Cadence.exe` on every push that changes `windows/`.
