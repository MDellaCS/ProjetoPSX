using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Camera/Gameplay Effects Settings", fileName = "CameraGameplayEffectsSettings")]
public sealed class CameraGameplayEffectsSettings : ScriptableObject
{
    [Tooltip("Metros somados a distancia base da camera enquanto o player esta em combate. Use valor negativo para aproximar.")]
    public float combatDistanceOffset = 1.15f;
    [Tooltip("Graus somados ao Pitch da camera enquanto o player esta em combate. Valores positivos mostram o player mais de cima.")]
    public float combatPitchOffset = 10f;
    [Tooltip("Tempo de transicao para entrar e sair do enquadramento de combate.")]
    [Min(0f)] public float combatBlendTime = .75f;
    [Tooltip("Controla a intensidade do blur e do ajuste termico de cores conforme o Heat positivo. X e o Heat normalizado (0 a 1); Y e a intensidade dos efeitos, limitada entre 0 e 1.")]
    public AnimationCurve positiveHeatEffectsCurve =
        AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Tempo de suavizacao das mudancas de intensidade do blur e do ajuste termico de cores.")]
    [Min(0f)] public float heatBlendTime = .2f;
    [Tooltip("Forca maxima do blur periferico no Heat positivo. Zero desliga o efeito; valores maiores desfocam mais os cantos.")]
    [Range(0f, 8f)] public float maximumHeatPeripheralBlur = 1f;
    [Tooltip("Temperatura adicionada ao valor base do Volume na intensidade maxima do Heat. Valores positivos deixam a imagem mais quente.")]
    [Range(-100f, 100f)] public float maximumHeatTemperature = 35f;
    [Tooltip("Saturacao adicionada ao valor base do Volume na intensidade maxima do Heat.")]
    [Range(-100f, 100f)] public float maximumHeatSaturation = 8f;
    [Tooltip("Contraste adicionado ao valor base do Volume na intensidade maxima do Heat.")]
    [Range(-100f, 100f)] public float maximumHeatContrast = 8f;
    private void OnValidate()
    {
        if (positiveHeatEffectsCurve == null ||
            positiveHeatEffectsCurve.length == 0)
        {
            positiveHeatEffectsCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }
}
