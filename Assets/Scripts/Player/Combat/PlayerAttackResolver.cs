using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerAttackResolver : MonoBehaviour
{
    private PlayerHeat heat;
    private PlayerMovement movement;
    private PlayerCombatStatus combatStatus;
    private PlayerGrappleAttackController grappleAttack;
    private int lastSelfJuggleFrame = -1;

    private void Awake()
    {
        heat = GetComponent<PlayerHeat>();
        movement = GetComponent<PlayerMovement>();
        combatStatus = GetComponent<PlayerCombatStatus>();
        grappleAttack = GetComponent<PlayerGrappleAttackController>();
    }

    public void BeginAttack()
    {
        lastSelfJuggleFrame = -1;
    }

    public bool Resolve(PlayerAttackRuntime runtime, PlayerAttackDefinition strike,
        EnemyBase enemy, float attackReach, Vector3 impactPosition,
        Vector3 impactDirection, PlayerHitboxTrackDefinition hitboxTrack,
        Collider impactCollider, bool skipHitstop = false, int delayedHitCycle = -1,
        int? contactDamage = null, Vector3? contactAttackerPosition = null,
        float attackDamageMultiplier = 1f, Vector3 particleImpactDirection = default)
    {
        if (runtime != null && runtime.IsGrappleAttack)
        {
            return grappleAttack != null && grappleAttack.ResolveHit(runtime,
                strike, enemy, attackReach, impactPosition, impactDirection,
                hitboxTrack, impactCollider, skipHitstop, delayedHitCycle,
                contactDamage, contactAttackerPosition,
                attackDamageMultiplier);
        }

        float distanceFromPlayer = Vector3.Distance(transform.position,
            impactPosition);
        float falloffMultiplier = strike.damageFalloff != null
            ? strike.damageFalloff.Evaluate(distanceFromPlayer)
            : 1f;
        int damage = contactDamage ?? Mathf.RoundToInt(runtime.Damage *
            falloffMultiplier * attackDamageMultiplier);
        Vector3 attackerPosition = contactAttackerPosition ?? transform.position;
        int hitCycle = !skipHitstop
            ? GetComponent<PlayerAttackAudioController>()?.GetHitCycle(hitboxTrack) ?? -1
            : delayedHitCycle;
        if (!skipHitstop && enemy != null && !enemy.IsDead &&
            CombatImpactSystem.TrySchedulePlayerImpact(transform, enemy.transform,
                runtime.Kind == PlayerAttackKind.Heavy, damage, () =>
                {
                    if (this != null && enemy != null && !enemy.IsDead)
                        Resolve(runtime, strike, enemy, attackReach, impactPosition,
                            impactDirection, hitboxTrack, impactCollider, true, hitCycle,
                            damage, attackerPosition, attackDamageMultiplier,
                            particleImpactDirection);
                }))
            return true;
        int poise = Mathf.RoundToInt(runtime.PoiseDamage);
        PlayerAttackType type = runtime.Definition.context switch
        {
            PlayerAttackContext.Dash => runtime.Kind == PlayerAttackKind.Heavy
                ? PlayerAttackType.DashHeavy
                : PlayerAttackType.DashLight,
            PlayerAttackContext.Air => runtime.Kind == PlayerAttackKind.Heavy
                ? PlayerAttackType.AerialHeavy
                : PlayerAttackType.AerialLight,
            _ => runtime.Kind == PlayerAttackKind.Heavy
                ? PlayerAttackType.Heavy
                : PlayerAttackType.Light
        };
        bool connected = enemy.TakeDamage(damage, attackerPosition, poise,
            out int dealt, out CombatPoiseHitResult poiseHit,
            true, type, attackReach, impactDirection, impactPosition, true,
            transform, particleImpactDirection: particleImpactDirection,
            deathReaction: GetRequestedReaction(strike.effects),
            deathLaunchSpeed: GetLaunchSpeed(), playerAttackRuntime: runtime);
        if (!connected) return false;

        runtime.HitConfirmed = true;
        Component audioSurfaceTarget = impactCollider != null
            ? impactCollider : enemy;
        PlayerAttackAudioController attackAudio = GetComponent<PlayerAttackAudioController>();
        if (skipHitstop)
            attackAudio?.NotifyDeferredHit(runtime, hitboxTrack, hitCycle, audioSurfaceTarget, impactPosition);
        else
            attackAudio?.NotifyHit(runtime, hitboxTrack, audioSurfaceTarget, impactPosition);
        if (strike.effects.juggle)
            ApplyJuggleToPlayer();
        CombatImpactSystem.ReportPlayerAttackImpact(transform, enemy.transform,
            runtime.Kind == PlayerAttackKind.Heavy, dealt,
            true,
            skipHitstop);
        runtime.CameraShakeReported = true;
        PlayerAttackEffectsDefinition effects = strike.effects;
        CombatReactionType reaction = GetRequestedReaction(effects);
        CombatPoiseSystem rules = CombatPoiseSystem.Instance;
        enemy.ApplyPoiseReaction(poiseHit, new CombatReactionRequest(
            reaction,
            attackerPosition,
            GetLaunchSpeed(),
            GetLaunchGravity(),
            rules.CalculateLaunchForce(dealt),
            rules.CalculateLaunchForce(dealt),
            rules.LaunchForwardsDeceleration,
            rules.JuggleLiftSpeed,
            rules.JuggleGravityMultiplier,
            rules.JuggleDuration,
            movement != null ? movement.GetJumpLaunchDuration() : .85f,
            movement != null ? movement.GetJumpLaunchHoldGravityMultiplier() : .35f
        ));
        if (poiseHit.CanReact && effects.launchUp && TryGetComponent(out PlayerSlideAttack slide))
            slide.HandleSlideLaunch(enemy);
        if (heat != null && heat.IsHeatModeActive &&
            runtime.GeneratesHeatOnHit)
            heat.AddHeat(dealt * heat.heatGeneratedPerDamageDealt);
        if (runtime.Definition.excludeFromRevolverMeter)
            combatStatus?.RegisterDamageDealtToEnemy();
        else
            combatStatus?.RegisterDamageDealtToEnemy(dealt);
        return true;
    }

    /// <summary>Aplica o dano final do golpe a objetos interativos do mundo.</summary>
    public bool ResolveUtilityTarget(PlayerAttackRuntime runtime,
        PlayerAttackDefinition strike, IPlayerAttackTarget target,
        Vector3 impactPosition, Vector3 impactDirection,
        PlayerHitboxTrackDefinition hitboxTrack, Collider impactCollider,
        bool skipHitstop = false, int delayedHitCycle = -1,
        int? contactDamage = null, float attackDamageMultiplier = 1f)
    {
        if (target == null)
            return false;

        float distanceFromPlayer = Vector3.Distance(transform.position,
            impactPosition);
        float falloffMultiplier = strike.damageFalloff != null
            ? strike.damageFalloff.Evaluate(distanceFromPlayer)
            : 1f;
        int damage = contactDamage ?? Mathf.RoundToInt(runtime.Damage *
            falloffMultiplier * attackDamageMultiplier);
        int hitCycle = !skipHitstop
            ? GetComponent<PlayerAttackAudioController>()?.GetHitCycle(hitboxTrack) ?? -1
            : delayedHitCycle;
        if (!skipHitstop && target is Component queuedTarget && queuedTarget != null &&
            CombatImpactSystem.TrySchedulePlayerImpact(transform, queuedTarget.transform,
                runtime.Kind == PlayerAttackKind.Heavy, damage, () =>
                {
                    if (this != null && queuedTarget != null)
                        ResolveUtilityTarget(runtime, strike, target, impactPosition,
                            impactDirection, hitboxTrack, impactCollider, true,
                            hitCycle, damage, attackDamageMultiplier);
                }))
        {
            runtime.GrappleTargetFound = true;
            return true;
        }
        damage = PlayerDebugToolkitHUD.ResolvePlayerDamage(damage);
        bool connected = target.ReceivePlayerAttack(damage, impactPosition,
            impactDirection);
        if (!connected)
            return false;

        runtime.HitConfirmed = true;
        Component hitObject = impactCollider != null
            ? impactCollider : target as Component;
        PlayerAttackAudioController attackAudio = GetComponent<PlayerAttackAudioController>();
        if (skipHitstop)
            attackAudio?.NotifyDeferredHit(runtime, hitboxTrack, hitCycle, hitObject, impactPosition);
        else
            attackAudio?.NotifyHit(runtime, hitboxTrack, hitObject, impactPosition);

        // Alvos interativos, como StrengthLevers, devem responder ao golpe
        // com o mesmo impacto basico de acertar uma entidade: hitstop local e
        // tremor unico por ataque. O alvo e necessariamente um Component na
        // implementacao Unity atual, mas a interface mantem a hitbox livre de
        // depender de um tipo concreto.
        if (target is Component targetComponent)
        {
            CombatImpactSystem.ReportPlayerAttackImpact(transform,
                targetComponent.transform,
                runtime.Kind == PlayerAttackKind.Heavy,
                damage,
                !runtime.CameraShakeReported,
                skipHitstop);
            runtime.CameraShakeReported = true;
        }

        if (heat != null && heat.IsHeatModeActive &&
            runtime.GeneratesHeatOnHit)
        {
            heat.AddHeat(damage * heat.heatGeneratedPerDamageDealt);
        }

        return true;
    }

    public void ApplySelfLaunchDown() =>
        movement?.BeginAerialDive(CombatPoiseSystem.Instance.LaunchForce);

    /// <summary>
    /// Aplica o impulso do player para cada impacto de Juggle confirmado,
    /// mantendo-o sincronizado com o inimigo. Consultas duplicadas no mesmo
    /// frame (por exemplo, volumes sobrepostos) contam apenas uma vez.
    /// </summary>
    public void ApplyJuggleToPlayer()
    {
        if (movement == null || lastSelfJuggleFrame == Time.frameCount)
            return;

        lastSelfJuggleFrame = Time.frameCount;

        CombatPoiseSystem rules = CombatPoiseSystem.Instance;
        movement.BeginAerialLight(rules.JuggleLiftSpeed,
            rules.JuggleGravityMultiplier, rules.JuggleDuration);
    }

    private static CombatReactionType GetRequestedReaction(
        PlayerAttackEffectsDefinition effects)
    {
        if (effects.launchUp && effects.launchForwards)
            return CombatReactionType.LaunchUpForwards;
        if (effects.launchDown) return CombatReactionType.LaunchDown;
        if (effects.launchUp) return CombatReactionType.LaunchUp;
        if (effects.launchForwards) return CombatReactionType.LaunchForwards;
        if (effects.launchBackwards) return CombatReactionType.LaunchBackwards;
        if (effects.juggle) return CombatReactionType.Juggle;
        return CombatReactionType.DefaultStagger;
    }

    private float GetLaunchSpeed() => movement != null
        ? movement.GetJumpLaunchSpeed() : 18f;
    private float GetLaunchGravity() => movement != null
        ? movement.GetJumpLaunchGravity() : -60f;
}
