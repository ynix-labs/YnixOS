# Guia de compilação

Instale o SDK .NET 10 e compile no Windows:

```powershell
dotnet restore YnixOS.slnx
dotnet build YnixOS.slnx
dotnet test YnixOS.slnx
```

Inicie a interface com `dotnet run --project src/YnixOS.App`; consulte a ajuda da CLI com `dotnet run --project src/YnixOS.CLI -- ajuda`. Os comandos da CLI incluem `ferramentas`, `analisar-iso`, `imagem-info`, `perfil validar`, `simular`, `midia preparar`, `midia gerar-iso`, `imagem preparar`, `imagem finalizar`, `autonomo validar/gerar/aplicar` e `logs exportar`.

`midia preparar <origem.iso>` monta a origem somente para leitura e copia os arquivos para uma pasta isolada gerenciada. `autonomo aplicar <workspace> <resposta.xml>` aceita somente uma cópia gerenciada com manifesto válido. `midia gerar-iso <workspace> <destino.iso>` valida a estrutura, cria o arquivo temporário com BIOS/UEFI pelo IMAPI2FS incluído no Windows e só publica a ISO depois da inspeção. `validar-iso <arquivo.iso>` repete a inspeção estrutural em uma ISO existente. A geração não requer o Windows ADK.

O ciclo de imagem exige terminal elevado. `imagem preparar <arquivo.wim|arquivo.esd> <índice> <pasta-de-trabalho>` cria uma cópia de trabalho; para ESD, exporta o índice selecionado para WIM antes da montagem. Use uma pasta em disco local: o programa bloqueia pasta de trabalho na mesma unidade removível da origem. `imagem finalizar <pasta-de-trabalho> confirmar|descartar` encerra a sessão. Se a CLI fechar inesperadamente, o manifesto da sessão permite recuperar o diretório com o mesmo comando. Nunca aponte a manutenção para a mídia original.

A inspeção de ISO precisa do Windows PowerShell, cmdlets Storage (`Mount-DiskImage`, `Get-DiskImage`, `Get-Volume`, `Dismount-DiskImage`) e DISM. A validação de XML comprova sintaxe e uma lista restrita de configurações; não substitui Windows SIM nem valida compatibilidade com cada versão de destino.
