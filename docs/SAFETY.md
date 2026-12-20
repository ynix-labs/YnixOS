# Segurança e limitações

As operações de leitura implementadas não alteram imagens. A inspeção de ISO calcula hash, verifica o descritor ISO 9660, monta temporariamente a origem em modo de leitura, enumera as edições com DISM e solicita desmontagem em `finally`. Ela não modifica a ISO de origem nem sua imagem de instalação. Uma falha ao desmontar é exibida com instruções de recuperação. O fluxo ainda não foi testado em uma ISO real e não representa validação de versão para distribuição.

Perfis que pedem alterações de aplicativos ou configurações são rejeitados porque o catálogo revisado de componentes e registros ainda não existe. Componentes protegidos também são bloqueados. A simulação de prontidão é somente um relatório; como `oscdimg` não foi localizado neste ambiente, ela relata corretamente esse bloqueio. Nenhuma extração, montagem ou modificação é executada pela simulação.

A preparação da mídia cria uma cópia dentro da pasta de trabalho gerenciada; a ISO de origem é montada somente para leitura e desmontada ao fim. O XML autônomo aceita idioma, região, teclado, fuso horário, arquitetura, nome do computador e preferências básicas de OOBE. Não aceita credenciais nem cria contas. O validador bloqueia DTD/entidades e elementos de senha/logon automático, mas verifica apenas sintaxe e segurança estrutural; não valida com Windows SIM nem contra uma versão específica do Windows. A aplicação escreve `autounattend.xml` de forma atômica somente na raiz de uma cópia gerenciada.

A manutenção DISM exige elevação e trabalha numa cópia privada. Um ESD é exportado para WIM antes de montar; cada sessão grava manifesto e pode ser confirmada com verificação de integridade ou descartada. A recuperação consulta o inventário real de imagens montadas e exige correspondência exata dos caminhos. Os testes usam executores simulados; não foi feita montagem real. O ESD x64 do pendrive foi consultado em modo somente leitura e suas quatro edições foram identificadas.

A reconstrução verifica arquivos de inicialização BIOS/UEFI, cria uma ISO temporária e só move para o destino após inspeção estrutural. Isso não prova que a mídia inicializa. `oscdimg` não está instalado e nenhum ISO real foi reconstruído ou validado neste ambiente. A matriz completa de compatibilidade por edição/build ainda não existe.

Use apenas mídia autorizada, preserve a origem e escolha outro destino. Defender, Firewall, Secure Boot, manutenção, atualizações, licenciamento e componentes críticos do shell devem permanecer protegidos. Não execute builds de imagem em sistemas de produção.
