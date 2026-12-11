<p align="center">
  <img src="brand/banner.png" alt="CapsLockViewer - tiny Caps Lock tray indicator" width="100%" />
</p>

<h3 align="center">
  Caps Lock indicator for Windows and Mac. About 10 MB of RAM on Windows, 14 MB on Mac.
</h3>

<p align="center">
  Tray icons, an on-screen alert when Caps Lock changes, and a settings window. Open source replacement for TrayStatus.
</p>

<p align="center">
  <a href="https://www.microsoft.com/store/apps/9PCKD6P3KSD1"><img alt="Get it from Microsoft" src="https://img.shields.io/badge/Get%20it%20from%20Microsoft-Free-0e0f14?style=for-the-badge&logo=microsoft&logoColor=22d3ee&labelColor=0e0f14&color=22d3ee" /></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-0e0f14?style=for-the-badge&labelColor=0e0f14&color=10b981" /></a>
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET%208-0e0f14?style=for-the-badge&labelColor=0e0f14&color=512bd4" />
</p>

<p align="center">
  <img alt="Windows" src="https://img.shields.io/badge/Windows%2010%2F11-1c1f26?style=flat-square&logo=windows" />
  <img alt="macOS" src="https://img.shields.io/badge/macOS%2013%2B-1c1f26?style=flat-square&logo=apple" />
  <img alt="WinForms" src="https://img.shields.io/badge/WinForms-1c1f26?style=flat-square" />
  <img alt="~10 MB RAM" src="https://img.shields.io/badge/~10%20MB%20RAM-1c1f26?style=flat-square&color=22d3ee" />
  <img alt="Light and dark" src="https://img.shields.io/badge/light%20%2B%20dark-1c1f26?style=flat-square" />
</p>

---

## Install

**Windows:** grab it from the **[Microsoft Store](https://www.microsoft.com/store/apps/9PCKD6P3KSD1)** in one click. Auto-updates, sandboxed, no SmartScreen warnings. Or download the exe from [Releases](https://github.com/RemielDev/CapsLockViewer/releases/tag/v2.0.0).

**Mac:** download **[CapsLockViewer-1.0.0-mac.dmg](https://github.com/RemielDev/CapsLockViewer/releases/download/mac-v1.0.0/CapsLockViewer-1.0.0-mac.dmg)** (330 KB, signed and notarized by Apple), open it and drag the app to Applications. It's also coming to the Mac App Store.

If you'd rather build from source or ship your own MSIX, see the build sections below.

---

## What it does

- **Tray icons** for Caps Lock (cyan A), and optionally Num Lock (1) and Scroll Lock (S). Filled when on, outlined when off. The outline is white on a dark taskbar and black on a light one.
- **On-screen alert** when Caps Lock changes: a short pill at the bottom, center or top of the screen you're using. It never takes focus and clicks pass through it. Optional for Num Lock and Scroll Lock, with an optional soft sound.
- **A real window.** Open the app from Start, or click the tray icon, to see each key's state live and change any setting. Opening it again while it runs brings the window back.
- **Finds the hidden-icon problem.** Windows 11 puts new tray icons in the ^ overflow menu, which made version 1 look like it did nothing. The window spots this and takes you to the setting that fixes it.
- **Starts with Windows**, quietly in the tray. About 10 MB of RAM. TrayStatus uses around 197 MB to show the same bits.

<p align="center">
  <img src="preview/ui/settings-dark.png" alt="Settings window, dark" width="45%" />
  <img src="preview/ui/settings-light.png" alt="Settings window, light" width="45%" />
</p>
<p align="center">
  <img src="preview/ui/alert-on-dark.png" alt="Caps Lock on alert" width="45%" />
</p>

## Mac

A menu bar version for macOS 13 and later, written in Swift with AppKit. Its source lives in [`mac/`](mac).

- **Menu bar icon:** a cyan A while Caps Lock is on, an outline while it's off. Optionally show it only while Caps Lock is on.
- **On-screen alert** when Caps Lock changes, at the bottom, center or top of the screen you're using, with an optional sound.
- **No permission prompts.** It reads only the Caps Lock flag with `CGEventSource.flagsState`, so it needs no Input Monitoring or Accessibility access.
- **About 14 MB of memory**, no measurable idle CPU, and zero leaks under `leaks` after hundreds of toggles. The app is a 520 KB universal binary.

<p align="center">
  <img src="preview/mac/settings-dark.png" alt="Mac settings window" width="45%" />
  <img src="preview/mac/alert-on-dark.png" alt="Mac Caps Lock alert" width="45%" />
</p>

Build it with `mac/build.sh` (needs the Xcode command line tools). `mac/release.sh direct` makes the notarized DMG and zip; `mac/release.sh store --upload` sends a build to App Store Connect.

## Run it from source

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project CapsLockViewer.csproj -c Release
```

## Build a standalone exe

```powershell
dotnet publish CapsLockViewer.csproj -c Release
```

Drops a self-contained exe at `bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/CapsLockViewer.exe` (~74 MB, no runtime needed on the target machine).

## Build the MSIX (Store / sideload)

Needs [Visual Studio 2022](https://visualstudio.microsoft.com/) or the build tools with the **Windows Application Packaging** workload.

```powershell
msbuild Package\CapsLockViewer.Package.wapproj /p:Configuration=Release /p:Platform=x64 /restore
```

Add `/p:UapAppxPackageBuildMode=StoreUpload` for the `.msixupload` that Partner Center takes.

Before submitting to the Store, swap `Identity Name` and `Publisher` in `Package/Package.appxmanifest` for the values from your Partner Center reservation, then rebuild.

## Regenerate the icons / Store tiles

```powershell
dotnet run --project CapsLockViewer.csproj -c Release -- --export-preview preview
dotnet run --project CapsLockViewer.csproj -c Release -- --export-store-assets Package\Assets
dotnet run --project CapsLockViewer.csproj -c Release -- --export-ico app.ico
dotnet run --project CapsLockViewer.csproj -c Release -- --render preview\ui
python store-screenshots\make_shots.py
```

## How it works

- Lock states are read with `user32!GetKeyState` on a 100 ms timer. No keyboard hook, nothing in your typing path.
- One copy runs at a time (named mutex). A second launch signals the first to show its window, then exits. Launches at sign-in stay in the tray.
- Start with Windows uses the MSIX `startupTask` when packaged, or `HKCU\...\Run` with `--startup` for the plain exe.
- Settings are a small JSON file in `%LOCALAPPDATA%\CapsLockViewer`. Version 1 settings carry over.
- The alert is a layered, click-through, no-activate window drawn with per-pixel alpha. The window and controls are owner-drawn WinForms, so there is no UI framework to load.
- `EmptyWorkingSet` runs now and then to keep memory near 10 MB.

## Layout

```
Program.cs        entry point, single instance, launch reason
TrayApp.cs        polling, tray icons, menu, alert and sound
SettingsForm.cs   the window
Controls.cs       owner-drawn toggle, row, tile, banner and button
AlertWindow.cs    the on-screen alert
IconFactory.cs    every icon, drawn in memory
Theme.cs          light and dark palettes, fonts, hidden-icon check, sound
Settings.cs       settings file and Start with Windows
Package/          MSIX packaging project and Store tiles
preview/          icon and UI images for this README
```

## Contributing

Keep it small and fast. Open an issue before anything bigger than a bug fix.

## License

[MIT](LICENSE). © 2026 RemielDev.
