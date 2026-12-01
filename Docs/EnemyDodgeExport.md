# Sistema de dodge dos inimigos

Levantamento do código e dos prefabs atuais em 29/11/2026. Valores de prefab podem ser alterados por instâncias ou configuração em tempo de execução. Tempos são em segundos e distâncias em unidades Unity, tratadas como metros na escala do projeto. Este documento descreve a implementação; não foram realizados testes em cena.

## Visão geral

`EnemyDodge` é um componente opcional de esquiva reativa. Quando uma hitbox de ataque do jogador alcança um inimigo, `EnemyHealth.TakeDamage` consulta o componente antes de aplicar guarda, dano à vida e poise. Se a esquiva for aceita, aquele impacto retorna sem aplicar esses efeitos. A consulta de reflexão de ataque ocorre antes da esquiva.

Uma esquiva iniciada consiste em um salto para trás, possivelmente seguido de outros saltos. O inimigo fica no estado `Dodging` também no intervalo entre saltos, e pode receber proteção residual depois do último. O alcance do ataque que disparou a esquiva influencia a distância de recuo.

O componente é opcional: `EnemyBase` consulta `EnemyDodge` existente no inimigo, sem adicioná-lo automaticamente. Na busca pelos assets do projeto, os prefabs com o componente são **GlassDoll** e **Marionette**. Configurações por instância ou componentes adicionados em runtime podem alterar essa relação.

## Quando uma nova esquiva pode começar

A tentativa ocorre ao resolver um ataque do jogador. A esquiva precisa estar ativa e habilitada; além disso:

- O inimigo precisa estar vivo, ter alvo e componentes de decisão e movimento, não estar sendo puxado por grapple nem lançado horizontalmente, e a recarga precisa ter terminado.
- Os estados que podem ser interrompidos são combate, preparação, fase ativa ou recuperação de ataque, guarda, stagger e pausa tática. Um ajuste opcional pode bloquear especificamente a recuperação e o stagger.
- A agressividade efetiva, incluindo o modificador do Director, deve ser menor ou igual ao limite configurado no inimigo.
- A água deve permitir dash; um `PracticeDummy` precisa permitir dodge. O estado de taunt bloqueia a tentativa.
- O dano recebido na consulta precisa ficar abaixo do limite global para iniciar uma esquiva e o sorteio de chance precisa ser bem-sucedido.

Ao iniciar, a esquiva cancela ataque e reposicionamento, encerra guarda ou stagger quando necessário, prepara o movimento, muda o estado para `Dodging` e começa o primeiro salto.

### Limite global de dano e penalidade aérea

Com um Enemy Director ativo, `Assets/Resources/Systems/Enemy/EnemyDirectorSettings.asset` configura:

- Um golpe com dano **igual ou superior a 33% da vida máxima do inimigo** não inicia uma nova esquiva. O valor comparado é o dano passado à consulta, antes da guarda; a comparação é por golpe, não por dano acumulado. Se dano ou vida máxima for não positivo, essa restrição não bloqueia a tentativa.
- No ar ou em estado lançado, a chance base é multiplicada por **0,1**, quando o inimigo habilita essa regra. Assim, 100% vira 10% e 70% vira 7%.
- Sem Director ativo, o código usa os valores de contingência **50% da vida máxima** e multiplicador aéreo **0,5**. Cada inimigo pode desativar a penalidade aérea.

A proteção de uma esquiva já em andamento ou residual é verificada antes do limite global de dano e da recarga: um golpe acima do limite não inicia uma esquiva, mas ainda pode ser evitado por uma proteção já ativa. As verificações de componente habilitado, permissão do dummy, bloqueio de recovery/stagger, água e taunt são executadas antes dessa proteção.

## Movimento, sequência e proteção

A distância de recuo calculada no começo da sequência é:

`distância para trás = baseHopDistance + max(0, alcance do ataque) × attackReachDistanceMultiplier`

O alcance vem da geometria horizontal da hitbox consultada no momento do contato, incluindo sua posição relativa ao jogador. No braço estendido, considera a distância horizontal até o centro da hitbox mais o raio da cápsula estendida. Não é necessariamente o alcance máximo do ataque inteiro.

A cada salto, o sistema sorteia um deslocamento lateral entre os limites configurados e combina esse deslocamento com o recuo. A direção é calculada em relação à posição do jogador no início de cada salto; o inimigo tenta virar para o jogador durante a esquiva. A velocidade horizontal é a distância resultante dividida pela duração do salto. Colisões e o multiplicador de distância de dash da água podem alterar o deslocamento real. Se estiver apoiado no chão ao iniciar o salto, recebe a velocidade vertical configurada; no ar, esse impulso não é aplicado.

Ao concluir cada salto:

1. Aplica a mudança configurada de agressividade e, se houver `EnemyTaunt` ativo, acumula o bônus de chance de provocação.
2. Sorteia a continuação, desde que não tenha alcançado o máximo de saltos adicionais. Se continuar, espera o intervalo configurado antes do próximo salto.
3. Caso termine, entra em recarga, recebe a proteção residual configurada, volta ao estado de combate e agenda a próxima decisão.

Durante `Dodging`, inclusive entre saltos, e durante a proteção residual, os ataques elegíveis do jogador são evitados sem novo sorteio, respeitando as verificações anteriores citadas acima. A proteção residual começa somente no término normal. Cancelamento externo limpa a proteção e, se o inimigo estiver esquivando, inicia a recarga e encerra o estado. Os temporizadores são atualizados pelo ciclo do inimigo, que fica suspenso em pausa, congelamento de inimigos por cutscene, congelamento de gameplay, morte, spawn ou espera pelo encontro.

## Configuração dos prefabs

| Propriedade | GlassDoll | Marionette |
|---|---:|---:|
| Vida máxima | 400 | 100 |
| Chance inicial por contato elegível | 100% | 70% |
| Agressividade efetiva máxima | 100% | 100% |
| Chance de cada continuação | 45,7% | 0% |
| Máximo de continuações adicionais | 2 | 0 |
| Intervalo entre saltos | 0,08 s | Não se aplica com 0 continuações |
| Recarga após a sequência | 1,2 s | 1,5 s |
| Distância base para trás | 0,5 m | 0,4 m |
| Multiplicador do alcance do ataque | 1× | 1,5× |
| Deslocamento lateral sorteado | −2 a +2 m | −0,25 a +0,25 m |
| Duração por salto | 0,2 s | 0,27 s |
| Velocidade vertical inicial no chão | 2 m/s | 2 m/s |
| Proteção após a sequência | 0,1 s | 0,18 s |
| Mudança de agressividade por salto | −20 pontos percentuais | 0 |
| Bônus de taunt por salto | +80 pontos percentuais | 0 |
| Bloqueio em recovery e stagger | Padrão do campo: desativado | Ativado |
| Multiplicador de chance no ar | Padrão do campo: ativado | Desativado |

Os dois últimos campos não aparecem serializados no trecho atual do prefab GlassDoll; os valores indicados são os inicializadores atuais de `EnemyDodge.cs`. A confirmação do estado efetivo de desserialização exige inspeção na Unity.

Com o Director ativo e a vida máxima dos prefabs, golpes de **132 ou mais** não iniciam uma esquiva da GlassDoll; golpes de **33 ou mais** não iniciam uma esquiva da Marionette. A regra de proteção já ativa continua sujeita à ordem descrita anteriormente.

Na GlassDoll, cada salto concluído tenta reduzir a agressividade em 20 pontos e adiciona 80 pontos à chance do próximo taunt elegível, acumulando enquanto o componente de taunt estiver ativo. A alteração de agressividade também depende das condições do componente de agressividade. Com duas continuações, uma sequência pode ter até **3 saltos**; a chance de realizar cada continuação é sorteada separadamente. A Marionette executa apenas o salto inicial e pode esquivar no ar com a chance base de 70%, sem aplicar o multiplicador aéreo global.

Exemplo geométrico: se o alcance horizontal informado pelo contato for **2 m**, o recuo base calculado será **2,5 m** para GlassDoll e **3,4 m** para Marionette, antes de combinar o deslocamento lateral e considerar a água e as colisões.

## Integração com os demais sistemas

- `PlayerHitboxController` calcula o alcance horizontal da geometria de contato e encaminha o impacto ao resolvedor; `PlayerAttackResolver` envia dano e alcance ao inimigo. O sistema de hitstop pode adiar a resolução do impacto.
- `EnemyHealth` consulta reflexão, depois dodge, e em seguida guarda e dano. Um impacto evitado não confirma o dano por esse caminho.
- `EnemyBase` atualiza o estado `Dodging`, solicita ao componente sua velocidade e a passa para `EnemyMovement`. `EnemyMovement` também pode cancelar uma esquiva quando outra reação assume o controle.
- `EnemyDirector` fornece o limiar global e o fator aéreo; `EnemyDecisions` e `EnemyAggression` fornecem agressividade e retomam as decisões após o fim.
- `EnemyTaunt` recebe o bônus acumulado por salto concluído, quando o componente está ativo. `WaterSensor` pode impedir a esquiva ou modificar sua velocidade horizontal.

## Fontes

- `Assets/Scripts/Enemy/EnemyDodge.cs`, `EnemyBase.cs`, `EnemyHealth.cs`, `EnemyMovement.cs`, `EnemyDecisions.cs`, `EnemyAggression.cs`, `EnemyTaunt.cs` e `PracticeDummy.cs`.
- `Assets/Scripts/Enemy/EnemyDirector.cs`, `EnemyDirectorSettings.cs` e `Assets/Resources/Systems/Enemy/EnemyDirectorSettings.asset`.
- `Assets/Scripts/Player/Combat/PlayerHitboxController.cs` e `PlayerAttackResolver.cs`.
- `Assets/Prefabs/Enemies/Normal/GlassDoll.prefab` e `Marionette.prefab`.
