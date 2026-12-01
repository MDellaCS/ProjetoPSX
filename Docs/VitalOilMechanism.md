# Vital Oil — dados e implementação atual

Levantamento dos arquivos do projeto em 29/11/2026. Os valores do jogador correspondem à configuração serializada em `Assets/Scenes/0. Bootstrap.unity`, com o moveset `MechanismMoveset`. Os cálculos e fluxos abaixo descrevem o código atual; não são resultados de testes em cena.

## Papel e valores

Vital Oil é o recurso de vida usado pelo **Mechanism**, cujo modo de recurso é Heat. O valor atual é um número inteiro guardado em `PlayerHealth`.

| Dado | Configuração atual |
|---|---:|
| Vital Oil máximo | 100 |
| Vital Oil inicial | 100 |
| Valor mínimo durante o jogo | 0 |
| Condição de morte | Vital Oil chegar a 0 |
| Limite de dano protegido por golpe | 80% do máximo: 80 pontos |
| Limiar para proteção contra golpe letal | Pelo menos 30% do máximo antes do golpe: 30 pontos |
| Vital Oil preservado pela proteção letal | 5% do máximo, arredondado para cima: 5 pontos |
| Recarga compartilhada das proteções | 30 s após uma proteção efetivamente reduzir dano |

O máximo exposto pelo código nunca é inferior a 1. A barra usa `VitalOilPercent = CurrentVitalOil / MaxVitalOil`. Na inicialização e em uma nova campanha, o recurso começa no máximo.

## Dano recebido

`PlayerHealth.TakeDamage` executa o fluxo abaixo para o modo de recurso do Mechanism:

1. Desconsidera o golpe se o jogador estiver morto ou em Heavy Stagger. Um dano positivo também quebra a sequência de ataques.
2. Parte do dano recebido não negativo e aplica o multiplicador de dano recebido do Heat, calculado antes de remover Heat. Na configuração atual, o multiplicador é **1 + 0,7 por marco completo de 10 Heat**, com tratamento especial para a fração do limite máximo quando cheio.
3. O Heat disponível absorve primeiro o dano multiplicado, até o valor de Heat atual. O restante é arredondado para cima para um inteiro.
4. O restante passa pela proteção de Vital Oil do moveset, quando disponível, e é subtraído do Vital Oil, limitado a zero.
5. Se Vital Oil chegar a zero, o estado muda para `Dead`. Perdas efetivas de Heat ou Vital Oil disparam `ResourcesLostToDamage`, usado pela HUD.

Exemplo: com **20 Heat**, **100 Vital Oil** e dano recebido de **10**, o multiplicador é 2,4. Dos 24 pontos resultantes, o Heat absorve 20 e o Vital Oil perde **4**, ficando em 96. As regras do ataque, imunidades e proteções também podem interferir.

Durante Rage, `RemoveHeat` bloqueia a remoção de Heat, mas o cálculo de absorção ainda desconta do dano restante a parcela que seria absorvida. Durante Burn o jogador continua vulnerável a dano; os estados de Burn impedem que stagger ou knockback substituam a reação de Burn.

## Proteção por golpe

O asset do Mechanism ativa `pityMechanic`, com limite de dano e proteção letal. As duas regras compartilham o mesmo tempo de recarga:

- Se disponível, o dano destinado ao Vital Oil é limitado a **80 pontos por golpe**, calculados como `floor(maxVitalOil × 0,8)`.
- Se o dano original destinado ao Vital Oil for letal e o jogador tiver pelo menos **30 pontos** antes do golpe, o dano é limitado ainda mais para preservar **5 pontos**. O teste de letalidade usa o dano antes do limite de 80.
- Se qualquer uma das regras realmente reduzir o dano, ambas entram em recarga por **30 s**. Se o dano não for reduzido, a recarga não começa.
- Durante a recarga, o dano destinado ao Vital Oil passa sem essas proteções. O contador avança com o tempo de jogo, mas não durante pausa, bloqueio de controle por cutscene ou congelamento de gameplay por impacto.

Exemplos com Heat zero e proteção disponível:

| Vital Oil antes | Dano destinado ao Vital Oil | Resultado | Proteção acionada |
|---:|---:|---:|---|
| 100 | 90 | 20 | Limite de 80 |
| 100 | 120 | 5 | Limite e proteção letal |
| 50 | 50 | 5 | Proteção letal |
| 20 | 30 | 0 | A proteção letal não atende ao limiar; o limite de 80 não reduz o dano |

Os percentuais são configurados por moveset. Se o máximo mudar, os valores absolutos são recalculados: o limite de dano arredonda para baixo e o valor preservado arredonda para cima, com mínimo de 1.

## Recuperação por fragmentos

A morte de um inimigo configurado como **Mechanical** em `EnemyGore` emite fragmentos de Vital Oil através de `CombatParticleSystem`. Cada fragmento tem seu próprio valor inteiro sorteado no intervalo inclusivo do inimigo. A coleta chama `PlayerHealth.RestoreVitalOil`: apenas valores positivos são aceitos, o jogador precisa estar vivo e o resultado é limitado ao máximo.

No prefab atual **GlassDoll**, o tipo é Mechanical, o intervalo é **2 a 5 Vital Oil por fragmento** e `currencyGorePieces` é **3**. Assim, a emissão configurada cria três fragmentos de Vital Oil, com recuperação potencial total de **6 a 15**, se todos forem coletados e houver espaço no recurso. A quantidade de fragmentos de Vital Oil usa esse número base; o multiplicador de overkill é aplicado ao cálculo dos fragmentos de currency, não ao número de fragmentos de Vital Oil. Os prefabs consultados de RagDoll, RagDoll Boss, FlyingPuppet, LimpRagDoll e CorpseRunEnemy estão serializados como Tissue, ainda que contenham um intervalo de Vital Oil no componente. Instâncias podem ter configurações próprias.

Os fragmentos de Vital Oil usam a mesma lógica de atração dos fragmentos coletáveis de currency, configurada no jogador do Bootstrap:

| Propriedade | Valor |
|---|---:|
| Espera antes de poder atrair ou coletar | 4 s |
| Raio de atração | 40 m |
| Raio de coleta | 0,4 m |
| Altura do ponto de atração em relação ao jogador | 1,8 m |
| Aceleração de referência | 15 m/s² |
| Rampa da curva de aceleração | 4 s, de multiplicador 0 a 1 |
| Velocidade máxima configurada | 1.000 m/s |

A distância é medida até o ponto de atração. O fragmento é consumido ao atingir o raio de coleta mesmo se o Vital Oil já estiver cheio ou se o moveset atual usar Health; nesse último caso, não restaura Vital Oil. O perfil de morte mecânica do GlassDoll tem duração base de 4 s; com o multiplicador global de vida de pickups **3×** e mínimo de **8 s**, seus fragmentos duram **12 s**, salvo coleta antecipada. O valor recuperado não é adicionado à carteira de currency.

## HUD e debug

A HUD de UI Toolkit mostra a barra de Vital Oil quando o moveset usa Heat; sua largura acompanha a porcentagem atual. Ao sofrer perda, uma camada indica o valor anterior por **1,2 s** e desaparece ao longo de **0,5 s**. O F3 apresenta `VITAL OIL: atual/máximo`.

Em builds de debug, God Mode impede a perda dos recursos, mas o golpe ainda pode confirmar, gerar feedback e afetar poise e reações. Comandos de debug também podem maximizar ou zerar os recursos; zerá-los dessa forma coloca o jogador no estado de morte.

## Morte, reinício e persistência

- Ao chegar a zero por dano, `PlayerState` entra em `Dead`; `PlayerGameOver` apresenta a sequência de morte, aciona o fluxo de Corpse Run e recarrega a cena após a apresentação.
- No reinício após a morte, `PlayerHealth.ResetForNewGame` restaura o Vital Oil ao máximo e zera a recarga da proteção; o Heat também é reiniciado pelo fluxo de Game Over.
- Saves manuais e checkpoints capturam `currentVitalOil` em `GameSaveService.SaveData`, atualmente na versão **2**. Ao carregar, `RestoreSaveVitalOil` limita o valor salvo entre **1 e o máximo** e zera a recarga da proteção. Para saves anteriores à versão 2, usa-se `currentHealth` como origem do Vital Oil.
- Ao trocar o modo de recurso pelo fluxo de troca de moveset, `ResetHealthForResourceMode` restaura tanto Health quanto Vital Oil ao máximo; o Heat é reiniciado separadamente.

## Localização da implementação

- `Assets/Scripts/Player/PlayerHealth.cs`: valor, inicialização, recuperação, dano, proteção, morte e restauração de save.
- `Assets/Scripts/Player/PlayerHeat.cs`: multiplicador de dano recebido, absorção e regra de Rage.
- `Assets/Scripts/Player/Combat/PlayerMovesetDefinition.cs` e `Assets/GameData/Player/Moveset/Mechanism/MechanismMoveset.asset`: modo de recurso e parâmetros de proteção.
- `Assets/Scripts/Enemy/EnemyGore.cs`, `Assets/Scripts/CombatParticles/CombatParticleSystem.cs` e `CurrencyGorePickup.cs`: emissão, sorteio, atração e coleta de fragmentos.
- `Assets/Prefabs/Enemies/Normal/GlassDoll.prefab`, `Assets/GameData/Particles/MechanicalDeathProfile.asset` e `Assets/Resources/Systems/Combat/CombatParticleSystemSettings.asset`: valores dos fragmentos e duração.
- `Assets/Scripts/Player/PlayerCurrencyWallet.cs` e `Assets/Scenes/0. Bootstrap.unity`: parâmetros de coleta e configuração do jogador.
- `Assets/Scripts/UI/PlayerHUDToolkit.cs`, `Assets/UI Toolkit/PlayerHUD.uxml`, `Assets/UI Toolkit/PlayerHUD.uss` e `Assets/Scripts/UI/PlayerDebugToolkitHUD.cs`: apresentação.
- `Assets/Scripts/Systems/GameSaveService.cs`, `Assets/Scripts/Player/PlayerGameOver.cs` e `Assets/Scripts/Player/Combat/PlayerMovesetController.cs`: save, reinício e troca de recurso.
