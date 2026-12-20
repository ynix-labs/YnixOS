# YnixOS Builder

Ferramenta de engenharia de imagens do Windows, desenvolvida em C#/.NET 10, WPF e CLI. O projeto continua em desenvolvimento e ainda não é um MVP.

## O que já está implementado

- Interface WPF em português do Brasil, com barra superior fixa para minimizar, maximizar/restaurar e fechar. A janela ajusta seu tamanho inicial à área de trabalho do monitor, sem limitar o modo maximizado; os painéis mudam de coluna conforme a largura e a página rola quando a altura disponível é menor.
- Carregamento e validação dos perfis JSON iniciais. Alterações em aplicativos e registro são bloqueadas porque ainda não existe catálogo revisado.
- CLI para detectar ferramentas, validar perfis, simular alterações, analisar imagens WIM/ESD com DISM, gerar e validar XML de instalação autônoma e exportar logs.
- Inspeção de ISO 9660 com SHA-256. A análise de uma ISO monta a origem temporariamente para leitura, encontra `sources\\install.wim`/`install.esd`, consulta índices/edições/arquitetura/versão com DISM, verifica arquivos comuns de boot BIOS/UEFI e solicita desmontagem em `finally`.
- Logs JSON Lines estruturados, com rotação limitada e exportação ZIP.

A interface WPF foi executada antes da última revisão do layout. A versão final responsiva compila, mas sua aparência precisa de nova confirmação interativa. Não havia uma ISO real; o caminho de inspeção de ISO ainda não foi executado com mídia real.

## O que falta

Montagem e desmontagem de imagens WIM/ESD para personalização, catálogo de componentes, alterações offline de registro, execução das personalizações, matriz completa de compatibilidade, pipeline de build, reconstrução com `oscdimg`, validação final de ISO e testes em Hyper-V. O XML de instalação autônoma não foi validado pelo Windows SIM. Não use esta versão para produzir mídia personalizada.

## Requisitos

Windows 10/11 x64, SDK .NET 10 (10.0.404 usado nesta sessão), Windows PowerShell, DISM e Git. A inspeção de ISO usa `Mount-DiskImage` e exige permissões disponíveis para a conta atual. A manutenção de imagens exige elevação. A criação de ISO requer `oscdimg` do Windows ADK; essa ferramenta não foi detectada neste ambiente.

## Compilar e executar

```powershell
dotnet build YnixOS.slnx
dotnet test YnixOS.slnx
dotnet run --project src/YnixOS.CLI -- tools
dotnet run --project src/YnixOS.CLI -- perfil validar profiles/gaming-lite.json
dotnet run --project src/YnixOS.CLI -- dry-run profiles/gaming-lite.json origem.iso destino.iso
dotnet run --project src/YnixOS.CLI -- inspect origem.iso
dotnet run --project src/YnixOS.CLI -- imagem-info origem.esd
dotnet run --project src/YnixOS.CLI -- unattend generate resposta.xml pt-BR pt-BR 0416:00000416 'E. South America Standard Time' LAB-PC x64
dotnet run --project src/YnixOS.CLI -- unattend validate resposta.xml
dotnet run --project src/YnixOS.CLI -- logs export logs.zip
dotnet run --project src/YnixOS.App
```

Os nomes dos comandos da CLI permanecem como palavras-chave técnicas. As mensagens, rótulos, perfis e documentação estão em português do Brasil. A validação de instalação autônoma verifica sintaxe XML, namespace e segurança de credenciais; ela não comprova compatibilidade com uma compilação específica do Windows. A exportação de logs cria um ZIP novo e não sobrescreve um arquivo existente.

Consulte [docs/SAFETY.md](docs/SAFETY.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/PROFILES.md](docs/PROFILES.md) e [TODO.md](TODO.md).
