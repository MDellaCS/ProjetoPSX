using UnityEngine;
using UnityEngine.InputSystem;
using System;

[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerCombatStatus : MonoBehaviour
{
    /// <summary>Dano de vida realmente aplicado por um ataque do jogador.</summary>
    public event Action<int> DamageDealtToEnemy;
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerCombatStatusSettings settings;
    private PlayerCombatStatusSettings Settings => settings != null ? settings : DefaultSettings;
    private static PlayerCombatStatusSettings defaultSettings;
    private static PlayerCombatStatusSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerCombatStatusSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    private enum DebugOverride { Neutral, ForceInCombat, ForceOutOfCombat }

    private float combatTimerDuration => Settings.combatTimerDuration;
    private float combatTimer;
    private bool hasAggroedEnemies;
    private DebugOverride debugOverride;

    public bool HasAggroedEnemies => hasAggroedEnemies;
    public float CombatTimer => combatTimer;
    public bool IsCombatStateForced => debugOverride != DebugOverride.Neutral;
    public bool IsForcedInCombat => debugOverride == DebugOverride.ForceInCombat;
    public bool IsOutOfCombat => debugOverride switch
    {
        DebugOverride.ForceInCombat => false,
        DebugOverride.ForceOutOfCombat => true,
        _ => !hasAggroedEnemies && combatTimer <= 0f
    };

    private void Update()
    {
        hasAggroedEnemies = EnemyBase.IsAnyEnemyAggroedOn(transform);
        if (hasAggroedEnemies || EnemyEncounter.IsPlayerInActiveEncounter(transform))
            combatTimer = combatTimerDuration;
        else
            combatTimer = Mathf.Max(0f, combatTimer - Time.deltaTime);
    }

    public void RegisterDamageDealtToEnemy() => combatTimer = combatTimerDuration;
    public void RegisterDamageDealtToEnemy(int damageDealt)
    {
        RegisterDamageDealtToEnemy();
        if (damageDealt > 0)
            DamageDealtToEnemy?.Invoke(damageDealt);
    }
    public void RegisterDamageTakenFromEnemy() => combatTimer = combatTimerDuration;

    public void ResetForNewGame()
    {
        combatTimer = 0f;
        hasAggroedEnemies = false;
        debugOverride = DebugOverride.Neutral;
    }

    public void DebugCycleCombatOverride()
    {
        if (!Debug.isDebugBuild) return;
        debugOverride = debugOverride switch
        {
            DebugOverride.Neutral => DebugOverride.ForceInCombat,
            DebugOverride.ForceInCombat => DebugOverride.ForceOutOfCombat,
            _ => DebugOverride.Neutral
        };
    }
}

