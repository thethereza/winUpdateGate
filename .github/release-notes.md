Download **WinUpdateGate-Setup.exe** below for Windows x64. The installer includes the .NET runtime, background tasks, shortcuts, and an uninstaller. Visual Studio is not required.

Win Update Gate lets you monitor and install selected Windows updates and choose when to restart. See the [README](https://github.com/thethereza/winUpdateGate#readme) for setup, legacy migration, and usage.

Settings now place each protection control on its own row with an explanation, group the theme buttons, and give diagnostics export a separate row. The redundant Open installer button is removed. Everything fits within the existing minimum window size without scrollbars.

The daily reminder uses a **When to run** picker with hours, five-minute intervals, and AM/PM. Noon and midnight conversion are covered by tests. Existing schedules are not changed until you choose Save schedule; an existing minute outside the five-minute choices is displayed at the previous five-minute interval.

Hidden updates continue to use local Windows data without an app-managed cache. Operation progress feedback and the installer fixes from previous releases are included.

**This application was coded by AI and has not been reviewed by a human. Use it entirely at your own risk.** Automated builds and tests pass before publication; isolated installation, migration, uninstall, and reboot-recovery validation remain pending. The installer is unsigned, so Windows may display a publisher or SmartScreen warning.

The accompanying `.sha256` file contains the installer checksum. To check a downloaded file in PowerShell:

```powershell
Get-FileHash .\WinUpdateGate-Setup.exe -Algorithm SHA256
```
