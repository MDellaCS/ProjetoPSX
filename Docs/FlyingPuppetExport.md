# FlyingPuppet — dados e comportamento atual

Levantamento do prefab `FlyingPuppet` e dos assets e scripts associados, conforme os arquivos do projeto em 29/11/2026. Valores serializados em instâncias específicas podem diferir do prefab. Tempos em segundos; distâncias em unidades Unity, tratadas como metros na escala do projeto. Os resultados dependem de colisões, do estado do jogador e das regras globais de combate.

## Identidade e atributos

| Propriedade | Valor atual |
|---|---:|
| Vida máxima | 800 |
| Poise máximo | 20 |
| Peso de seleção no Enemy Director | 30 |
| Peso em impactos físicos | 2 |
| CharacterController | Altura 2,5 m; raio 0,55 m; centro local `(0; 1,25; 0)` |
| Velocidade lenta / padrão / perseguição | 1,1 / 2,2 / 3,3 m/s |
| Rotação de movimentação | 35°/s |
| Gravidade configurada / limite de queda | −60 m/s² / 30 m/s |
| Altura de voo desejada | 3,7 m acima do chão de referência |
| Correção de altura | Até 5 m/s, além do movimento de bobbing |
| Perfil de stagger | 0,8 s; deslocamento de 0,2 m |

A configuração global atual converte cada unidade de vida inimiga e de dano inimigo em **1 ponto**. O poise usa as regras globais: espera de **2 s** para regeneração e taxa serializada **20 vezes o máximo por segundo mais 2 pontos por segundo**: para 20 de poise, **402 pontos/s**, até o limite. O código usa o valor 20 diretamente como multiplicador; isso equivale a 2.000% por segundo. O voo usa um raycast de até 20 m abaixo, iniciado 2 m acima da posição, ignorando o próprio jogador e inimigos ao determinar o chão. Se não encontrar chão, usa como referência a altura inicial. A superfície da água pode ser tratada como chão; o FlyingPuppet não flutua como inimigo terrestre.

O prefab permite **Launch Down** e **Juggle** e bloqueia **Launch Up** e lançamento horizontal por **Launch Forwards/Backwards**. A aplicação depende da quebra de poise e das demais regras de reação. Na locomoção, usa controle de orientação para perseguição, com alinhamento mínimo configurado em 0.

O bobbing configura altura entre **0,15 e 0,35 m**, frequência lenta de **0,1–0,2**, frequência rápida de **0,3–0,4**, troca a cada **3–6 s** e transição de frequência de **0,5**. O movimento tem limiar de **0,05**, exige **0,4 s** parado e usa impulso visual/vertical configurado com duração **0,25 s**, altura **0,3 m** e velocidade vertical **4 m/s**.

## Decisão e agressividade

- Intervalo de decisão: **4–5 s**. O comportamento especial Teleport Dive é considerado antes da seleção normal de ataques.
- Agressividade inicial sorteada: **25%–85%**, limitada a **0%–100%**. A taxa de mudança configurada é **2–5 pontos por segundo**, com intervalo de mudança de **3–6 s**.
- Modificadores configurados: jogador de costas **+2**; fora da câmera **−4**; jogador a mais de **12 m**, **+5 por segundo**; jogador no ar, **+10 por segundo**; dano recebido pelo inimigo, **−10 por percentual da vida máxima** segundo a regra do componente. Quando o jogador recebe dano de inimigo, o prefab está configurado para recuar.
- Reposicionamento dura **5–10 s**; chance configurada sorteada de **25%–50%**. Distância preferida de órbita **2,1–3,2 m**, força **0,35–0,8** e troca de direção a cada **3–6 s**. Separação de grupo: raio **4–6 m** e força **1–2**.
- Pausa tática está habilitada: chance individual sorteada de **10%–25%** e duração de **3–5 s**. Compromisso de perseguição dura **4 s**, com recarga de **6 s**.

As faixas representam configuração de sorteio, não uma promessa de que cada ação ocorrerá no extremo de cada faixa. As decisões também dependem de alvo, estado, elegibilidade e autorização do Director.

## Seleção de ataques

O moveset possui duas aberturas normais, ambas exigindo autorização do Enemy Director:

| Abertura | Peso base | Requisitos principais |
|---|---:|---|
| FlyerSweep | 200 | FlyingPuppet no ar; jogador no chão; distância horizontal 0–1,6 m; agressividade 0%–100%; linha de visão |
| FlyerAirSpin | 60 | Ambos no ar; distância horizontal 0–1,5 m; agressividade 40%–100%; linha de visão |

Os pesos não são probabilidades fixas: apenas ataques válidos participam, e o seletor ajusta o peso pela distância em relação à distância preferida. Os dois exigem ângulo máximo de **180°** e usam rotação de ataque especial de **120°/s** enquanto configurados para mirar. O limite do moveset é **5 ataques por sequência**. Após Air Spin, existe uma transição para outro Air Spin com **33%** de chance, desde que permaneça elegível; não exige confirmação de acerto. Sweep encerra a sequência.

A distância exigida para seleção é horizontal entre as posições do inimigo e do alvo. O alcance de uma hitbox, por sua vez, depende da sua geometria, da altura e do movimento; não deve ser confundido com essa distância de seleção.

## Ataques

Os danos e poise abaixo são por acerto, antes das regras defensivas do jogador. As coordenadas locais das hitboxes partem do centro real do CharacterController do inimigo. Todas as tracks abaixo usam varredura para acompanhar o movimento.

### FlyerSweep

| Dado | Valor |
|---|---:|
| Dano / poise | 25 / 25 |
| Preparação / ativo / recuperação | 1,50 / 0,25 / 1,40 s |
| Hitbox | Esfera, raio 1,45 m |
| Trajetória local do centro | `(0; 0; 0,8)` → `(0; −1; 0,4)` |
| Janela da hitbox | Toda a fase ativa |
| Reação solicitada | Launch Down, sujeita às regras do jogador |
| Acertos | Uma oportunidade por execução |

Durante o Active, o inimigo desce a **12 m/s**. O ataque acompanha o alvo durante a preparação e deixa de corrigir a direção na fase ativa. A posição local e a descida conjunta determinam a área atingida.

### FlyerAirSpin

| Dado | Valor |
|---|---:|
| Dano / poise por acerto | 25 / 25 |
| Preparação / ativo / recuperação | 0,70 / 1,70 / 5,00 s |
| Hitbox | Esfera de raio 2,35 m centrada no inimigo |
| Janela da hitbox | Toda a fase ativa |
| Reação solicitada | Launch Forwards; golpe marcado para Heavy Stagger |
| Repetição de acertos | Intervalo mínimo de 0,5 s por alvo |

Durante preparação e fase ativa, o deslocamento autorado total é de **2 m para frente e 2 m lateralmente**, distribuídos pela curva do ataque; ele continua mirando o alvo em ambas as fases. O visual executa **3 voltas** nesse período; isso gira o visual, enquanto a IA e o collider permanecem na raiz. A hitbox pode tentar atingir mais de uma vez, mas o resultado efetivo depende das condições do jogador, incluindo a imunidade enquanto estiver em Heavy Stagger.

### FlyerTeleportDive

O mergulho especial é escolhido pelo comportamento do FlyingPuppet, e não por uma abertura normal. Quando disponível, a decisão tem **80% de chance** por tentativa; o código também exige alvo, ataque válido, autorização do Director e disponibilidade da fila compartilhada `Flyer.TeleportDive`. A recarga configurada é de **5 s**, iniciada quando a solicitação do ataque é aceita, inclusive quando entra na fila. A fila global usa atraso configurado de **5 frames**, sujeito ao controle da fila.

| Dado | Valor |
|---|---:|
| Seleção | Distância horizontal de 3 a 40 m; agressividade 0%–100%; qualquer contexto de solo do inimigo e do alvo |
| Dano / poise | 30 / 30 |
| Preparação usada pelo comportamento | 0,45 s de subida + 1,20 s de espera oculta = **1,65 s** |
| Active no asset | 0,50 s; pode terminar ao pousar ou ser mantido durante a descida |
| Recuperação | 1,80 s |
| Hitbox | Cápsula vertical com raio configurado 1,6 m e altura configurada 2,76 m; centro local `(0; 0; 0)` → `(0; −0,56; 0)` |
| Reação solicitada | Launch Down; golpe marcado para Heavy Stagger |
| Acertos | Uma oportunidade por execução |

O asset registra Windup de **1,25 s**, mas a implementação específica substitui esse valor por **1,65 s** ao iniciar o mergulho. A sequência é:

1. Sobe por **0,45 s** a **9 m/s**.
2. Registra a posição do jogador e o chão ou superfície da água nessa posição; fica invisível e não selecionável como alvo, e é deslocado para **9 m acima** do ponto marcado. Permanece oculto por **1,2 s**.
3. Reaparece e desce a **14 m/s** com a hitbox ativa. A fase termina ao atingir o chão ou a superfície da água. Se a descida exceder **5 s**, o código tenta posicioná-lo no chão e inicia a recuperação.
4. Recupera no chão por **1,8 s**, antes de voltar ao comportamento normal de voo.

Durante subida, espera oculta e descida, a colisão física com o jogador é ignorada; o código também ignora temporariamente colisões com outros inimigos e restaura os estados ao terminar ou cancelar. O marcador de ponto de queda configurado em **2,6 × 0,05 × 2,6 m** é um gizmo de debug controlado pelo F3.

## Recompensa e apresentação

O `EnemyGore` do prefab está configurado como **Tissue**. Ao morrer, emite normalmente **3 fragmentos de currency**, cada um com valor sorteado de **2 a 5**, total potencial **6–15** se todos forem coletados. Um golpe final de pelo menos **50% da vida máxima** caracteriza overkill para essa recompensa e multiplica por **2** a quantidade de fragmentos de currency: **6 fragmentos**, total potencial **12–30**. O intervalo é por fragmento. O multiplicador de quantidade visual de partículas do inimigo é **0,8**. A configuração Tissue não ativa a emissão adicional de fragmentos de Vital Oil destinada a inimigos Mechanical.

O prefab usa animações vinculadas ao estado `Base Layer.L1` para os três ataques, com transição de **0,08 s** e root motion desativado. O deslocamento de gameplay é controlado pelos componentes de movimento e ataque.

## Fontes

- `Assets/Prefabs/Enemies/Normal/FlyingPuppet.prefab`.
- `Assets/GameData/Enemy/Movesets/FlyingPuppet/FlyingPuppetMoveset.asset`, `FlyerSweep.asset`, `FlyerAirSpin.asset` e `FlyerTeleportDive.asset`.
- `Assets/GameData/Enemy/EnemyStaggerProfile.asset`, `Assets/Resources/Combat/CombatUnitSettings.asset`, `Assets/Resources/Systems/Combat/CombatPoiseSystemSettings.asset` e `Assets/Resources/Systems/Enemy/EnemyDirectorSettings.asset`.
- `Assets/Scripts/Enemy/FlyingPuppet.cs`, `EnemyBase.cs`, `EnemyDecisions.cs`, `EnemyAggression.cs`, `EnemyMovement.cs`, `EnemyHealth.cs`, `EnemyAttackController.cs`, `EnemySpecialAttackQueue.cs` e `EnemyGore.cs`.
- `Assets/Scripts/Enemy/Combat/EnemyAttackDefinition.cs`, `EnemyAttackSelector.cs`, `EnemyAttackRuntime.cs`, `EnemyAttackHitboxController.cs` e `EnemyMovesetDefinition.cs`.
- `Assets/Scripts/CombatParticles/CombatParticleSystem.cs` e `Assets/Scripts/Systems/CombatPoiseSystem.cs`.

