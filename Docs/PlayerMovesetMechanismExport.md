# Dados de combate - Mechanism

Fonte: `Assets/GameData/Player/Moveset/Mechanism/` e perfis de movimento referenciados. Dados dos assets salvos; valores globais dos componentes do jogador e efeitos de runtime nao estao incluidos.

Arquivo: `Assets/GameData/Player/Moveset/Mechanism/MechanismMoveset.asset`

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
| `L1` | `L1` (`Assets/GameData/Player/Moveset/Mechanism/L1.asset`) | Light -> `L2`; Light -> `L1h` (hold do mesmo clique) |
| `L1h` | `L1h` (`Assets/GameData/Player/Moveset/Mechanism/L1h.asset`) | nenhuma |
| `L2` | `L2` (`Assets/GameData/Player/Moveset/Mechanism/L2.asset`) | Light -> `L3` |
| `L3` | `L3` (`Assets/GameData/Player/Moveset/Mechanism/L3.asset`) | Light -> `L4` |
| `L4` | `L4` (`Assets/GameData/Player/Moveset/Mechanism/L4.asset`) | Light -> `L5`; Light -> `L4h` (hold do mesmo clique) |
| `L4h` | `L4h` (`Assets/GameData/Player/Moveset/Mechanism/L4h.asset`) | Light -> `L5` |
| `L5` | `L5` (`Assets/GameData/Player/Moveset/Mechanism/L5.asset`) | Light -> `L6` |
| `L6` | `L6` (`Assets/GameData/Player/Moveset/Mechanism/L6.asset`) | Light -> `L7` |
| `L7` | `L7` (`Assets/GameData/Player/Moveset/Mechanism/L7.asset`) | Light -> `L8` |
| `L8` | `L8` (`Assets/GameData/Player/Moveset/Mechanism/L8.asset`) | nenhuma |
| `H1` | `H1` (`Assets/GameData/Player/Moveset/Mechanism/H1.asset`) | nenhuma |
| `D1` | `D1` (`Assets/GameData/Player/Moveset/Mechanism/D1.asset`) | nenhuma |
| `AirL1` | `AirL1` (`Assets/GameData/Player/Moveset/Mechanism/AirL1.asset`) | Light -> `AirL2` |
| `AirL2` | `AirL2` (`Assets/GameData/Player/Moveset/Mechanism/AirL2.asset`) | Light -> `AirL3` |
| `AirL3` | `AirL3` (`Assets/GameData/Player/Moveset/Mechanism/AirL3.asset`) | Light -> `AirL4` |
| `AirL4` | `AirL4` (`Assets/GameData/Player/Moveset/Mechanism/AirL4.asset`) | Light -> `AirL5` |
| `AirL5` | `AirL5` (`Assets/GameData/Player/Moveset/Mechanism/AirL5.asset`) | Light -> `AirL6` |
| `AirL6` | `AirL6` (`Assets/GameData/Player/Moveset/Mechanism/AirL6.asset`) | Light -> `AirL7` |
| `AirL7` | `AirL7` (`Assets/GameData/Player/Moveset/Mechanism/AirL7.asset`) | nenhuma |
| `AirH1` | `AirH1` (`Assets/GameData/Player/Moveset/Mechanism/AirH1.asset`) | nenhuma |

## Configuracao do moveset

Campos serializados; campos ausentes usam os valores padrao das classes C#. `resourceMode`: 0 = Heat, 1 = Health. Em regras de cancelamento, `action`: 1 = Heavy, 2 = Jump, 3 = Dash, 4 = Grapple; `allowedPhases` e uma mascara: 1 = Windup, 2 = Active, 4 = Recovery (combinaveis; -1 inclui todas). `finishActiveBeforeCancelling: 1` aguarda o fim de Active. Valores 0/1 nos demais campos booleanos representam desligado/ligado.

```yaml
  displayName: Mechanism
  resourceMode: 0
  pityMechanic:
    enabled: 1
    limitDamage: 1
    maxDamagePercent: 0.8
    preventLethalDamage: 1
    minimumVitalOilPercent: 0.3
    survivorVitalOilPercent: 0.05
    cooldownSeconds: 30
  slideAttack: Slide # Asset: Slide.asset
  movementSpeedMultiplier: 1
  allowDash: 1
  allowAirJump: 1
  allowJump: 1
  allowAirDash: 1
  jumpHeightMultiplier: 1
  jumpDurationMultiplier: 1
  dashImpulse: 12.8
  dashCooldown: 1
  attackMovementSpeedPercent: 25
  attackMovementDistanceMultiplier: 1
  lightWindupActiveRotationSpeed: 450
  heavyWindupActiveRotationSpeed: 350
  heldAttackBranchThreshold: 0.3
  comboResetDelay: 0.4
  lightTransitionTiming:
    minimumDelayAfterWindup: 0
    continuationWindow: 0.9
  heavyTransitionTiming:
    minimumDelayAfterWindup: 0
    continuationWindow: 0.9
  extendedArmHitboxRadius: 0.4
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
  - action: 4
    allowedPhases: -1
    finishActiveBeforeCancelling: 0
  heavyCancelRules:
  - action: 2
    allowedPhases: 4
    finishActiveBeforeCancelling: 1
  - action: 3
    allowedPhases: 4
    finishActiveBeforeCancelling: 1
  - action: 4
    allowedPhases: 4
    finishActiveBeforeCancelling: 1
```

## Ataques

Tempos em segundos; dano e Poise sao valores base por acerto, sujeitos as regras globais. Movimento usa o perfil referenciado quando presente; `livre` ignora o perfil. Janelas de hitbox sao normalizadas dentro de Active.

| Ataque | Tipo/contexto | Windup/Active/Recovery | Cooldown | Dano/Poise | Movimento (distancia; janela) | Flags e efeitos |
|---|---|---|---:|---|---|---|
| AirH1 | pesado/ar | 0.5/0.03/0.35 | 0 | 20/80 | 0.6; 0 -> 0.5 | active ate tocar o chao; launchDown, juggle |
| AirL1 | leve/ar | 0.02/0.15/0.05 | 0 | 2/2 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL2 | leve/ar | 0.02/0.15/0.05 | 0 | 2/2 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL3 | leve/ar | 0.02/0.15/0.05 | 0 | 2/2 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL4 | leve/ar | 0.02/0.15/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL5 | leve/ar | 0.02/0.15/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL6 | leve/ar | 0.02/0.15/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| AirL7 | leve/ar | 0.02/0.15/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| BurnExplosion | pesado/chao | 0/0.06/0 | 0 | 120/80 | 0.6; 0 -> 0.5 | launchUp, launchForwards |
| D1 | leve/dash | 0.06/0.15/0.06 | 0 | 5/50 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; launchForwards |
| Grapple | leve/chao | 0.03/0.4/0 | 0.65 | 3/20 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido |
| H1 | pesado/chao | 0.5/0.03/0.35 | 0 | 20/80 | 0.6; 0 -> 0.5 | launchForwards |
| L1 | leve/chao | 0.03/0.16/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L1h | leve/chao | 0.4/0.05/0 | 0 | 6/50 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; launchUp |
| L2 | leve/chao | 0.03/0.16/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L3 | leve/chao | 0.03/0.16/0.08 | 0 | 3/3 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L4 | leve/chao | 0.28/0.4/0.08 | 0 | 1/1 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L4h | leve/chao | 0.3/2/0.1 | 0 | 1/1 | livre | gera Heat quando aplicavel; braco estendido; juggle |
| L5 | leve/chao | 0.28/0.1/0.08 | 0 | 10/10 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L6 | leve/chao | 0.03/0.1/0.08 | 0 | 10/10 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L7 | leve/chao | 0.12/0.5/0.03 | 0 | 10/10 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; juggle |
| L8 | leve/chao | 0.7/0.25/0.6 | 0 | 40/120 | 0.6; 0 -> 0.5 | gera Heat quando aplicavel; braco estendido; launchUp, launchForwards |
| Slide | leve/chao | 0/1/0 | 0 | 0/30 | 0.6; 0 -> 0.5 | launchUp |

## Hitboxes

Coordenadas em (x, y, z), locais ao jogador. Cada repeticao adicional da trajetoria permite novo acerto; tracks do mesmo grupo compartilham controle de acertos por alvo e ciclo.

| Ataque | Grupo | Janela | Forma | Trajetoria | Repeticao |
|---|---:|---|---|---|---|
| AirH1 | 0 | 0 -> 1 | esfera r=2.2 | linear (0, 0.5, 1) -> (0, 0.5, 1) | repeticoes=0 |
| AirL1 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (0.36, 0.36, 0) -> (0, 0.36, 5) | repeticoes=0 |
| AirL1 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 5) -> (0.36, 0.36, 0) | repeticoes=0 |
| AirL2 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (-0.36, 0.36, 0) -> (0, 0.36, 5) | repeticoes=0 |
| AirL2 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 5) -> (-0.36, 0.36, 0) | repeticoes=0 |
| AirL3 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (0.36, 0.36, 0) -> (0, 0.36, 5) | repeticoes=0 |
| AirL3 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 5) -> (0.36, 0.36, 0) | repeticoes=0 |
| AirL4 | 0 | 0 -> 0.8 | esfera r=0.85 | linear (-0.76, -0.4, 0) -> (0.58, 1.11, 4) | repeticoes=0 |
| AirL4 | 1 | 0.8 -> 1 | esfera r=0.85 | linear (0.58, 1.11, 4) -> (-0.76, 0, 0) | repeticoes=0 |
| AirL5 | 0 | 0 -> 0.8 | esfera r=0.85 | linear (0.76, -0.4, 0) -> (-0.58, 1.11, 4) | repeticoes=0 |
| AirL5 | 1 | 0.8 -> 1 | esfera r=0.85 | linear (-0.58, 1.11, 4) -> (0.76, 0, 0) | repeticoes=0 |
| AirL6 | 0 | 0 -> 0.8 | esfera r=0.85 | linear (-0.76, -0.4, 0) -> (0.58, 1.11, 4) | repeticoes=0 |
| AirL6 | 1 | 0.8 -> 1 | esfera r=0.85 | linear (0.58, 1.11, 4) -> (-0.76, 0, 0) | repeticoes=0 |
| AirL7 | 0 | 0 -> 0.8 | esfera r=0.85 | linear (0.76, -0.4, 0) -> (-0.58, 1.11, 4) | repeticoes=0 |
| AirL7 | 1 | 0.8 -> 1 | esfera r=0.85 | linear (-0.58, 1.11, 4) -> (0.76, 0, 0) | repeticoes=0 |
| BurnExplosion | 0 | 0 -> 1 | esfera r=6 | orbita ang=0 -> 0, dist=0 -> 0, alt=0, raio=1 -> 9 | repeticoes=0 |
| D1 | 0 | 0 -> 1 | esfera r=2.2 | linear (0, 0.5, 1) -> (0, 0.5, 1) | repeticoes=0 |
| Grapple | 0 | 0 -> 0.5 | esfera r=1 | linear (0.36, 0.36, 0) -> (0, 0.36, 15) | repeticoes=0 |
| H1 | 0 | 0 -> 1 | esfera r=2.2 | linear (0, 0.5, 1) -> (0, 0.5, 1) | repeticoes=0 |
| L1 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (0.36, 0.36, 0) -> (0, 0.36, 8) | repeticoes=0 |
| L1 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 9) -> (0.36, 0.36, 0) | repeticoes=0 |
| L1h | 0 | 0 -> 1 | esfera r=2.2 | linear (0, 0.5, 1) -> (0, 0.5, 1) | repeticoes=0 |
| L2 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (-0.36, 0.36, 0) -> (0, 0.36, 8) | repeticoes=0 |
| L2 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 9) -> (-0.36, 0.36, 0) | repeticoes=0 |
| L3 | 0 | 0 -> 0.5 | esfera r=0.85 | linear (0.36, 0.36, 0) -> (0, 0.36, 8) | repeticoes=0 |
| L3 | 1 | 0.5 -> 1 | esfera r=0.85 | linear (0, 0.36, 9) -> (0.36, 0.36, 0) | repeticoes=0 |
| L4 | 0 | 0 -> 1 | esfera r=0.85 | linear (-0.36, 0.36, 0) -> (0, 0.36, 8) | repeticoes=4 |
| L4h | 0 | 0 -> 1 | esfera r=0.85 | linear (0.36, 0.36, 0) -> (0, 0.36, 8) | repeticoes=24, alterna lado |
| L5 | 0 | 0 -> 0.5 | esfera r=0.85 | orbita ang=80 -> -15, dist=0 -> 9.8, alt=0.36, raio=0.85 -> 0.85 | repeticoes=0 |
| L5 | 0 | 0.5 -> 1 | esfera r=0.85 | orbita ang=-15 -> -80, dist=9.8 -> 0, alt=0.36, raio=0.85 -> 0.85 | repeticoes=0 |
| L6 | 0 | 0 -> 0.5 | esfera r=0.85 | orbita ang=-80 -> 15, dist=0 -> 9.8, alt=0.36, raio=0.85 -> 0.85 | repeticoes=0 |
| L6 | 0 | 0.5 -> 1 | esfera r=0.85 | orbita ang=15 -> 80, dist=9.8 -> 0, alt=0.36, raio=0.85 -> 0.85 | repeticoes=0 |
| L7 | 0 | 0 -> 0.2 | esfera r=1 | linear (0.36, 0.36, 0) -> (0, 0.36, 10) | repeticoes=0 |
| L7 | 1 | 0.7 -> 0.9 | esfera r=1 | linear (0, 0.36, 10) -> (0.36, 0.36, 0) | repeticoes=0 |
| L8 | 0 | 0 -> 0.5 | esfera r=0.85 | orbita ang=191.9 -> -26.4, dist=0 -> 13.9, alt=0.36, raio=2 -> 2 | repeticoes=0 |
| L8 | 0 | 0.5 -> 1 | esfera r=0.85 | orbita ang=-26.4 -> -112.7, dist=13.9 -> 0, alt=0.36, raio=2 -> 2 | repeticoes=0 |
| Slide | 0 | 0 -> 1 | esfera r=1.24 | linear (0, -0.24, 0.51) -> (0, -0.24, 0.51) | repeticoes=0 |

## Limites deste resumo

Curvas, rotacoes, parametros inativos e todos os campos serializados nao reproduzidos aqui devem ser consultados nos assets de origem. A referencia ao perfil de movimento pode ser verificada em cada asset de ataque. Um node sem asset nao executa o ataque correspondente. Entradas registradas nao garantem que uma acao esteja habilitada.
