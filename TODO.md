# TODO

## P0 — ciclo de imagem
- [x] Solução .NET 10 com Core, Engine, CLI, WPF e xUnit.
- [x] Validação de perfil e bloqueio de alterações sem catálogo.
- [x] Logs JSONL com rotação e exportação ZIP.
- [x] Leitor de metadados WIM/ESD via DISM (índice, nome e tamanho; arquitetura/edição/versão detalhadas não aparecem na listagem resumida do DISM).
- [x] Inspeção de ISO em modo de leitura: setor ISO 9660, SHA-256, descoberta de imagem, consulta DISM e desmontagem solicitada na limpeza.
- [x] Simulação de prontidão verifica estrutura da ISO, destino e ferramentas.
- [x] Geração de XML autônomo e validação estrutural/segurança de credenciais.
- [x] Interface WPF para perfil, ISO, simulação, barra fixa e reorganização responsiva.
- [x] Build sem avisos/erros e 15 testes unitários aprovados.
- [ ] Confirmar visualmente a versão atual em 1360×768 e em tela maximizada.
- [x] Consultar o ESD x64 real do pendrive via DISM elevado, sem modificar a mídia; quatro edições listadas.
- [ ] Consultar o ESD x86 do pendrive, mediante autorização para abrir UAC.
- [ ] Testar o fluxo de ISO em mídia real e verificar desmontagem.
- [ ] Instalar/detectar ADK e validar simulação com mídia real.

## P1 — mecanismo de personalização
- [ ] Área de trabalho isolada, validação de caminho, bloqueio entre processos e verificação de espaço livre.
- [ ] Ciclo DISM de montagem/inventário/commit/descarte com cancelamento, recuperação e limpeza.
- [ ] Catálogo revisado de AppX, recursos e capabilities com regras de compatibilidade/proteção.
- [ ] Transação de registro offline, backups e reversão.
- [ ] Validação do XML pelo Windows SIM e pela versão de destino; fluxo de conta local seguro sem senha em texto simples.
- [ ] Comando oscdimg tipado, reconstrução ISO, integridade de saída e SHA-256.

## P2 — produto e distribuição
- [ ] Concluir MVVM e telas de dashboard, perfis, personalização, ajustes, instalação autônoma, build e validação.
- [ ] Importar/exportar/editar/duplicar/comparar perfis e manter histórico.
- [ ] Matriz Windows por edição/build/arquitetura e documentação de ciclo de suporte.
- [ ] Integração em mídia de laboratório e automação opcional para Hyper-V descartável.
- [ ] Pacote, assinatura e fluxo de release reproduzível.
