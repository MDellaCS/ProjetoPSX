using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Settings/PlayerSlopeSettings", fileName = "PlayerSlopeSettings")]
public sealed class PlayerSlopeSettings : ScriptableObject
{
    [Tooltip("Inclinacao maxima, em graus, que o jogador consegue subir caminhando. Acima dela, ele escorrega.")]
    [Range(0f, 89f)] public float maximumWalkableSlope = 60f;
    [Tooltip("Aceleracao adicional do Slide em uma descida.")]
    [Min(0f)] public float slideSlopeAcceleration = 30f;
    [Tooltip("Aceleracao que puxa o jogador para baixo em inclinacoes acima do limite.")]
    [Min(0f)] public float steepSlopeSlideAcceleration = 45f;
    [Tooltip("Velocidade maxima ao escorregar automaticamente por uma inclinacao acima do limite.")]
    [Min(0f)] public float steepSlopeMaximumSlideSpeed = 15f;
}
