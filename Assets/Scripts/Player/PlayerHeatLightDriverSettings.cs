using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerHeatLightDriver", fileName = "PlayerHeatLightDriverSettings")]
public sealed class PlayerHeatLightDriverSettings : ScriptableObject
{
    [Tooltip("Multiplicador de intensidade com Heat zero; permite manter um brilho residual.")]
    [Min(0f)] public float minimumIntensityMultiplier = .65f;
    [Tooltip("Multiplicador adicional de intensidade ao atingir o Heat maximo.")]
    [Min(0f)] public float maximumIntensityMultiplier = 1.5f;
    [Tooltip("Alcance relativo da luz com Heat zero.")]
    [Min(0f)] public float minimumRangeMultiplier = .75f;
    [Tooltip("Alcance relativo da luz ao atingir o Heat maximo.")]
    [Min(0f)] public float maximumRangeMultiplier = 1.25f;
    [Tooltip("Tempo em segundos para a luz acompanhar mudancas de Heat. Zero aplica imediatamente.")]
    [Min(0f)] public float responseTime = .2f;
    [Tooltip("Quanto a intensidade pulsa no Heat maximo. Zero desativa a pulsacao.")]
    [Range(0f, .5f)] public float maximumHeatPulse = .06f;
    [Tooltip("Velocidade da pulsacao em ciclos por segundo.")]
    [Min(0f)] public float pulseFrequency = 1.5f;
}
