# Arquitetura

- `YnixOS.Core`: modelos de domínio e regras determinísticas para validar perfis, sem APIs do Windows.
- `YnixOS.Engine`: carregamento de perfis, validação estrutural/hash de ISO, montagem temporária de ISO via PowerShell, descoberta de arquivos, inspeção WIM/ESD via DISM, plano de simulação, geração/validação estrutural de XML autônomo e logs limitados.
- `YnixOS.CLI`: detecção de ferramentas, inspeção, validação de perfis, simulação, XML de instalação autônoma e exportação de logs.
- `YnixOS.App`: WPF em pt-BR, com `BuilderViewModel`, comandos assíncronos, barra de título fixa, ajuste inicial ao monitor, maximização sem limites artificiais e cartões responsivos.
- `YnixOS.Tests`: testes unitários isolados, sem exigir uma ISO real.

DISM e PowerShell usam comandos fixos e argumentos separados. A inspeção de ISO é somente leitura e solicita desmontagem mesmo se uma etapa posterior falhar. O serviço de área de trabalho copia o conteúdo para uma pasta gerenciada; operações DISM usam cópia de trabalho, manifesto de recuperação e decisão explícita de confirmar ou descartar. O reconstrutor cria uma ISO temporária e só a publica após inspeção estrutural. A simulação é assíncrona para não congelar a janela enquanto calcula o hash de uma ISO grande.

O próximo ciclo de engenharia deve adicionar operações permitidas tipadas para personalização, catálogo revisado de componentes, validação por edição/build, diagnóstico de limpeza e testes de integração com mídia de laboratório autorizada.
