Download **WinUpdateGate-Setup.exe** below for Windows x64. The installer includes the .NET runtime, background tasks, shortcuts, and an uninstaller. Visual Studio is not required.

Win Update Gate lets you monitor and install selected Windows updates and choose when to restart. See the [README](https://github.com/thethereza/winUpdateGate#readme) for setup, legacy migration, and usage.

This version fixes first-time background configuration failing with “The system cannot find the file specified” when legacy scheduled tasks are absent. Setup no longer opens the app after failed configuration. The uninstaller now reminds you to restore hidden updates first if you want Windows to offer them again; uninstall does not unhide updates.

It also fixes a worker-start timing issue that could make an immediate second request time out while the previous worker was exiting.

Hidden updates now use a local-only Windows Update search, with no separate app-managed cache and no pause-policy changes for that lookup. An animated progress indicator and operation status show while requests are running; navigation is temporarily disabled to prevent overlapping page requests.

**This application was coded by AI and has not been reviewed by a human. Use it entirely at your own risk.** Automated builds and tests pass before publication; isolated installation, migration, uninstall, and reboot-recovery validation remain pending. The installer is unsigned, so Windows may display a publisher or SmartScreen warning.

The accompanying `.sha256` file contains the installer checksum. To check a downloaded file in PowerShell:

```powershell
Get-FileHash .\WinUpdateGate-Setup.exe -Algorithm SHA256
```
