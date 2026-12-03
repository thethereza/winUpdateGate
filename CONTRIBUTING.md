# Contributing

Thank you for helping improve Win Update Gate. Small, focused pull requests are easiest to review.

1. Read the [developer guide](docs/development.md) and [architecture overview](docs/architecture.md).
2. Use preview mode for interface work. Do not activate setup or change Windows Update settings during normal build/test work.
3. Keep Windows-specific integration in `WinUpdateGate.Windows`; keep shared models and validation in `WinUpdateGate.Core`.
4. Run `dotnet build -c Release` and `dotnet test -c Release` before submitting a change.
5. Include screenshots for visible interface changes and describe any installation, policy, or recovery behavior you changed.

Use an isolated Windows VM for deployment, update installation, interruption, and reboot-recovery tests. Document the Windows edition/build and what was actually verified. Do not report an ordinary unit-test run as proof of system-level recovery.

Never commit local project definitions, credentials, restore snapshots, logs, personal configuration, or build output. Report defects through [GitHub Issues](https://github.com/thethereza/winUpdateGate/issues), with redacted diagnostics where useful.

Contributions are provided under the project's [MIT license](LICENSE).
