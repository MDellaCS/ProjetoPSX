using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public abstract class PlayerSettingsEditor : Editor
{
    protected struct Group
    {
        public readonly string title;
        public readonly string[] fields;
        public Group(string title, params string[] fields)
        {
            this.title = title;
            this.fields = fields;
        }
    }

    protected abstract Group[] Groups { get; }
    private readonly Dictionary<string, bool> expanded = new();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

        foreach (Group group in Groups)
        {
            if (!expanded.TryGetValue(group.title, out bool open))
                open = true;
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, group.title);
            EditorGUILayout.EndFoldoutHeaderGroup();
            expanded[group.title] = open;
            if (!open) continue;
            EditorGUI.indentLevel++;
            foreach (string field in group.fields)
            {
                SerializedProperty property = serializedObject.FindProperty(field);
                if (property != null) EditorGUILayout.PropertyField(property, true);
            }
            EditorGUI.indentLevel--;
        }
        serializedObject.ApplyModifiedProperties();
    }
}

[CustomEditor(typeof(PlayerMovementSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerMovementSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Escada", "ladderCollisionRadiusMultiplier"),
        new Group("Caminhada", "speed", "acceleration", "releaseDeceleration", "reverseDeceleration", "momentumDeceleration", "rotationSpeed"),
        new Group("Impulso durante ataque", "attackMomentumDeceleration"),
        new Group("Agachar", "crouchSpeedMultiplier", "crouchingHeightMultiplier", "crouchingRadiusPercentOfHeight", "standingClearanceMask", "standingClearancePadding"),
        new Group("Deslizar", "slideStartSpeedPercent", "slideEndSpeed", "slideFriction", "steeringStrength"),
        new Group("Inclinacoes", "slopeSettings"),
        new Group("Gravidade", "gravity", "terminalFallSpeed"),
        new Group("Pulo", "jumpHeight", "coyoteTime", "jumpDuration", "jumpHoldGravityMultiplier"),
        new Group("Dash", "dashDuration"),
        new Group("Movimento no ar", "airControl", "airMaxSpeedMultiplier", "airDrag"),
        new Group("Interacao com inimigos", "enemyHeadSeparationSpeed", "interactionWeight"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerAnimationPresenterSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerAnimationPresenterSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Animacao de movimento", "moveSpeedThreshold"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerAttackMovementSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerAttackMovementSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Avanco do ataque", "lockOnAttackStopDistance"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerCombatStatusSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerCombatStatusSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Estado de combate", "combatTimerDuration"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerRevolverShotSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerRevolverShotSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Carga do Revolver Meter", "meterMaximum", "meterPerDamageDealt", "fullChargeFireDelay"),
        new Group("Disparo", "range", "hitMask", "piercingDistance"),
        new Group("Sons", "shotSound", "enemyHitSound", "meterFullSound", "meter20PercentSound", "meter40PercentSound", "meter60PercentSound", "meter80PercentSound"),
        new Group("Assistencia de mira", "centerAimRadius", "centerAimWeight", "targetRefreshInterval"),
        new Group("Definicao do ataque", "attackDefinition"),
        new Group("Depuracao", "gizmoLineWidth"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerCurrencyWalletSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerCurrencyWalletSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Coleta", "collectRadius", "playerCurrencyCenterHeightOffset"),
        new Group("Atracao", "attractionRadius", "attractionDelay", "attractionAcceleration", "attractionAccelerationRampDuration", "attractionAccelerationCurve", "maximumAttractionSpeed"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerHealthSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerHealthSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Recursos", "resourceMode", "pityMechanic", "maxHealth", "maxVitalOil", "allowVitalOilRecovery"),
        new Group("Poise", "maxPoise"),
        new Group("Light Stagger", "lightStaggerDuration", "lightStaggerDistance", "lightStaggerPushDuration"),
        new Group("Heavy Stagger", "heavyStaggerDuration", "heavyStaggerDistance", "heavyStaggerPushDuration", "heavyStaggerMinimumDurationPercent"),
        new Group("Reacoes permitidas", "canBeLaunchedUp", "canBeLaunchedDown", "canBeLaunchedForwards", "canBeJuggled"),
        new Group("Particulas", "damageParticleProfile", "deathParticleProfile", "particleCountMultiplier", "bodyPartProfile"),
        new Group("Debug - Carga F7", "debugChargeMinDamage", "debugChargeMaxDamage", "debugChargeMinKnockback", "debugChargeMaxKnockback", "debugChargeLaunchThreshold", "debugChargeMaxSeconds"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerHeatLightDriverSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerHeatLightDriverSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Intensidade e alcance", "minimumIntensityMultiplier", "maximumIntensityMultiplier", "minimumRangeMultiplier", "maximumRangeMultiplier", "responseTime"),
        new Group("Pulsacao", "maximumHeatPulse", "pulseFrequency"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerHeatSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerHeatSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Capacidade de Heat", "maxHeat"),
        new Group("Ataques Heavy: tempos", "heavyWindupTimingEfficiency", "heavyActiveTimingEfficiency", "heavyRecoveryTimingEfficiency", "heavyTimingEfficiencyByHeatNotch"),
        new Group("Dano recebido", "receivedDamageScaling", "receivedDamageMultiplierPerNotch"),
        new Group("Resfriamento passivo", "passiveHeatCoolingAfterGainDelay", "initialPassiveHeatCoolingPerSecond", "finalPassiveHeatCoolingPerSecond", "passiveHeatCoolingRampDuration", "passiveHeatCoolingRampExponent"),
        new Group("Burn", "burnPreExplosionDuration", "burnInitialStunDuration", "burningDuration", "burningHeatDescentCurve", "burnFinalStunDuration", "burnMovementSpeedMultiplier"),
        new Group("Explosao de Burn", "burnExplosionAttack"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerHitboxControllerSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerHitboxControllerSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Colisao dos ataques", "hitboxQueryMask"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerInputBufferSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerInputBufferSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Buffer de comandos", "bufferDuration"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerLockOnSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerLockOnSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Alcance", "acquisitionRange", "lossRange"),
        new Group("Troca de alvo", "stickDeadZone", "switchInterval", "mouseThreshold", "mouseProgressInterval", "mouseMinimumProgress"),
        new Group("Mira e camera", "magnetismSpeed", "inputAngleLimit", "cameraTargetWeight"),
        new Group("Sons", "lockOnStartSound", "lockOnStartVolume", "lockOnEndSound", "lockOnEndVolume", "lockOnSwitchSound", "lockOnSwitchVolume"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerSlopeSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSlopeSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Limite para caminhar", "maximumWalkableSlope"),
        new Group("Deslizes em rampas", "slideSlopeAcceleration", "steepSlopeSlideAcceleration", "steepSlopeMaximumSlideSpeed"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerSlideAttackSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSlideAttackSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Ataque de slide", "minimumSlideSpeed", "launchedEnemyCollisionIgnoreDuration", "launchForwardConversion"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerSwingControllerSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSwingControllerSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Comandos", "releaseOnJump"),
        new Group("Selecao de ancora", "minimumAnchorHeight", "cameraViewportMargin", "obstructionMask", "anchorSurfaceTolerance"),
        new Group("Gizmos", "debugGizmoRadius"),
        new Group("Movimento", "swingCycleDuration", "swingFigureEightOpening", "swingMotionCurve", "jumpReleaseForwardForce", "detachOnWorldCollision"),
        new Group("Entrada no percurso", "swingEntryPathWeight"),
        new Group("Rotacao", "faceSwingDirection", "swingRotationSpeed"),
        new Group("Corda", "ropeAttachOffset", "ropeWidth", "ropeColor"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerLockOnSpotlightSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerLockOnSpotlightSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Transicao", "transitionDuration", "transitionCurve", "fadeDuration"),
        new Group("Acompanhamento", "followDelay", "imprecisionAmplitude", "imprecisionFrequency", "switchPreviewDistance"),
        new Group("Luz", "lightColor", "lightIntensity", "lightHeight", "lightRange", "coneAngle", "beamOpacity"),
        new Group("Escurecimento", "darkness", "edgeSoftness"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerLocalLightEmitterSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerLocalLightEmitterSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Perfil", "profile"),
        new Group("Posicao e rotacao", "positionOffset", "rotationOffset"),
        new Group("Intensidade e previa", "intensityMultiplier", "previewFlickerInEditor"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(PlayerLocalLightEmitter))]
[CanEditMultipleObjects]
public sealed class PlayerLocalLightEmitterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("settings"));
        serializedObject.ApplyModifiedProperties();
    }
}

