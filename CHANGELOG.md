# Histórico de alterações

## 0.5.0 — validação real de mídia (2026-12-20)
- Instalado o Windows ADK somente com Deployment Tools em `V:\Dev\WindowsADK`; `oscdimg` e Windows SIM foram detectados.
- Reconstruída ISO Windows 10 x64/x86 a partir da cópia local íntegra do pendrive. `validar-iso` aprovou estrutura, inicialização BIOS e UEFI e as quatro edições Home, Home Single Language, Education e Pro. SHA-256: `1727D7FF462F0EFB536B6E706E1C2A8B5351900E8A8C07365BA938FDB3B34E88` (8.034.711.552 bytes).
- DISM montou uma cópia WIM real do índice Windows 10 Home x64 e descartou as alterações com código 0; a sessão e o diretório de montagem foram removidos.
- Baixado QEMU CLI portátil em `V:\Dev\QEMU` (versão 11.2.0; SHA-512 do instalador conferido com o publicador). A ISO iniciou pelo menu BIOS e alcançou a tela do Windows Setup em português do Brasil; a instalação não foi iniciada.
- A compatibilidade do XML com Windows SIM segue pendente.
- Diagnóstico do log do Windows SIM: `imgmgr.exe` e `dism.exe` do ADK em `V:\Dev\WindowsADK` têm versão 10.0.26100.9457, igual à exigida. A geração do catálogo falha depois, em `CbsSessionAdaptor` / `OfflineImageImpl.InitializePackages`, com `ArgumentException` (“valor não recai no intervalo esperado”); não é evidência de ADK ausente ou desatualizado.

## 0.4.0 — fluxo de mídia e imagem (2026-12-20)
- Copiada e validada a raiz completa do pendrive Windows x64/x86; hashes dos ESDs preservados e arquivos BIOS/UEFI confirmados. A reconstrução real percorreu a pré-validação e foi bloqueada pela ausência de `oscdimg`, sem criar saída.
- Perfil seguro aplicado à cópia real preparada; `autounattend.xml` de 1.104 bytes foi gerado e aprovado pelo validador restrito da CLI.
- A saída `perfil aplicar` agora diferencia configurações solicitadas dos valores efetivos que entram no XML, inclusive os padrões PT-BR; testes ampliados para 45.
- A preparação de mídia por pasta compara o SHA-256 do ESD/WIM da origem com o da cópia antes de gravar o manifesto.
- Dry Run agora valida descritores ISO/UDF sem calcular o hash de toda a imagem; inspeção explícita continua calculando SHA-256. Adicionado teste que cobre a inspeção estrutural leve.
- Interface reorganizada em quatro guias: Mídia, Perfil, Instalação e Relatório. Campos e ações de instalação ficam juntos sem rolagem vertical em 1360×768; relatório limitado a 220 px com rolagem interna e fonte menor.
- CLI de perfis ganhou importação, exportação, duplicação e comparação, com validação e destinos sem sobrescrita; 43 testes aprovados.
- Criados guias de perfis e contribuição em PT-BR, com esquema real, catálogo suportado, limites atuais e fluxo de testes.
- Adicionado preparo de cópia gerenciada a partir de pasta de instalação do pendrive, com validação de `setup.exe`, imagem WIM/ESD e boot; CLI e WPF expõem o fluxo.
- Copiada mídia x64 real do pendrive em laboratório local; SHA-256 de `install.esd` coincidiu com o original. CLI preparou a pasta e aplicou o perfil PT-BR, gerando o XML na cópia.
- Acrescentado teste para impedir que o destino de preparação fique dentro da origem USB; build sem avisos/erros e 39 testes aprovados.
- Validação de cópia preparada agora rejeita manifesto por link simbólico e hash SHA-256 fora de formato; 40 testes aprovados.
- Adicionado catálogo validado de configurações de perfil para idioma, região, teclado, fuso, nome e arquitetura; aplicação por CLI e interface gera `autounattend.xml` seguro na cópia preparada.
- Compactados os botões e textos auxiliares; campos de nome e arquitetura reorganizados em colunas proporcionais após inspeção visual em 1360×768.
- Perfis agora validam valores do catálogo com as mesmas regras do gerador de XML; entradas desconhecidas, duplicadas ou inválidas são bloqueadas antes de gravar.
- Proteções obrigatórias ampliadas para Firewall, Secure Boot e dependências de aplicativos modernos, com testes para rejeitar tentativas por nomes exatos em PT-BR ou inglês.
- Ampliada a cobertura do Dry Run: saída CLI exibe listas solicitadas e proteções; validação bloqueia nomes exatos PT-BR de componentes essenciais.
- Dry Run agora detalha aplicativos/configurações solicitados e componentes protegidos do produto/perfil; bloqueios por componentes protegidos aceitam também os nomes PT-BR e continuam usando correspondência exata.
- Executado novamente o fluxo CLI `autonomo gerar` → `autonomo validar` com `pt-BR`, teclado ABNT2 e fuso horário brasileiro; o XML de laboratório passou sem problemas.
- Extraída a geração de XML para serviço da Engine com validação antes da gravação, escrita atômica, nome único e hash SHA-256; adicionada cobertura automatizada dos valores PT-BR.
- Adicionado formulário responsivo em PT-BR para gerar XML autônomo com idioma, região, teclado, fuso, nome opcional e arquitetura; o arquivo passa por validação estrutural antes de ser salvo. A janela agora inicia maximizada e pode ser restaurada.
- Verificados em execução o Dry Run em amostra UDF (bloqueio correto pela ausência de `oscdimg`) e exportação dos logs CLI para ZIP; corrigida uma duplicação de espaço na mensagem de ferramenta ausente.
- Refinado o tratamento do erro DISM 740 para reconhecer apenas mensagens de elevação, traduzido o fallback de edição desconhecida e ampliada a cobertura unitária.
- Textos dos componentes protegidos nos perfis revisados para português do Brasil; mensagens de bloqueio do DISM por falta de elevação agora orientam a abertura como administrador.
- Adicionadas cópia isolada de mídia, aplicação segura de XML autônomo e reconstrução BIOS/UEFI com inspeção estrutural antes da publicação.
- Adicionado ciclo DISM com cópia de trabalho, exportação de ESD para WIM, confirmação/descarte e recuperação registrada.
- CLI e interface ligadas aos serviços registrados por injeção de dependência; textos de operação mantidos em português do Brasil.
- Atualizados guia, segurança e estado da sessão para distinguir fluxos implementados de validações ainda não feitas em mídia real.
- Adicionado `validar-iso` para conferir estrutura, edições e inicialização; o reconstrutor não publica ISO reprovada. Traduzidos campos de risco e componentes protegidos na saída do CLI.
- Perfis novos agora usam níveis de risco em português; valores antigos em inglês continuam aceitos para compatibilidade. A simulação também traduz os nomes das etapas.
- Bloqueada pasta de trabalho DISM na mesma unidade removível da imagem de origem, para impedir gravação temporária no pendrive.
- Adicionado reconhecimento da sequência de descritores UDF além de ISO 9660. Uma imagem UDF de dados real baseada em `D:\x64` foi criada para a prova de inspeção; ela não é inicializável e a consulta DISM ainda exige elevação.
- Verificados no CLI os fluxos de gerar/validar XML e exportar logs.
- Build sem avisos/erros e 28 testes automatizados aprovados; testes de sistema usam executores simulados. Inspeção DISM completa, `oscdimg` e inicialização em VM continuam pendentes.

## 0.3.0 — ajustes de interface e idioma (2026-12-20)
- Interface, mensagens e documentação convertidas para português do Brasil.
- Removidos limites artificiais de largura/altura que impediam o modo maximizado de ocupar o monitor.
- Reorganizados cartões e campos para telas 1360×768, com uma ou duas colunas responsivas e rolagem vertical quando necessária.
- Ajustado contraste de campos e opções de perfis.
- Comandos, exemplos e resultados da CLI agora usam português; aliases em inglês continuam disponíveis para compatibilidade.
- Corrigido o parse dos tamanhos de imagem quando o DISM usa pontos como separadores de milhar.
- Build concluído sem avisos/erros; 15 testes passaram. Consulta elevada somente leitura ao ESD x64 do pendrive `D:\` encontrou Home, Home Single Language, Education e Pro.

## 0.2.0 — base de engenharia (2026-12-20)
- Adicionados logs JSONL estruturados, rotação limitada e exportação ZIP.
- Adicionada leitura de metadados WIM/ESD por DISM.
- Adicionada inspeção de ISO em modo de leitura com montagem temporária.
- Adicionada geração e validação estrutural/segura de XML autônomo.
- Adicionada interface WPF funcional para perfil, ISO e simulação.
- Imagem real, personalização, reconstrução de ISO e testes em VM continuam pendentes.
