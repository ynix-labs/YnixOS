# Guia de compilação

Instale o SDK .NET 10 e compile no Windows:

```powershell
dotnet restore YnixOS.slnx
dotnet build YnixOS.slnx
dotnet test YnixOS.slnx
```

Inicie a interface com `dotnet run --project src/YnixOS.App`; consulte a ajuda da CLI com `dotnet run --project src/YnixOS.CLI -- help`. O WPF usa `net10.0-windows`. Os perfis JSON são copiados para junto do executável.

A análise de ISO precisa do Windows PowerShell e dos cmdlets Storage (`Mount-DiskImage`, `Get-DiskImage`, `Get-Volume`, `Dismount-DiskImage`), além do DISM. É necessário ter uma ISO real para exercitar o fluxo completo. Arquivos WIM/ESD podem ser consultados diretamente com `image-info`, mas o DISM pode exigir terminal elevado.

A personalização de imagens via DISM ainda não foi implementada. A reconstrução de ISO precisará do Windows ADK Deployment Tools e de `oscdimg.exe`, ausente no ambiente verificado. Uma compilação bem-sucedida não comprova suporte completo.
