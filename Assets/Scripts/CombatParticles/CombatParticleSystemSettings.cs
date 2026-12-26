using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/CombatParticleSystem", fileName = "CombatParticleSystemSettings")]
public sealed class CombatParticleSystemSettings : ScriptableObject
{
    [Tooltip("Numero maximo de particulas visuais simultaneas. As mais antigas sao reutilizadas ao atingir o limite.")]
    [Min(1)] [SerializeField] internal int maximumVisualParticles = 192;
    [Tooltip("Layers que representam chao e paredes. Particulas so colidem com Colliders nestas layers.")]
    [SerializeField] internal LayerMask worldCollisionLayers = ~0;
    [Header("Currency Gore")]
    [Tooltip("Material opcional dos fragmentos de gore que carregam currency. Vazio usa um material dourado gerado pelo sistema.")]
    [SerializeField] internal Material currencyGoreVisualMaterial;
    [Tooltip("Multiplica o tempo de vida normal dos fragmentos que carregam currency.")]
    [Min(1f)] [SerializeField] internal float currencyGoreLifetimeMultiplier = 5f;
    [Tooltip("Tempo de vida minimo, em segundos, de um fragmento que carrega currency.")]
    [Min(0f)] [SerializeField] internal float minimumCurrencyGoreLifetime = 12f;
    [Header("Desaparecimento dos Fragmentos")]
    [Tooltip("Perfil de fade unico usado por todas as particulas e partes do corpo. Vazio usa 0,5 s extras de fade linear.")]
    [SerializeField] internal CombatFadeProfile fadeProfile;
    [Tooltip("Obsoleto: o fade agora vem do Fade Profile. Mantido apenas para preservar o valor serializado.")]
    [HideInInspector] [SerializeField] internal float particleFadeStartRemainingPercent = 25f;
    [Tooltip("Porcentagem restante do tempo de vida da currency em que ela comeca a piscar na primeira velocidade.")]
    [Range(0f, 100f)] [SerializeField] internal float currencyBlinkStartRemainingPercent = 30f;
    [Tooltip("Porcentagem restante do tempo de vida da currency em que ela troca para a piscada mais rapida.")]
    [Range(0f, 100f)] [SerializeField] internal float currencyFastBlinkStartRemainingPercent = 10f;
    [Tooltip("Quantidade de piscadas por segundo da currency no primeiro estagio de aviso.")]
    [Min(0f)] [SerializeField] internal float currencyBlinkFrequency = 3f;
    [Tooltip("Quantidade de piscadas por segundo da currency no estagio final antes de desaparecer.")]
    [Min(0f)] [SerializeField] internal float currencyFastBlinkFrequency = 9f;

    private void OnValidate()
    {
        currencyGoreLifetimeMultiplier = Mathf.Max(1f,
            currencyGoreLifetimeMultiplier);
        minimumCurrencyGoreLifetime = Mathf.Max(0f,
            minimumCurrencyGoreLifetime);
        currencyBlinkStartRemainingPercent = Mathf.Clamp(
            currencyBlinkStartRemainingPercent, 0f, 100f);
        currencyFastBlinkStartRemainingPercent = Mathf.Clamp(
            currencyFastBlinkStartRemainingPercent, 0f,
            currencyBlinkStartRemainingPercent);
        currencyBlinkFrequency = Mathf.Max(0f, currencyBlinkFrequency);
        currencyFastBlinkFrequency = Mathf.Max(0f,
            currencyFastBlinkFrequency);
    }
}
