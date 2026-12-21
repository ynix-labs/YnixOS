# Manutenção de aplicativos provisionados

Acesse a guia **Mídia**, escolha uma ISO ou a raiz do pendrive e aguarde a cópia local. O YnixOS encontra `sources\\install.wim`/`install.esd`, lista as edições e abre **Componentes**. A guia trabalha com pacotes AppX provisionados na imagem Windows selecionada. Recursos opcionais, capabilities, pacotes de driver e alterações offline de registro não fazem parte desta tela ainda.

1. Escolha a edição detectada e clique **Montar edição**. A origem precisa estar na cópia preparada; ISO e pendrive não são modificados.
2. O Windows solicitará elevação administrativa. O YnixOS cria uma cópia WIM privada; um ESD é exportado para WIM antes da montagem.
3. Use **Atualizar lista** para consultar os pacotes provisionados. Marque exatamente os aplicativos a remover e escolha **Remover selecionados da cópia**.
4. Para incluir aplicativo, selecione o arquivo APPX/MSIX ou bundle. Informe dependências opcionais (selecione vários arquivos) e uma licença XML quando o pacote exigir. Escolha **Adicionar pacote**.
5. **Confirmar e aplicar à cópia** valida e publica o WIM editado na mídia preparada. **Descartar alterações** desmonta sem publicar o que foi alterado.

O DISM decide se cada pacote é válido para a imagem e edição. A lista representa pacotes provisionados, não todos os recursos opcionais do Windows. Não use curinga nem remova pacotes desconhecidos em lote. A mídia original permanece intacta.

Se a origem selecionada for ESD, o arquivo é preservado em `%LOCALAPPDATA%\\YnixOS Builder\\origens-preservadas` e o resultado passa a ser `sources\\install.wim` na cópia preparada. Gere uma nova ISO depois da confirmação.
