# Perfis de personalização

Os perfis são arquivos JSON em `profiles/`. Cada arquivo descreve escolhas; ele não é um script e não pode executar comandos. O carregador valida o formato, as listas, o nível de risco e as configurações suportadas antes de um perfil ser aceito.

## Formato atual

```json
{
  "id": "uso-diario",
  "name": "Uso Diário",
  "version": 1,
  "description": "Configuração segura em português do Brasil.",
  "riskLevel": "SEGURO",
  "applications": [],
  "settings": [
    "Idioma=pt-BR",
    "Região=pt-BR",
    "Teclado=0416:00000416",
    "FusoHorário=E. South America Standard Time",
    "Arquitetura=x64"
  ],
  "protectedComponents": [
    "Microsoft Defender",
    "Firewall do Windows",
    "Inicialização segura (Secure Boot)",
    "Windows Update",
    "Instalador do Windows",
    "Microsoft Store",
    "Componentes de rede",
    "Componentes de inicialização",
    "Drivers essenciais",
    "Pilha de manutenção do Windows",
    "Infraestrutura de atualização",
    "Interface do Windows",
    "Dependências de aplicativos modernos"
  ]
}
```

`id` aceita letras ASCII, números, ponto, sublinhado e hífen (até 80 caracteres). `version` deve ser positivo. `riskLevel` aceita `SEGURO`, `AVANÇADO` ou `EXPERIMENTAL`; os aliases antigos em inglês ainda são lidos. Os campos `applications`, `settings` e `protectedComponents` são obrigatórios, mesmo quando vazios.

## Configurações aplicáveis

`settings` usa entradas `Nome=Valor`. Hoje o catálogo suporta `Idioma`, `Região`, `Teclado`, `FusoHorário`, `NomeComputador` e `Arquitetura`. Nomes desconhecidos e repetidos são rejeitados. O valor é validado com as regras do gerador de XML; valores inválidos impedem a aplicação. Quando uma entrada não é informada, a aplicação usa os padrões seguros `pt-BR`, teclado `0416:00000416`, fuso `E. South America Standard Time` e arquitetura `x64`.

Aplicar o perfil gera `autounattend.xml`, valida-o e grava-o uma única vez na raiz de uma cópia de mídia preparada. A operação não altera a ISO nem o pendrive de origem.

## Aplicativos, compatibilidade e riscos

O campo `applications` de perfis JSON continua bloqueado até que um catálogo compatível por edição/build possa ser validado. A guia **Componentes** é uma operação explícita separada: lista pacotes AppX provisionados da imagem offline montada e aceita remoção/adicionamento individual pelo DISM, sem curinga. Recursos opcionais, capabilities e dependências por edição/build ainda não são gerenciados nessa guia.

O JSON atual ainda não contém campos executáveis de compatibilidade, recursos, dependências ou histórico. Os perfis `gaming-lite`, `developer`, `clean-everyday` e `custom` são pontos de partida; eles não afirmam que remoções ou otimizações de aplicativos estejam disponíveis. Perfil importado de terceiros nunca deve ser tratado como confiável apenas por ter passado pela validação estrutural.

## Validar e aplicar pela CLI

```powershell
dotnet run --project src/YnixOS.CLI -- perfil validar profiles/clean-everyday.json
dotnet run --project src/YnixOS.CLI -- perfil aplicar profiles/clean-everyday.json <pasta-da-mídia-preparada>
```

A validação do perfil não substitui a validação do XML nem uma matriz de compatibilidade do Windows. A interface oferece carregar os perfis fornecidos, validar, simular e aplicar configurações suportadas. Pela CLI, também é possível importar, exportar, duplicar e comparar perfis; edição pela interface e histórico ainda estão pendentes.

## Gerenciar perfis pela CLI

```powershell
dotnet run --project src/YnixOS.CLI -- perfil importar externo.json profiles
dotnet run --project src/YnixOS.CLI -- perfil exportar profiles/clean-everyday.json copia.json
dotnet run --project src/YnixOS.CLI -- perfil duplicar profiles/clean-everyday.json meu-perfil "Meu Perfil" profiles
dotnet run --project src/YnixOS.CLI -- perfil comparar profiles/clean-everyday.json profiles/gaming-lite.json
```

Importação e exportação validam o JSON antes de gravar. Os destinos precisam ser novos; nenhum desses comandos substitui um arquivo existente.
