# Ataque pesado terrestre e sistema de Heat — Mechanism

Levantamento dos arquivos e da configuração serializada do jogador em `Assets/Scenes/0. Bootstrap.unity`, em 29/11/2026. Os valores dependem da configuração atual, dos upgrades e das regras de cada alvo. Tempos em segundos e distâncias em unidades da Unity, equivalentes a metros na escala do projeto.

## Ataque pesado terrestre — H1

O comando de ataque pesado com o jogador no chão inicia **H1**. A definição do moveset não possui uma continuação para esse golpe. Os números abaixo são para o jogador sem Heat, antes das regras do alvo.

| Característica | Valor |
|---|---|
| Dano base | 20 pontos por acerto |
| Dano de poise | 100 por acerto: dano base × 5 |
| Preparação | 0,50 s |
| Fase ativa | 0,03 s |
| Recuperação | 0,35 s |
| Hitbox | Esfera de raio 2,2 m, com centro local `(0; 0,5; 1)` |
| Alcance geométrico frontal | Aproximadamente 3,2 m a partir do centro do jogador durante o golpe |
| Acertos | Uma oportunidade por alvo |
| Efeito | Solicita lançamento para frente, com força baseada no dano efetivamente causado e sujeito à reação permitida pelo alvo |
| Deslocamento | Perfil `AttackMovement1`: avança 0,6 m linearmente nos primeiros 60% da preparação + fase ativa |
| Rotação | 350°/s durante preparação e fase ativa |

O alcance indica a posição e o raio da hitbox relativa ao jogador, não uma distância garantida desde a posição inicial: o avanço, a posição do alvo e seu collider interferem. A configuração global atual converte uma unidade de dano base em um ponto de dano. O avanço é o do perfil referenciado, e não o valor antigo de movimento armazenado dentro do asset H1.

Durante a recuperação, salto, dash e grapple podem cancelar o pesado. O Heat disponível é capturado e consumido no início do ataque, mesmo se ele errar; essa carga permanece associada ao golpe durante sua execução.

## Funcionamento do Heat

O Mechanism utiliza Heat como recurso. O limite inicial é **100**, e o mínimo é **0**. Ataques leves marcados para gerar Heat concedem **0,45 Heat por ponto de dano efetivamente causado à vida do inimigo**; para alvos interativos elegíveis, o cálculo usa o dano recebido pelo alvo. O ganho respeita o limite máximo. Por exemplo, 20 pontos de dano efetivo geram 9 de Heat. Não se ganha Heat durante as fases de Burn, incluindo Rage.

Cada **10 Heat** completos formam um marco de poder. Abaixo do limite máximo, somente marcos completos contam para os multiplicadores. Ao atingir o máximo, uma fração adicional do limite também conta: por exemplo, um máximo de 105 gera 10,5 marcos quando cheio. Uma tolerância de 0,01 é aplicada perto do limite.

### Efeito no ataque pesado

Ao iniciar H1 fora de Rage, todo o Heat disponível é gasto, inclusive a parcela que ainda não completou um marco. Para `N` marcos de poder capturados:

- Multiplicador de dano: **1 + 1,6 × N**.
- Multiplicador de dano de poise: **1 + 0,5 × N**.
- Multiplicador de duração da preparação e da recuperação: **1 ÷ (1 + 0,8 × N)**. A fase ativa permanece em 0,03 s.
- Dano e poise são arredondados para inteiros pelo jogo.

| Heat capturado | Marcos | Dano H1 | Poise H1 | Preparação | Recuperação |
|---:|---:|---:|---:|---:|---:|
| 0–9,99 | 0 | 20 | 100 | 0,500 s | 0,350 s |
| 10 | 1 | 52 | 150 | 0,278 s | 0,194 s |
| 50 | 5 | 180 | 350 | 0,100 s | 0,070 s |
| 100 | 10 | 340 | 600 | 0,056 s | 0,039 s |

A linha de 0–9,99 pressupõe o limite inicial de 100; Heat positivo nessa faixa ainda é consumido. Na prática, o dano final depende do inimigo e de suas reações.

### Ao receber dano

Antes de aplicar o dano aos recursos do Mechanism, o jogo o multiplica por **1 + 0,7 × N**, usando os marcos de Heat naquele momento. O Heat absorve primeiro esse valor ampliado; o restante reduz Vital Oil, arredondado para cima e sujeito à mecânica de proteção do moveset. Assim, Heat aumenta tanto o poder ofensivo quanto o dano recebido, mas também funciona como camada de absorção.

Exemplo com **20 Heat**, dois marcos e dano recebido de 10: multiplicador **2,4**, total **24**; 20 são absorvidos pelo Heat e os 4 restantes seguem para Vital Oil, antes da proteção aplicável. Durante Rage, a remoção de Heat é bloqueada: a parcela calculada como absorvida não reduz a reserva.

### Resfriamento passivo

Em combate, a contagem para resfriar fica retida. Fora de combate, ou em água configurada para resfriar Heat, começa uma espera de **5 s** após o último ganho de Heat ou a saída de combate. Então o Heat cai a uma taxa que sobe de **0,2 para 18 por segundo** ao longo de **15 s**, com rampa exponencial de parâmetro **1,4**; após a rampa, permanece na taxa final. Ganhar Heat reinicia a espera e a rampa; voltar ao combate reinicia a rampa. O resfriamento normal não é executado durante Burn.

## Burn e explosão

Com Heat no máximo, jogador em estado normal e o ataque de explosão disponível, pressionar **R** inicia Burn. O início interrompe ações e limpa a sequência de ataques.

1. **Pré-explosão — 1,5 s:** o jogador pode andar lentamente, a **20%** da velocidade normal.
2. **Explosão e stun — 0,4 s:** a explosão é executada e o jogador fica atordoado. Se a explosão ainda estiver ativa ao final do tempo, o sistema espera seu término.
3. **Rage, se desbloqueado — 5 s:** o jogador recupera os movimentos normais e mantém Heat no máximo. Ataques pesados usam a potência máxima sem gastar Heat. Em seguida começa Burning.
4. **Burning — 8 s:** o jogador anda a **20%** da velocidade e o Heat desce até zero seguindo a curva configurada no Bootstrap, com desaceleração nas extremidades. A fase interrompe ações e reinicia a sequência de ataques.
5. **Stun de recuperação — 1,5 s:** Heat fica em zero; ao final, o jogador retorna ao estado normal.

Atingir Heat máximo, por si só, não inicia Burn: o comando e as condições acima precisam ser atendidos.

### Dano e alcance da explosão

A explosão usa `BurnExplosion`: dano base **20**, poise base **100** e fase ativa de **0,06 s**. Captura a potência correspondente ao **Heat máximo**, sem consumi-lo ao disparar. Com capacidade inicial de 100, isso resulta em **340 de dano antes do falloff** e **600 de poise** por alvo. Ela solicita lançamento para cima e para frente, conforme as regras de reação do inimigo.

A hitbox é uma esfera centrada no jogador cujo raio cresce de **0,01 até 15 m** durante a fase ativa; cada alvo pode ser atingido uma vez. O dano usa a distância do jogador até o ponto de impacto: multiplicador **1** até 7 m, descendo pela curva configurada até **0,35** aos 18 m e além. O dano é arredondado; o poise usa a carga do ataque sem esse falloff. O alcance de contato também depende do collider do alvo.

## Progressão: Carga e Rage

O upgrade **Carga** aumenta a capacidade máxima de Heat. Seus cinco níveis compráveis concedem, respectivamente, **+5, +5, +5, +5 e +10**, totalizando **+30**: limite de **130** com todos adquiridos. O último nível desbloqueia **Rage** por **5 s** após o stun inicial da explosão. A capacidade maior também aumenta os marcos e, portanto, o potencial do pesado e da explosão quando o Heat está cheio.

## Fontes

- `Assets/GameData/Player/Moveset/Mechanism/H1.asset`, `BurnExplosion.asset` e `MechanismMoveset.asset`.
- `Assets/Scenes/0. Bootstrap.unity`: configuração serializada de `PlayerHeat` e referência da explosão.
- `Assets/Profiles/Player/AttackMovement/AttackMovement1.asset` e `Assets/Resources/Combat/CombatUnitSettings.asset`.
- `Assets/GameData/Player/Progression/Charge.asset` e `Rage.asset`.
- `Assets/Scripts/Player/PlayerHeat.cs`, `PlayerHealth.cs`, `PlayerState.cs`, `Combat/PlayerAttackRuntime.cs`, `Combat/PlayerAttackResolver.cs`, `Combat/PlayerHitboxController.cs` e `Combat/PlayerCombatStatus.cs`.
