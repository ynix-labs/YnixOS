# Manutenção de aplicativos provisionados

Acesse a guia **Componentes** depois de preparar uma cópia de mídia em **Instalação**. A guia trabalha com pacotes AppX provisionados na imagem Windows selecionada. Recursos opcionais, capabilities, pacotes de driver e alterações offline de registro não fazem parte desta tela ainda.

1. Selecione `sources\\install.wim` ou `sources\\install.esd` dentro da pasta de mídia preparada. A origem do pendrive/ISO não é aceita.
2. Informe o índice da edição desejada e escolha **Montar cópia**. O Windows solicitará elevação administrativa. O YnixOS cria uma cópia WIM privada; um ESD é exportado para WIM antes da montagem.
3. Use **Atualizar lista** para consultar os pacotes provisionados. Marque exatamente os aplicativos a remover e escolha **Remover selecionados da cópia**.
4. Para incluir aplicativo, selecione o arquivo APPX/MSIX ou bundle. Informe dependências opcionais (selecione vários arquivos) e uma licença XML quando o pacote exigir. Escolha **Adicionar pacote**.
5. **Confirmar e aplicar à cópia** valida e publica o WIM editado na mídia preparada. **Descartar alterações** desmonta sem publicar o que foi alterado.

O DISM decide se cada pacote é válido para a imagem e edição. A lista representa pacotes provisionados, não todos os recursos opcionais do Windows. Não use curinga nem remova pacotes desconhecidos em lote. A mídia original permanece intacta.

Se a origem selecionada for ESD, o arquivo é preservado em `%LOCALAPPDATA%\\YnixOS Builder\\origens-preservadas` e o resultado passa a ser `sources\\install.wim` na cópia preparada. Gere uma nova ISO depois da confirmação.
