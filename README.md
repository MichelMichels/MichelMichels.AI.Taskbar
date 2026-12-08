# MichelMichels.AI.Taskbar

A multipurpose Windows taskbar app that lives in the tray. It's built in the same style as [Hot Corners](https://github.com/MichelMichels/MichelMichels.AI.HotCorners): a Fluent tray menu, per-user install and auto-update.

## Features

- **Translucent taskbar (experimental).** Makes the taskbar see-through. See the note below.
- Tray icon with a Windows 11 Fluent menu, and an option to start the app with Windows.
- Updates itself from the GitHub releases.

More taskbar tools can follow; this is the first.

### About the experimental translucent taskbar

On Windows 11 the taskbar is drawn in XAML. To reach its background, the app loads a small native helper (`MichelMichels.AI.Taskbar.Tap.dll`) into `explorer.exe` through the XAML diagnostics interface, the same technique TranslucentTB uses, and makes the background elements transparent.

This is marked experimental on purpose:

- On recent Windows builds the taskbar may paint its background in a way the helper can't reach, so the toggle can turn on without a visible change. The app says so when that happens.
- A Windows update can change the taskbar's internals and break it.
- If the helper ever destabilizes the taskbar, Explorer restarts on its own, and the app re-applies the setting.

Turning the option off restores the taskbar, and the app also restores it when it exits.

## Install

Download `MichelMichels.AI.Taskbar-win-Setup.exe` from the [latest release](https://github.com/MichelMichels/MichelMichels.AI.Taskbar/releases/latest) and run it. It installs for the current user, without admin rights, and installs the .NET 10 Desktop Runtime if it's missing. Uninstall it from Settings > Apps.

The installer isn't code-signed yet, so Windows SmartScreen warns the first time. Choose "More info" and "Run anyway".

## Build and run

Requires the .NET 10 SDK and Visual Studio's "Desktop development with C++" workload (for the native helper).

```powershell
.\build-native.ps1
dotnet run --project src/MichelMichels.AI.Taskbar
```

The native helper is a separate C++ project (`src/MichelMichels.AI.Taskbar.Tap`), because the .NET CLI can't build a C++ project. `build-native.ps1` builds it with MSBuild into `artifacts/native/x64`, and the .NET project copies the DLL next to its exe. Without the DLL the app still runs; the translucent taskbar option is then disabled.

Settings are stored in `%AppData%\MichelMichels.AI.Taskbar\settings.json`. "Start with Windows" adds an entry to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Release

The installer is built with [Velopack](https://velopack.io). Push a version tag and the release workflow builds the native helper, packs and publishes the release on GitHub:

```powershell
git tag v1.0.0
git push origin v1.0.0
```

## License

[MIT](LICENSE)
