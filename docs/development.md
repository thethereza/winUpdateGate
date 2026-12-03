# Developer guide

## Requirements

- Windows x64 and the .NET 10 SDK selected by `global.json`.
- Visual Studio 2026 with .NET desktop development for the XAML designer.
- PowerShell for build tooling; Inno Setup 6.7.3 for installer compilation.

The root `.vsconfig` lists the minimal Visual Studio workload. No machine-specific IDE export is required.

## Build and test

```powershell
dotnet restore WinUpdateGate.sln
dotnet build WinUpdateGate.sln -c Release
dotnet test WinUpdateGate.sln -c Release
dotnet format WinUpdateGate.sln whitespace
```

Tests do not install Windows updates, register background tasks, or modify update policy. Run system-level deployment and recovery tests in a disposable Windows VM.

## Edit the interface

Open `WinUpdateGate.sln`, set `WinUpdateGate.App` as the startup project, and select the **Preview** launch profile. Views are under `src/WinUpdateGate.App/Views`, with XAML and code-behind together. Designer data comes from `UpdatesViewModel`, which has no Windows API calls.

```powershell
dotnet run --project src/WinUpdateGate.App -- --preview
dotnet run --project src/WinUpdateGate.App -- --preview --dark
```

Preview uses sample updates and simulated protection/restart status. External links and the separate setup wizard remain explicit user actions. The normal **Desktop** profile talks to the protected worker after setup.

## Build the installer

Install the Inno Setup compiler, then run:

```powershell
winget install --id JRSoftware.InnoSetup --exact
./tools/Build-Installer.ps1
```

The script runs tests, publishes a self-contained x64 build, compiles `installer/WinUpdateGate.iss`, and writes:

```text
artifacts/installer/WinUpdateGate-Setup.exe
artifacts/installer/WinUpdateGate-Setup.exe.sha256
```

Use `-Compiler <path-to-ISCC.exe>` for a custom compiler location. `-SkipTests` is intended for CI after an earlier test step. Building a setup package does not run it. Local builds are unsigned unless a maintainer adds a signing process.

Setup is intended for the Windows administrator account that will use the application. It creates an elevated on-demand worker for that account, a normal-privilege daily prompt, and a SYSTEM startup guard. It is not a multi-user service broker.

### Legacy migration

If the PowerShell tool is active, select migration in Setup and close its dialog before proceeding. Setup refuses to compete with enabled legacy tasks without that explicit choice. It preserves original settings and backs up task XML under the protected application data directory. Old source files and backups are not deleted.

### Removal and recovery

Use Windows Apps or the generated `unins000.exe`. The uninstaller removes tasks and restores the original captured policy before deleting program files. This may restore automatic updates. Logs, original snapshots, and per-user preferences are retained for recovery.

The executable also has engineering-only `--setup`, `--migrate-legacy`, and `--remove` modes for compatibility. Normal deployment and upgrades should use the packaged installer. Package configuration/removal modes require elevation and the protected installation path.

## Screenshots and branding

```powershell
./tools/Capture-Screenshots.ps1
./tools/Build-Icon.ps1
```

Screenshot capture renders the application itself using preview data; it does not capture the desktop. It bypasses the startup notice without recording acknowledgement. The icon script converts the checked-in PNG into a multi-resolution ICO without regenerating the logo.

## Explicit diagnostic scan

```powershell
WinUpdateGate.exe --scan-report C:\path\to\report.json
```

This mode invokes search, not download or installation. On supported policy editions it performs the pause-date workaround while retaining `NoAutoUpdate`, then restores the block. Unlike an ordinary test run, it is an explicit Windows Update operation and can change the pause timestamps. Review and redact reports before sharing.

## CI

The Windows workflow restores, builds, tests, and packages the installer. Third-party actions are pinned to commits. The compiler download is versioned and checksum-verified. Workflow artifacts contain the installer and SHA-256 file; they do not contain user state or live diagnostic reports.

### Publish a release

Set the same version in `Directory.Build.props` and `installer/WinUpdateGate.iss`, commit the changes, and push a matching version tag:

```powershell
git push origin main
git tag v1.1.0
git push origin v1.1.0
```

Use a new version for each release. Tag builds validate both version files, then run the normal build, tests, and installer packaging. Only after that succeeds does a separate job receive release-write permission, download the tested artifact, verify its checksum, and publish a GitHub Release with the installer and checksum. Main-branch builds and pull requests cannot publish releases. The release is created as a draft with both assets before it becomes public. Release notes come from `.github/release-notes.md`; update them when behavior or validation changes.

Existing releases are never overwritten. If publication fails after creating a draft, inspect that draft and its assets before publishing it manually or deleting it to retry. Normal workflow reruns of an already published tag fail publication rather than replacing downloads.
