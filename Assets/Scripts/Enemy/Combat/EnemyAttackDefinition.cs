using System;
using System.Collections.Generic;
using UnityEngine.Serialization;
using UnityEngine;

public enum EnemyAttackKind { Light, Heavy, Special }
public enum EnemyAttackContext { Ground, Air, Any }
public enum EnemyHitboxShape { Sphere, Capsule, Box }
public enum EnemyHitboxAnchorMode { Procedural, FollowAnchors }
public enum EnemyHitboxTrajectoryMode { Linear, Orbit }
public enum EnemyHitboxAxis { X, Y, Z }

[Serializable]
public sealed class EnemyAttackMovementDefinition
{
    [Tooltip("Antes da corrida, espera Windup Duration; corre ate Preferred Range e espera Windup Duration novamente antes de iniciar Active.")]
    public bool approachTargetUntilPreferredRange;
    [Tooltip("Velocidade horizontal durante a aproximacao. Zero usa a Fast Speed configurada no movimento deste inimigo.")]
    [Min(0f)] public float approachSpeed;
    [Tooltip("Tempo maximo para alcancar a Preferred Range. Ao expirar, o ataque e cancelado e o inimigo libera seu turno.")]
    [Min(.1f)] public float approachTimeout = 6f;
    [Tooltip("Distancia total percorrida para frente durante Windup e Active.")]
    public float forwardDistance;
    [Tooltip("Distancia lateral total durante Windup e Active. Valores positivos movem para a direita.")]
    public float lateralDistance;
    [Tooltip("Ponto normalizado de Windup + Active em que o movimento comeca.")]
    [Range(0f, 1f)] public float startNormalized;
    [Tooltip("Ponto normalizado de Windup + Active em que o movimento termina.")]
    [Range(0f, 1f)] public float endNormalized = 1f;
    [Tooltip("Curva que distribui o deslocamento dentro da janela configurada.")]
    public AnimationCurve movementCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Mantem o inimigo mirando o jogador durante Windup.")]
    public bool faceTargetDuringWindup = true;
    [Tooltip("Permite corrigir a direcao do ataque durante Active.")]
    public bool faceTargetDuringActive;
    [Tooltip("Quando o ataque confirma um acerto, interrompe o deslocamento ao chegar a uma distancia definida depois do alvo. Se errar, o movimento completo continua.")]
    public bool stopAtDistancePastTargetOnHit;
    [Tooltip("Distancia horizontal que o inimigo deve ultrapassar o alvo antes de parar, somente se este ataque acertar.")]
    [Min(0f)] public float distancePastTargetOnHit = 1f;
}

[Serializable]
public sealed class EnemyAttackRequirements
{
    [Tooltip("Menor distancia horizontal permitida para selecionar o ataque.")]
    [Min(0f)] public float minimumRange;
    [Tooltip("Maior distancia horizontal permitida para selecionar o ataque.")]
    [Min(0f)] public float maximumRange = 1.8f;
    [Tooltip("Estado de solo exigido do proprio inimigo.")]
    public EnemyAttackContext selfContext = EnemyAttackContext.Any;
    [Tooltip("Estado de solo exigido do jogador alvo.")]
    public EnemyAttackContext targetContext = EnemyAttackContext.Any;
    [Tooltip("Maior angulo, em graus, entre a frente do inimigo e o jogador.")]
    [Range(0f, 180f)] public float maximumTargetAngle = 180f;
    [Tooltip("Exige uma linha livre entre o centro do inimigo e o centro do jogador.")]
    public bool requiresLineOfSight;
    [Tooltip("Camadas que podem bloquear a linha de visao deste ataque.")]
    public LayerMask lineOfSightBlockingLayers = ~0;
    [Tooltip("Agressividade efetiva minima necessaria para selecionar o ataque.")]
    [Range(0f, 100f)] public float minimumAggressionPercent;
    [Tooltip("Agressividade efetiva maxima permitida para selecionar o ataque.")]
    [Range(0f, 100f)] public float maximumAggressionPercent = 100f;
    [Tooltip("Distancia ideal usada para favorecer este ataque entre outras opcoes validas.")]
    [Min(0f)] public float preferredRange = 1f;
}

[Serializable]
public sealed class EnemyHitboxTrackDefinition
{
    [Tooltip("Forma geometrica usada para detectar o jogador.")]
    public EnemyHitboxShape shape = EnemyHitboxShape.Sphere;
    [Tooltip("Procedural interpola valores locais. Follow Anchors acompanha sockets do modelo.")]
    public EnemyHitboxAnchorMode anchorMode = EnemyHitboxAnchorMode.Procedural;
    [Tooltip("Linear interpola Start e End. Orbit circula ao redor do centro real do inimigo.")]
    public EnemyHitboxTrajectoryMode trajectoryMode = EnemyHitboxTrajectoryMode.Linear;
    [Tooltip("ID do anchor principal quando Anchor Mode e Follow Anchors.")]
    public string primaryAnchorId;
    [Tooltip("ID do segundo anchor usado por Capsules em Follow Anchors.")]
    public string secondaryAnchorId;
    [Tooltip("Posicao local inicial relativa ao centro real do CharacterController.")]
    public Vector3 startLocalPosition;
    [Tooltip("Posicao local final relativa ao centro real do CharacterController.")]
    public Vector3 endLocalPosition;
    [Tooltip("Rotacao local inicial do volume.")]
    public Vector3 startLocalEuler;
    [Tooltip("Rotacao local final do volume.")]
    public Vector3 endLocalEuler;

    [Header("Procedural Orbit")]
    [Tooltip("Angulo inicial da orbita em graus; zero aponta para frente.")]
    public float orbitStartAngleDegrees;
    [Tooltip("Angulo final da orbita; valores acima de 360 fazem multiplas voltas.")]
    public float orbitEndAngleDegrees = 360f;
    [Tooltip("Distancia horizontal inicial da orbita.")]
    [Min(0f)] public float orbitStartDistance = 1f;
    [Tooltip("Distancia horizontal final da orbita.")]
    [Min(0f)] public float orbitEndDistance = 1f;
    [Tooltip("Altura local da orbita em relacao ao centro do inimigo.")]
    public float orbitHeight;
    [Tooltip("Curva de progressao angular da orbita.")]
    public AnimationCurve orbitAngleCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Curva de progressao da distancia orbital.")]
    public AnimationCurve orbitDistanceCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Raio inicial da hitbox orbital.")]
    [Min(.01f)] public float orbitStartRadius = .5f;
    [Tooltip("Raio final da hitbox orbital.")]
    [Min(.01f)] public float orbitEndRadius = .5f;
    [Tooltip("Curva de progressao do raio orbital.")]
    public AnimationCurve orbitRadiusCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Raio de Sphere e Capsule.")]
    [Min(.01f)] public float radius = .5f;
    [Tooltip("Comprimento total da Capsule, incluindo extremidades.")]
    [Min(.02f)] public float capsuleHeight = 1f;
    [Tooltip("Eixo longitudinal da Capsule procedural.")]
    public EnemyHitboxAxis capsuleAxis = EnemyHitboxAxis.Z;
    [Tooltip("Tamanho total da Box nos eixos locais.")]
    public Vector3 boxSize = Vector3.one;
    [Tooltip("Inicio desta Track dentro do Strike, de zero a um.")]
    [Range(0f, 1f)] public float activeStartNormalized;
    [Tooltip("Fim desta Track dentro do Strike, de zero a um.")]
    [Range(0f, 1f)] public float activeEndNormalized = 1f;
    [Tooltip("Tracks no mesmo Hit Group compartilham acertos e intervalo de repeticao contra o jogador.")]
    [Min(0)] public int hitGroup;
    [Tooltip("Permite acertar novamente durante o mesmo Strike.")]
    public bool allowRepeatHits;
    [Tooltip("Intervalo minimo entre acertos repetidos.")]
    [Min(.01f)] public float repeatHitInterval = .1f;
}

[Serializable]
internal sealed class LegacyEnemyAttackStrikeDefinition
{
    [Tooltip("Reacao solicitada caso este Strike quebre o Poise do jogador. Launch Backwards lanca o alvo na direcao do atacante.")]
    public CombatReactionType reaction = CombatReactionType.DefaultStagger;
    [Tooltip("Cria uma hitbox entre o centro do personagem e cada track ativa deste golpe, preenchendo o espaco ate o impacto.")]
    public bool usesExtendedArmHitbox = false;
    [Tooltip("Volumes que formam este Strike.")]
    public List<EnemyHitboxTrackDefinition> hitboxes = new();
}

[Serializable]
public sealed class EnemyGrabSettings
{
    [Tooltip("Faz o ataque prender o jogador quando a hitbox acerta.")]
    public bool enabled;
    [Tooltip("Tempo maximo do grab, em segundos. Ao terminar sem escape, aplica o dano final.")]
    [Min(.1f)] public float duration = 4f;
    [Tooltip("Tempo de espera, em segundos, antes de iniciar o dano periodico.")]
    [Min(0f)] public float damageDelay = 1f;
    [Tooltip("Dano aplicado por segundo depois da espera inicial.")]
    [Min(0)] public int damagePerSecond = 2;
    [Tooltip("Dano adicional aplicado quando o jogador nao escapa antes do fim.")]
    [Min(0)] public int failureDamage = 8;
    [Tooltip("Valor que o jogador precisa atingir para escapar do grab.")]
    [Min(.01f)] public float escapeTarget = 20f;
    [Tooltip("Pontos adicionados por cada novo acionamento de uma direcao de movimento.")]
    [Min(0f)] public float progressPerPress = 2f;
    [Tooltip("Pontos removidos por segundo continuamente enquanto o grab esta ativo.")]
    [Min(0f)] public float progressDecayPerSecond = 1f;
    [Tooltip("Intensidade minima do analogico para contar um novo acionamento de direcao.")]
    [Range(.01f, 1f)] public float stickThreshold = .5f;
}

[CreateAssetMenu(fileName = "EnemyAttack", menuName = "Projeto PSX/Enemy/Attack Definition")]
public sealed class EnemyAttackDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Identificador estavel usado pelo moveset, debug e apresentacao.")]
    public string attackId = "Attack";
    [Tooltip("Categoria semantica do ataque.")]
    public EnemyAttackKind kind;
    [Tooltip("Contexto em que o proprio inimigo pode iniciar o ataque.")]
    public EnemyAttackContext context = EnemyAttackContext.Ground;
    [Tooltip("Estado opcional enviado ao Animator sem controlar a simulacao do ataque.")]
    public string animationStateId;
    [Tooltip("Marcadores livres usados por inimigos especificos, como Charge, Sweep ou AirSpin.")]
    public List<string> tags = new();
    [Tooltip("Chave compartilhada por ataques exclusivos. Inimigos com a mesma chave aguardam a fila global e apenas um pode manter o ataque reservado por vez. Deixe vazio para ataques sem fila.")]
    public string specialQueueId;

    [Header("Timing")]
    [Tooltip("Tempo de preparacao antes das hitboxes ficarem ativas.")]
    [Min(0f)] public float windupDuration = .6f;
    [Tooltip("Duracao da fase ativa que executa as hitboxes.")]
    [Min(.001f)] public float activeDuration = .1f;
    [Tooltip("Tempo de recuperacao depois do Active.")]
    [Min(0f)] public float recoveryDuration = .7f;

    [Header("Power")]
    [Tooltip("Dano base em unidades, convertido pelo valor global de dano inimigo antes das demais regras de combate.")]
    [InspectorName("Dano base (unidades)")]
    [Min(0)] public int baseDamage = 10;
    [Tooltip("Multiplica o dano de Poise baseado no dano base do ataque. 1 usa o mesmo valor; valores menores ou maiores reduzem ou aumentam o Poise causado.")]
    [Min(0f)] public float poiseMultiplier = 1f;
    [Tooltip("Quando este ataque quebra o Poise do jogador, aplica HeavyStagger, que o torna imune a novos danos e permite sair mais cedo com dash ou pulo.")]
    public bool causesHeavyStagger;

    [Header("Grab")]
    [Tooltip("Configuracoes opcionais de retencao e escape ao acertar o jogador.")]
    public EnemyGrabSettings grab = new();

    [Tooltip("Movimento de gameplay executado independentemente da animacao.")]
    public EnemyAttackMovementDefinition movement = new();

    [Header("Requirements")]
    [Tooltip("Condicoes necessarias para este ataque ser selecionado.")]
    public EnemyAttackRequirements requirements = new();

    [Tooltip("Reacao solicitada caso este ataque quebre o Poise do jogador.")]
    public CombatReactionType reaction = CombatReactionType.DefaultStagger;
    [Tooltip("Cria uma Capsule entre o centro do inimigo e cada hitbox ativa deste ataque.")]
    public bool usesExtendedArmHitbox;
    [Tooltip("Volumes que formam o ataque durante a fase Active.")]
    public List<EnemyHitboxTrackDefinition> hitboxes = new();

    [FormerlySerializedAs("strikes"), SerializeField, HideInInspector]
    private List<LegacyEnemyAttackStrikeDefinition> legacyStrikes;
    [SerializeField, HideInInspector] private int extendedArmMigrationVersion;
    [SerializeField, HideInInspector] private int attackDataVersion;

    private void OnEnable()
    {
        if (attackDataVersion != 0 || legacyStrikes == null ||
            legacyStrikes.Count == 0 || legacyStrikes[0] == null) return;
        var legacy = legacyStrikes[0];
        reaction = legacy.reaction;
        usesExtendedArmHitbox = extendedArmMigrationVersion == 0
            ? usesExtendedArmHitbox || legacy.usesExtendedArmHitbox
            : legacy.usesExtendedArmHitbox;
        hitboxes = legacy.hitboxes;
        attackDataVersion = 1;
    }

    public bool HasTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag) || tags == null)
            return false;
        // Laco manual: evita a closure/delegate alocada por List.Exists em
        // consultas por frame.
        for (int index = 0; index < tags.Count; index++)
            if (string.Equals(tags[index], tag,
                StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
