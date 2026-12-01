using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerLockOn", fileName = "PlayerLockOnSettings")]
public sealed class PlayerLockOnSettings : ScriptableObject
{
    [Tooltip("Distancia maxima para adquirir um inimigo visivel, em metros.")]
    [Min(0f)] public float acquisitionRange = 20f;
    [Tooltip("Distancia de perda do alvo, maior que a distancia de aquisicao, em metros.")]
    [Min(0f)] public float lossRange = 25f;
    [Tooltip("Deslocamento minimo do analogico direito, em qualquer direcao, para trocar de alvo.")]
    [Range(0f, 1f)] public float stickDeadZone = .6f;
    [Tooltip("Intervalo minimo entre trocas de alvo, em segundos.")]
    [Min(0f)] public float switchInterval = .3f;
    [Tooltip("Distancia acumulada do mouse para trocar de alvo, em pixels, em qualquer direcao.")]
    [Min(1f)] public float mouseThreshold = 50f;
    [Tooltip("Tempo, em segundos, para verificar o progresso do mouse na direcao inicial. Se o progresso for insuficiente, o acumulado volta a zero.")]
    [Min(.01f)] public float mouseProgressInterval = .3f;
    [Tooltip("Progresso minimo em pixels na direcao inicial durante cada intervalo. Zero desativa a exigencia de progresso.")]
    [Min(0f)] public float mouseMinimumProgress = 5f;
    [HideInInspector] public float deathDelay = .2f;
    [Tooltip("Velocidade maxima de giro para o alvo durante a preparacao do ataque, em graus por segundo.")]
    [Min(0f)] public float magnetismSpeed = 540f;
    [Tooltip("Angulo maximo usado na consulta de magnetismo por direcao. Ataques com lock-on ignoram esse limite.")]
    [Range(0f, 180f)] public float inputAngleLimit = 90f;
    [Tooltip("Quanto a camera desloca horizontalmente o enquadramento do jogador em direcao ao alvo travado: 0 mantem o foco no jogador, 0,5 fica no meio e 1 acompanha a posicao horizontal do alvo.")]
    [Range(0f, 1f)] public float cameraTargetWeight = .6f;
    [Tooltip("Som reproduzido apenas quando o lock-on e iniciado e encontra um alvo.")]
    public AudioClip lockOnStartSound;
    [Tooltip("Volume do som de inicio do lock-on, antes do volume global de efeitos sonoros.")]
    [Range(0f, 1f)] public float lockOnStartVolume = 1f;
    [Tooltip("Som reproduzido quando o lock-on termina, inclusive se nao encontrar outro alvo apos uma morte.")]
    public AudioClip lockOnEndSound;
    [Tooltip("Volume do som de fim do lock-on, antes do volume global de efeitos sonoros.")]
    [Range(0f, 1f)] public float lockOnEndVolume = 1f;
    [Tooltip("Som reproduzido ao trocar de alvo com o mouse ou analogico direito.")]
    public AudioClip lockOnSwitchSound;
    [Tooltip("Volume do som de troca de alvo, antes do volume global de efeitos sonoros.")]
    [Range(0f, 1f)] public float lockOnSwitchVolume = 1f;
    private void OnValidate()
    {
        lossRange = Mathf.Max(acquisitionRange + .01f, lossRange);
        mouseProgressInterval = Mathf.Max(.01f, mouseProgressInterval);
        mouseMinimumProgress = Mathf.Max(0f, mouseMinimumProgress);
        deathDelay = Mathf.Max(0f, deathDelay);
    }
}
