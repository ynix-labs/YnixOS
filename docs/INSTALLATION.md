# Instalação

Esta é uma compilação a partir do código-fonte, não um pacote de distribuição. Instale o SDK .NET 10 no Windows, clone o repositório da Ynix Labs e siga o [guia de compilação](BUILD_GUIDE.md). A interface desktop é exclusiva do Windows e copia os perfis para a pasta de saída.

A análise de ISO precisa dos cmdlets Storage do Windows PowerShell e do DISM. A reconstrução de ISO requer `oscdimg` do Windows ADK. Aplique um perfil a uma cópia preparada com `dotnet run --project src/YnixOS.CLI -- perfil aplicar <perfil.json> <pasta-da-mídia-preparada>`. As chaves aceitas são `Idioma`, `Região`, `Teclado`, `FusoHorário`, `NomeComputador` e `Arquitetura`, sempre em `Nome=Valor`.
