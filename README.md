# Garimpo

Jogo arcade 2D de escavação para **Windows 11**, feito em **C# + MonoGame 3.8.6.1 (WindowsDX / DirectX 11) + .NET 10 LTS**.

Você pilota uma pequena escavadeira numa mina vista de frente. O objetivo é abrir túneis, juntar esmeraldas e ouro, derrubar sacos sobre os monstros e usar as cerejas para virar o jogo. O jogo segue a tradição dos arcades de escavação dos anos 80. **Nome, personagens, pixel art, sons, trilha e mapas são originais**, gerados por código neste repositório.

> **Baixar:** pegue o `Garimpo-<versão>-win-x64.zip` em [Releases](https://github.com/pedroroliveira/DiggerWin/releases/latest), extraia e execute `Garimpo.exe` (Windows 10/11 x64, sem instalar nada).

![Partida em andamento](docs/screenshots/jogando.png)

| | |
|---|---|
| ![Título](docs/screenshots/titulo.png) | ![Bônus](docs/screenshots/bonus.png) |
| ![Ouro, cerejas e Furão](docs/screenshots/ouro-cereja-furao.png) | ![Fase 7](docs/screenshots/fase-07.png) |
| ![Fim de jogo](docs/screenshots/fim-de-jogo.png) | ![Ranking](docs/screenshots/ranking.png) |

---

## 1. Requisitos

| Para | Precisa de |
|---|---|
| **Jogar** a versão publicada (`publish/win-x64`) | Windows 10/11 x64 e GPU com DirectX 11 (qualquer GPU integrada moderna). **Não** precisa do .NET instalado (a publicação é autocontida). |
| **Compilar** | .NET SDK **10.0.404** (fixado em `global.json`, aceita patches 10.0.4xx) e acesso ao NuGet na primeira restauração. O MGCB (pipeline de conteúdo) é restaurado sozinho como ferramenta local (`.config/dotnet-tools.json`). |
| **Editar no Visual Studio** | Visual Studio 2026 com a carga de trabalho "Desenvolvimento de área de trabalho .NET". Abra `Garimpo.sln`. |

Versões fixadas:

| Componente | Versão | Onde |
|---|---|---|
| .NET SDK | 10.0.404 | `global.json` |
| MonoGame.Framework.WindowsDX / Content.Builder.Task | 3.8.6.1 | `Directory.Packages.props` |
| dotnet-mgcb (+ editor) | 3.8.6.1 | `.config/dotnet-tools.json` |
| xUnit / runner / Test SDK | 2.9.3 / 3.1.5 / 18.12.0 | `Directory.Packages.props` |
| Dependências transitivas | lockfiles | `**/packages.lock.json` |

## 2. Como executar

**Versão publicada:** dê dois cliques em `publish\win-x64\Garimpo.exe`. A pasta inteira pode ser copiada para qualquer lugar (pendrive, outra máquina), porque todos os recursos estão em `Content\`.

**A partir do código-fonte:**

```powershell
./scripts/build.ps1                 # dotnet tool restore + restore + build Release
./src/Garimpo/bin/Release/net10.0-windows/win-x64/Garimpo.exe
```

ou, sem scripts:

```powershell
dotnet tool restore
dotnet restore
dotnet build -c Release
dotnet run --project src/Garimpo -c Release
```

## 3. Scripts PowerShell

| Script | O que faz |
|---|---|
| `scripts/build.ps1 [-Configuration Debug]` | Restaura ferramentas e pacotes e compila a solução (Release por padrão). |
| `scripts/test.ps1 [-AutoTest]` | `dotnet test` dos testes de lógica. Com `-AutoTest`, também roda o roteiro automático do jogo. |
| `scripts/publish.ps1 [-Zip] [-Verify]` | `dotnet publish` Release, `win-x64`, **self-contained** em `publish/win-x64`, e confere se todos os recursos estão na pasta. Com `-Zip`, gera também o `.zip` da release e o SHA-256. Com `-Verify`, copia a publicação para uma pasta temporária **fora do repositório** e executa o roteiro automático de lá. |
| `scripts/autotest.ps1 [-Exe ...] [-NoAudio] [-Fullscreen]` | Abre o jogo em modo de teste automático (veja §10) e mostra o resultado. |
| `scripts/generate-assets.ps1` | Regenera sprites, fonte, sons, ícone e `Content.mgcb` (só é necessário ao alterar a arte ou os sons). |

## 4. Controles

| Tecla | Ação |
|---|---|
| Setas ou **WASD** | Mover (contínuo enquanto a tecla estiver pressionada; a última direção pressionada tem prioridade) |
| **Espaço** ou **F1** | Disparar |
| **Enter** | Iniciar / confirmar |
| **P** ou **Esc** | Pausar / continuar (na pausa, **Q** volta ao menu) |
| **R** | Jogar novamente após o Game Over |
| **M** | Ligar/desligar o áudio |
| **F11** | Alternar janela / tela cheia |

Perder o foco da janela pausa a partida e limpa o estado do teclado. Teclas que continuarem pressionadas ao voltar à janela são ignoradas até serem soltas.

A janela pode ser redimensionada livremente. O quadro lógico de **320×200** é desenhado num `RenderTarget2D` e ampliado com `SamplerState.PointClamp`, usando escala inteira sempre que possível e barras pretas no espaço que sobra. A tela cheia é "sem bordas" e não troca o modo de vídeo.

## 5. Regras

### Escavação e movimento
- A **grade lógica** (20×11 células de 16 px) é a fonte da verdade. Cada célula é terra ou túnel, e **entre duas células abertas existe ou não uma passagem**. Dois túneis paralelos em linhas vizinhas ficam separados por uma parede fina até alguém escavá-la. O desenho dos túneis é gerado desses mesmos dados: o que aparece aberto é exatamente o que é transitável.
- O movimento é alinhado à grade, com interpolação suave. A escavação acontece na metade do passo (é quando a esmeralda é coletada), e a terra aberta fica aberta até o fim da fase.
- **Curvas:** uma curva pedida perto do início de um passo (até 35%) faz a escavadeira voltar suavemente à célula de origem e virar ali. Uma curva pedida mais tarde fica memorizada por 0,25 s e é aplicada na próxima célula. A inversão de sentido é imediata.
- **Bloqueios:** bordas e sacos. Um saco só pode ser empurrado na horizontal, e apenas se a célula seguinte estiver livre (sem saco, ouro, esmeralda ou monstro).

### Sacos e ouro
Estados: **em repouso → empurrado → sem apoio/balançando → em queda → estabilizado → rompido (ouro)**.
- Um saco sem terra (ou outro saco) embaixo balança por 0,9 s e cai.
- Na queda, esmaga o jogador e os monstros logo abaixo dele, **inclusive durante o bônus**.
- Queda de **2 células ou mais** rompe o saco e expõe o ouro. Quedas menores apenas o estabilizam.
- O ouro vale 500 pontos para o jogador, pode ser comido pelos monstros e some depois de 9 s (pisca nos últimos 2,5 s).

### Monstros
- **Olhudo:** persegue o jogador pelos túneis existentes, usando a distância real calculada pelos túneis (busca em largura), com uma dose de aleatoriedade.
- **Furão:** forma agressiva e temporária que escava o próprio caminho e destrói as esmeraldas por onde passa. Um Olhudo vira Furão quando fica preso, ao acaso (com chance bem maior se os túneis não levarem até o jogador) e com limite de Furões simultâneos. Depois de alguns segundos ele volta a ser Olhudo.
- Os monstros entram aos poucos pela(s) entrada(s) do mapa (**M**), com intervalo e limite de monstros simultâneos.
- Encontros são resolvidos de forma determinística: um monstro só escolhe uma célula que nenhum outro ocupe ou tenha reservado, e as decisões seguem uma ordem fixa.
- Fora do bônus, encostar num monstro custa uma vida.

### Disparo
- Um projétil por vez, na direção para onde a escavadeira está virada. Ele para na terra, em sacos e nas bordas, e elimina o primeiro monstro atingido.
- A recarga começa no impacto e cresce com a fase (1,2 s → até 3 s). A disponibilidade aparece na **lâmpada da cabine** (verde pulsando = pronto, vermelha = recarregando) e na barra **TIRO** do HUD.

### Cerejas e bônus
- As cerejas aparecem (na primeira entrada, ou na célula **C** do mapa) **depois que todos os monstros previstos para a fase entraram na mina**.
- Pegá-las dá 1.000 pontos e inicia a caça: os monstros ficam azuis, dão meia-volta e fogem. Encostar neles os elimina, e a barra **BÔNUS** mostra o tempo restante. Nos últimos 2,5 s a barra fica vermelha, os monstros piscam e um aviso sonoro toca.
- Ao terminar, os monstros voltam a perseguir normalmente.

### Pontuação (valores em `GameConfig`)

| Evento | Pontos |
|---|---|
| Esmeralda | 25 |
| Sequência de 8 esmeraldas | +250 |
| Ouro | 500 |
| Monstro eliminado por disparo ou saco | 250 |
| Cerejas | 1.000 |
| Monstros capturados no bônus | 200, 400, 800, 1.600... (dobra a cada captura no mesmo bônus) |
| Vida extra | a cada 20.000 pontos |

**Regra da sequência de esmeraldas:** a sequência continua enquanto cada esmeralda for coletada até **1,0 s** (tempo de jogo, configurável em `EmeraldStreakWindow`) depois da anterior. Na 8ª esmeralda seguida o jogo dá +250 e recomeça a contagem (16 seguidas = 2 bônus). Um intervalo maior ou a morte da escavadeira zeram a sequência. Pausas não contam, porque o tempo de jogo para.

### Vidas e morte
- O jogo começa com **3 vidas no total, incluindo a ativa**, e cada morte consome **exatamente uma**: a vida é descontada uma única vez, na transição "jogando → morrendo". O máximo é de 9 vidas.
- **Política após a morte** (se ainda houver vidas):
  - Pontos, terreno escavado, esmeraldas e ouro coletados ficam como estavam.
  - Os monstros ativos voltam para a fila de entrada, e o total da fase não muda.
  - Sacos em movimento ou balançando são estabilizados na célula mais próxima.
  - Projétil e bônus são cancelados.
  - A escavadeira volta ao início, ou à célula aberta e livre mais próxima, caso um saco esteja lá.
  - Aparece "PRONTO!" e a escavadeira pisca por 1,2 s.

### Conclusão de fase e progressão
- A fase termina quando **não há mais esmeraldas** ou quando **todos os monstros previstos foram eliminados**. Monstros que ainda não entraram contam como pendentes, para evitar uma conclusão prematura.
- Depois dos 8 mapas, a lista recomeça com dificuldade maior: velocidade dos monstros, quantidade total, monstros simultâneos, intervalo de entrada, precisão da perseguição, recarga do disparo e duração do bônus. Tudo fica preso a limites jogáveis (por exemplo, os monstros nunca ficam mais rápidos que a escavadeira). Veja `Difficulty.ForLevel`.

## 6. Mapas

Os mapas ficam em `src/Garimpo/Content/Maps/`. Eles são arquivos de texto UTF-8, listados em ordem em `maps.txt` e copiados para a saída pelo pipeline de conteúdo (`/copy`). Há 8 mapas artesanais:

| # | Nome | Destaque |
|---|---|---|
| 1 | Primeiro Veio | Uma entrada, túnel em "L" até o jogador |
| 2 | Galerias Gêmeas | Duas entradas, galeria central isolada do jogador |
| 3 | Poço Central | Poço vertical que se divide em dois braços |
| 4 | Escadaria | Escada diagonal ligando o topo ao jogador e uma entrada lateral isolada |
| 5 | Anel de Pedra | Jogador preso dentro de um anel de túneis |
| 6 | Cruzamento | Cruz de túneis com sacos ladeando o poço |
| 7 | Labirinto | Duas redes de túneis separadas |
| 8 | Fundo da Mina | Túnel em "U" e muitos sacos |

### Formato

```text
; comentário
nome: Primeiro Veio

[terreno]            ; 11 linhas × 20 colunas
###############.....
...
[objetos]            ; 11 linhas × 20 colunas
...................M
..$......$......$...
...
```

| Camada | Símbolo | Significado |
|---|---|---|
| terreno | `#` | terra |
| terreno | `.` | túnel (túneis vizinhos já nascem conectados) |
| objetos | `.` | nada |
| objetos | `E` | esmeralda (sempre em terra) |
| objetos | `$` | saco de ouro |
| objetos | `P` | início do jogador (exatamente 1, em túnel) |
| objetos | `M` | entrada dos monstros (1 a 4, em túnel) |
| objetos | `C` | cereja (opcional, em túnel; padrão = primeira entrada) |

**Validação** (`MapParser`): todos os erros são reunidos numa única mensagem, com arquivo, linha e coluna. O validador detecta:
- símbolos inválidos;
- camadas com número errado de linhas ou colunas;
- seções ou nome ausentes;
- falta ou excesso de `P`, falta ou excesso de `M`, mais de uma `C`, nenhuma esmeralda;
- **objetos sobrepostos a terreno incompatível** (`P`/`M`/`C` sobre terra, esmeralda sobre túnel);
- entrada de monstros sobreposta ou próxima demais do início (menos de 4 células);
- **saco sem apoio** (cairia logo no início da fase).

Os testes carregam e validam todos os mapas incluídos. Para criar um mapa, adicione um arquivo `levelNN.txt`, inclua-o em `maps.txt` e rode `scripts/generate-assets.ps1` (atualiza o `Content.mgcb`) ou adicione a entrada `/copy` manualmente.

## 7. Estrutura

```text
Garimpo.sln
global.json / Directory.Build.props / Directory.Packages.props / .config/dotnet-tools.json
src/Garimpo.Core/            regras puras, sem MonoGame (testáveis sem janela)
  Config/                    GameConfig (todos os tempos, velocidades e pontos), Difficulty
  Grid/                      Direction, Cell, Vec2, GridSpace (grade ↔ mundo ↔ tela), GridMotion, Terrain
  Maps/                      MapParser (formato + validação), MapDefinition, MapLibrary
  Simulation/                World (fase), GameSession (partida), ScoreKeeper, entidades, eventos, Rng
  Persistence/               UserSettings, HighScoreTable, GameStorage (JSON em LocalApplicationData)
src/Garimpo/                 jogo MonoGame (WindowsDX)
  GarimpoGame.cs             janela, ciclo, render target 320×200, teclas globais
  Input/                     InputManager (pressionada / mantida / liberada, foco)
  Rendering/                 DisplayManager (escala/tela cheia), Assets/SpriteAtlas, BitmapFont,
                             WorldRenderer, HudRenderer, Effects (partículas, textos, tremor)
  Audio/                     AudioManager (efeitos + música, tolerante a falhas)
  Screens/                   Title, Options, Ranking, Gameplay (pausa, transições, Game Over, iniciais)
  Diagnostics/               AutoTestRunner (roteiro automático)
  Content/                   Content.mgcb, Textures/, Sounds/, Data/, Maps/
tests/Garimpo.Core.Tests/    testes xUnit da lógica
tools/Garimpo.AssetGen/      gerador da pixel art, fonte, sons, trilha, ícone e Content.mgcb
scripts/                     build / test / publish / autotest / generate-assets (PowerShell)
```

Pontos de arquitetura:
- **A simulação é separada da apresentação.** `World`/`GameSession` recebem `PlayerInput` e emitem `GameEvent`s. A tela de jogo transforma esses eventos em sons, partículas e textos. A lógica nunca toca em `GraphicsDevice`, texturas ou áudio.
- **Passo fixo:** a simulação roda a 60 Hz com acumulador próprio. O intervalo de cada quadro é limitado a 0,1 s, e o acumulador é zerado ao pausar e retomar, para não haver saltos. A pausa, a perda de foco e o Game Over simplesmente param o acumulador, o que congela quedas, recargas, monstros e bônus.
- **Sem alocações por quadro:** partículas e textos usam vetores pré-alocados, números são desenhados sem criar strings e os recursos são carregados uma única vez. A medição do autoteste mostrou **0 bytes alocados por quadro** durante a partida.
- **Determinismo:** a mesma semente e as mesmas entradas reproduzem a mesma partida (há teste para isso).

## 8. Persistência

Os arquivos ficam em `%LOCALAPPDATA%\Garimpo\`:
- `settings.json`: áudio ligado/desligado, volumes de música e efeitos (0–10), tela cheia, escala da janela e mostrar FPS.
- `highscores.json`: ranking com 10 posições (iniciais, pontos, fase, data).

Se um arquivo estiver ausente, o jogo usa os valores padrão. Se estiver **inválido**, o jogo restaura os padrões e guarda uma cópia como `*.invalido`. Valores fora da faixa são corrigidos. A gravação é atômica (arquivo temporário seguido de troca) e uma falha de escrita nunca derruba o jogo.

## 9. Áudio

São 25 efeitos (escavação, coleta, sequência, ouro, balanço, queda, pouso e rompimento dos sacos, disparo, impacto, entrada, morte, captura e transformação de monstros, morte do jogador, cerejas, aviso e fim do bônus, vida extra, início e fim de fase, Game Over, menu e pausa) e duas trilhas chiptune originais: o tema principal, em lá menor, e o tema do bônus. Tudo é sintetizado por `tools/Garimpo.AssetGen` e carregado pelo pipeline de conteúdo do MonoGame (`SoundEffectProcessor`).

Se não houver dispositivo de áudio, ou se ele falhar durante o jogo, o áudio é desativado sem interromper a partida, e a tela de opções mostra "INDISPONÍVEL". Para simular isso, use `Garimpo.exe --no-audio`.

## 10. Ferramentas de depuração e teste automático

**Somente em builds Debug**, durante a partida:

| Tecla | Ferramenta |
|---|---|
| F2 | Mostrar a grade lógica, as passagens abertas, as células reservadas pelos monstros e a célula do jogador |
| F3 | Ativar o bônus |
| F4 / Shift+F4 | Carregar o próximo / anterior mapa |
| F5 | Recarregar os mapas do disco (prefere `src/Garimpo/Content/Maps` do repositório) e reiniciar a fase |

**Opções de linha de comando** (qualquer build):

| Opção | Efeito |
|---|---|
| `--autotest <pasta>` | Roteiro automático: menu, opções, ranking, partida com piloto automático, bônus, pausa, perda de foco, medição de FPS e alocações, os 8 mapas e a fase 12, escala da janela, saco rompendo, ouro, cerejas e Furão, Game Over com iniciais, reinício com R e ranking. Grava capturas PNG e `autotest.log` e encerra com código 0 se tudo passar. As preferências e o ranking do teste ficam em `<pasta>\data`. |
| `--autotest-fullscreen` | Inclui a alternância de tela cheia no roteiro. |
| `--no-audio` | Simula a ausência de áudio. |
| `--level N` / `--seed N` | Começa na fase N / usa uma semente fixa. |
| `--data-dir <pasta>` | Grava preferências e ranking em outra pasta. |

## 11. Verificação realizada

Verificações executadas nesta entrega, nesta máquina (Windows 11 Pro 10.0.26300 x64 em VM Parallels, SDK 10.0.404):

| Verificação | Resultado |
|---|---|
| `dotnet restore` / `dotnet build -c Release` | ✅ 0 avisos, 0 erros |
| `dotnet test` (75 testes) | ✅ todos aprovados |
| `dotnet publish -c Release -r win-x64 --self-contained` | ✅ `publish/win-x64` (~114 MB, todos os recursos incluídos) |
| Executável publicado copiado para `%TEMP%` e executado fora do repositório (`publish.ps1 -Verify`) | ✅ roteiro automático aprovado |
| Roteiro automático sem áudio + alternância de tela cheia | ✅ aprovado (tela cheia sem bordas a 5120×2880 e volta para janela) |
| Desempenho (VSync desligado, partida em andamento) | ✅ cerca de 3.000 FPS, 0 bytes alocados/quadro, nenhuma coleta de lixo |

Os testes de lógica cobrem:
- escavação e transitabilidade (incluindo a correspondência entre o desenho dos túneis e as passagens);
- curvas com tolerância e com memória, inversão de sentido, bordas e bloqueio por saco;
- empurrão de saco (com espaço livre, bloqueado por outro saco, bloqueado na borda), balanço, queda curta (estabiliza) e longa (rompe), saco sobre saco;
- coleta e desaparecimento do ouro, esmagamento de monstro (pontuado uma única vez) e do jogador;
- pontuação, sequência de esmeraldas, vidas extras e limite de vidas;
- consumo de uma única vida por morte (mesmo com contatos simultâneos), reposicionamento e Game Over após 3 mortes;
- conclusão de fase com monstros pendentes, por eliminação e por esmeraldas;
- disparo único, recarga, impacto na terra, eliminação de monstro;
- aparecimento das cerejas, início, captura em cadeia (200/400/800), aviso e fim do bônus, fuga dos monstros, sacos perigosos durante o bônus;
- reinício da partida, validação de mapas (todos os casos de erro), persistência (ausente, corrompida, fora da faixa, ida e volta) e limites de dificuldade;
- partidas aleatórias longas em todos os mapas verificando invariantes, e reprodutibilidade por semente.

### O que não foi verificado manualmente
O ambiente de desenvolvimento não permite jogar com teclado real nem ouvir o áudio. Por isso, ficaram **sem validação manual**:
- a sensação dos controles ao teclado (o roteiro injeta entradas na simulação, sem passar pelo teclado físico);
- a qualidade sonora e a mixagem: os sons foram carregados e tocados sem erro, e os níveis foram checados numericamente (nenhum corte, picos normalizados), mas não foram ouvidos;
- o redimensionamento arrastando a borda da janela com o mouse (a lógica de escala, letterbox e troca de escala foi verificada pelo roteiro);
- a perda de foco real ao trocar de janela (o roteiro aciona o mesmo tratador do evento `Deactivated`);
- a digitação das iniciais pelo teclado físico (o roteiro confirma as iniciais pelo método de teste equivalente).

Para conferir esses pontos, jogue uma partida e use **Alt+Tab** (deve pausar), **F11**, **M**, redimensione a janela e faça mais de 1.000 pontos (o 10º lugar do ranking inicial) para digitar as iniciais.

## 12. Recursos originais e licenças de terceiros

Toda a arte (escavadeira, Olhudo, Furão, esmeralda, saco, ouro, cerejas, efeitos, 4 paletas de terra, 16 peças de túnel, logotipo e ícone), a fonte bitmap com acentos do português, os efeitos sonoros e as duas trilhas são gerados por `tools/Garimpo.AssetGen`, sem arquivos de terceiros. Os PNG/WAV gerados ficam no repositório. Para recriá-los, rode `scripts/generate-assets.ps1`, que também grava uma pré-visualização ampliada em `artifacts/preview/`.

Os componentes redistribuídos na versão publicada (MonoGame, SharpDX e runtime .NET) estão listados, com suas licenças, em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
