using UnityEditor;

[CustomEditor(typeof(CameraFollowSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraFollowSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Alvo e prioridade", "targetHeightOffsetPercent", "gameplayCameraPriority"),
        new Group("Controle da camera", "horizontalMouseSensitivity", "gamepadLookSpeed", "lockCursorOnStart"),
        new Group("Acompanhamento", "followSmoothTime", "teleportSnapDistance"),
        new Group("Colisao", "cinemachineCollisionLayers", "collisionRadius", "collisionInSmoothTime", "collisionOutSmoothTime"),
    };
    protected override Group[] Groups => groups;
}

[CustomEditor(typeof(CameraGameplayEffectsSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraGameplayEffectsSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Combate", "combatDistanceOffset", "combatPitchOffset", "combatBlendTime"),
        new Group("Transicao do Heat", "positiveHeatEffectsCurve", "heatBlendTime"),
        new Group("Blur periferico", "maximumHeatPeripheralBlur"),
        new Group("Cores termicas", "maximumHeatTemperature", "maximumHeatSaturation", "maximumHeatContrast"),
    };
    protected override Group[] Groups => groups;
}

