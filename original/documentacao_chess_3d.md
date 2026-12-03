# ♟️ Wizard's Chess 3D — Gothic Cathedral

Uma aplicação web jogável de **Xadrez de Bruxo em 3D**, construída em arquivo único (*Single-File Web App*), ambientada em uma **Catedral Gótica minimalista** com interface baseada nos padrões do **Material Design 3**.

---

## 📋 Visão Geral

O projeto combina renderização 3D em tempo real, validação completa das regras oficiais de xadrez, síntese de áudio procedural e um motor de Inteligência Artificial avançado rodando em *background* (sem travar a interface).

### Tecnologias Utilizadas
* **Three.js (r128):** Motor gráfico 3D WebGL para o cenário, tabuleiro, peças esculpidas, iluminação, sombras e física de partículas.
* **Chess.js (0.10.3):** Motor de regras de xadrez (movimentos legais, roque, *en passant*, promoção, xeque, xeque-mate, empate e geração de notação algébrica SAN).
* **Tone.js (14.8.49):** Síntese de áudio procedural no navegador (sem arquivos MP3/WAV externos), com reverberação de catedral.
* **Tailwind CSS + Material Symbols:** Estilização *glassmorphic* inspirada no Material Design 3 com navegação de nível único.
* **Web Workers (Blob Inline):** Execução assíncrona do motor de IA em uma *thread* separada.

---

## ✨ O que o Projeto Faz (Funcionalidades)

### 1. Ambiente 3D e Peças Esculpidas
* **Catedral Gótica Minimalista:** Colunas agrupadas, arcos ogivais (*ribbed vaults*), vitrais laterais, Rosácea Norte iluminada e 18 velas encantadas flutuantes.
* **Tabuleiro de 64 Casas:** Blocos 3D elevados com textura procedural de Mármore Marfim e Obsidiana Polida, separados por canais de rejunte em latão dourado e coordenadas algébricas (`A–H`, `1–8`) nas quatro bordas.
* **32 Peças Personalizadas:** Modeladas proceduralmente (`LatheGeometry` e `ExtrudeGeometry`) em **Mármore Branco** (com detalhes dourados) contra **Obsidiana Negra** (com detalhes ametista).

### 2. Animações Procedurais
* **Idle (Repouso):** Leve levitação, balanço sutil e rotação contínua das coroas e halos das peças.
* **Movimento:** Deslizamento suave sobre a pedra, arco de salto parabólico para Cavalos e movimentação simultânea da Torre no Roque.
* **Ataque e Despedaçamento (*Shatter*):** Em capturas, a peça atacante recua, salta e esmaga a peça defensora, estilhaçando-a em 38 fragmentos físicos com gravidade, quique no tabuleiro e uma onda de choque luminosa.

### 3. Interação e Controles
* **Arrastar e Soltar 3D (*Drag-and-Drop*):** Clique e segure em uma peça para fazê-la levitar e acompanhar o cursor/toque com inclinação dinâmica e anel indicador da casa alvo.
* **Clique para Mover:** Seleção tradicional com destaque das casas legais (discos azuis para lances quietos e anéis vermelhos para capturas).
* **Câmera Orbitável:** Arraste fora das peças para girar a câmera, use o *scroll* para zoom ou alterne entre 4 ângulos pré-definidos (*Cathedral*, *Player View*, *Opponent View* e *Top-Down*).
* **Voltar Lances (*Undo*):** Botão **Voltar** ou atalho `Ctrl+Z` / `Cmd+Z` para desfazer jogadas, restaurando peças despedaçadas, contadores e histórico.

### 4. Controle Livre de Lados e Modos de Jogo
* **Alternância em Tempo Real:** Na barra superior, você pode alternar independentemente **Mármore (Brancas)** e **Obsidiana (Pretas)** entre **Você** e **IA** a qualquer momento — inclusive no meio da partida.
* **Modos Suportados:**
  * **Jogador vs. IA** (com sorteio aleatório 50/50 do lado inicial).
  * **2 Jogadores Local** (Você vs. Você).
  * **IA vs. IA** (modo espectador).
  * **Passar o controle:** Se você passar o turno atual para a IA no meio do jogo, ela assume imediatamente.

### 5. Histórico de Lances (Move Log)
* Painel lateral flutuante em Material Design 3 que registra todos os lances em **Notação Algébrica em Português (SAN)** (ex.: `1. e4 e5`, `2. ♞Cf3`).
* **Inspeção no Tabuleiro 3D:** Passar o mouse ou clicar sobre qualquer lance do histórico destaca as casas de origem e destino diretamente no tabuleiro 3D.
* **Exportação PGN:** Botão para copiar a partida inteira em formato PGN para a área de transferência.

### 6. Áudio Procedural de Catedral
* Sons gerados em tempo real para seleção de peças, arraste de pedra sobre o tabuleiro, impacto pesado de ataque, estilhaçamento cristalino de obsidiana/mármore e acorde de vitória, com botão de *mute* na barra superior.

---

## ⚙️ Como Funciona (Arquitetura Interna)

O aplicativo é estruturado em torno da classe principal `WizardsChessApp` e da classe `CathedralAudio`, divididos em 4 pilares:

### 1. Sincronização Lógica e Visual
* O estado oficial da partida reside na instância do `Chess.js` (`this.chess`).
* Cada peça 3D é armazenada em um `Map` (`this.pieceMeshes`) indexado pela coordenada algébrica (ex.: `'e4'`).
* Ao executar um lance (`executeMove`), o estado lógico é atualizado, a posição é registrada no histórico e a animação 3D correspondente (`animateGlideMove` ou `animateAttackAndShatter`) é disparada.

### 2. Motor de Inteligência Artificial (Negamax + Poda Alfa-Beta)
A IA avalia o tabuleiro virtualmente sem alterar a cena 3D, utilizando:
* **Negamax com Poda Alfa-Beta:** Algoritmo de busca em árvore simétrico que elimina ramos matematicamente inferiores (*cutoffs*), garantindo a mesma precisão tanto para Brancas quanto para Pretas.
* **Quiescence Search:** Extensão de busca nas folhas da árvore para resolver sequências de capturas e promoções, evitando o *efeito horizonte*.
* **Ordenação de Lances (MVV-LVA + Killer Moves):** Avalia primeiro capturas vantajosas (*Most Valuable Victim - Least Valuable Attacker*), promoções, roques e *killer moves* para maximizar as podas Alfa-Beta.
* **Avaliação Heurística Posicional:** Combina valor material das peças, Tabelas Posicionais (*Piece-Square Tables* com transição automática para Rei no final de jogo), desenvolvimento de peças menores, colunas abertas/7ª fileira para Torres e segurança do Rei.
* **Livro de Aberturas e Anti-Oscilação:** Contém aberturas clássicas (Italiana, Ruy Lopez, Siciliana, Gambito da Dama) e penalidades severas contra repetição de posições (`positionHistory`) e movimentação repetitiva de Torres na abertura.

| Nível | Profundidade de Busca | Recursos Ativos |
| :--- | :--- | :--- |
| **Fácil** | 1 *ply* | Avaliação básica + ruído estocástico alto (jogo casual). |
| **Médio** | 3 *plies* + Quiescência | Negamax, Poda Alfa-Beta, Livro de Aberturas e Tabelas Posicionais. |
| **Mestre** | 4 *plies* + Quiescência | Busca profunda determinística, Killer Moves, Anti-Repetição e *Mop-up* de final. |

### 3. Execução Assíncrona via Web Worker
Para evitar que o cálculo de milhares de nós da árvore de busca congele a interface ou as animações 3D:
* O código do motor de IA é empacotado dinamicamente em um `Blob` e executado em um **Web Worker** (`this.aiWorker`).
* Quando é a vez da IA, a *thread* principal envia o estado atual (`FEN`, dificuldade, histórico de posições) ao Worker e continua renderizando a cena 3D a **60 FPS**.
* Ao encontrar o melhor lance, o Worker retorna a jogada e a telemetria (`profundidade`, `nós avaliados` e `pontuação em peões`), que é exibida na barra superior.

### 4. Loop de Renderização (`animate`)
Executa continuamente via `requestAnimationFrame`:
1. Interpola suavemente a posição esférica da câmera (`camSpherical`).
2. Atualiza animações de repouso (*idle*) das peças e halos.
3. Calcula física de gravidade, quique e rotação dos estilhaços de peças capturadas (`shatterParticles`).
4. Anima a flutuação das velas da catedral.

---

## 🚀 Como Executar e Atalhos

Como toda a aplicação está contida em um único arquivo HTML (`index.html`), não há necessidade de compilação ou instalação de pacotes locais:

1. Abra o arquivo `index.html` diretamente em qualquer navegador moderno (Chrome, Edge, Firefox, Safari) com acesso à internet (para carregamento das bibliotecas via CDN).
2. **Controles Rápidos:**
   * **Clique / Arraste na peça:** Selecionar ou mover peça.
   * **Arraste fora das peças:** Girar a câmera 3D.
   * **Scroll do Mouse:** Zoom in / Zoom out.
   * **`Ctrl + Z` (ou `Cmd + Z`):** Voltar lance (*Undo*).