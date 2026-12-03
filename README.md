<div align="center">
  <img src="docs/images/reboot-defense.png" width="100%" alt="Win Update Gate: a guardian shielding an active workspace from an unwanted restart">
  <h1>Win Update Gate</h1>
  <p><strong>Windows updates. Your selection. Your restart.</strong></p>
  <p>Stay on top of Windows updates without handing over control of when your PC restarts.</p>
  <p>
    <a href="https://github.com/thethereza/winUpdateGate/actions/workflows/build.yml"><img src="https://github.com/thethereza/winUpdateGate/actions/workflows/build.yml/badge.svg" alt="Windows build"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT license"></a>
    <img src="https://img.shields.io/badge/platform-Windows%20x64-0078D4" alt="Windows x64">
    <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  </p>
  <p><a href="#download">Download</a> &middot; <a href="#getting-started">Get started</a> · <a href="#screenshots">Screenshots</a> · <a href="docs/development.md">Developer guide</a> · <a href="https://github.com/thethereza/winUpdateGate/issues">Report an issue</a></p>
</div>

## Download

### [Download Win Update Gate for Windows x64](https://github.com/thethereza/winUpdateGate/releases/latest/download/WinUpdateGate-Setup.exe)

**Current release: [v1.1.4](https://github.com/thethereza/winUpdateGate/releases/tag/v1.1.4)** — reorganized Settings, explained protection controls, and an hour/minute/AM–PM schedule picker.

Windows 10 (build 19041 or later) or Windows 11, 64-bit. The installer includes the .NET runtime, background tasks, shortcuts, and an uninstaller. No Visual Studio, separate .NET installation, or GitHub sign-in is required.

[Release notes and all versions](https://github.com/thethereza/winUpdateGate/releases) · [SHA-256 checksum](https://github.com/thethereza/winUpdateGate/releases/latest/download/WinUpdateGate-Setup.exe.sha256) · [Installation instructions](#install-background-access)

The installer is unsigned, so Windows may display a publisher or SmartScreen warning. This application was coded by AI and has not been reviewed by a human; use it entirely at your own risk. Full isolated installation, migration, and reboot-recovery testing remains pending.

## Keep your updates. Keep your place.

An automatic Windows Update restart can cost you more than a few minutes. It can close unsaved work, interrupt a long-running task, or wipe out the application state you were relying on—even when your files are saved. Reopening everything does not always put you back where you left off.

Win Update Gate is built for people who want to stay up to date without that disruption. It puts automatic updates behind a gate while still letting you monitor available updates, review what they do, and install the ones you choose. When a restart is needed, you can save your work, finish what you are doing, and restart on your own schedule.

**Keep security updates part of your routine, and make the restart a deliberate decision.**

![Win Update Gate showing available updates in light mode](docs/images/updates-light.png)

> [!WARNING]
> This application was coded by AI and has not been reviewed by a human. It changes Windows Update policies and can install system updates. Use it entirely at your own risk. Full isolated installation, migration, and reboot-recovery testing is still pending.

## What it does

| Review before installing | Keep control of the system |
| --- | --- |
| Scan available updates, search by title or KB, and filter software, security, and driver updates. | Apply an automatic-update block, with a startup task that reasserts protection. |
| Select individual updates, select all visible rows, or clear the selection. | Download and install only after explicit confirmation. |
| Hide unwanted updates and review or restore them later. | See pending-restart status; the app never initiates an automatic restart. |
| Inspect Windows Update history and the application's operation log. | Review an explained, optional temporary-unblock retry if an installation is rejected. |

Light, dark, and system themes, a configurable daily prompt, diagnostic export, and links to Microsoft Update Catalog are built in. **Open Windows Update** opens Windows Settings; it does not request a restart or start an installation.

**Hidden updates are read locally** from Windows Update's existing data, without an online scan or a separate saved list. An animated loading indicator shows when an operation is in progress.

## Screenshots

Screenshots use preview data rather than a live scan or a capture of someone's desktop.

<details>
<summary><strong>Dark theme</strong></summary>

![Available updates in dark mode](docs/images/updates-dark.png)

</details>

<details>
<summary><strong>Settings and project link</strong></summary>

![Win Update Gate settings](docs/images/settings.png)

</details>

## Getting started

### Try the interface without installing

On Windows, install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), clone the repository, and run:

```powershell
git clone https://github.com/thethereza/winUpdateGate.git
cd winUpdateGate
dotnet run --project src/WinUpdateGate.App -- --preview
```

Preview uses sample updates. It does not scan, download, install, or change update policies. Links to Windows Settings, GitHub, and the separate setup wizard still work when explicitly opened.

The first desktop launch displays an AI-authorship and risk notice. Confirming the checkbox and continuing saves acknowledgement for that Windows user; it stays hidden on later launches unless the notice version changes.

### Install background access

Get the installer from the [Download section](#download), then follow these steps.

To build it yourself, follow the [developer guide](docs/development.md#build-the-installer). Development builds are also available as the **WinUpdateGate-windows-x64** artifact from a successful [Windows build](https://github.com/thethereza/winUpdateGate/actions/workflows/build.yml).

1. Run `WinUpdateGate-Setup.exe` from the Windows administrator account that will use the app.
2. If the original PowerShell Win Update Gate is installed, select **Migrate the existing PowerShell Win Update Gate tasks** and close its update dialog before continuing.
3. Setup installs the app and bundled .NET runtime, creates shortcuts, protects program files, and configures its background tasks.
4. Open Win Update Gate and choose **Check for updates**.

The installer does not require Visual Studio or a separate .NET installation on the target PC. Setup and the app do not automatically install available Windows updates.

### Uninstall

**Hidden updates stay hidden after uninstalling.** If you want Windows to offer them again, restore them from **Hidden updates** in the app before uninstalling.

Use **Windows Settings → Apps → Win Update Gate → Uninstall**, or run `unins000.exe` from the installation directory. Uninstall removes the background tasks and installed files, and restores the original captured Windows Update settings. **Restoring those settings may re-enable automatic updates.** Recovery snapshots, logs, and user preferences are retained.

## How it works

The desktop normally runs without elevation. Setup creates a protected, elevated worker that the UI starts through Task Scheduler. Requests travel over a local named pipe restricted to the installing user's SID. The worker accepts defined operations, not arbitrary commands or executable paths.

| Task | Runs as | Responsibility |
| --- | --- | --- |
| `WinUpdateGateDesktop-Worker` | Installing administrator account, elevated | On-demand scans, selected installation, hidden updates, scheduling, and policy changes |
| `WinUpdateGateDesktop-DailyPrompt` | Installing user, normal privileges | Scheduled scan and selection window; stays silent when no visible updates are available |
| `WinUpdateGateDesktop-BootGuard` | SYSTEM | Reasserts the block at startup and provides interruption recovery |

Update identities and revisions are checked again before installation, so an old list cannot blindly reinstall a changed or already-installed package. The desktop and worker share a versioned request/response protocol.

## Compatibility and limits

- Targets **Windows x64**, with Windows 10 build 19041 or later as the installer minimum.
- Uses Windows Update Agent COM APIs, Task Scheduler, and registry policies. Some pause behavior relies on an undocumented Windows setting; future Windows changes can affect it.
- The Windows 10 Pro scan workaround keeps `NoAutoUpdate` enabled while temporarily removing pause dates, then restores the block. Equivalent blocking on Home and other unverified editions is **not claimed**.
- Windows Settings or an explicit manual update action can change policies or stage updates independently of this app. Existing staged updates can still finish during a restart.
- Build and automated tests are verified. A live scan has been exercised; a full isolated install/uninstall, migration, and reboot-recovery cycle has not yet been verified.

## Develop and contribute

Open `WinUpdateGate.sln` in **Visual Studio 2026** with the **.NET desktop development** workload. Set `WinUpdateGate.App` as the startup project and use its **Preview** profile to edit XAML safely.

```powershell
dotnet build WinUpdateGate.sln -c Release
dotnet test WinUpdateGate.sln -c Release
```

```text
src/
  WinUpdateGate.App/       WPF views, view models, controls, preferences, branding
  WinUpdateGate.Core/      Shared models, worker protocol, selection validation
  WinUpdateGate.Windows/   Windows Update, policy, IPC, Task Scheduler, deployment
tests/
  WinUpdateGate.Tests/     Regression tests
installer/                Setup/uninstall script and risk notice
tools/                    Build, icon conversion, and screenshot scripts
docs/                     Developer guide, architecture, and screenshots
```

See [development](docs/development.md), [architecture](docs/architecture.md), and [contributing](CONTRIBUTING.md) for details. Please do not test update installation or policy changes on a workstation as part of an ordinary test run.

## License

[MIT](LICENSE) — Copyright © 2026 thethereza. Third-party dependencies retain their own [licenses and notices](THIRD_PARTY_NOTICES.md).
