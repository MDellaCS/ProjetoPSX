using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerSlideAttack", fileName = "PlayerSlideAttackSettings")]
public sealed class PlayerSlideAttackSettings : ScriptableObject
{
    [Tooltip("Velocidade horizontal minima para a hitbox do Slide ficar ativa.")]
    [Min(0f)] public float minimumSlideSpeed = 12f;
    [Tooltip("Tempo em que o player atravessa apenas o inimigo que o Slide acabou de lancar.")]
    [Min(0f)] public float launchedEnemyCollisionIgnoreDuration = .15f;
    [Tooltip("Converte a velocidade atual do Slide em impulso horizontal para o inimigo lancado.")]
    [Min(0f)] public float launchForwardConversion = 0f;
}
