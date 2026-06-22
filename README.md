# GreyDwarfTamer

Mod para **Valheim** que permite automatizar a coleta de itens no mundo usando Greydwarfs aliados. Construído como side project de fim de semana para explorar a API de modding do jogo.

## 📋 Sobre

O **GreyDwarfTamer** introduz um sistema de automação de coleta totalmente integrado aos assets nativos do jogo. Ao construir um baú específico e hastear uma bandeira verde em um mastro próximo, o jogador invoca 5 Greydwarfs aliados que fazem o *sweep* da área, coletam itens do chão e os depositam automaticamente no baú mais proximo ao totem.

## ⚙️ Como funciona

1. Construa um **baú comum** proximo de onde você construirá o totem dos anões cizentos (bandeira verde).
2. Construa um **mastro** e equipe a **bandeira verde** (disponível no menu "Outros" da UI de construção).
3. Em poucos segundos, 5 Greydwarfs aliados são spawnados nas proximidades.
4. Os Greydwarfs percorrem a área coletando itens do chão.
5. Os itens coletados são inseridos diretamente no inventário do baú.

## ⚖️ Balanceamento

Para preservar a progressão natural do jogo, o custo de construção foi pensado para não trivializar o gameplay:

| Recurso | Quantidade | Motivo |
|---|---|---|
| Madeira de Qualidade (Fine Wood) | 10 | Exige minério de bronze e o machado correto |
| Pele de Troll | 15 | Exige caçar pelo menos 3 Trolls |

## 🛠️ Stack técnica

- **Linguagem:** C#
- **Framework de modding:** [BepInEx](https://github.com/BepInEx/BepInEx)
- **Engine do jogo:** Unity

## 📁 Estrutura do projeto

```
GreyDwarfTamer/
├── Plugin.cs           # Entry point do plugin BepInEx
├── PieceRegistrar.cs   # Registro das peças customizadas (baú/bandeira) no jogo
├── TotemPiece.cs        # Lógica do totem/trigger de spawn
├── WorkerDwarfAI.cs     # IA dos Greydwarfs aliados (coleta e movimentação)
└── GreyDwarfTamer.csproj
```

## 🚀 Instalação

### Pré-requisitos

- [Valheim](https://store.steampowered.com/app/892970/Valheim/) instalado
- [BepInEx](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) instalado no jogo

### Passos

1. Baixe a última release do mod (ou compile a partir do código-fonte — veja abaixo).
2. Copie o arquivo `GreyDwarfTamer.dll` para a pasta:
   ```
   <pasta_do_valheim>/BepInEx/plugins/
   ```
3. Inicie o jogo normalmente.

## 🔨 Compilando o projeto

### Pré-requisitos

- .NET Framework (compatível com o `csproj`, ver `TargetFramework`)
- Referências às DLLs do Valheim e do BepInEx (geralmente apontadas no `.csproj` a partir da pasta de instalação do jogo)

### Passos

```bash
git clone https://github.com/seu-usuario/GreyDwarfTamer.git
cd GreyDwarfTamer
dotnet build -c Release
```

O `.dll` compilado estará em `bin/Release/net481/GreyDwarfTamer.dll`.

## 🧠 Decisões de arquitetura

- **Spawn trigger:** inicialmente planejado a partir da classe nativa do `Ward` (totem de proteção PvP), mas a estrutura de herança trouxe acoplamentos que inviabilizaram a implementação no tempo disponível. A solução final usa um `GameObject` mais simples (bandeira), com uma propriedade de cor customizada exposta na UI.
- **Movimentação e coleta:** reutiliza a máquina de estados de movimentação nativa dos Greydwarfs. A inserção de itens no baú é feita por proximidade, sem animações customizadas de pickup/deposit — prioridade dada à lógica de backend dentro do prazo do projeto.

## 📌 Status

Projeto funcional de ponta a ponta, com pontos conhecidos de refatoração. Desenvolvido como exercício de entrega rápida em escopo reduzido.

## 📄 Licença

Licença ainda não definida.