# Combo leve terrestre — Mechanism

Dados dos assets e do código presentes no projeto em 29/11/2026. Tempos em segundos; posições e distâncias em unidades da Unity (metros, na escala do projeto). Os valores representam a configuração, sujeitos à colisão, à posição dos personagens e às regras do alvo.

## Sequência e comandos

- Com o jogador no chão, o ataque leve começa em **L1**. A sequência normal é **L1 → L2 → L3 → L4 → L5 → L6 → L7 → L8**.
- Segurar o clique original por **0,3 s** habilita **L1 → L1h** ou **L4 → L4h**, conforme o ataque atual. A transição segurada espera o término natural do ataque em andamento. L1h encerra seu ramo; L4h pode continuar para L5. Soltar o botão invalida o comando segurado.
- As continuações não exigem confirmação de acerto. A janela normal começa no início da fase ativa e vai até **0,9 s** depois; o combo expira **0,4 s após o fim da fase ativa**, salvo continuação já pendente. O buffer e as regras de cancelamento também influenciam quando o comando é executado.
- Ataque pesado pode cancelar nas três fases; salto e dash podem ser solicitados na fase ativa ou recuperação, aguardando o fim da fase ativa. Grapple pode cancelar em qualquer fase imediatamente. A rotação durante preparação e fase ativa é de **450°/s**.

## Regras comuns

- **Dano:** a tabela mostra dano base por acerto. A configuração global atual converte cada unidade em **1 ponto de dano**. Dano efetivamente recebido pode depender do alvo. O dano de poise por acerto é o dano convertido multiplicado pelo fator de poise da tabela, arredondado.
- **Heat:** todos os golpes geram Heat ao acertar enquanto o modo Heat estiver ativo, proporcional ao dano efetivamente causado e ao multiplicador configurado no jogador.
- **Braço estendido:** todos os golpes criam também uma cápsula entre o centro do jogador e o centro de cada hitbox ativa, com raio **0,4** e origem deslocada **0,45** para cima em relação ao centro do jogador.
- **Deslocamento:** exceto L4h, os golpes usam o perfil `AttackMovement1`: avanço de **0,6 m**, linear, entre 0% e 60% da duração combinada de preparação e fase ativa; o multiplicador de distância do moveset é 1. L4h permite movimento livre durante todas as fases a **33%** da velocidade de movimento, usando esse controle no lugar do perfil.
- **Acertos:** cada grupo de hitbox registra separadamente os alvos atingidos em cada ciclo. Grupos diferentes podem acertar o mesmo alvo; tracks com o mesmo grupo e ciclo compartilham o registro. Os totais máximos abaixo supõem que o alvo seja atingido em todas as oportunidades e não consideram alterações feitas pelo alvo.
- **Coordenadas:** `(x, y, z)` são locais ao jogador: x lateral, y vertical e z frontal. Nas órbitas, 0° aponta para frente e 90° para a direita. Alcances são extensões geométricas configuradas em relação ao jogador durante o golpe, não distâncias garantidas a partir da posição inicial: o jogador pode avançar e a forma do alvo influencia o contato.
- **Juggle:** L1–L7, inclusive L4h, solicitam juggle, mantendo no ar inimigos elegíveis que já estejam aéreos; o acerto também aciona o impulso de juggle do jogador. L1h e L8 solicitam lançamento para cima, condicionado às regras de reação do inimigo; L8 também solicita lançamento para frente.

## Resumo de cada ataque

| Ataque | Preparação | Ativo | Recuperação | Dano por acerto | Poise por acerto | Oportunidades por alvo | Próximo |
|---|---:|---:|---:|---:|---:|---:|---|
| L1 | 0,03 | 0,16 | 0,08 | 3 | 3 | 2 | L2 ou L1h |
| L1h | 0,40 | 0,05 | 0 | 6 | 18 | 1 | Encerra o ramo |
| L2 | 0,03 | 0,16 | 0,08 | 3 | 3 | 2 | L3 |
| L3 | 0,03 | 0,16 | 0,08 | 3 | 3 | 2 | L4 |
| L4 | 0,28 | 0,40 | 0,08 | 2 | 2 | 5 | L5 ou L4h |
| L4h | 0,30 | 2,00 | 0,10 | 2 | 2 | 25 | L5 |
| L5 | 0,28 | 0,10 | 0,08 | 8 | 8 | 1 | L6 |
| L6 | 0,03 | 0,10 | 0,08 | 8 | 8 | 1 | L7 |
| L7 | 0,12 | 0,50 | 0,03 | 9 | 9 | 2 | L8 |
| L8 | 0,60 | 0,25 | 0,60 | 20 | 60 | 1 | Encerra a sequência |

## Trajetórias e alcance

### L1, L2 e L3

Cada golpe tem duas esferas de raio **1**, com grupos de acerto diferentes: ida durante os primeiros 50% da fase ativa e retorno durante os 50% finais. A ida parte de `(0,36; 0,36; 0)` em L1 e L3, e de `(-0,36; 0,36; 0)` em L2, chegando a `(0; 0,36; 9)`; o retorno percorre o caminho inverso. A extremidade frontal da esfera chega aproximadamente a **10 m** do centro do jogador. Até **6 de dano e 6 de poise** por ataque se as duas passagens acertarem o mesmo alvo.

### L1h

Uma esfera de raio **2,2**, centrada em `(0; 0,5; 1)` durante toda a fase ativa. A borda frontal chega a aproximadamente **3,2 m** do centro do jogador. Causa **6 de dano e 18 de poise** por alvo e solicita lançamento para cima.

### L4

Uma esfera de raio **1** percorre `(-0,36; 0,36; 0) → (0; 0,36; 9)` em **5 ciclos** ao longo da fase ativa. A borda frontal chega a aproximadamente **10 m** do centro do jogador. Cada ciclo pode atingir novamente o mesmo alvo: máximo teórico de **10 de dano e 10 de poise**.

### L4h

Uma esfera de raio **1** percorre `(0,36; 0,36; 0) → (0; 0,36; 9)` em **25 ciclos**, espelhando a trajetória lateral a cada ciclo alternado. A borda frontal chega a aproximadamente **10 m** do centro do jogador. Cada ciclo pode atingir novamente o mesmo alvo: máximo teórico de **50 de dano e 50 de poise**. O jogador pode se mover durante o golpe conforme a regra comum de L4h.

### L5 e L6

Cada golpe tem duas tracks orbitais de esfera, ambas com raio **1**, altura local **0,36** e o mesmo grupo de acerto; juntas permitem **um acerto por alvo**. Em cada metade da fase ativa, a distância do centro da esfera varia entre **0 e 10 m** do centro do jogador, para fora e depois para dentro. A borda da esfera chega a aproximadamente **11 m** radialmente.

- **L5:** ângulos de **80° → −15°** na ida e **−15° → −80°** no retorno. Dano e poise: **8**.
- **L6:** ângulos de **−80° → 15°** na ida e **15° → 80°** no retorno. Dano e poise: **8**.

### L7

Duas esferas em grupos distintos. A primeira, raio **1,2**, percorre `(0,36; 0,36; 0) → (0; 0,36; 13)` entre **0% e 20%** da fase ativa. A segunda, raio **1,3**, retorna de `(0; 0,36; 13) → (0,36; 0,36; 0)` entre **70% e 90%**. Suas bordas frontais chegam aproximadamente a **14,2 m** e **14,3 m**, respectivamente. Até **18 de dano e 18 de poise** se ambas acertarem o mesmo alvo.

### L8

Duas tracks orbitais de esfera, raio **2**, altura local **0,36** e mesmo grupo de acerto: juntas permitem **um acerto por alvo**. Na primeira metade da fase ativa, o centro vai de **0 a 14 m**, girando de **191,9° a −26,4°**; na segunda, retorna de **14 a 0 m**, girando de **−26,4° a −112,7°**. A borda da esfera chega a aproximadamente **16 m** radialmente. Causa **20 de dano e 60 de poise** e solicita lançamento para cima e para frente.

## Fontes

- `Assets/GameData/Player/Moveset/Mechanism/MechanismMoveset.asset` e os assets `L1`, `L1h`, `L2`–`L8` e `L4h` na mesma pasta.
- `Assets/Profiles/Player/AttackMovement/AttackMovement1.asset` e `Assets/Resources/Combat/CombatUnitSettings.asset`.
- `Assets/Scripts/Player/Combat/PlayerAttackDefinition.cs`, `PlayerAttackRuntime.cs`, `PlayerAttackResolver.cs`, `PlayerHitboxController.cs`, `PlayerMovesetDefinition.cs` e `PlayerMovesetController.cs`.
