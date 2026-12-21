# Solução de problemas

- **Compilação:** confira o SDK com `dotnet --info` e restaure com `dotnet restore YnixOS.slnx`.
- **Janela e resolução:** a barra superior fica fixa; a janela ajusta o tamanho inicial à área útil do monitor. Maximizar usa toda a área de trabalho. Os cartões trocam de coluna conforme a largura e a rolagem vertical aparece quando falta altura.
- **Componente IMAPI2FS indisponível:** confirme que o aplicativo está sendo executado no Windows. A criação da ISO usa o componente de imagem que acompanha o Windows e não depende do ADK.
- **Falha ao montar ISO:** os cmdlets Storage do Windows PowerShell precisam estar disponíveis e a conta deve poder montar mídia. Se a desmontagem falhar, use o Explorador de Arquivos ou `Dismount-DiskImage` no caminho da origem.
- **Falha de metadados WIM/ESD:** confira se o arquivo é uma imagem válida e se o DISM está disponível. O DISM retornou erro 740 ao consultar o pendrive atual sem elevação.
- **Compatibilidade de XML:** a validação estrutural não garante que o Windows Setup aceitará o arquivo. Windows SIM e validação por compilação ainda estão pendentes.
- **Perfil bloqueado:** entradas de aplicativos/configurações são recusadas porque os catálogos e operações não existem ainda.
- **Logs:** gravados em `%LOCALAPPDATA%\YnixOS Builder\logs`. Use `logs exportar <novo-arquivo.zip>` para exportar os arquivos retidos.
