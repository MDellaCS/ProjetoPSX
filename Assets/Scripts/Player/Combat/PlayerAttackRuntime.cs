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
    public readonly PlayerAttackKind Kind;
    public readonly int Damage;
    public readonly int PoiseDamage;
    public readonly float WindupDuration;
    public readonly float ActiveDuration;
    public readonly float RecoveryDuration;
    public readonly float HeatConsumed;
    public readonly float WindupActiveRotationSpeed;
    public readonly float ExtendedArmHitboxRadius;
    public readonly float ExtendedArmHitboxHeightOffset;
    public readonly float ExtendedArmHitboxDamageMultiplier;
    public readonly bool IsGrappleAttack;
    public bool HitConfirmed;
    internal bool CameraShakeReported;

    public PlayerAttackRuntime(PlayerAttackDefinition definition, PlayerHeat heat,
        float windupActiveRotationSpeed, float extendedArmHitboxRadius,
        float extendedArmHitboxHeightOffset, bool isGrappleAttack = false,
        float extendedArmDamagePercent = 100f,
        bool useBaseDamageHeatCost = false)
    {
        Definition = definition;
        Kind = definition.kind == PlayerAttackKind.Heavy || useBaseDamageHeatCost
            ? PlayerAttackKind.Heavy : PlayerAttackKind.Light;
        int damage = CombatUnitSettings.PlayerDamage(definition.baseDamage);
        int poise = Mathf.Max(0, Mathf.RoundToInt(damage * Mathf.Max(0f, definition.poiseMultiplier)));
        float timing = 1f;
        float consumed = 0f;
        if (Kind == PlayerAttackKind.Heavy && heat != null)
        {
            bool isBurnExplosion = definition.attackId == "BurnExplosion";
            PlayerHeat.HeavyAttackCharge charge = isBurnExplosion
                ? heat.CaptureBurnExplosionCharge()
                : useBaseDamageHeatCost
                    ? heat.ConsumeHeatForHeavyAttack(definition.baseDamage)
                    : heat.ConsumeHeatForHeavyAttack();
            damage = heat.CalculateHeavyDamage(damage, charge.DamageMultiplier);
            poise = heat.CalculateHeavyPoiseDamage(poise, charge.PoiseMultiplier);
            timing = 1f / Mathf.Max(.01f, Mathf.Lerp(1f, charge.DamageMultiplier, .5f));
            consumed = charge.HeatConsumed;
        }
        Damage = Mathf.Max(0, damage);
        PoiseDamage = poise;
        WindupDuration = definition.windupDuration * timing;
        ActiveDuration = definition.activeDuration *
            (useBaseDamageHeatCost ? timing : 1f);
        RecoveryDuration = definition.recoveryDuration * timing;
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
