using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/CombatPoiseSystem", fileName = "CombatPoiseSystemSettings")]
public sealed class CombatPoiseSystemSettings : ScriptableObject
{
    [Header("Global Poise Regeneration")]
    [Tooltip("Tempo sem receber qualquer golpe antes de o Poise poder comecar a regenerar.")]
    [Min(0f)] [SerializeField] internal float poiseRegenDelay = 3f;
    [Tooltip("Porcentagem do Poise maximo regenerada por segundo. Ex.: 0.05 regenera 5% por segundo.")]
    [Min(0f)] [SerializeField] internal float poiseRegenMaxPercentPerSecond = .05f;
    [Tooltip("Quantidade fixa de Poise regenerada por segundo, somada a parcela percentual.")]
    [Min(0f)] [SerializeField] internal float poiseRegenFlatPerSecond = 5f;

    [Header("Global Launch Forwards e Down")]
    [Tooltip("Forca base dos lancamentos para frente e para baixo. O dano ajusta o resultado suavemente ao redor deste valor; zero desativa o impulso.")]
    [Min(0f)] [SerializeField] internal float launchForce = 40f;

    [Tooltip("Percentual da forca base usado como limite inferior para golpes de dano baixo. Ex.: 75 usa 75% da forca.")]
    [Min(0f)] [SerializeField] internal float minimumLaunchForcePercent = 75f;
    [Tooltip("Percentual da forca base usado como limite superior para golpes de dano alto. Valores abaixo do minimo sao tratados como iguais ao minimo.")]
    [Min(0f)] [SerializeField] internal float maximumLaunchForcePercent = 125f;
    [Tooltip("Velocidade horizontal perdida por segundo durante o lancamento para frente ou para tras. Valores maiores fazem o movimento parar mais rapido.")]
    [Min(.01f)] [SerializeField] internal float launchForwardsDeceleration = 160f;

    // Preservados para nao descartar dados de configuracoes anteriores.
    [HideInInspector] [SerializeField] internal float launchForwardsForcePerDamageDealt = .42f;
    [HideInInspector] [SerializeField] internal float minimumLaunchForce = 8f;
    [HideInInspector] [SerializeField] internal float maximumLaunchForce = 35f;
    [Header("Impactos e Splats Globais")]
    [Tooltip("Velocidade relativa minima para uma colisao causar dano, Poise e Stagger. Vale para parede, chao e inimigos arremessados.")]
    [Min(0f)] [SerializeField] internal float minimumImpactSpeed = 10f;
    [Tooltip("Dano causado por cada unidade de intensidade de impacto calculada pela massa e velocidade relativa.")]
    [Min(0f)] [SerializeField] internal float impactDamagePerIntensity = 15f;
    [Tooltip("Poise causado por cada unidade de intensidade de impacto calculada pela massa e velocidade relativa.")]
    [Min(0f)] [SerializeField] internal float impactPoisePerIntensity = 20f;
    [Tooltip("Intervalo global, por inimigo, entre aplicacoes de dano e Poise por colisao. Durante a protecao a fisica, o deslocamento e o stagger do impacto continuam funcionando normalmente.")]
    [Min(0f)] [SerializeField] internal float enemyCollisionDamageProtectionDuration = .5f;
    [Tooltip("Tempo de Stagger aplicado apos um Wall Splat ou Floor Splat. Colisoes entre inimigos usam a reacao de Poise normal.")]
    [Min(0f)] [SerializeField] internal float staticImpactStunDuration = 3f;
    [Tooltip("Camadas que contam como superficies estaticas para Wall Splat. O chao usa a mesma fisica ao pousar apos um Launch.")]
    [SerializeField] internal LayerMask staticImpactLayers = ~0;

    [Header("Global Aerial Reactions")]
    [Tooltip("Velocidade vertical aplicada ao manter um alvo em Juggle.")]
    [Min(0f)] [SerializeField] internal float juggleLiftSpeed = 2f;
    [Tooltip("Multiplicador temporario de gravidade usado durante Juggle.")]
    [Range(0f, 1f)] [SerializeField] internal float juggleGravityMultiplier = .3f;
    [Tooltip("Duracao da gravidade modificada aplicada por cada Juggle.")]
    [Min(0f)] [SerializeField] internal float juggleDuration = .2f;

}
