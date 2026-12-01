using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerAnimationPresenter", fileName = "PlayerAnimationPresenterSettings")]
public sealed class PlayerAnimationPresenterSettings : ScriptableObject
{
    [Tooltip("Velocidade minima para apresentar a animacao de movimento.")]
    [Min(0f)] public float moveSpeedThreshold = .1f;
}
