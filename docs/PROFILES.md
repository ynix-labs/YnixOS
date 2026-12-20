# Perfis

Os arquivos de perfil JSON usam `id`, `name`, `version`, `description`, `riskLevel`, `applications`, `settings` e `protectedComponents`. O risco deve ser `SAFE`, `ADVANCED` ou `EXPERIMENTAL`. IDs aceitam letras, números, ponto, sublinhado e hífen. Perfis inválidos são rejeitados.

Os quatro perfis iniciais têm listas vazias de aplicativos e configurações. Qualquer lista não vazia é rejeitada porque os catálogos revisados e os manipuladores ainda não foram implementados. Assim, um perfil não indica que uma operação não suportada será executada. Perfis externos devem ser tratados como não confiáveis.

Importação/exportação, edição, duplicação, comparação e histórico de versões estão pendentes. XML autônomo usa um gerador tipado separado e não contém credenciais. A compatibilidade com Windows SIM e com a compilação de destino não foi validada.
