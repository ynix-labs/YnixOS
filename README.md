# YnixOS Builder

Ferramenta de engenharia de imagens do Windows, desenvolvida em C#/.NET 10, WPF e CLI. O projeto continua em desenvolvimento e ainda não é um MVP.

## O que já está implementado

- Interface WPF em português do Brasil com fluxo enxuto: escolher ISO ou pendrive inicia a cópia automaticamente, encontra `install.wim`/`install.esd`, identifica as edições e prepara o destino da ISO. A guia Componentes abre ao terminar a preparação. Os campos se reorganizam conforme a largura da janela; o log permanece visível no rodapé.
- Carregamento e validação dos perfis JSON iniciais. Configurações de idioma, teclado, fuso, nome e arquitetura são suportadas; a gestão de aplicativos provisionados fica na guia Componentes.
- CLI em PT-BR para detectar ferramentas, validar/aplicar perfis, simular alterações, analisar imagens WIM/ESD com DISM, preparar cópia de ISO ou pasta de instalação de pendrive, validar XML autônomo, montar/confirmar/descartar imagens de trabalho e reconstruir ISO.
- CLI de perfis permite importar, exportar, duplicar e comparar arquivos JSON validados, sempre sem sobrescrever arquivos existentes.
- Perfis aplicam idioma, região, teclado, fuso horário, nome do computador e arquitetura por `autounattend.xml` restrito e validado, sem sobrescrever arquivos na cópia gerenciada.
- A guia Componentes monta uma cópia privada WIM/ESD, lista todos os pacotes AppX provisionados que o DISM identifica, remove os selecionados e provisiona APPX/MSIX/bundles com dependências e licença XML opcionais. As alterações só chegam à cópia preparada depois de confirmar a sessão; descartar abandona as alterações. A mídia original não é modificada.
- Inspeção de ISO 9660 e UDF com SHA-256. A análise monta a origem temporariamente para leitura, encontra `sources\\install.wim`/`install.esd`, consulta índices/edições/arquitetura/versão com DISM, verifica arquivos comuns de boot BIOS/UEFI e solicita desmontagem em `finally`.
- Logs JSON Lines estruturados, com rotação limitada e exportação ZIP. O Dry Run lê somente metadados do arquivo e descritores ISO/UDF, sem calcular hash completo nem montar a imagem; a inspeção explícita calcula SHA-256 e monta a origem em modo somente leitura. O mecanismo de montagem DISM protege a origem usando cópia de trabalho; ESD é exportado para WIM antes da montagem e há recuperação de sessão registrada.
- Preparação de área de trabalho isolada a partir de ISO ou pendrive. Cópias concluídas são reutilizadas; cópias interrompidas continuam dos arquivos já concluídos, sem repetir o trabalho. Formulário PT-BR para gerar XML seguro, aplicação atômica de `autounattend.xml` validado e reconstrução de ISO com inspeção estrutural antes da publicação.

A interface inicia maximizada na área útil do monitor e mantém os controles para restaurar e redimensionar. A geração da ISO usa o IMAPI2FS incluído no Windows, sem exigir instalação do ADK. A ISO ainda precisa ser validada em máquina virtual para confirmar a inicialização real.

## O que falta

Inventário e operação sobre recursos opcionais e capabilities do Windows, alterações offline de registro, validação do XML com Windows SIM e matriz de compatibilidade por edição/build. A guia Componentes cobre pacotes AppX provisionados; o DISM pode rejeitar pacotes necessários ou incompatíveis com a edição selecionada.

## Requisitos

Windows 10/11 x64, SDK .NET 10, Windows PowerShell e DISM. A inspeção de ISO usa `Mount-DiskImage` e exige permissões disponíveis para a conta atual. A manutenção de imagens exige elevação. A geração de ISO usa o componente IMAPI2FS do próprio Windows e não requer o ADK.

## Compilar e executar

```powershell
dotnet build YnixOS.slnx
dotnet test YnixOS.slnx
dotnet run --project src/YnixOS.CLI -- ferramentas
dotnet run --project src/YnixOS.CLI -- perfil validar profiles/gaming-lite.json
dotnet run --project src/YnixOS.CLI -- midia preparar-pasta 'D:\x64'
dotnet run --project src/YnixOS.CLI -- perfil aplicar profiles/clean-everyday.json <pasta-da-mídia-preparada>
dotnet run --project src/YnixOS.CLI -- simular profiles/gaming-lite.json origem.iso destino.iso
dotnet run --project src/YnixOS.CLI -- analisar-iso origem.iso
dotnet run --project src/YnixOS.CLI -- validar-iso resultado.iso
dotnet run --project src/YnixOS.CLI -- imagem-info origem.esd
dotnet run --project src/YnixOS.CLI -- autonomo gerar resposta.xml pt-BR pt-BR 0416:00000416 'E. South America Standard Time' LAB-PC x64
dotnet run --project src/YnixOS.CLI -- autonomo validar resposta.xml
dotnet run --project src/YnixOS.CLI -- logs exportar logs.zip
dotnet run --project src/YnixOS.App
```

Os exemplos usam os comandos em português do Brasil. Aliases em inglês continuam disponíveis para compatibilidade. A validação de instalação autônoma verifica sintaxe XML, namespace e segurança de credenciais; ela não comprova compatibilidade com uma compilação específica do Windows. A exportação de logs cria um ZIP novo e não sobrescreve um arquivo existente.

Consulte [docs/SAFETY.md](docs/SAFETY.md), [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/PROFILES.md](docs/PROFILES.md), [CONTRIBUTING.md](CONTRIBUTING.md) e [TODO.md](TODO.md).
