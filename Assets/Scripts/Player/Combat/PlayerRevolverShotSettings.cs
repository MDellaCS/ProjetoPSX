using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/Revolver Shot", fileName = "RevolverShotSettings")]
public sealed class PlayerRevolverShotSettings : ScriptableObject
{
    [Header("Revolver Meter")]
    [Tooltip("Quantidade de meter necessaria para habilitar um disparo. O dano de vida realmente causado alimenta o medidor na proporcao configurada.")]
    [Min(.01f)] public float meterMaximum = 100f;
    [Tooltip("Quanto do medidor e preenchido por ponto de vida realmente removido por ataques do jogador. Dano de colisao nao alimenta o medidor.")]
    [Min(0f)] public float meterPerDamageDealt = 1f;
    [Tooltip("Tempo, em segundos de jogo, que o medidor precisa permanecer cheio antes de liberar o disparo.")]
    [Min(0f)] public float fullChargeFireDelay = .5f;

    [Header("Disparo")]
    [Tooltip("Alcance maximo do hitscan em metros.")]
    [Min(.1f)] public float range = 40f;
    [Tooltip("Camadas consideradas pelo hitscan. Geometria solida e inimigos entre o jogador e o alvo assistido bloqueiam o disparo.")]
    public LayerMask hitMask = Physics.DefaultRaycastLayers;
    [Tooltip("Distancia que o tiro percorre depois do alvo assistido. Sem alvo assistido, a distancia comeca no primeiro inimigo atingido. Outros inimigos nesse trecho tambem recebem dano; geometrias solidas continuam bloqueando o disparo.")]
    [Min(0f)] public float piercingDistance = 5f;

    [Header("Sons")]
    [Tooltip("Som tocado no jogador quando o hitscan dispara.")]
    public AudioCue shotSound = new();
    [Tooltip("Som tocado no ponto de impacto sempre que o tiro acerta um inimigo.")]
    public AudioCue enemyHitSound = new();
    [Tooltip("Som tocado ao completar o Revolver Meter.")]
    public AudioCue meterFullSound = new();
    [Tooltip("Som tocado quando o medidor cruza 20 por cento.")]
    public AudioCue meter20PercentSound = new();
    [Tooltip("Som tocado quando o medidor cruza 40 por cento.")]
    public AudioCue meter40PercentSound = new();
    [Tooltip("Som tocado quando o medidor cruza 60 por cento.")]
    public AudioCue meter60PercentSound = new();
    [Tooltip("Som tocado quando o medidor cruza 80 por cento.")]
    public AudioCue meter80PercentSound = new();

    [Header("Assistencia de mira")]
    [Tooltip("Raio maximo, em coordenadas normalizadas da tela, para adquirir inimigos perto do centro da camera. Zero exige alinhamento exato.")]
    [Range(0f, .5f)] public float centerAimRadius = .12f;
    [Tooltip("Peso dado a proximidade ao centro da camera ao comparar alvos. Valores maiores favorecem o centro; valores menores favorecem inimigos proximos.")]
    [Min(0f)] public float centerAimWeight = 1f;
    [Tooltip("Intervalo minimo entre atualizacoes do alvo assistido, em segundos.")]
    [Min(0f)] public float targetRefreshInterval = .05f;

    [Header("Definicao do ataque")]
    [Tooltip("Ataque que fornece windup, duracao ativa, recuperacao, dano, poise, movimento e efeitos. Mantenha as hitboxes vazias: o acerto e resolvido pelo hitscan.")]
    public PlayerAttackDefinition attackDefinition;

    [Header("Depuracao")]
    [Tooltip("Largura, em pixels, da linha preta do alvo do tiro enquanto o F3 esta aberto.")]
    [Min(1f)] public float gizmoLineWidth = 8f;

    private void OnValidate()
    {
        meterMaximum = Mathf.Max(.01f, meterMaximum);
        fullChargeFireDelay = Mathf.Max(0f, fullChargeFireDelay);
        range = Mathf.Max(.1f, range);
        piercingDistance = Mathf.Max(0f, piercingDistance);
        gizmoLineWidth = Mathf.Max(1f, gizmoLineWidth);
    }
}
