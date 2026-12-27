# ghost.ggCHECKER

[Русский](README.md) · [Architecture (RU)](docs/ARCHITECTURE.md) · [Changelog (RU)](CHANGELOG.md)

**1.0.0 · Windows x64 · WPF · .NET 8**

ghost.ggCHECKER checks a Windows PC for traces of Counter-Strike 2 cheats. Matching runs locally. Review the context of each finding before drawing conclusions.

## Features

- Scan files and archives by name, extension, hash and content signature.
- Enumerate NTFS files through the MFT and review rename events in the USN journal.
- Inspect USB history, recent activity, program execution, registry entries and signs of cleanup.
- Review Steam accounts, running processes, CS2 memory and possible injection indicators.

## Quick start

Use Windows 10 or 11 x64 with administrator privileges. Framework-dependent builds require the [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0).

1. Extract the entire release. Keep `Apps/` and `data/` beside `ghost.ggCHECKER.exe`.
2. Launch the application and confirm the administrator prompt. There are no startup dialogs: the loading window appears first, then the main window.
3. Review automatic findings or select a search scope and start a scan. Keep player reports private.

## Installation

The release file is **`ghost.ggCHECKER-1.0.0-setup.exe`** (~75 MB): one installer, no installed .NET required.

- run the installer, pick a folder and optionally a desktop shortcut;
- the app is self-contained: .NET 8, `Apps/` and `data/` are installed with it, no internet needed;
- silent install: `ghost.ggCHECKER-1.0.0-setup.exe /VERYSILENT`;
- build: `build.ps1` (produces `outputs/portable` and `outputs/selfcontained`), then compile `tools\installer.iss` with Inno Setup.

## Build

Install the .NET 8 SDK on Windows and run this command from the repository root.

```powershell
dotnet build src\ghost.ggCHECKER.csproj -c Release
```

The WPF views, services and models live in `src/Views/`, `src/Services/` and `src/Models/`. MSBuild copies `Apps/`, `data/` and top-level configuration files to the output directory.

## Integrity and privacy

Startup requires the original `data/database.json`, `data/branding.json`, `data/banner.png` and `data/app.ico`. When shipping verified changes to these files or the 18 listed executables, update the SHA-256 values in `src/Services/SelfIntegrity.cs` and rebuild.

There is no hidden telemetry. Startup may query public IP services, request Steam Community XML profiles by Steam ID, fetch avatars and publish Discord Rich Presence when configured. Remote branding images can trigger additional requests. See [security and privacy (RU)](SECURITY.md).

## License

[MIT](LICENSE) for the project code. Copyright (c) 2026 ghost.gg. [Third-party tools (RU)](docs/THIRD_PARTY.md) retain their own licenses.
