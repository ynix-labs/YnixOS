# Arquitetura

- `YnixOS.Core`: modelos de domínio e regras determinísticas para validar perfis, sem APIs do Windows.
- `YnixOS.Engine`: carregamento/validação de perfis, validação estrutural/hash de ISO, montagem temporária via PowerShell, cópia isolada de ISO ou pasta de instalação de pendrive, descoberta de arquivos, inspeção WIM/ESD via DISM, plano de simulação, geração/validação estrutural de XML autônomo e logs limitados.
- `YnixOS.CLI`: detecção de ferramentas, inspeção, validação de perfis, simulação, XML de instalação autônoma e exportação de logs.
- `YnixOS.App`: WPF em pt-BR, com `BuilderViewModel`, comandos assíncronos, barra de título fixa, ajuste inicial ao monitor, maximização sem limites artificiais e cartões responsivos.
- `YnixOS.Tests`: testes unitários isolados, sem exigir uma ISO real.

DISM e PowerShell usam comandos fixos e argumentos separados. A inspeção de ISO é somente leitura e solicita desmontagem mesmo se uma etapa posterior falhar. O serviço de área de trabalho copia o conteúdo para uma pasta gerenciada; preparação de pasta de instalação confere o SHA-256 da imagem WIM/ESD antes e depois da cópia. Operações DISM usam cópia de trabalho, manifesto de recuperação e decisão explícita de confirmar ou descartar. O reconstrutor cria uma ISO temporária e só a publica após inspeção estrutural. A simulação valida os descritores ISO/UDF sem calcular o hash completo nem montar a mídia; a inspeção explícita calcula SHA-256.

Perfis aceitam somente chaves `Nome=Valor` do catálogo de configurações de instalação autônoma (idioma, região, teclado, fuso horário, nome do computador e arquitetura). O serviço converte essas chaves para opções tipadas, gera o XML restrito, valida e aplica atomicamente à raiz de uma cópia preparada sem sobrescrita. Aplicativos continuam bloqueados porque sua remoção exige catálogo validado por edição/build. O próximo ciclo deve adicionar esse catálogo, operações de registro offline e integração com servicing real.
