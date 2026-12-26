using System.Collections.Generic;
using UnityEngine;

/// <summary>Vida, Poise, Stagger, morte e feedback de dano do inimigo.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class EnemyHealth : MonoBehaviour
{
    private const float UnkillableHealthRegenPerSecond = 10000f;
    private static readonly int BaseColorProperty =
        Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorProperty =
        Shader.PropertyToID("_Color");

    private sealed class RendererColorState
    {
        public Renderer renderer;
        public MaterialPropertyBlock originalBlock;
    }

    [Header("Health")]
    [Tooltip("Quantidade de unidades de vida maxima do inimigo. O valor de cada unidade e definido em Combat Unit Settings.")]
    [InspectorName("Vida maxima (unidades)")]
    [Min(1)] [SerializeField] private int maxHealth = 100;
    [Tooltip("Impede que a vida chegue a zero; util para bonecos de teste.")]
    [SerializeField] private bool isUnkillable;

    [Header("Enemy Director")]
    [Tooltip("Quantidade do orcamento do Director ocupada quando este inimigo se torna Lead. Pesos menores permitem mais inimigos atacando ao mesmo tempo.")]
    [Range(1f, 100f)] [SerializeField] private float directorWeight = 30f;

    public float DirectorWeight => Mathf.Clamp(directorWeight, 1f, 100f);

    [Header("Poise")]
    [Tooltip("Poise necessario para causar Stagger.")]
    [Min(1)] [SerializeField] private int maxPoise = 60;

    [Header("Stagger")]
    [Tooltip("Perfil que define a duracao e o deslocamento do stagger deste inimigo.")]
    [SerializeField] private EnemyStaggerProfile staggerProfile;

    private float StaggerDuration => staggerProfile != null ? staggerProfile.staggerDuration : 1f;
    private float StaggerKnockbackDistance => staggerProfile != null ? staggerProfile.staggerKnockbackDistance : .14f;

    [Header("Visual Feedback")]
    [Tooltip("Cor aplicada enquanto o inimigo esta bloqueando ataques.")]
    [SerializeField] private Color guardingStateColor = new(.55f, .2f, .8f, 1f);
    [Tooltip("Cor aplicada durante o windup de um ataque.")]
    [SerializeField] private Color windupStateColor = Color.yellow;
    [Tooltip("Cor aplicada durante a fase ativa de um ataque.")]
    [SerializeField] private Color activeStateColor = new(1f, .25f, .1f, 1f);
    [Tooltip("Cor aplicada durante o recovery de um ataque.")]
    [SerializeField] private Color recoveryStateColor = new(1f, .65f, .1f, 1f);
    [Tooltip("Cor aplicada enquanto o inimigo esta esquivando.")]
    [SerializeField] private Color dodgingStateColor = Color.cyan;
    [Tooltip("Cor aplicada enquanto o inimigo esta em stagger.")]
    [SerializeField] private Color staggeredStateColor = new(1f, .5f, 0f, 1f);
    [Tooltip("Cor aplicada enquanto o inimigo provoca o jogador.")]
    [SerializeField] private Color tauntingStateColor = new(1f, .25f, .7f, 1f);
    [Tooltip("Cor aplicada enquanto o inimigo espera na fila de um ataque especial.")]
    [SerializeField] private Color specialQueueStateColor = new(.2f, .8f, 1f, 1f);

    private EnemyBase owner;
    private EnemyDecisions brain;
    private EnemyMovement movement;
    private EnemyAttackController attacks;
    private EnemyGuard guard;
    private EnemyDodge dodge;
    private EnemyGore gore;
    private EnemyAttackReflector attackReflector;
    private static readonly List<Renderer> rendererScratch = new();
    private readonly List<RendererColorState> enemyRenderers = new();
    private readonly HashSet<Renderer> cachedEnemyRenderers = new();
    private MaterialPropertyBlock colorBlock;
    private readonly CombatPoiseState poise = new();
    private float staggerTimer;
    private bool isGuardBreakStagger;
    private bool grappleStaggerLocked;
    private bool isShowingGuardVisual;
    private float unkillableHealthRegenRemainder;
    private float nextCollisionDamageTime;
    private int resolvedMaxHealth;

    private void Awake()
    {
        colorBlock = new MaterialPropertyBlock();
    }

    public bool IsDead { get; private set; }
    public int CurrentHealth { get; private set; }
    public int MaxHealth => resolvedMaxHealth > 0 ? resolvedMaxHealth : CombatUnitSettings.EnemyHealth(maxHealth);
    public float CurrentPoise => poise.Current;
    public int MaxPoise => maxPoise;
    public float HealthPercent => Mathf.Clamp01((float)CurrentHealth / MaxHealth);

    /// <summary>Limita dano e Poise de colisao sem interferir na reacao fisica.</summary>
    internal bool TryConsumeCollisionDamageProtection(float duration)
    {
        if (duration <= 0f)
            return true;
        if (Time.time < nextCollisionDamageTime)
            return false;

        nextCollisionDamageTime = Time.time + duration;
        return true;
    }

    internal void Initialize(EnemyBase enemy, EnemyDecisions enemyDecisions,
        EnemyMovement locomotion, EnemyAttackController attackController,
        EnemyGuard enemyGuard, EnemyDodge enemyDodge)
    {
        if (colorBlock == null)
            colorBlock = new MaterialPropertyBlock();

        owner = enemy;
        brain = enemyDecisions;
        movement = locomotion;
        attacks = attackController;
        guard = enemyGuard;
        dodge = enemyDodge;
        gore = GetComponent<EnemyGore>();
        attackReflector = GetComponent<EnemyAttackReflector>();
        resolvedMaxHealth = CombatUnitSettings.EnemyHealth(maxHealth);
        CurrentHealth = resolvedMaxHealth;
        poise.Initialize(maxPoise);
        CacheEnemyRenderers();
        SetStateVisual(owner.CurrentState);
    }

    public void TickPoise()
    {
        bool reacting = owner.CurrentState == EnemyBase.State.Staggered ||
            movement.IsLaunched || movement.IsLaunchedForwards;
        poise.Tick(maxPoise, !reacting);
    }

    /// <summary>
    /// Mantem bonecos marcados como invenciveis prontos para teste. A taxa e
    /// fixa de 10.000 de vida por segundo e nunca ultrapassa a vida maxima.
    /// </summary>
    public void TickHealth()
    {
        if (!isUnkillable || IsDead || CurrentHealth >= MaxHealth)
        {
            unkillableHealthRegenRemainder = 0f;
            return;
        }

        float healingWithRemainder = UnkillableHealthRegenPerSecond *
            Time.deltaTime + unkillableHealthRegenRemainder;
        int healing = Mathf.FloorToInt(healingWithRemainder);
        unkillableHealthRegenRemainder = healingWithRemainder - healing;
        if (healing <= 0)
            return;

        int healthBeforeHealing = CurrentHealth;
        CurrentHealth = (int)System.Math.Min(MaxHealth, (long)CurrentHealth + healing);
        if (CurrentHealth != healthBeforeHealing)
            owner.RaiseHealthChanged();
    }

    public bool TakeDamage(int damage, Vector3 attackerPosition, int poiseDamage,
        out int damageDealt, out CombatPoiseHitResult poiseResult,
        bool fromPlayerAttack = false,
        PlayerAttackType playerAttackType = PlayerAttackType.None,
        float playerAttackReach = 0f,
        Vector3 impactDirection = default,
        Vector3 impactPosition = default,
        bool hasImpactPosition = false,
        Transform attacker = null,
        Vector3 particleImpactDirection = default,
        CombatReactionType deathReaction = CombatReactionType.DefaultStagger,
        float deathLaunchSpeed = 0f,
        PlayerAttackRuntime playerAttackRuntime = null)
    {
        Vector3 inheritedVelocity = movement.EntityCharacterController != null
            ? movement.EntityCharacterController.velocity : Vector3.zero;
        Vector3 velocityBeforeHit = inheritedVelocity;
        damageDealt = 0;
        poiseResult = default;
        if (IsDead) return false;
        if (fromPlayerAttack && attackReflector != null &&
            attackReflector.TryReflect(playerAttackType, attacker,
                attackerPosition))
            return false;
        if (fromPlayerAttack && dodge != null &&
            dodge.TryAvoidPlayerAttack(playerAttackReach, damage, playerAttackRuntime))
            return false;
        if (fromPlayerAttack)
            movement.CancelSlideLaunchHorizontalImpulse();
        guard?.TryBlock(playerAttackType, attackerPosition,
            ref damage, ref poiseDamage);
        if (fromPlayerAttack)
            damage = PlayerDebugToolkitHUD.ResolvePlayerDamage(damage);
        int finalHitDamage = Mathf.Max(0, damage);
        int healthBeforeDamage = CurrentHealth;
        CurrentHealth -= finalHitDamage;
        if (damage > 0)
            DamageNumberSpawner.ShowEnemyDamage(transform, damage);
        poiseResult = poise.ReceiveHit(poiseDamage, maxPoise);
        if (isGuardBreakStagger)
            poiseResult = default;

        if (CurrentHealth <= 0)
        {
            if (isUnkillable)
                CurrentHealth = 1;
            else
            {
                CurrentHealth = 0;
                damageDealt = Mathf.Max(0, healthBeforeDamage - CurrentHealth);
                if (fromPlayerAttack) PlayerDebugToolkitHUD.RecordPlayerDamage(damageDealt);
                brain.OnDamaged(damageDealt);
                Vector3 resolvedDirection = ResolveImpactDirection(attackerPosition,
                    impactDirection);
                Vector3 particleDirection = ResolveParticleImpactDirection(
                    resolvedDirection, impactPosition, hasImpactPosition,
                    attackerPosition, fromPlayerAttack,
                    particleImpactDirection);
                if (poiseResult.CanReact)
                {
                    bool forwards = deathReaction == CombatReactionType.LaunchForwards ||
                        deathReaction == CombatReactionType.LaunchUpForwards;
                    bool backwards = deathReaction == CombatReactionType.LaunchBackwards;
                    if ((forwards || backwards) && movement.CanBeLaunchedForwards)
                    {
                        Vector3 launchDirection = transform.position - attackerPosition;
                        launchDirection.y = 0f;
                        if (launchDirection.sqrMagnitude < .0001f)
                            launchDirection = resolvedDirection;
                        if (backwards) launchDirection = -launchDirection;
                        Vector3 launchVelocity = launchDirection.normalized *
                            CombatPoiseSystem.Instance.CalculateLaunchForce(damageDealt);
                        inheritedVelocity.x = launchVelocity.x;
                        inheritedVelocity.z = launchVelocity.z;
                    }
                    if ((deathReaction == CombatReactionType.LaunchUp ||
                        deathReaction == CombatReactionType.LaunchUpForwards) &&
                        movement.CanBeLaunchedUp)
                        inheritedVelocity.y = deathLaunchSpeed;
                }
                // Um golpe de cima para baixo nao pode herdar o lancamento
                // que jogaria as pecas para cima ou para longe.
                float downward = Mathf.Clamp01(-particleDirection.y);
                if (downward > 0f)
                {
                    inheritedVelocity = Vector3.Lerp(inheritedVelocity,
                        velocityBeforeHit, downward);
                    inheritedVelocity.y = Mathf.Min(inheritedVelocity.y, 0f);
                }
                owner.RaiseHealthChanged();
                CombatParticleSystem.ReportEnemyDamage(owner, damageDealt,
                    true, particleDirection, impactPosition, hasImpactPosition, gore,
                    finalHitDamage, MaxHealth, inheritedVelocity);
                Die(damageDealt, resolvedDirection, particleDirection, inheritedVelocity);
                return true;
            }
        }
        damageDealt = Mathf.Max(0, healthBeforeDamage - CurrentHealth);
        if (fromPlayerAttack) PlayerDebugToolkitHUD.RecordPlayerDamage(damageDealt);
        brain.OnDamaged(damageDealt);
        owner.RaiseHealthChanged();
        Vector3 resolvedHitDirection = ResolveImpactDirection(attackerPosition,
            impactDirection);
        CombatParticleSystem.ReportEnemyDamage(owner, damageDealt, false,
            ResolveParticleImpactDirection(resolvedHitDirection, impactPosition,
                hasImpactPosition, attackerPosition, fromPlayerAttack,
                particleImpactDirection),
            impactPosition, hasImpactPosition, gore);
        return true;
    }

    public void ApplyPoiseStagger(Vector3 attackerPosition, bool superStagger)
    {
        if (IsDead || !owner.AllowsStagger) return;
        ClearGrappleStaggerLock();
        dodge?.CancelDodge();
        owner.CancelTaunt();
        bool wasAlreadyStaggered = owner.CurrentState == EnemyBase.State.Staggered;
        isGuardBreakStagger = false;
        movement.ApplyKnockback(attackerPosition, StaggerKnockbackDistance);
        attacks.CancelAttack();
        brain.CancelReposition();
        staggerTimer = StaggerDuration * (superStagger ? 2f : 1f);
        owner.CurrentState = EnemyBase.State.Staggered;
        if (!wasAlreadyStaggered)
            guard?.NotifyStaggerStarted();
    }

    /// <summary>Coloca o inimigo em stagger travado enquanto o grapple o desloca.</summary>
    internal void BeginGrappleStagger()
    {
        if (IsDead || owner == null)
            return;

        bool wasAlreadyStaggered = owner.CurrentState == EnemyBase.State.Staggered;
        dodge?.CancelDodge();
        owner.CancelTaunt();
        owner.CancelGuardForDodge();
        attacks.CancelAttack();
        brain.CancelReposition();
        movement.BeginGrapplePull();
        grappleStaggerLocked = true;
        owner.SetGrapplePulled(true);
        isGuardBreakStagger = false;
        staggerTimer = 0f;
        owner.CurrentState = EnemyBase.State.Staggered;
        if (!wasAlreadyStaggered)
            guard?.NotifyStaggerStarted();
    }

    /// <summary>Libera o grapple e mantem o inimigo em stagger pelo recovery configurado.</summary>
    internal void EndGrappleStagger(float recoveryDuration)
    {
        if (owner == null)
            return;

        ClearGrappleStaggerLock();
        if (IsDead)
            return;

        staggerTimer = Mathf.Max(staggerTimer, Mathf.Max(0f,
            recoveryDuration));
        if (staggerTimer <= 0f &&
            owner.CurrentState == EnemyBase.State.Staggered)
        {
            owner.CurrentState = EnemyBase.State.Combat;
        }
    }

    private void ClearGrappleStaggerLock()
    {
        if (!grappleStaggerLocked)
            return;

        grappleStaggerLocked = false;
        owner?.SetGrapplePulled(false);
        movement?.EndGrapplePull();
    }

    internal void EndStaggerForGuard()
    {
        staggerTimer = 0f;
        isGuardBreakStagger = false;
    }

    internal void EndStaggerForDodge()
    {
        staggerTimer = 0f;
        isGuardBreakStagger = false;
    }

    internal void ApplyGuardBreakStagger(Vector3 attackerPosition, float duration)
    {
        if (IsDead || !owner.AllowsStagger || movement.IsLaunched)
            return;

        movement.ApplyKnockback(attackerPosition, StaggerKnockbackDistance);
        attacks.CancelAttack();
        brain.CancelReposition();
        staggerTimer = Mathf.Max(0f, duration);
        isGuardBreakStagger = staggerTimer > 0f;
        owner.CurrentState = staggerTimer > 0f
            ? EnemyBase.State.Staggered : EnemyBase.State.Combat;
    }

    /// <summary>Aplica o Stagger fixo de uma colisao contra superficie.</summary>
    internal void ApplyStaticImpactStagger(float duration)
    {
        if (IsDead || !owner.AllowsStagger) return;
        dodge?.CancelDodge();
        owner.CancelTaunt();
        attacks.CancelAttack();
        brain.CancelReposition();
        staggerTimer = duration;
        owner.CurrentState = duration > 0f
            ? EnemyBase.State.Staggered : EnemyBase.State.Combat;
    }

    internal void TickStagger()
    {
        if (grappleStaggerLocked)
            return;

        staggerTimer -= Time.deltaTime;
        if (staggerTimer > 0f) return;
        isGuardBreakStagger = false;
        owner.CurrentState = EnemyBase.State.Combat;
    }

    public void SetUnkillable(bool value) => isUnkillable = value;

    internal void SetGuardVisual(bool isGuarding)
    {
        isShowingGuardVisual = isGuarding;
        ApplyStateVisual(owner != null
            ? owner.CurrentState : EnemyBase.State.Idle);
    }

    /// <summary>Atualiza a cor de estado em todos os renderers do modelo.</summary>
    internal void SetStateVisual(EnemyBase.State state)
    {
        ApplyStateVisual(state);
    }

    private void ApplyStateVisual(EnemyBase.State state)
    {
        if (isShowingGuardVisual || state == EnemyBase.State.Guarding)
        {
            SetEnemyColor(guardingStateColor);
            return;
        }

        switch (state)
        {
            case EnemyBase.State.Windup:
                SetEnemyColor(windupStateColor);
                break;
            case EnemyBase.State.Active:
                SetEnemyColor(activeStateColor);
                break;
            case EnemyBase.State.Recovery:
                SetEnemyColor(recoveryStateColor);
                break;
            case EnemyBase.State.Dodging:
                SetEnemyColor(dodgingStateColor);
                break;
            case EnemyBase.State.Staggered:
                SetEnemyColor(staggeredStateColor);
                break;
            case EnemyBase.State.Taunting:
                SetEnemyColor(tauntingStateColor);
                break;
            case EnemyBase.State.SpecialAttackQueue:
                SetEnemyColor(specialQueueStateColor);
                break;
            default:
            RestoreOriginalRendererProperties();
                break;
        }
    }

    private Vector3 ResolveImpactDirection(Vector3 attackerPosition,
        Vector3 impactDirection)
    {
        impactDirection.y = 0f;
        if (impactDirection.sqrMagnitude > .0001f)
            return impactDirection.normalized;

        Vector3 fallbackDirection = transform.position - attackerPosition;
        fallbackDirection.y = 0f;
        return fallbackDirection.sqrMagnitude > .0001f
            ? fallbackDirection.normalized : transform.forward;
    }

    private Vector3 ResolveParticleImpactDirection(Vector3 fallbackDirection,
        Vector3 impactPosition, bool hasImpactPosition,
        Vector3 attackerPosition, bool fromPlayerAttack,
        Vector3 explicitParticleDirection)
    {
        // Mantem Y: a direcao explicita do golpe pode apontar para baixo.
        if (explicitParticleDirection.sqrMagnitude > .0001f)
            return explicitParticleDirection.normalized;

        if (fromPlayerAttack)
        {
            Vector3 awayFromPlayer = transform.position - attackerPosition;
            awayFromPlayer.y = 0f;
            if (awayFromPlayer.sqrMagnitude > .0001f)
                return awayFromPlayer.normalized;
        }

        if (!hasImpactPosition)
            return fallbackDirection;

        Vector3 radialDirection = transform.position - impactPosition;
        radialDirection.y = 0f;
        return radialDirection.sqrMagnitude > .0001f
            ? radialDirection.normalized
            : fallbackDirection;
    }

    private void Die(int lethalDamage, Vector3 impactDirection,
        Vector3 particleImpactDirection, Vector3 inheritedVelocity)
    {
        if (IsDead) return;
        GetComponent<PracticeDummy>()?.CreateRespawnInstance();
        IsDead = true;
        GetComponentInChildren<EnemyBodyPartDeathParticles>(true)?.EmitDeathParts(
            particleImpactDirection, lethalDamage, inheritedVelocity);
        owner.RaiseDied();
        Destroy(gameObject);
    }

    private void CacheEnemyRenderers()
    {
        // Lista reutilizada: esta rotina roda a cada mudanca de estado visual.
        GetComponentsInChildren(true, rendererScratch);
        foreach (Renderer renderer in rendererScratch)
        {
            if (renderer == null || !cachedEnemyRenderers.Add(renderer))
                continue;

            var originalBlock = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(originalBlock);
            enemyRenderers.Add(new RendererColorState
            {
                renderer = renderer,
                originalBlock = originalBlock.isEmpty ? null : originalBlock
            });
        }
        rendererScratch.Clear();
    }

    private void SetEnemyColor(Color color)
    {
        // Inclui renderers adicionados depois da inicializacao e aplica a cor
        // por instancia, sem criar copias de materiais ou afetar outros usos
        // do mesmo asset de material.
        CacheEnemyRenderers();
        foreach (RendererColorState state in enemyRenderers)
        {
            if (state.renderer == null)
                continue;

            state.renderer.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorProperty, color);
            colorBlock.SetColor(LegacyColorProperty, color);
            state.renderer.SetPropertyBlock(colorBlock);
        }
    }

    private void RestoreOriginalRendererProperties()
    {
        CacheEnemyRenderers();
        foreach (RendererColorState state in enemyRenderers)
        {
            if (state.renderer != null)
                state.renderer.SetPropertyBlock(state.originalBlock);
        }
    }
}

