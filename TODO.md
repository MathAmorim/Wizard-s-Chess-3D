# TODO — Wizard's Chess 3D (Godot 4.7)

## 🎨 Substituição de Modelos 3D (Tripo Studio)

### 1. Cenário 3D — Catedral Gótica (Tripo)
- [x] **Planejar a troca dos modelos do cenário procedural (`CathedralBuilder.cs`) por um cenário feito no Tripo Studio**
  - [x] Definir os módulos/peças do cenário a gerar no Tripo (colunas góticas, arcos ogivais, altar/plataforma do tabuleiro, rosácea, vitrais, castiçais/velas flutuantes).
  - [x] Exportar em `.glb` com *low-poly* inteligente / *remesh* e texturas PBR otimizadas para Godot 4.7.
  - [x] Importar em `assets/models/cathedral/` e alinhar escala, pivôs e iluminação (sombras, *rim light* e *fog*) mantendo o tabuleiro centralizado em `(0, 0, 0)`.
  - [x] Substituir ou tornar alternável a geração procedural em `src/Visuals/CathedralBuilder.cs`.

### 2. Peças de Xadrez 3D (Tripo)
- [ ] **Planejar a troca das peças procedurais (`PieceFactory.cs`) por peças feitas no Tripo Studio**
  - [ ] Gerar e revisar os 6 modelos base no Tripo: **Peão**, **Torre**, **Cavalo**, **Bispo**, **Rainha** e **Rei** (estilo gótico/bruxo consistente com a catedral).
  - [ ] Exportar em `.glb` com pivô centralizado na base (`y = 0`) e altura proporcional ao tabuleiro (`~0.9` a `~1.95` unidades).
  - [ ] Definir materiais/variações para **Mármore Branco** (detalhes dourados) e **Obsidiana Negra** (detalhes ametista), preservando contraste claro entre os lados.
  - [ ] Importar em `assets/models/pieces/` e atualizar `src/Visuals/PieceFactory.cs` mantendo os colisores de *raycast* (`PieceCollisionLayer`), animações *idle*, deslizamento, ataque e efeito de despedaçamento (`ShatterSystem.cs`).

---

## 🔊 Integração dos Áudios da Pasta `assets/sounds/`

- [ ] **Substituir a trilha ambiente procedural e adicionar músicas de encerramento usando os arquivos de `assets/sounds/`**
  - [ ] **Ambiente (bus `Ambient`)**: carregar e tocar em loop/alternância as faixas de `assets/sounds/ambient/` (`The_Grandmaster_s_Silence.mp3`, `The_Weighted_Board.mp3`) com transição suave (*fade*) no lugar do drone procedural de `CathedralAudio.cs`.
  - [ ] **Vitória**: tocar `assets/sounds/vitoria/The_Ivory_Gambit.mp3` ao vencer a partida / xeque-mate.
  - [ ] **Derrota**: tocar `assets/sounds/derrota/The_Weight_Of_Leaving.mp3` quando o jogador perder para a IA.
  - [ ] **Empate**: tocar `assets/sounds/empate/The_Quiet_Standstill.mp3` em empates (afogamento, repetição tríplice, 50 lances ou material insuficiente).
  - [ ] Reduzir/pausar suavemente a trilha ambiente ao tocar o tema de encerramento e retomá-la ao reiniciar a partida (`ResetGame`), mantendo os efeitos sonoros das peças separados no bus `SFX`.

---

## 🎬 Modo de Replay (Arquivo `.pgn` ou Texto Colado)

- [ ] **Parser e Carregamento de PGN**
  - [ ] Carregar partida a partir de um arquivo `.pgn` (diálogo nativo `FileDialog`) ou colando o texto PGN diretamente em uma janela de importação.
  - [ ] Ler cabeçalhos PGN (`[Event]`, `[Date]`, `[White]`, `[Black]`, `[Result]`) e validar a sequência de lances SAN (com mensagem clara caso o PGN seja inválido).
- [ ] **Controles de Reprodução**
  - [ ] **Play / Pause** (e atalho `Espaço`).
  - [ ] **Velocidade**: **1x**, **2x**, **4x** (escalando também a velocidade das animações 3D de movimento/captura para não encavalar).
  - [ ] **Navegação passo a passo**: voltar 1 lance (`←`), avançar 1 lance (`→`), ir para o início (`|<`) e ir para o final (`>|`).
- [ ] **Recursos Extras Recomendados para Replay**
  - [ ] **Clique direto no Histórico de Lances / Barra de Progresso (*Scrubber*)**: saltar instantaneamente para qualquer lance da partida sem precisar passar um por um.
  - [ ] **Destaque fixo do último lance** (origem → destino no tabuleiro 3D) para facilitar acompanhar jogadas rápidas em 2x/4x.
  - [ ] **Botão "Jogar a partir daqui"**: encerrar o replay na posição atual e continuar a partida contra a IA ou 2 Jogadores a partir daquele momento.
  - [ ] **Inverter perspectiva da câmera** (lado das Brancas / Pretas) e exibir os metadados da partida (jogadores, data e resultado) na HUD de replay.
  - [ ] *(Opcional)* **Barra de avaliação da IA** mostrando quem estava melhor em cada lance do replay.
