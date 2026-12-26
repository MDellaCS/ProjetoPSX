using UnityEngine;

public enum PlayerAttackPhase { None, Windup, Active, Recovery }

public sealed class PlayerAttackRuntime
{
    private System.Collections.Generic.HashSet<(int group, int cycle)> deferredHitSounds;
    internal bool MarkDeferredHitSound(int group, int cycle)
    {
        deferredHitSounds ??= new System.Collections.Generic.HashSet<(int, int)>();
        return deferredHitSounds.Add((group, cycle));
    }

    public readonly PlayerAttackDefinition Definition;
    public PlayerAttackKind Kind { get; private set; }
    public int Damage { get; private set; }
    public int PoiseDamage { get; private set; }
    public float WindupDuration { get; private set; }
    public float ActiveDuration { get; private set; }
    public float RecoveryDuration { get; private set; }
    public float HeatConsumed { get; private set; }
    public bool GeneratesHeatOnHit { get; private set; }
    public float WindupActiveRotationSpeed { get; private set; }
    public readonly float ExtendedArmHitboxRadius;
    public readonly float ExtendedArmHitboxHeightOffset;
    public readonly float ExtendedArmHitboxDamageMultiplier;
    public readonly bool IsGrappleAttack;
    // Grapple: ha um acerto aguardando o hitstop (HitConfirmed ainda falso).
    internal bool GrappleTargetFound;
    // O jogador pediu para cancelar este ataque (dash, pulo, esquiva...).
    internal bool CancelRequested;
    public bool HitConfirmed;
    internal bool CameraShakeReported;

    public bool PromoteToHeavy(PlayerHeat heat, float rotationSpeed,
        float heatCostMultiplier)
    {
        if (Kind == PlayerAttackKind.Heavy || Definition.kind == PlayerAttackKind.Heavy)
            return false;

        Kind = PlayerAttackKind.Heavy;
        GeneratesHeatOnHit = false;
        int damage = CombatUnitSettings.PlayerDamage(Definition.baseDamage);
        int poise = Mathf.Max(0, Mathf.RoundToInt(damage *
            Mathf.Max(0f, Definition.poiseMultiplier)));
        if (heat != null)
        {
            PlayerHeat.HeavyAttackCharge charge = heat.ConsumeHeatForHeavyAttack(
                Definition.baseDamage, heatCostMultiplier);
            damage = heat.CalculateHeavyDamage(damage, charge.DamageMultiplier);
            poise = heat.CalculateHeavyPoiseDamage(poise, charge.PoiseMultiplier);
            WindupDuration = Definition.windupDuration * charge.TimingMultiplier;
            ActiveDuration = Definition.activeDuration * charge.ActiveTimingMultiplier;
            RecoveryDuration = Definition.recoveryDuration * charge.RecoveryTimingMultiplier;
            HeatConsumed = charge.HeatConsumed;
        }
        Damage = Mathf.Max(0, damage);
        PoiseDamage = poise;
        WindupActiveRotationSpeed = Mathf.Max(0f, rotationSpeed);
        return true;
    }

    public PlayerAttackRuntime(PlayerAttackDefinition definition, PlayerHeat heat,
        float windupActiveRotationSpeed, float extendedArmHitboxRadius,
        float extendedArmHitboxHeightOffset, bool isGrappleAttack = false,
        float extendedArmDamagePercent = 100f,
        bool useBaseDamageHeatCost = false,
        float heatCostMultiplier = 1f)
    {
        Definition = definition;
        GeneratesHeatOnHit = !useBaseDamageHeatCost && definition.generatesHeatOnHit;
        Kind = definition.kind == PlayerAttackKind.Heavy || useBaseDamageHeatCost
            ? PlayerAttackKind.Heavy : PlayerAttackKind.Light;
        int damage = CombatUnitSettings.PlayerDamage(definition.baseDamage);
        int poise = Mathf.Max(0, Mathf.RoundToInt(damage * Mathf.Max(0f, definition.poiseMultiplier)));
        float timing = 1f;
        float activeTiming = 1f;
        float recoveryTiming = 1f;
        float consumed = 0f;
        if (Kind == PlayerAttackKind.Heavy && heat != null)
        {
            bool isBurnExplosion = definition.attackId == "BurnExplosion";
            PlayerHeat.HeavyAttackCharge charge = isBurnExplosion
                ? heat.CaptureBurnExplosionCharge()
                : useBaseDamageHeatCost
                    ? heat.ConsumeHeatForHeavyAttack(definition.baseDamage,
                        heatCostMultiplier)
                    : heat.ConsumeHeatForHeavyAttack();
            damage = heat.CalculateHeavyDamage(damage, charge.DamageMultiplier);
            poise = heat.CalculateHeavyPoiseDamage(poise, charge.PoiseMultiplier);
            timing = charge.TimingMultiplier;
            activeTiming = charge.ActiveTimingMultiplier;
            recoveryTiming = charge.RecoveryTimingMultiplier;
            consumed = charge.HeatConsumed;
        }
        Damage = Mathf.Max(0, damage);
        PoiseDamage = poise;
        WindupDuration = definition.windupDuration * timing;
        ActiveDuration = definition.activeDuration * activeTiming;
        RecoveryDuration = definition.recoveryDuration * recoveryTiming;
        HeatConsumed = consumed;
        WindupActiveRotationSpeed = Mathf.Max(0f,
            windupActiveRotationSpeed);
        ExtendedArmHitboxRadius = Mathf.Max(.01f, extendedArmHitboxRadius);
        ExtendedArmHitboxHeightOffset = extendedArmHitboxHeightOffset;
        ExtendedArmHitboxDamageMultiplier =
            Mathf.Clamp(extendedArmDamagePercent, 0f, 100f) / 100f;
        IsGrappleAttack = isGrappleAttack;
    }
}
