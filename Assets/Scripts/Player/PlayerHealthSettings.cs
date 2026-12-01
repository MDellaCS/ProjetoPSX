using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerHealth", fileName = "PlayerHealthSettings")]
public sealed class PlayerHealthSettings : ScriptableObject
{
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
}
