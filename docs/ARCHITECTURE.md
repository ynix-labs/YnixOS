# Arquitetura

- `YnixOS.Core`: modelos de domínio e regras determinísticas para validar perfis, sem APIs do Windows.
- `YnixOS.Engine`: carregamento de perfis, validação estrutural/hash de ISO, montagem temporária de ISO via PowerShell, descoberta de arquivos, inspeção WIM/ESD via DISM, plano de simulação, geração/validação estrutural de XML autônomo e logs limitados.
- `YnixOS.CLI`: detecção de ferramentas, inspeção, validação de perfis, simulação, XML de instalação autônoma e exportação de logs.
- `YnixOS.App`: WPF em pt-BR, com `BuilderViewModel`, comandos assíncronos, barra de título fixa, ajuste inicial ao monitor, maximização sem limites artificiais e cartões responsivos.
- `YnixOS.Tests`: testes unitários isolados, sem exigir uma ISO real.

DISM e PowerShell usam comandos fixos e argumentos separados. A inspeção de ISO é somente leitura e solicita desmontagem mesmo se uma etapa posterior falhar. Ela ainda não extrai uma área de trabalho nem monta um WIM. O Dry Run é assíncrono na interface para não congelar a janela enquanto calcula o hash de uma ISO grande.

A futura mutação de imagens deverá usar operações permitidas tipadas, espaço isolado, bloqueio entre processos, cancelamento, timeout, decisão explícita de confirmar/descartar, diagnóstico de limpeza e testes de integração com mídia de laboratório autorizada.
