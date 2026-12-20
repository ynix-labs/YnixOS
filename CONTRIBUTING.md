# Contribuir

Contribuições devem manter o projeto em português do Brasil, respeitar a separação entre Core, Engine, CLI e WPF e preservar o comportamento seguro de origem somente leitura. Mudanças de interface devem ser responsivas e todos os botões precisam executar uma ação implementada ou declarar claramente a limitação.

## Ambiente

- Windows 10/11 x64 para compilar e executar a interface WPF.
- SDK .NET 10.
- Git.
- DISM e os cmdlets Storage do Windows para inspeção e manutenção de mídia.
- Windows ADK Deployment Tools (`oscdimg`) para reconstruir ISO.
- Elevação somente para operações DISM de montagem/commit/discard.

## Fluxo de desenvolvimento

1. Crie uma branch de trabalho a partir de `main`.
2. Preserve APIs de ferramentas externas com argumentos separados; não monte comandos de shell com texto arbitrário de perfil.
3. Para lógica nova, adicione testes unitários determinísticos. Use executores simulados para DISM, PowerShell e `oscdimg`; não dependa de mídia real em testes unitários.
4. Execute:

   ```powershell
   dotnet build YnixOS.slnx
   dotnet test YnixOS.slnx
   git diff --check
   ```

5. Em testes de integração, use uma cópia descartável e local da mídia. Confirme o estado real de montagem antes de limpar arquivos; nunca descarte resíduos de uma montagem incerta.
6. Atualize `TODO.md`, `CHANGELOG.md` e `docs/SESSION_STATE.md` com resultados observados. Não marque um teste como aprovado sem executá-lo.

## Segurança e revisão

- Não altere a origem da ISO ou do pendrive.
- Não remova Defender, Firewall, Secure Boot, Windows Update, Store, rede, boot, drivers ou dependências protegidas.
- Não aceite remoção AppX sem catálogo por edição/build e testes de compatibilidade.
- Não grave credenciais no XML autônomo.
- Valide caminhos, hashes, manifesto e estado da imagem antes de escrever.
- Documente dependências, permissões, falhas conhecidas e recuperação.

Pull requests devem resumir o comportamento alterado, listar comandos/testes executados e declarar explicitamente o que continua pendente. Não inclua ISOs, ESDs, WIMs, instaladores ou logs locais no repositório.
