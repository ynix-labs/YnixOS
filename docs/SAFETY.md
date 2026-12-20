# Segurança e limitações

As operações de leitura implementadas não alteram imagens. A inspeção de ISO calcula hash, verifica o descritor ISO 9660, monta temporariamente a origem em modo de leitura, enumera as edições com DISM e solicita desmontagem em `finally`. Ela não modifica a ISO de origem nem sua imagem de instalação. Uma falha ao desmontar é exibida com instruções de recuperação. O fluxo ainda não foi testado em uma ISO real e não representa validação de versão para distribuição.

Perfis que pedem alterações de aplicativos ou configurações são rejeitados porque o catálogo revisado de componentes e registros ainda não existe. Componentes protegidos também são bloqueados. O Dry Run é somente um relatório de prontidão; como `oscdimg` não foi localizado neste ambiente, ele relata corretamente esse bloqueio. Nenhuma extração, montagem ou modificação é executada pela simulação.

A geração de XML autônomo aceita idioma, região, teclado, fuso horário, arquitetura, nome do computador e preferências básicas de OOBE. Não aceita credenciais nem cria contas. O validador bloqueia DTD/entidades e elementos de senha/logon automático, mas verifica apenas sintaxe e segurança estrutural; não valida com Windows SIM nem contra uma versão específica do Windows.

A análise verifica nomes comuns de arquivos de inicialização BIOS/UEFI, mas não prova que a mídia inicializa. A leitura dos índices, edições, arquitetura e versão WIM/ESD tem testes unitários, mas ainda não foi executada contra um WIM/ESD real neste ambiente. A matriz completa de compatibilidade por edição/build ainda não existe.

Use apenas mídia autorizada, preserve a origem e escolha outro destino. Defender, Firewall, Secure Boot, manutenção, atualizações, licenciamento e componentes críticos do shell devem permanecer protegidos. Não execute builds de imagem em sistemas de produção.
