using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Esquiva reativa opcional. Um acerto do jogador pode iniciar uma retirada
/// com continuacoes configuraveis.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyDodge : MonoBehaviour
{
    [Header("Decision")]
    [Tooltip("Chance de esquivar ao ser alcancado por um ataque do jogador, caso a esquiva esteja disponivel.")]
    [Range(0f, 100f)] [SerializeField] private float dodgeChanceOnHit = 25f;
    [Tooltip("Agressividade efetiva maxima para considerar uma esquiva. Com 5, o inimigo so pode desviar em 5 por cento ou menos. Inclui o modificador do EnemyDirector.")]
    [FormerlySerializedAs("minimumAggressionPercentToDodge")]
    [Range(0f, 100f)] [SerializeField] private float maximumAggressionPercentToDodge = 100f;
    [Tooltip("Chance percentual de tentar outra esquiva depois de cada salto concluido, ate atingir o maximo de continuacoes.")]
    [Range(0f, 100f)] [SerializeField] private float continuationChance = 65f;
    [Tooltip("Tempo parado entre um salto concluido e a proxima continuacao. Durante esse intervalo, o inimigo continua no estado de esquiva.")]
    [Min(0f)] [SerializeField] private float continuationInterval = .15f;
    [Tooltip("Quantidade maxima de saltos adicionais depois da esquiva inicial. Zero significa que nao ha continuacoes.")]
    [Min(0)] [SerializeField] private int maximumContinuations = 2;
    [Tooltip("Tempo apos a ultima esquiva antes de poder iniciar outra sequencia.")]
    [Min(0f)] [SerializeField] private float dodgeCooldown = 1.5f;
    [Tooltip("Pontos percentuais somados a chance do proximo taunt elegivel apos cada salto de esquiva. Use 0 para desativar; o bonus acumula ate uma decisao de taunt.")]
    [Min(0f)] [SerializeField] private float tauntChanceBoostAfterDodge;
    [Tooltip("Mudanca em pontos percentuais na agressividade a cada salto concluido. Valor positivo aumenta, negativo reduz e 0 mantem a agressividade.")]
    [SerializeField] private float aggressionChangePerDodge;

    [Tooltip("Impede iniciar esquivas durante a recuperacao dos ataques ou enquanto estiver em stagger.")]
    [SerializeField] private bool blockDuringRecoveryAndStagger;
    [Tooltip("Aplica a penalidade global de chance de esquiva enquanto estiver no ar.")]
    [SerializeField] private bool applyAirborneChanceMultiplier = true;

    [Header("Extensoes")]
    [Tooltip("Modulo opcional que controla o movimento da esquiva. Vazio usa o salto para tras padrao.")]
    [SerializeField] private EnemyDodgeMovement movementOverride;
    [Tooltip("Chance de solicitar o ataque escolhido apos terminar a esquiva. Zero desativa a tentativa.")]
    [Range(0f, 100f)] [SerializeField] private float followupAttackChance;
    [Tooltip("Ataque a solicitar apos a esquiva. Deve ser uma abertura valida do moveset e obter autorizacao normal do Director.")]
    [SerializeField] private EnemyAttackDefinition followupAttack;

    [Header("Retreat")]
    [Tooltip("Distancia fixa adicionada a cada salto para tras.")]
    [Min(0f)] [SerializeField] private float baseHopDistance = .4f;
    [Tooltip("Multiplica o alcance horizontal real da hitbox do ataque do jogador, incluindo sua distancia ao centro do player, para definir a distancia de cada salto.")]
    [FormerlySerializedAs("attackRadiusDistanceMultiplier")]
    [Min(0f)] [SerializeField] private float attackReachDistanceMultiplier = 1.5f;
    [Tooltip("Distancia maxima de cada salto, incluindo desvio lateral, em metros. Zero remove o limite.")]
    [Min(0f)] [SerializeField] private float maximumHopDistance;
    [Tooltip("Deslocamento lateral minimo, em metros, aplicado aleatoriamente a cada salto de esquiva. Valores negativos vao para a esquerda e positivos para a direita do inimigo.")]
    [SerializeField] private float minimumLateralDodgeOffset = -.25f;
    [Tooltip("Deslocamento lateral maximo, em metros, aplicado aleatoriamente a cada salto de esquiva. Valores negativos vao para a esquerda e positivos para a direita do inimigo.")]
    [SerializeField] private float maximumLateralDodgeOffset = .25f;
    [Tooltip("Duracao de cada salto para tras. Distancia dividida por duracao determina a velocidade.")]
    [Min(.01f)] [SerializeField] private float hopDuration = .27f;
    [Tooltip("Velocidade vertical inicial do salto, aplicada apenas quando o inimigo esta apoiado no chao.")]
    [Min(0f)] [SerializeField] private float hopVerticalSpeed = 2f;
    [Tooltip("Tempo extra sem receber ataques do jogador depois do ultimo salto.")]
    [Min(0f)] [SerializeField] private float protectionAfterDodge = .18f;

    private EnemyBase owner;
    private EnemyDecisions brain;
    private EnemyMovement movement;
    private EnemyAttackController attacks;
    private float cooldownRemaining;
    private float protectionRemaining;
    private IEnemyDodgeMovement activeMovement;
    private DefaultDodgeMovement defaultMovement;
    private sealed class DodgeDecision { public bool accepted; }
    private readonly ConditionalWeakTable<PlayerAttackRuntime, DodgeDecision> attackDecisions = new();

    internal bool IsDodging => owner != null &&
        owner.CurrentState == EnemyBase.State.Dodging;
    internal bool IsAvoidingPlayerAttacks => isActiveAndEnabled &&
        (IsDodging || protectionRemaining > 0f);

    private void OnDisable() => CancelDodge();

    internal void Initialize(EnemyBase enemy, EnemyDecisions enemyDecisions,
        EnemyMovement enemyMovement, EnemyAttackController attackController)
    {
        owner = enemy;
        brain = enemyDecisions;
        movement = enemyMovement;
        attacks = attackController;
    }

    internal void TickTimers()
    {
        cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
        if (!IsDodging)
        {
            if (activeMovement != null)
            {
                activeMovement.End(true);
                activeMovement = null;
                cooldownRemaining = dodgeCooldown;
            }
            protectionRemaining = Mathf.Max(0f,
                protectionRemaining - Time.deltaTime);
        }
    }

    internal bool TryAvoidPlayerAttack(float attackReach, int incomingDamage,
        PlayerAttackRuntime attackRuntime = null)
    {
        if (!isActiveAndEnabled || owner == null ||
            !owner.CanPracticeDummyDodge)
            return RejectAttack(attackRuntime);
        if (blockDuringRecoveryAndStagger &&
            (owner.CurrentState == EnemyBase.State.Recovery ||
             owner.CurrentState == EnemyBase.State.Staggered))
            return RejectAttack(attackRuntime);
        // Agua funda: sem esquiva (configuravel no WaterProfile).
        if (owner.Water != null && !owner.Water.AllowsDash)
            return RejectAttack(attackRuntime);
        if (owner.CurrentState == EnemyBase.State.Taunting)
            return RejectAttack(attackRuntime);
        if (IsAvoidingPlayerAttacks)
        {
            if (attackRuntime != null && !attackDecisions.TryGetValue(attackRuntime, out _))
                attackDecisions.Add(attackRuntime, new DodgeDecision { accepted = true });
            return true;
        }
        if (attackRuntime != null && attackDecisions.TryGetValue(attackRuntime, out DodgeDecision prior))
            return prior.accepted;
        // Durante o puxao do grapple o movimento e controlado externamente.
        if (owner.IsGrapplePulled)
            return RejectAttack(attackRuntime);
        if (owner == null || owner.IsDead || brain == null ||
            movement == null || movement.IsLaunchedForwards ||
            !CanInterruptCurrentState() ||
            brain.Target == null || cooldownRemaining > 0f ||
            brain.EffectiveAggressionPercent > maximumAggressionPercentToDodge ||
            !EnemyDirector.CanDodgeIncomingDamage(
                incomingDamage, owner.MaxHealth))
        {
            return RejectAttack(attackRuntime);
        }


        bool isAirborne = movement.IsLaunched || movement.IsLaunchedForwards;
        float effectiveChance = dodgeChanceOnHit *
            (applyAirborneChanceMultiplier ? EnemyDirector.GetDodgeChanceMultiplier(isAirborne) : 1f);
        bool accepted = Random.value * 100f < effectiveChance;
        EnemyDodgeMovement customMovement = movementOverride != null && movementOverride.isActiveAndEnabled
            ? movementOverride : null;
        if (accepted && customMovement != null &&
            !customMovement.CanBegin(owner, movement, brain.Target, attackReach))
            accepted = false;
        if (attackRuntime != null)
            attackDecisions.Add(attackRuntime, new DodgeDecision { accepted = accepted });
        if (!accepted)
            return false;

        if (owner.CurrentState == EnemyBase.State.Guarding)
            owner.CancelGuardForDodge();
        if (owner.CurrentState == EnemyBase.State.Staggered)
            owner.EndStaggerForDodge();
        attacks?.CancelAttack();
        brain.CancelReposition();
        movement.PrepareForDodge();
        owner.CurrentState = EnemyBase.State.Dodging;
        defaultMovement ??= new DefaultDodgeMovement(this);
        activeMovement = customMovement != null ? customMovement : defaultMovement;
        activeMovement.Begin(owner, movement, brain.Target, attackReach);
        return true;
    }

    private bool RejectAttack(PlayerAttackRuntime attackRuntime)
    {
        if (attackRuntime != null && !attackDecisions.TryGetValue(attackRuntime, out _))
            attackDecisions.Add(attackRuntime, new DodgeDecision { accepted = false });
        return false;
    }

    private bool CanInterruptCurrentState()
    {
        // A esquiva reage ao golpe que iria acertar. Por isso ela precisa
        // interromper tanto a locomocao quanto qualquer fase de um ataque,
        // Guarda ou Stagger.
        return owner.CurrentState == EnemyBase.State.Combat ||
            owner.CurrentState == EnemyBase.State.Windup ||
            owner.CurrentState == EnemyBase.State.Active ||
            owner.CurrentState == EnemyBase.State.Recovery ||
            owner.CurrentState == EnemyBase.State.Guarding ||
            owner.CurrentState == EnemyBase.State.Staggered ||
            owner.CurrentState == EnemyBase.State.TacticalIdle;
    }

    internal Vector3 TickDodge()
    {
        if (!IsDodging || activeMovement == null)
            return Vector3.zero;
        Vector3 velocity = activeMovement.Tick(out bool finished);
        if (finished)
            FinishDodge();
        if (owner != null && owner.Water != null)
            velocity *= owner.Water.DashDistanceMultiplier;
        return velocity;
    }

    internal void CancelDodge()
    {
        protectionRemaining = 0f;
        if (activeMovement != null)
        {
            activeMovement.End(true);
            activeMovement = null;
        }
        if (!IsDodging)
            return;
        cooldownRemaining = dodgeCooldown;
        owner.CurrentState = EnemyBase.State.Combat;
    }

    private void FinishDodge()
    {
        activeMovement?.End(false);
        activeMovement = null;
        protectionRemaining = protectionAfterDodge;
        cooldownRemaining = dodgeCooldown;
        owner.CurrentState = EnemyBase.State.Combat;
        brain.ScheduleNextDecision();
        if (followupAttack != null && followupAttackChance > 0f &&
            Random.value * 100f < followupAttackChance)
            attacks?.TryBeginOpening(followupAttack);
    }

    private sealed class DefaultDodgeMovement : IEnemyDodgeMovement
    {
        private readonly EnemyDodge settings;
        private EnemyBase enemy;
        private EnemyMovement locomotion;
        private Transform target;
        private float hopDistance;
        private float hopTimeRemaining;
        private float continuationTimeRemaining;
        private float currentHopTravelDistance;
        private Vector3 currentHopDirection;
        private int continuationsStarted;

        public DefaultDodgeMovement(EnemyDodge settings) => this.settings = settings;

        public void Begin(EnemyBase enemy, EnemyMovement movement, Transform target, float attackReach)
        {
            this.enemy = enemy;
            locomotion = movement;
            this.target = target;
            hopDistance = settings.baseHopDistance + Mathf.Max(0f, attackReach) * settings.attackReachDistanceMultiplier;
            continuationsStarted = 0;
            continuationTimeRemaining = 0f;
            StartHop();
        }

        public Vector3 Tick(out bool finished)
        {
            finished = false;
            if (continuationTimeRemaining > 0f)
            {
                continuationTimeRemaining -= Time.deltaTime;
                if (continuationTimeRemaining <= 0f) StartHop();
                else { FacePlayer(); return Vector3.zero; }
            }
            FacePlayer();
            Vector3 velocity = currentHopDirection *
                (currentHopTravelDistance / Mathf.Max(.01f, settings.hopDuration));
            if (settings.maximumHopDistance > 0f && Time.deltaTime > 0f)
                velocity *= Mathf.Clamp01(hopTimeRemaining / Time.deltaTime);
            hopTimeRemaining -= Time.deltaTime;
            if (hopTimeRemaining <= 0f)
            {
                enemy.OnDodgeHopCompleted(settings.tauntChanceBoostAfterDodge, settings.aggressionChangePerDodge);
                if (continuationsStarted < settings.maximumContinuations &&
                    Random.value * 100f < settings.continuationChance)
                {
                    continuationsStarted++;
                    continuationTimeRemaining = settings.continuationInterval;
                    if (continuationTimeRemaining <= 0f) StartHop();
                }
                else finished = true;
            }
            return velocity;
        }

        public void End(bool interrupted)
        {
            hopTimeRemaining = 0f;
            continuationTimeRemaining = 0f;
        }

        private Vector3 TowardPlayer()
        {
            Vector3 direction = target != null ? target.position - enemy.transform.position : enemy.transform.forward;
            direction.y = 0f;
            if (direction.sqrMagnitude <= .0001f) direction = enemy.transform.forward;
            return direction.normalized;
        }

        private void FacePlayer() => locomotion.FaceDirection(TowardPlayer());

        private void StartHop()
        {
            continuationTimeRemaining = 0f;
            hopTimeRemaining = Mathf.Max(.01f, settings.hopDuration);
            Vector3 towardPlayer = TowardPlayer();
            float lateralOffset = Random.Range(
                Mathf.Min(settings.minimumLateralDodgeOffset, settings.maximumLateralDodgeOffset),
                Mathf.Max(settings.minimumLateralDodgeOffset, settings.maximumLateralDodgeOffset));
            Vector3 offset = -towardPlayer * hopDistance + Vector3.Cross(Vector3.up, towardPlayer) * lateralOffset;
            if (settings.maximumHopDistance > 0f)
                offset = Vector3.ClampMagnitude(offset, settings.maximumHopDistance);
            currentHopTravelDistance = offset.magnitude;
            currentHopDirection = currentHopTravelDistance > .0001f ? offset / currentHopTravelDistance : -towardPlayer;
            if (locomotion.IsGrounded) locomotion.SetVerticalVelocity(settings.hopVerticalSpeed);
        }
    }
}
