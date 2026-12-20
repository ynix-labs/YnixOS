# YnixOS Builder

Windows image engineering foundation for transparent, conservative customization. Built with C#/.NET 10, WPF and a CLI.

## Current state

The current foundation provides profile JSON validation, a non-destructive dry-run planner, tool detection and ISO structural sampling with SHA-256. The WPF shell starts and shows tool status. ISO extraction, DISM image index inspection/mount/commit, registry changes, Unattend generation, `oscdimg` rebuild and VM validation are not implemented. Do not treat this build as an MVP or use it to produce customized media.

## Requirements

Windows 10/11 x64, .NET 10 SDK (10.0.404 used for this session), PowerShell 7 or Windows PowerShell, and Git. Image servicing needs elevated rights and DISM. ISO creation needs Windows ADK Deployment Tools `oscdimg`. A clean working directory and a separate output destination are required for future build operations.

## Build and run

```powershell
dotnet build YnixOS.slnx
dotnet test YnixOS.slnx
dotnet run --project src/YnixOS.CLI -- tools
dotnet run --project src/YnixOS.CLI -- profile validate profiles/gaming-lite.json
dotnet run --project src/YnixOS.CLI -- dry-run profiles/gaming-lite.json source.iso output.iso
dotnet run --project src/YnixOS.App
```

`inspect` samples ISO structures for signatures and boot filenames; it does not mount/extract media and cannot authoritatively detect image editions or bootability.

## Safety

No real image mutation is performed by this foundation. Profiles are parsed and validated; unknown risk values and protected component removals are rejected. Dry-run only prints a plan. Never overwrite the source ISO. See [docs/SAFETY.md](docs/SAFETY.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [TODO.md](TODO.md).
