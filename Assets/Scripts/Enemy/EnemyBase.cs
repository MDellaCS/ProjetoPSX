using System;
using System.Collections.Generic;
using UnityEngine;

public interface IFlyingEnemyCollision
{
    bool IgnoresPlayerCollision { get; }
}

/// <summary>
/// Identidade e ciclo de vida do inimigo. Os sistemas de jogo ficam nos
/// componentes do mesmo GameObject; inimigos especificos sobrescrevem ganchos.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(EnemyDecisions))]
[RequireComponent(typeof(EnemyAggression))]
[RequireComponent(typeof(EnemyAttackController))]
[RequireComponent(typeof(EnemyMovement))]
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(EnemyDebug))]
[RequireComponent(typeof(EnemyReactionController))]
[RequireComponent(typeof(EnemyBodyPartDeathParticles))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public class EnemyBase : MonoBehaviour
{
    public enum State
    {
        Idle,
        Combat,
        Windup,
        Active,
        Recovery,
        Guarding,
        Dodging,
        Taunting,
        Staggered,
        TacticalIdle,
        SpecialAttackQueue
    }

    private static readonly HashSet<EnemyBase> activeEnemies = new();
    public static event Action<EnemyBase> EnemyDied;
    public event Action<EnemyBase, int, int> HealthChanged;
    public event Action<EnemyBase> Died;

    private EnemyDecisions brain;
    private EnemyAttackController attacks;
    private EnemyMovement movement;
    private EnemyHealth health;
    private EnemyDebug debugView;
    private EnemyGuard guard;
    private EnemyDodge dodge;
    private EnemyGrabController enemyGrab;
    private EnemyTaunt taunt;
    private EnemyReactionController reactions;
    private PracticeDummy practiceDummy;
    private CharacterController characterController;
    private bool initialized;
    private bool isSpawning;
    private bool isTemporarilyUntargetable;
    private bool isGrapplePulled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeEnemies.Clear();
        EnemyDied = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RebuildActiveEnemies()
    {
        foreach (EnemyBase enemy in UnityEngine.Object.FindObjectsByType<EnemyBase>(
            FindObjectsInactive.Exclude))
            activeEnemies.Add(enemy);

        foreach (EnemyEncounter encounter in
            UnityEngine.Object.FindObjectsByType<EnemyEncounter>(FindObjectsInactive.Exclude))
            encounter.RefreshEnemyDeathSubscription();
    }

    private State currentState = State.Idle;
    public State CurrentState
    {
        get => currentState;
        internal set
        {
            if (currentState == value)
                return;

            currentState = value;
            if (health != null)
                health.SetStateVisual(currentState);
        }
    }
    public bool IsDead => health != null && health.IsDead;
    public bool IsInAttackSequence => CurrentState == State.Windup ||
        CurrentState == State.Active || CurrentState == State.Recovery;
    public bool IsLaunched => movement != null && movement.IsLaunched;
    public bool IsLaunchedForwards => movement != null && movement.IsLaunchedForwards;
    public bool CanBeCombatTarget => isActiveAndEnabled && !IsDead &&
        !isTemporarilyUntargetable &&
        brain != null && !brain.IsWaitingForEncounter;
    public bool IsSpawning => isSpawning;
    public bool IsGrapplePulled => isGrapplePulled;

    [Tooltip("Exibe a barra de chefe e participa da vitÃ³ria do encontro quando derrotado.")]
    [SerializeField] private bool isBoss;
    [Tooltip("Nome mostrado na barra do chefe. Vazio usa o nome da entidade.")]
    [SerializeField] private string bossName;
    public bool IsBoss => isBoss;
    internal string BossName => string.IsNullOrWhiteSpace(bossName)
        ? name.Replace("(Clone)", "").Trim() : bossName.Trim();
    internal EnemyEncounter BossEncounter { get; private set; }
    internal bool HasLivingPlayerTarget => brain != null && brain.HasLivingPlayerTarget;
    internal bool WaitingForEncounter => brain == null || brain.IsWaitingForEncounter;
    internal bool IsInBossCombat => HasLivingPlayerTarget && !WaitingForEncounter &&
        (brain.HoldBossTarget || CurrentState != State.Idle);
    internal void HoldBossTarget(bool hold) => brain.HoldBossTarget = hold;

    [Header("Agua")]
    [Tooltip("Marque em chefes (ou qualquer inimigo) para ignorar a agua por completo: sem lentidao, flutuacao nem bloqueio de ataques.")]
    [SerializeField] private bool ignoreWater;
    private WaterSensor water;

    public bool IgnoresWater => ignoreWater;
    internal WaterSensor Water => water;
    /// <summary>Falso para inimigos que nao nadam (voadores): a agua so atua como piso do voo.</summary>
    internal virtual bool FloatsInWater => true;
    public int CurrentHealth => health != null ? health.CurrentHealth : 0;
    public int MaxHealth => health != null ? health.MaxHealth : 0;
    public float ImpactWeight => movement != null
        ? movement.ImpactWeight : 1f;
    public Vector3 LaunchForwardsVelocity => movement != null
        ? movement.LaunchForwardsVelocity : Vector3.zero;
    public float CurrentAggressionPercent => brain != null ? brain.CurrentAggressionPercent : 0f;
    internal float DirectorSelectionAggressionPercent => brain != null
        ? brain.DirectorSelectionAggressionPercent : 0f;
    public float DirectorWeight => health != null ? health.DirectorWeight : 100f;
    public Transform Target => brain != null ? brain.Target : null;
    internal bool IsPlayerLockTarget
    {
        get
        {
            PlayerLockOn lockOn = brain != null && brain.TargetMovement != null
                ? brain.TargetMovement.LockOn : null;
            return lockOn != null && lockOn.isActiveAndEnabled && lockOn.Target == this;
        }
    }
    public bool IsGuarding => guard != null && guard.IsGuarding;
    /// <summary>
    /// Centro de combate do inimigo. Hitboxes e ataques sem um ponto visual
    /// explicito devem partir daqui, nao dos pes do Transform raiz.
    /// </summary>
    public Vector3 AttackOrigin
    {
        get
        {
            if (characterController == null)
                characterController = GetComponent<CharacterController>();
            return characterController != null
                ? transform.TransformPoint(characterController.center)
                : transform.position;
        }
    }
    [Tooltip("Transform filho usado como ponto de mira do lock-on. Se vazio, usa o centro de combate do inimigo.")]
    [SerializeField] private Transform lockOnAimPoint;
    [Tooltip("Deslocamento local aplicado ao ponto de mira do lock-on, em metros.")]
    [SerializeField] private Vector3 lockOnAimOffset;
    public Vector3 LockOnAimPoint => lockOnAimPoint != null
        ? lockOnAimPoint.TransformPoint(lockOnAimOffset)
        : AttackOrigin + transform.TransformVector(lockOnAimOffset);

    protected EnemyAttackDefinition CurrentAttack =>
        attacks != null ? attacks.CurrentAttack?.Definition : null;
    protected EnemyDecisions Brain => brain;
    protected EnemyAttackController AttackController => attacks;
    protected EnemyMovement Movement => movement;
    protected EnemyHealth Health => health;

    private void Awake() => EnsureInitialized();

    private void EnsureInitialized()
    {
        if (initialized)
            return;
        SetColliderLayer("Enemy");
        brain = GetOrAdd<EnemyDecisions>();
        attacks = GetOrAdd<EnemyAttackController>();
        movement = GetOrAdd<EnemyMovement>();
        GetOrAdd<GameplayFootstepEmitter>();
        health = GetOrAdd<EnemyHealth>();
        debugView = GetOrAdd<EnemyDebug>();
        characterController = GetOrAdd<CharacterController>();
        guard = GetComponent<EnemyGuard>();
        dodge = GetComponent<EnemyDodge>();
        enemyGrab = GetComponent<EnemyGrabController>();
        taunt = GetComponent<EnemyTaunt>();
        practiceDummy = GetComponent<PracticeDummy>();
        reactions = GetOrAdd<EnemyReactionController>();
        water = GetOrAdd<WaterSensor>();
        water.Immune = ignoreWater;

        movement.Initialize(this, health);
        attacks.Initialize(this, brain, movement);
        health.Initialize(this, brain, movement, attacks, guard, dodge);
        reactions.Initialize(this, health, movement);
        brain.Initialize(this, movement, attacks, health, guard);
        guard?.Initialize(this, brain, health, attacks, movement);
        dodge?.Initialize(this, brain, movement, attacks);
        taunt?.Initialize(this, brain, movement);
        debugView.Initialize(this, brain, attacks, movement, health);
        initialized = true;
    }

    private void SetColliderLayer(string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0)
            return;

        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        foreach (Collider enemyCollider in colliders)
            if (enemyCollider != null)
                enemyCollider.gameObject.layer = layer;
    }

    private T GetOrAdd<T>() where T : Component
    {
        T component = GetComponent<T>();
        return component != null ? component : gameObject.AddComponent<T>();
    }

    protected virtual void OnEnable()
    {
        if (isBoss) BossEncounter = GetComponentInParent<EnemyEncounter>();
        activeEnemies.Add(this);
    }
    protected virtual void OnDisable()
    {
        enemyGrab?.CancelGrab();
        brain?.CancelReposition();
        if (isGrapplePulled && health != null)
            health.EndGrappleStagger(0f);
        activeEnemies.Remove(this);
        EnemyDirector.ReleaseEnemy(this);
        EnemySpecialAttackQueue.Release(this);
    }

    // Return the concrete collection so foreach uses HashSet's struct
    // enumerator instead of boxing an IEnumerable enumerator in hot paths.
    internal static HashSet<EnemyBase> ActiveEnemies => activeEnemies;
    internal EnemyMovement SeparationMovement => movement;
    internal bool HasPlannableOpening => attacks != null && attacks.HasPlannableOpening();
    internal bool HasAvailableOpening => attacks != null &&
        (brain != null && brain.HasPlannedOpening
            ? brain.PlannedOpeningReady : attacks.HasAvailableOpening());
    internal void CancelGuardForAirborne() => guard?.CancelForAirborne();
    internal void CancelGuardForDodge() => guard?.CancelForDodge();
    internal void EndStaggerForDodge() => health?.EndStaggerForDodge();
    internal void SetGrapplePulled(bool value) => isGrapplePulled = value;
    public void BeginGrappleStagger() => health?.BeginGrappleStagger();
    public void EndGrappleStagger(float recoveryDuration) =>
        health?.EndGrappleStagger(recoveryDuration);
    internal bool IsGrabbing => enemyGrab != null && enemyGrab.IsActive;
    internal bool TryBeginGrab(PlayerHealth victim, EnemyAttackRuntime attack)
    {
        if (enemyGrab == null) enemyGrab = GetOrAdd<EnemyGrabController>();
        return enemyGrab.TryBegin(this, victim, attack);
    }
    internal void CancelEnemyGrab() => enemyGrab?.CancelGrab();
    internal void CancelDodge() => dodge?.CancelDodge();
    internal void CancelTaunt() => taunt?.CancelTaunt();
    internal void OnDodgeHopCompleted(float tauntChanceBonus,
        float aggressionChange)
    {
        brain?.ApplyDodgeAggressionChange(aggressionChange);
        taunt?.AddChanceBoost(tauntChanceBonus);
    }
    internal void OnDamageDealtToPlayer() => taunt?.OnDamageDealtToPlayer();
    internal bool TryAvoidPlayerAttack(float attackReach,
        int incomingDamage = 0) => dodge != null &&
        dodge.TryAvoidPlayerAttack(attackReach, incomingDamage);

    private void Update()
    {
        if (!GamePauseController.IsPaused && !IsDead)
            brain.ResolvePlayer();
        if (GamePauseController.IsPaused || CutsceneController.AreEnemiesFrozen ||
            IsDead || isSpawning ||
            brain.IsWaitingForEncounter ||
            CombatImpactSystem.IsGameplayFrozen(this))
            return;

        if (IsGrabbing)
        {
            enemyGrab.TickGrab();
            return;
        }
        TickEnemySpecificSystems();
        EnemySpecialAttackQueue.Tick();

        brain.TickAggression();
        guard?.TickCooldown();
        dodge?.TickTimers();
        taunt?.TickCooldown();
        health.TickHealth();
        health.TickPoise();
        reactions.Tick();
        UpdateVerticalMovement(movement);
        brain.TickCommitment();

        if ((movement.IsLaunched || movement.IsLaunchedForwards) &&
            CurrentState != State.Dodging)
        {
            movement.Move(Vector3.zero);
            return;
        }

        switch (CurrentState)
        {
            case State.Idle:
                brain.TickIdle();
                movement.Move(Vector3.zero);
                break;
            case State.Combat:
                if (!TickSpecificCombat())
                    brain.TickCombat();
                break;
            case State.TacticalIdle:
                brain.TickTacticalIdle();
                movement.Move(Vector3.zero);
                break;
            case State.SpecialAttackQueue:
                movement.Move(Vector3.zero);
                break;
            case State.Windup:
                attacks.TickWindup();
                break;
            case State.Active:
                attacks.TickActive();
                break;
            case State.Recovery:
                attacks.TickRecovery();
                if (CurrentState == State.Recovery)
                    movement.Move(Vector3.zero);
                break;
            case State.Guarding:
                guard?.TickGuard();
                movement.Move(guard != null
                    ? guard.GetGuardRetreatVelocity() : Vector3.zero);
                break;
            case State.Dodging:
                movement.Move(dodge != null
                    ? dodge.TickDodge() : Vector3.zero);
                break;
            case State.Taunting:
                taunt?.TickTaunt();
                if (CurrentState == State.Taunting)
                    movement.SetVerticalVelocity(0f);
                movement.Move(Vector3.zero);
                break;
            case State.Staggered:
                if (!isGrapplePulled)
                    guard?.TickStaggerGuard();
                if (CurrentState == State.Staggered)
                {
                    health.TickStagger();
                    movement.Move(Vector3.zero);
                }
                break;
        }
    }

    // Ganchos especificos: sistemas Unity de subclasses devem usar este hook
    // em vez de declarar outro Update e ocultar o ciclo de vida da base.
    protected virtual void TickEnemySpecificSystems() { }
    protected virtual bool TickSpecificCombat() => false;
    protected virtual void UpdateVerticalMovement(EnemyMovement locomotion) =>
        locomotion.ApplyGravity();
    protected virtual bool CanUseAttack(EnemyAttackDefinition attack) =>
        (practiceDummy == null || practiceDummy.AllowAttacks) &&
        (water == null || water.AllowsAttacks);
    protected virtual bool TryChooseSpecialCombatAction() => false;
    protected virtual void OnAttackStarted(EnemyAttackDefinition attack) { }
    protected virtual void OnAttackActiveStarted(EnemyAttackDefinition attack) { }
    protected virtual bool ShouldEndAttackActiveEarly(EnemyAttackRuntime attack) => false;
    protected virtual bool ShouldHoldAttackActive(EnemyAttackRuntime attack) => false;
    internal virtual bool AllowsStagger => true;
    internal virtual bool AllowsPoiseReaction => true;
    protected virtual void OnAttackRecoveryStarted(EnemyAttackDefinition attack) { }
    protected virtual bool ShouldHoldAttackRecovery(EnemyAttackRuntime attack) => false;
    protected virtual void OnDamageReceived(int damageDealt) { }
    protected virtual void OnAttackEnded(EnemyAttackDefinition attack) { }

    internal bool CanSelectAttack(EnemyAttackDefinition attack) =>
        CanUseAttack(attack);
    internal bool CanPracticeDummyDodge => practiceDummy == null ||
        practiceDummy.AllowDodging;
    internal bool CanPracticeDummyBlock => practiceDummy == null ||
        practiceDummy.AllowBlocking;

    public void ResetPracticeDummyState()
    {
        EnsureInitialized();
        if (practiceDummy != null)
        {
            brain?.ResetForPracticeDummy();
            if (reactions != null)
                reactions.ResetPending();
            CurrentState = State.Idle;
        }
    }
    internal bool ChooseSpecialCombatAction() => TryChooseSpecialCombatAction();
    internal void NotifyAttackStarted(EnemyAttackDefinition attack) =>
        OnAttackStarted(attack);
    internal void NotifyAttackActive(EnemyAttackDefinition attack) =>
        OnAttackActiveStarted(attack);
    internal bool ShouldHoldAttackActivePhase(EnemyAttackRuntime attack) =>
        ShouldHoldAttackActive(attack);
    internal bool ShouldEndAttackActivePhaseEarly(EnemyAttackRuntime attack) =>
        ShouldEndAttackActiveEarly(attack);
    internal bool ShouldHoldAttackRecoveryPhase(EnemyAttackRuntime attack) =>
        ShouldHoldAttackRecovery(attack);
    internal void NotifyAttackRecoveryStarted(EnemyAttackDefinition attack) =>
        OnAttackRecoveryStarted(attack);
    internal void NotifyAttackEnded(EnemyAttackDefinition attack) =>
        OnAttackEnded(attack);

    public bool TakeDamage(int damage, Vector3 attackerPosition, int poiseDamage,
        out int damageDealt, out CombatPoiseHitResult poiseResult,
        bool fromPlayerAttack = false,
        PlayerAttackType playerAttackType = PlayerAttackType.None,
        float playerAttackRadius = 0f,
        Vector3 impactDirection = default,
        Vector3 impactPosition = default,
        bool hasImpactPosition = false,
        Transform attacker = null,
        Vector3 particleImpactDirection = default,
        CombatReactionType deathReaction = CombatReactionType.DefaultStagger,
        float deathLaunchSpeed = 0f,
        PlayerAttackRuntime playerAttackRuntime = null)
    {
        bool wasApplied = health.TakeDamage(damage, attackerPosition,
            poiseDamage, out damageDealt,
            out poiseResult,
            fromPlayerAttack, playerAttackType, playerAttackRadius,
            impactDirection, impactPosition, hasImpactPosition, attacker,
            particleImpactDirection, deathReaction, deathLaunchSpeed, playerAttackRuntime);
        if (wasApplied && damageDealt > 0)
        {
            practiceDummy?.NotifyDamageTaken();
            if (!IsDead) OnDamageReceived(damageDealt);
        }
        return wasApplied;
    }
    internal bool TryConsumeCollisionDamageProtection(float duration) =>
        health != null && health.TryConsumeCollisionDamageProtection(duration);
    public bool ApplyPoiseReaction(CombatPoiseHitResult poiseHit,
        CombatReactionRequest request) => reactions.Apply(poiseHit, request);
    public void ApplyLaunchUpHorizontalImpulse(Vector3 direction, float speed) =>
        movement.ApplyLaunchUpHorizontalImpulse(direction, speed);
    public bool ApplyBodyImpactLaunch(Vector3 direction, float speed,
        float deceleration) => movement != null &&
        movement.ApplyBodyImpactLaunch(direction, speed, deceleration);
    public void CancelSlideLaunchHorizontalImpulse() =>
        movement.CancelSlideLaunchHorizontalImpulse();
    public void SetEncounterEngaged(Transform player)
    {
        EnsureInitialized();
        brain.SetEncounterEngaged(player);
    }
    public void SetWaitingForEncounter()
    {
        EnsureInitialized();
        brain.SetWaitingForEncounter();
    }
    /// <summary>Impede IA, colisao e selecao como alvo enquanto o efeito de spawn toca.</summary>
    public void SetSpawning(bool value)
    {
        EnsureInitialized();
        isSpawning = value;
    }

    /// <summary>Oculta temporariamente este inimigo das selecao de alvos.</summary>
    public void SetTemporarilyUntargetable(bool value) =>
        isTemporarilyUntargetable = value;

    internal void SetWaitingForSpecialAttackQueue(bool value)
    {
        if (value)
            CurrentState = State.SpecialAttackQueue;
        else if (CurrentState == State.SpecialAttackQueue)
        {
            CurrentState = State.Combat;
            brain?.DecideImmediately();
        }
    }

    internal void NotifySpecialAttackQueueFailed(string queueId)
    {
        attacks?.OnSpecialAttackQueueFailed(queueId);
        SetWaitingForSpecialAttackQueue(false);
    }
    public void SetUnkillable(bool value)
    {
        EnsureInitialized();
        health.SetUnkillable(value);
    }
    public string GetDebugStatusText() => debugView.GetStatusText();

    internal void RaiseHealthChanged() =>
        HealthChanged?.Invoke(this, CurrentHealth, MaxHealth);

    internal void RaiseDied()
    {
        Died?.Invoke(this);
        EnemyDied?.Invoke(this);
    }

    public static bool IsAnyEnemyAggroedOn(Transform player)
    {
        foreach (EnemyBase enemy in activeEnemies)
        {
            if (enemy != null && enemy.Target == player &&
                enemy.CurrentState != State.Idle && !enemy.IsDead)
                return true;
        }
        return false;
    }

    public static void NotifyPlayerDamagedByEnemy()
    {
        foreach (EnemyBase enemy in activeEnemies)
        {
            if (enemy != null)
                enemy.brain.ReactToPlayerDamagedByEnemy();
        }
    }

}

