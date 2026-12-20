# Estado da sessão — 20/12/2026

Projeto: `V:\Projetos\CSharp\YnixOS`; repositório público: https://github.com/ynix-labs/YnixOS.

Todo o texto de interface, mensagens, exemplos e documentação foi ajustado para português do Brasil; nomes técnicos de API, opções XML e aliases da CLI continuam conforme seus formatos públicos. A janela mantém os controles de minimizar/maximizar/fechar, ajusta-se à área útil e reorganiza os painéis conforme a largura.

Foram implementados serviços de área de trabalho gerenciada, cópia de mídia, XML autônomo seguro, ciclo de montagem DISM com cópia WIM/exportação ESD, manifesto de recuperação, reconstrutor de ISO BIOS/UEFI e validação estrutural antes da publicação. O CLI inclui comandos em português para essas operações. Os logs são estruturados e a aplicação/CLI usam injeção de dependência.

Ambiente: Windows 10 build 19045, SDK .NET 10.0.404, PowerShell 7.7, DISM presente e `oscdimg` ausente. Pendrive `D:\` contém ESDs x64 e x86. Uma consulta elevada somente leitura ao ESD x64 encontrou Windows 10 Home, Home Single Language, Education e Pro. Foi criada uma imagem UDF de dados da pasta `D:\x64` em `work/iso-lab`; ela não tem catálogo de boot e não serve para instalar/inicializar. A inspeção não elevada reconheceu e montou a imagem, mas o DISM retornou código 740; confirmou-se que a imagem foi desmontada na limpeza.

Verificação anterior: `dotnet build YnixOS.slnx` terminou com 0 avisos e 0 erros; `dotnet test YnixOS.slnx` aprovou 28 testes. Os testes cobrem operações com DISM/`oscdimg` simulados, reconhecimento UDF, rejeição de ISO reprovada e bloqueio de pasta de trabalho na unidade removível da origem. A simulação CLI leu e calculou o hash da imagem UDF real; o único bloqueio foi `oscdimg`. A inspeção chegou à consulta DISM, que retornou código 740 e deixou a imagem desmontada. A interface atualizada foi aberta e conferida maximizada; controles, rótulos em português e rolagem estavam presentes. Os fluxos CLI de perfil, geração/validação de XML e exportação de logs foram executados com sucesso. Não houve enumeração real de edições pela ISO, montagem WIM real, reconstrução ISO real nem inicialização em VM.

Nesta retomada, perfis passaram a mostrar componentes protegidos em português; a CLI e a interface traduzem especificamente o erro DISM 740, sem classificar qualquer ocorrência do número 740 como problema de elevação. O nome de imagem ausente no parser agora tem fallback em português. Foi executada a ajuda da CLI e validado o perfil `clean-everyday.json`; ambas as saídas estavam em português e o perfil não apresentou problemas. Build concluído com 0 avisos/erros e 29 testes passaram, incluindo teste unitário novo para o fallback localizado.

Também foram executados o Dry Run CLI em uma amostra UDF pequena (relatório PT-BR correto, bloqueado somente pela ausência de `oscdimg`) e a exportação CLI dos logs (ZIP criado e contém `operations.jsonl`). Corrigido espaço duplicado na mensagem de ferramenta ausente.

O projeto ainda não atende todo o checklist de MVP; faltam principalmente catálogo e aplicação real de personalizações, ciclo DISM real, ADK/`oscdimg`, reconstrução de ISO inicializável e inicialização em VM.

Nesta continuação, a interface desktop ganhou formulário PT-BR para gerar `autounattend.xml` (idioma, região, teclado, fuso horário, nome opcional e arquitetura). A geração foi extraída para serviço da Engine, validado antes da gravação e salvo atomicamente em arquivo único com SHA-256; o arquivo fica selecionado para validação/aplicação. O teste visual de runtime confirmou geração e validação via interface com os defaults PT-BR. Arquitetura aparece como campo editável com padrão `x64`, e o gerador aceita somente `x64` ou `arm64`. A janela inicia maximizada na área de 1360×768 e mantém os controles de restaurar/redimensionar. Build passou com zero avisos/erros e os 30 testes passaram, incluindo novo teste para geração PT-BR, validação, hash e nomes sem sobrescrita.

Verificação adicional da CLI: `autonomo gerar` e `autonomo validar` concluíram com XML PT-BR, teclado `0416:00000416` e fuso `E. South America Standard Time`; resultado `Valido: true`, sem problemas. O arquivo ficou apenas na pasta de laboratório ignorada pelo Git.

Próximo passo: avançar no catálogo explícito de personalizações suportadas e seus testes com montagem simulada. O ciclo DISM em cópia real continua pendente de autorização específica. A inspeção/reconstrução ISO inicializável ainda depende de `oscdimg` do ADK e teste em VM. Não executar o instalador do pendrive.
