using UnityEngine;

public enum PlayerResourceMode
{
    Heat,
    Health
}

[System.Serializable]
public sealed class PlayerPityMechanicSettings
{
    [Tooltip("Ativa a protecao global de VitalOil do jogador.")]
    public bool enabled;
    [Tooltip("Limita quanto VitalOil um unico golpe pode remover.")]
    public bool limitDamage = true;
    [Tooltip("Fracao maxima do VitalOil maximo removida por um golpe.")]
    [Range(0f, 1f)] public float maxDamagePercent = .8f;
    [Tooltip("Impede golpes letais quando o VitalOil esta acima do limite configurado.")]
    public bool preventLethalDamage = true;
    [Tooltip("Fracao minima do VitalOil maximo exigida para impedir a morte.")]
    [Range(0f, 1f)] public float minimumVitalOilPercent = .3f;
    [Tooltip("Fracao do VitalOil maximo preservada ao impedir um golpe letal.")]
    [Range(0f, 1f)] public float survivorVitalOilPercent = .05f;
    [Tooltip("Tempo em segundos ate a protecao poder atuar novamente apos reduzir o dano.")]
    [Min(0f)] public float cooldownSeconds = 30f;
}

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerHealth", fileName = "PlayerHealthSettings")]
public sealed class PlayerHealthSettings : ScriptableObject
{
    [Tooltip("Recurso global do jogador. Movesets Human podem substituir Heat por Health.")]
    public PlayerResourceMode resourceMode = PlayerResourceMode.Heat;
    [Tooltip("Protecoes globais contra dano de VitalOil. Nao se aplica quando o moveset usa Health.")]
    public PlayerPityMechanicSettings pityMechanic = new();
    [Tooltip("Vida maxima usada por movesets configurados com o recurso Health. Ao chegar a zero, o jogador morre.")]
    [Min(1)] public int maxHealth = 100;
    [Tooltip("VitalOil maximo do moveset Mechanism. Ao chegar a zero, o jogador morre.")]
    [Min(1)] public int maxVitalOil = 1500;
    [Tooltip("Permite recuperar Vital Oil por fontes de jogo que chamam a recuperacao. Desativado impede a cura por fragmentos.")]
    public bool allowVitalOilRecovery;
    [Tooltip("Poise maximo do player. Enquanto estiver acima de zero, golpes nao causam Stagger, Juggle ou Launches.")]
    [Min(1)] public int maxPoise = 100;
    [Tooltip("Duracao fixa do LightStagger. Nao varia com o dano ou o Poise do ataque que o causou.")]
    [Min(0f)] public float lightStaggerDuration = .8f;
    [Tooltip("Distancia horizontal fixa percorrida pelo jogador ao receber LightStagger, antes de colisoes com o cenario.")]
    [Min(0f)] public float lightStaggerDistance = .6f;
    [Tooltip("Tempo usado para percorrer a distancia de LightStagger. O empurrao desacelera ate parar durante esse intervalo.")]
    [Min(.01f)] public float lightStaggerPushDuration = .16f;
    [Tooltip("Duracao fixa do HeavyStagger. Nao varia com o dano ou o Poise do ataque que o causou.")]
    [Min(0f)] public float heavyStaggerDuration = 1.2f;
    [Tooltip("Distancia horizontal fixa percorrida pelo jogador ao receber HeavyStagger, antes de colisoes com o cenario.")]
    [Min(0f)] public float heavyStaggerDistance = 1f;
    [Tooltip("Tempo usado para percorrer a distancia de HeavyStagger. O empurrao desacelera ate parar durante esse intervalo.")]
    [Min(.01f)] public float heavyStaggerPushDuration = .22f;
    [Tooltip("Fracao da duracao total do HeavyStagger que precisa passar antes de permitir cancelar com dash ou pulo.")]
    [Range(0f, 1f)] public float heavyStaggerMinimumDurationPercent = .4f;
    [Tooltip("Permite que uma quebra de Poise lance o player para cima.")]
    public bool canBeLaunchedUp = true;
    [Tooltip("Permite que uma quebra de Poise lance o player para baixo enquanto estiver no ar.")]
    public bool canBeLaunchedDown = true;
    [Tooltip("Permite que uma quebra de Poise lance o player horizontalmente para longe do atacante ou de volta em direcao a ele.")]
    public bool canBeLaunchedForwards = true;
    [Tooltip("Permite que uma quebra de Poise mantenha o player em Juggle no ar.")]
    public bool canBeJuggled = true;
    [Tooltip("Perfil de particulas emitido sempre que o player recebe dano. Vazio usa o padrao global de golpe.")]
    public CombatParticleProfile damageParticleProfile;
    [Tooltip("Perfil de gore emitido quando o player morre. Vazio usa o padrao global de morte.")]
    public CombatParticleProfile deathParticleProfile;
    [Tooltip("Multiplica a quantidade final de particulas do player depois dos limites do perfil. Use 0 para desativar as particulas dele.")]
    [Min(0f)] public float particleCountMultiplier = 1f;
    [Tooltip("Perfil de fisica usado para separar o corpo do player em pedacos ao morrer. Vazio mantem o modelo sem fragmentacao.")]
    public EnemyBodyPartProfile bodyPartProfile;
    [Tooltip("Dano do golpe de debug F7 com um toque rapido (carga zero).")]
    [SerializeField, Min(1)] private int debugChargeMinDamage = 1;
    [Tooltip("Dano do golpe de debug F7 com a carga completa.")]
    [SerializeField, Min(1)] private int debugChargeMaxDamage = 300;
    [Tooltip("Distancia em metros do empurrao do F7 com um toque rapido.")]
    [SerializeField, Min(0f)] private float debugChargeMinKnockback = .4f;
    [Tooltip("Distancia em metros do empurrao do F7 na carga completa, quando nao ha lancamento.")]
    [SerializeField, Min(0f)] private float debugChargeMaxKnockback = 3.5f;
    [Tooltip("Carga (0 a 1) a partir da qual o F7 lanca o player para tras, com a forca global de lancamento pelo dano.")]
    [SerializeField, Range(0f, 1f)] private float debugChargeLaunchThreshold = .75f;
    [Tooltip("Segundos segurando F7 ate atingir a carga completa.")]
    [SerializeField, Min(.01f)] private float debugChargeMaxSeconds = 5f;

    public int DebugChargeMinDamage => debugChargeMinDamage;
    public int DebugChargeMaxDamage => debugChargeMaxDamage;
    public float DebugChargeMinKnockback => debugChargeMinKnockback;
    public float DebugChargeMaxKnockback => debugChargeMaxKnockback;
    public float DebugChargeLaunchThreshold => debugChargeLaunchThreshold;
    public float DebugChargeMaxSeconds => Mathf.Max(.01f, debugChargeMaxSeconds);

    public GoreSet Gore => new(damageParticleProfile, deathParticleProfile,
        particleCountMultiplier);
}
