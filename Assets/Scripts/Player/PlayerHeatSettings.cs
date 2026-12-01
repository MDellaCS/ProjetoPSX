using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerHeat", fileName = "PlayerHeatSettings")]
public sealed class PlayerHeatSettings : ScriptableObject, ISerializationCallbackReceiver
{
    [Tooltip("Limite positivo inicial de Heat, antes dos upgrades. Cada 10 Heat equivale a um notch de poder; Carga adiciona capacidade acima deste limite.")]
    [Min(1f)] public float maxHeat = 100f;
    [Tooltip("Formato do aumento de dano causado por pesados conforme os notches de Heat. Linear usa n, quadratico n ao quadrado, cubico n ao cubo e exponencial 2 elevado a n menos 1.")]
    public PlayerHeat.DamageScalingMode dealtDamageScaling = PlayerHeat.DamageScalingMode.Linear;
    [Tooltip("Coeficiente do aumento de dano causado por ataques pesados. Multiplica o resultado do modo de escalonamento escolhido; no modo linear, 0,5 resulta em 2x com dois notches.")]
    [InspectorName("Dano causado por notch")]
    [Min(0f)] public float damageMultiplierPerNotch = .5f;
    [Tooltip("Formato do aumento de dano recebido conforme os notches de Heat. Linear usa n, quadratico n ao quadrado, cubico n ao cubo e exponencial 2 elevado a n menos 1.")]
    public PlayerHeat.DamageScalingMode receivedDamageScaling = PlayerHeat.DamageScalingMode.Linear;
    [Tooltip("Coeficiente do aumento de dano recebido. Multiplica o resultado do modo de escalonamento escolhido; no modo linear, 0,5 resulta em 2x com dois notches.")]
    [InspectorName("Dano recebido por notch")]
    [Min(0f)] public float receivedDamageMultiplierPerNotch = -1f;
    [Tooltip("Heat gerado por cada ponto de dano realmente retirado da vida do inimigo por um ataque leve marcado para gerar Heat.")]
    [Min(0f)] public float heatGeneratedPerDamageDealt = .3f;
    [Tooltip("Tempo minimo desde o ultimo ganho de Heat, ou desde sair de combate, antes que o resfriamento passivo possa comecar. Enquanto em combate, este tempo fica travado e nao comeca a contar.")]
    [Min(0f)] public float passiveHeatCoolingAfterGainDelay = 3f;
    [Tooltip("Heat removido por segundo no inicio do resfriamento, apos o Start Delay.")]
    [Min(0f)] public float initialPassiveHeatCoolingPerSecond = .2f;
    [Tooltip("Heat removido por segundo quando a rampa de resfriamento chega ao fim.")]
    [Min(0f)] public float finalPassiveHeatCoolingPerSecond = 18f;
    [Tooltip("Tempo fora de combate para a taxa de resfriamento ir do valor Initial ate o Final.")]
    [Min(0f)] public float passiveHeatCoolingRampDuration = 15f;
    [Tooltip("Formato da aceleracao da rampa. Valores maiores mantem o resfriamento fraco por mais tempo e aceleram perto do final.")]
    [Min(.01f)] public float passiveHeatCoolingRampExponent = 1.4f;
    [Tooltip("Tempo de Pre-Explosion em que o player pode apenas andar lentamente antes de explodir.")]
    [Min(0f)] public float burnPreExplosionDuration = 1.5f;
    [Tooltip("Duracao do stun completo causado pela propria explosao de Burn.")]
    [Min(0f)] public float burnInitialStunDuration = 3f;
    [Tooltip("Duracao do Burn depois da explosao. Durante esse tempo o player anda lentamente e perde Heat ate o alvo final.")]
    [Min(0f)] public float burningDuration = 5f;
    [Tooltip("Controla como o Heat cai durante o tempo de Burning. O eixo X representa o tempo normalizado; Y representa a parte da queda de Heat ja aplicada. Uma curva linear distribui a queda uniformemente.")]
    public AnimationCurve burningHeatDescentCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Duracao do stun de Burn Recovery aplicado ao fim do Burn.")]
    [Min(0f)] public float burnFinalStunDuration = 1f;
    [Tooltip("Multiplicador da velocidade de movimento durante Pre-Explosion e Burn.")]
    [Range(0f, 1f)] public float burnMovementSpeedMultiplier = .3f;
    [Tooltip("Asset de ataque executado automaticamente quando o Burn explode. Controla dano, Poise, Strikes, hitboxes, falloff e efeitos como qualquer outro ataque do player.")]
    public PlayerAttackDefinition burnExplosionAttack;
    public void OnBeforeSerialize() { }

    public void OnAfterDeserialize()
    {
        if (receivedDamageMultiplierPerNotch < 0f)
            receivedDamageMultiplierPerNotch = Mathf.Max(0f, damageMultiplierPerNotch);
    }
}
