# Build guide

Install .NET 10 SDK and build on Windows with `dotnet build YnixOS.slnx`. Run `dotnet test YnixOS.slnx`. The WPF project targets `net10.0-windows`. For future image operations install Windows ADK Deployment Tools and verify `oscdimg.exe`; DISM is supplied by Windows. ADK and elevated servicing prerequisites are not needed for this foundation.
