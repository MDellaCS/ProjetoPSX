# Dados de combate - Human

Fonte: `Assets/GameData/Player/Moveset/Human/` e perfis de movimento referenciados. Dados dos assets salvos; valores globais dos componentes do jogador e efeitos de runtime nao estao incluidos.

Arquivo: `Assets/GameData/Player/Moveset/Human/HumanMoveset.asset`

### Entradas

| Botao | Contexto | Node inicial |
|---|---|---|
| Light | Ground | `L1` |
| Heavy | Ground | `H1` |
| Light | Dash | `D1` |
| Light | Air | `AirL1` |
| Heavy | Air | `AirH1` |

### Nodes e transicoes

| Node | Asset de ataque | Transicoes |
|---|---|---|
| `L1` | `L1` (`Assets/GameData/Player/Moveset/Human/L1.asset`) | Light -> `L2` |
| `L2` | `L2` (`Assets/GameData/Player/Moveset/Human/L2.asset`) | Light -> `L3` |
| `L3` | `L3` (`Assets/GameData/Player/Moveset/Human/L3.asset`) | Light -> `L4` |
| `L4` | `L4` (`Assets/GameData/Player/Moveset/Human/L4.asset`) | nenhuma |
| `H1` | `H1` (`Assets/GameData/Player/Moveset/Human/H1.asset`) | nenhuma |
| `D1` | (sem asset: fileID 0) | nenhuma |
| `AirL1` | `AirL1` (`Assets/GameData/Player/Moveset/Human/AirL1.asset`) | Light -> `AirL2` |
| `AirL2` | `AirL2` (`Assets/GameData/Player/Moveset/Human/AirL2.asset`) | Light -> `AirL3` |
| `AirL3` | (sem asset: fileID 0) | Light -> `AirL4` |
| `AirL4` | (sem asset: fileID 0) | Light -> `AirL5` |
| `AirL5` | (sem asset: fileID 0) | Light -> `AirL6` |
| `AirL6` | (sem asset: fileID 0) | Light -> `AirL7` |
| `AirL7` | (sem asset: fileID 0) | Light -> `AirL8` |
| `AirL8` | (sem asset: fileID 0) | nenhuma |
| `AirH1` | `AirH1` (`Assets/GameData/Player/Moveset/Human/AirH1.asset`) | nenhuma |

## Configuracao do moveset

Campos serializados; campos ausentes usam os valores padrao das classes C#. `resourceMode`: 0 = Heat, 1 = Health. Em regras de cancelamento, `action`: 1 = Heavy, 2 = Jump, 3 = Dash, 4 = Grapple; `allowedPhases` e uma mascara: 1 = Windup, 2 = Active, 4 = Recovery (combinaveis; -1 inclui todas). `finishActiveBeforeCancelling: 1` aguarda o fim de Active. Valores 0/1 nos demais campos booleanos representam desligado/ligado.

```yaml
  displayName: Human
  resourceMode: 1
  movementSpeedMultiplier: 0.65
  allowDash: 0
  allowAirJump: 0
  allowJump: 0
  allowAirDash: 0
  jumpHeightMultiplier: 0.6
  jumpDurationMultiplier: 1
  dashImpulse: 8
  dashCooldown: 1.5
  lightWindupActiveRotationSpeed: 450
  heavyWindupActiveRotationSpeed: 350
  heldAttackBranchThreshold: 0.3
  lightTransitionTiming:
    minimumDelayAfterWindup: 0
    continuationWindow: 0.9
  heavyTransitionTiming:
    minimumDelayAfterWindup: 0
    continuationWindow: 0.9
  extendedArmHitboxRadius: 0.25
  extendedArmHitboxHeightOffset: 0.45
  lightCancelRules:
  - action: 2
    allowedPhases: 6
    finishActiveBeforeCancelling: 1
  - action: 3
    allowedPhases: 6
    finishActiveBeforeCancelling: 1
  - action: 1
    allowedPhases: 7
    finishActiveBeforeCancelling: 0
  heavyCancelRules:
  - action: 2
    allowedPhases: 4
    finishActiveBeforeCancelling: 1
  - action: 3
    allowedPhases: 4
    finishActiveBeforeCancelling: 1
```

## Ataques

Tempos em segundos; dano e Poise sao valores base por acerto, sujeitos as regras globais. Movimento usa o perfil referenciado quando presente; `livre` ignora o perfil. Janelas de hitbox sao normalizadas dentro de Active.

| Ataque | Tipo/contexto | Windup/Active/Recovery | Cooldown | Dano/Poise | Movimento (distancia; janela) | Flags e efeitos |
|---|---|---|---:|---|---|---|
| AirH1 | pesado/ar | 0.5/0.03/0.35 | 0 | 45/20 | 0.6; 0 -> 0.5 | active ate tocar o chao; launchDown, selfLaunchDown |
| AirL1 | leve/ar | 0.02/0.15/0.05 | 0 | 7/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL2 | leve/ar | 0.02/0.15/0.05 | 0 | 7/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL3 | leve/ar | 0.08/0.2/0.08 | 0 | 20/3 | 0.6; 0 -> 0.5 | active ate tocar o chao; gera Heat quando aplicavel; braco estendido; launchDown, selfLaunchDown |
| H1 | pesado/chao | 0.5/0.03/0.35 | 0 | 45/20 | 0.6; 0 -> 0.5 | nenhum |
| L1 | leve/chao | 0.02/0.2/0.08 | 0 | 10/5 | 0.6; 0 -> 0.5 | braco estendido |
| L2 | leve/chao | 0.02/0.2/0.08 | 0 | 10/5 | 0.6; 0 -> 0.5 | braco estendido |
| L3 | leve/chao | 0.08/0.4/0.1 | 0 | 7/3 | 0.6; 0 -> 0.5 | braco estendido |
| L4 | leve/chao | 0.22/0.2/0.3 | 0 | 25/15 | 0.6; 0 -> 0.5 | braco estendido |

## Hitboxes

Coordenadas em (x, y, z), locais ao jogador. Cada repeticao adicional da trajetoria permite novo acerto; tracks do mesmo grupo compartilham controle de acertos por alvo e ciclo.

| Ataque | Grupo | Janela | Forma | Trajetoria | Repeticao |
|---|---:|---|---|---|---|
| AirH1 | 0 | 0 -> 1 | esfera r=1.2 | linear (0.36, 0.4, 0.7) -> (0, -0.8, 0.7) | repeticoes=0 |
| AirL1 | 0 | 0 -> 1 | esfera r=0.3 | linear (0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| AirL2 | 0 | 0 -> 1 | esfera r=0.3 | linear (-0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| AirL3 | 0 | 0 -> 1 | esfera r=1 | linear (0.36, 1.3, 0.8) -> (0.36, -0.8, 0.8) | repeticoes=0 |
| H1 | 0 | 0 -> 1 | esfera r=1.2 | linear (0.36, -0.36, 0.7) -> (0, 0, 1.2) | repeticoes=0 |
| L1 | 0 | 0 -> 1 | esfera r=0.3 | linear (0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| L2 | 0 | 0 -> 1 | esfera r=0.3 | linear (-0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| L3 | 0 | 0 -> 0.3333 | esfera r=0.3 | linear (0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| L3 | 1 | 0.3333 -> 0.6666 | esfera r=0.3 | linear (-0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| L3 | 2 | 0.6666 -> 1 | esfera r=0.3 | linear (0.36, 0.36, 0.2) -> (0, 0.36, 1.8) | repeticoes=0 |
| L4 | 0 | 0 -> 1 | esfera r=0.3 | orbita ang=-150 -> 50, dist=0.2 -> 1.8, alt=0.36, raio=0.3 -> 0.3 | repeticoes=0 |

## Limites deste resumo

Curvas, rotacoes, parametros inativos e todos os campos serializados nao reproduzidos aqui devem ser consultados nos assets de origem. A referencia ao perfil de movimento pode ser verificada em cada asset de ataque. Um node sem asset nao executa o ataque correspondente. Entradas registradas nao garantem que uma acao esteja habilitada.
