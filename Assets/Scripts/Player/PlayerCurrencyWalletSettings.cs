using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerCurrencyWallet", fileName = "PlayerCurrencyWalletSettings")]
public sealed class PlayerCurrencyWalletSettings : ScriptableObject
{
    [Tooltip("Distancia em que um fragmento de gore com valor e coletado pelo jogador.")]
    [Min(.01f)] public float collectRadius = .65f;
    [Tooltip("Alcance maximo em que fragmentos de gore com currency comecam a ser sugados pelo jogador.")]
    [Min(.01f)] public float attractionRadius = 8f;
    [Tooltip("Offset vertical do ponto central do Player usado para atrair e coletar currency.")]
    public float playerCurrencyCenterHeightOffset = .8f;
    [Tooltip("Tempo minimo apos nascer antes de um fragmento de gore poder ser atraido pelo jogador.")]
    [Min(0f)] public float attractionDelay = .3f;
    [Tooltip("Aceleracao usada para puxar fragmentos de gore coletaveis ao jogador.")]
    [Min(0f)] public float attractionAcceleration = 32f;
    [Tooltip("Tempo dentro do alcance de atracao para a aceleracao percorrer toda a curva configurada abaixo.")]
    [Min(.01f)] public float attractionAccelerationRampDuration = 1.2f;
    [Tooltip("Multiplicador da aceleracao conforme o tempo que a currency esta sendo atraida. Aumente a curva para os fragmentos ganharem velocidade progressivamente.")]
    public AnimationCurve attractionAccelerationCurve =
        new AnimationCurve(new Keyframe(0f, .25f), new Keyframe(1f, 1f));
    [Tooltip("Velocidade maxima dos fragmentos de gore enquanto sao atraidos ao jogador.")]
    [Min(0f)] public float maximumAttractionSpeed = 14f;
}
