# Plano de entrega

## P0 — ciclo funcional mínimo
- [x] Solução .NET 10 com Core, Engine, CLI, WPF, injeção de dependência e logs.
- [x] Validação de perfil, bloqueio de componentes protegidos por nome exato e bloqueio de alterações sem catálogo revisado; Dry Run lista solicitações, proteções e bloqueios.
- [x] CLI em PT-BR para ferramentas, inspeção, simulação, mídia, imagem, XML autônomo e logs.
- [x] Inspeção DISM por índice com arquitetura, edição, versão e tamanho; pendrive x64 real identificou quatro edições em consulta somente leitura.
- [x] Fluxo de inspeção ISO em modo de leitura, hash, descoberta de imagem e desmontagem solicitada na limpeza; a inspeção da mídia UDF disponível chegou ao DISM, mas a enumeração por ISO real segue pendente por exigir elevação.
- [x] Simulação de prontidão verifica estrutura, caminhos e ferramentas, sem alterar arquivos.
- [x] XML autônomo restrito validado e aplicado atomicamente a cópia gerenciada de mídia.
- [x] Preparar mídia a partir de uma pasta de instalação do pendrive em cópia local validada, preservando a origem e ignorando links de reanálise.
- [x] Preparar a raiz completa do pendrive x64/x86 em cópia local; hashes dos ESDs copiados coincidem com os arquivos de origem e BIOS/UEFI foram encontrados.
- [x] Preparação recusa o manifesto se o hash do ESD/WIM da cópia divergir do arquivo de origem.
- [x] Formulário desktop gera XML autônomo PT-BR com valores editáveis e validação estrutural antes de gravar; compatibilidade por compilação Windows ainda pendente de Windows SIM.
- [x] Preparação de área de trabalho isolada com manifesto e proteção contra links de reanálise.
- [x] Ciclo DISM implementado com cópia, exportação ESD→WIM, montagem, confirmação/descarte e recuperação de sessão; o ciclo completo com DISM real ainda precisa ser executado em cópia de laboratório.
- [x] Reconstrutor de ISO com argumentos BIOS/UEFI, validação estrutural temporária, hash e publicação sem sobrescrita.
- [x] Comando `validar-iso` verifica a estrutura final, edições e presença de inicialização BIOS/UEFI.
- [x] Interface responsiva em PT-BR; documentação de uso e segurança.
- [x] Documentação em PT-BR de arquitetura, instalação, compilação, segurança, troubleshooting, perfis e contribuição.
- [x] Interface reorganizada em guias Mídia, Perfil, Instalação e Relatório; opções de instalação cabem em 1360×768 e o relatório foi reduzido.
- [x] CLI permite importar, exportar, duplicar e comparar perfis com validação e sem sobrescrita.
- [x] Dry Run verifica a estrutura ISO/UDF sem montar nem calcular o hash completo; o SHA-256 permanece na inspeção explícita.
- [x] CLI de aplicação de perfil informa separadamente as opções solicitadas e os valores efetivos, incluindo padrões PT-BR; cobertura unitária dedicada.
- [x] Compilação sem avisos/erros e 45 testes automatizados aprovados (última execução: 20/12/2026).
- [x] Preparar mídia real do pendrive em cópia local e reconstruir uma ISO x64/x86 com `oscdimg`.
- [x] Executar montagem/descarte usando DISM real numa cópia de laboratório; o descarte removeu a sessão sem manter montagem.
- [x] Instalar/detectar Windows ADK Deployment Tools e reconstruir ISO real com `oscdimg`.
- [x] Validar ISO final e inicialização do Windows Setup em VM QEMU descartável (menu de boot e tela de idioma PT-BR).
- [ ] Validar XML com Windows SIM para uma compilação alvo.

## P1 — personalizações
- [x] Listar/remover pacotes AppX provisionados e adicionar APPX/MSIX em cópia WIM/ESD montada, com dependências/licença opcionais.
- [ ] Catálogo de recursos opcionais e capabilities com regras de compatibilidade por edição/build; verificar pacotes críticos antes de oferecer remoção ampla.
- [x] Aplicar configurações suportadas de idioma, região, teclado, fuso, nome e arquitetura via XML autônomo validado na cópia da mídia; remoção de aplicativos ainda bloqueada até existir catálogo compatível.
- [ ] Transação de registro offline, backups e reversão.
- [ ] Matriz Windows por edição/build/arquitetura e documentação de suporte.

## P2 — produto e distribuição
- [ ] Editar perfis pela interface e manter histórico (importação, exportação, duplicação e comparação pela CLI concluídas).
- [ ] Telas completas para inventário, personalização e validação final.
- [ ] Pacote, assinatura e fluxo de lançamento reproduzível.
