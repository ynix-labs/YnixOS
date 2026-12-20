# TODO

## P0 — next
- [x] Create .NET 10 solution and project boundaries.
- [x] Add baseline profile validation, dry-run planner, tool detection and docs.
- [x] Build succeeds with .NET SDK 10.0.404 (0 warnings, 0 errors).
- [x] Run baseline xUnit suite (5 passed).
- [x] Publish public repository under Ynix Labs (`ynix-labs/YnixOS`).
- [ ] Add structured rotating logs and CLI exit-code coverage.
- [ ] Replace ISO byte sampling with safe mount/extract and authoritative DISM `/Get-WimInfo` inspection.

## P1 — image engine
- [ ] Isolated workspace/path policy and concurrency lock.
- [ ] Safe extract, DISM mount/inventory/commit/discard lifecycle with cancellation and cleanup.
- [ ] Allowlisted AppX/capability catalog and compatibility checks.
- [ ] Offline registry transaction/rollback.
- [ ] Unattend model, XML validation and review.
- [ ] ADK detection, oscdimg argument construction, rebuild and SHA-256 validation.

## P2 — product quality
- [ ] Complete MVVM dashboard, source, profiles, customization, tweaks, unattend, build and validation screens.
- [ ] Integration tests on lab media; optional disposable Hyper-V automation.
- [ ] Windows edition/build/architecture compatibility matrix and support lifecycle documentation.
- [ ] Packaging, signing/release workflow and reproducible distribution.
