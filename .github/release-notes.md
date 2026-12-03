Download **WinUpdateGate-Setup.exe** below for Windows x64. The installer includes the .NET runtime, background tasks, shortcuts, and an uninstaller. Visual Studio is not required.

Win Update Gate lets you monitor and install selected Windows updates and choose when to restart. See the [README](https://github.com/thethereza/winUpdateGate#readme) for setup, legacy migration, and usage.

**This application was coded by AI and has not been reviewed by a human. Use it entirely at your own risk.** Automated builds and tests pass before publication; isolated installation, migration, uninstall, and reboot-recovery validation remain pending. The installer is unsigned, so Windows may display a publisher or SmartScreen warning.

The accompanying `.sha256` file contains the installer checksum. To check a downloaded file in PowerShell:

```powershell
Get-FileHash .\WinUpdateGate-Setup.exe -Algorithm SHA256
```
