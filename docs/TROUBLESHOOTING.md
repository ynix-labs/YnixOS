# Troubleshooting

- Restore/build errors: verify `dotnet --info` and restore NuGet connectivity.
- `oscdimg` unavailable: install the matching Windows ADK Deployment Tools or define `OSCDIMG` to the executable path. ISO creation is not implemented yet.
- ISO inspection errors: confirm the file exists and is readable. Structural sampling is not full ISO validation.
- Profile rejected: inspect JSON syntax, risk level, ID and protected component entries.
- WPF launch: run on Windows with the .NET 10 Windows Desktop runtime.
