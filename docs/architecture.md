# Architecture

Win Update Gate separates portable data and validation from Windows integration and the WPF desktop. The executable supports both interactive and background modes; there is no continuously running Windows service.

```mermaid
flowchart LR
    UI[WPF desktop] -->|Start registered task| TS[Task Scheduler]
    TS --> Worker[Elevated worker]
    UI <-->|User-restricted named pipe| Worker
    Worker --> WUA[Windows Update Agent]
    Worker --> Policy[Update policies and pause settings]
    Boot[Startup guard as SYSTEM] --> Policy
```

## Projects

| Project | Responsibility |
| --- | --- |
| `WinUpdateGate.Core` | Update rows, versioned request/response records, and identity/revision selection validation. No Windows APIs. |
| `WinUpdateGate.Windows` | COM update access, registry policies, worker IPC, scheduled tasks, setup, migration, and restoration. |
| `WinUpdateGate.App` | Startup routing, WPF views, selection/filter view model, theme and notice preferences, and external links. |
| `WinUpdateGate.Tests` | Selection, formatting, protocol, preference compatibility, filtering, and snapshot-conversion regressions. |

## Operations and protection

The worker serializes update operations with a named mutex. Scans use WUA search criteria for visible or hidden, uninstalled updates. Selected identities and revisions are rescanned and validated before installation. COM objects stay inside the worker; the UI receives data records.

On supported policy editions, the scan workaround leaves `NoAutoUpdate=1` in force while temporarily removing pause dates, and reasserts the block in a `finally` path. An install rejection can offer an explicit temporary-unblock retry. The boot guard reasserts protection after a restart or interruption; it does not install updates or initiate a restart.

## Deployment and state

Setup copies a self-contained build to `%ProgramFiles%\WinUpdateGateDesktop`, applies restricted write permissions, and registers the three tasks described in the README. Inno Setup owns shortcuts, the Windows Apps entry, and the file uninstaller. The app's noninteractive package modes configure and remove background state.

Original registry values, operation logs, and recovery markers live in `%ProgramData%\WinUpdateGateDesktop`. Appearance and versioned risk-notice acknowledgement live under `%LocalAppData%\WinUpdateGateDesktop`. The first original-settings snapshot is preserved across upgrades. Migration imports the legacy original snapshot and backs up its task XML before disabling legacy tasks.

The installer checks for active app and Windows Update operations before changing files. An unsuccessful configuration attempts to restore prior task definitions and policy values. Uninstall performs background cleanup after confirmation and stops if cleanup fails, before proceeding with file removal.

These are implementation behaviors, not a claim that every failure/reboot scenario has been verified. The system-level validation limitations in the README remain applicable.
