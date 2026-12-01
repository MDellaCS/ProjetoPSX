using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerCombatStatus", fileName = "PlayerCombatStatusSettings")]
public sealed class PlayerCombatStatusSettings : ScriptableObject
{
    [Tooltip("Tempo em segundos que o player permanece em combate depois do ultimo aggro, dano causado ou dano recebido.")]
    [Min(0f)] public float combatTimerDuration = 5f;
}
