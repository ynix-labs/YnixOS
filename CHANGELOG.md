# Histórico de alterações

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
