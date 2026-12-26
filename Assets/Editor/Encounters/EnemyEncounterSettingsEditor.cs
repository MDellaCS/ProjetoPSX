using UnityEditor;

[CustomEditor(typeof(EnemyEncounterSettings))]
[CanEditMultipleObjects]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class EnemyEncounterSettingsEditor : PlayerSettingsEditor
{
    private static readonly Group[] groups =
    {
        new Group("Conclusao", "completionDelayAfterLastEnemyDeath", "slowMotionOnLastDefeat", "ignoreAttackDuration"),
    };
    protected override Group[] Groups => groups;
}
