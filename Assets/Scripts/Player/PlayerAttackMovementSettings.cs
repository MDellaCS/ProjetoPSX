using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerAttackMovement", fileName = "PlayerAttackMovementSettings")]
public sealed class PlayerAttackMovementSettings : ScriptableObject
{
    [Tooltip("Espaco minimo entre o jogador e o inimigo travado ao avancar durante um ataque, em metros.")]
    [Min(0f)] public float lockOnAttackStopDistance = .15f;
}
