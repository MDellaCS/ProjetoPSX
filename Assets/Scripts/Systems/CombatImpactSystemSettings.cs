using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/CombatImpactSystem", fileName = "CombatImpactSystemSettings")]
public sealed class CombatImpactSystemSettings : ScriptableObject
{
    public enum DamageShakeScaling { Linear, Quadratic, Cubic, Exponential }

    [Header("Duracao do tremor")]
    [Tooltip("Duracao em segundos reais do tremor causado por um ataque leve do jogador.")]
    [Min(0f)] [SerializeField] internal float lightShakeDuration = .015f;
    [Tooltip("Duracao em segundos reais do tremor causado por um ataque pesado, dano recebido ou impacto contra o cenario.")]
    [Min(0f)] [SerializeField] internal float heavyShakeDuration = .1f;

    [Header("Global Camera Shake")]
    [Tooltip("Curva global do impacto. X=0 e o inicio do shake; X=1 e o fim.")]
    [SerializeField] internal AnimationCurve impactShakeIntensity =
        AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [Tooltip("Dano efetivamente causado que atinge a intensidade maxima de tremor. Danos menores escalam proporcionalmente.")]
    [Min(1f)] [SerializeField] internal float damageForMaximumShake = 500f;
    [Tooltip("Deslocamento maximo da camera quando o dano de referencia e atingido.")]
    [Min(0f)] [SerializeField] internal float maximumShakeDistance = .25f;
    [Tooltip("Rotacao maxima de Yaw causada pelo golpe quando o dano de referencia e atingido.")]
    [Min(0f)] [SerializeField] internal float maximumShakeYaw = 4f;

    [Tooltip("Como o dano escala a intensidade do tremor ate o valor maximo. Exponencial usa o expoente configurado abaixo.")]
    [SerializeField] internal DamageShakeScaling damageShakeScaling = DamageShakeScaling.Linear;
    [Tooltip("Expoente usado pelo modo Exponencial: 1 e linear; valores maiores concentram a intensidade em danos altos.")]
    [Min(.01f)] [SerializeField] internal float shakeDamageExponent = 1.5f;
    [Tooltip("Variacao aleatoria da intensidade entre impactos. 0,1 varia a intensidade em ate 10 por cento.")]
    [Range(0f, 1f)] [SerializeField] internal float shakeAmplitudeVariation = .1f;
    [Tooltip("Desvio aleatorio em graus da direcao horizontal do tremor em cada impacto.")]
    [Range(0f, 180f)] [SerializeField] internal float shakeDirectionVariation = 8f;
    [Tooltip("Quantidade de oscilacao adicional durante o tremor. Zero preserva somente a curva de intensidade.")]
    [Range(0f, 1f)] [SerializeField] internal float shakeOscillation = .25f;
    [Tooltip("Frequencia em oscilacoes por segundo da variacao adicional durante o tremor.")]
    [Min(0f)] [SerializeField] internal float shakeOscillationFrequency = 12f;

}
