using UnityEngine;

/// <summary>Gancho de combate (ataque de grapple em inimigo): puxao e velocidades.</summary>
[System.Serializable]
public sealed class CombatGrappleSettings
{
    [Header("Mira")]
    [Tooltip("Sem lock-on, angulo maximo em graus entre o centro da camera e um inimigo para o gancho mirar nele.")]
    [Range(1f, 90f)] public float enemyAimAngle = 25f;
    [Tooltip("Quantos graus por segundo o braco consegue curvar para seguir um inimigo que se mexe. 0 desliga a curva; valores altos quase nao deixam o alvo escapar.")]
    [Min(0f)] public float armTurnSpeed = 180f;

    [Header("Puxao")]
    [Tooltip("Distancia minima entre as superficies do jogador e do inimigo ao terminar o puxao, em metros.")]
    [Min(0f)] public float pullStopDistance = 1f;
    [Tooltip("Velocidade media, em m/s, do puxao de um inimigo mais leve ate o jogador.")]
    [Min(.1f)] public float lighterEnemyPullSpeed = 50f;
    [Tooltip("Velocidade media, em m/s, do puxao do jogador ate um inimigo mais pesado, parede ou chao. Com pesos iguais, cada um anda na menor das duas.")]
    [Min(.1f)] public float heavierEnemyPullSpeed = 22f;
    [Tooltip("Pausa, em segundos, entre o gancho conectar e o puxao comecar. Da impacto a conexao.")]
    [Min(0f)] public float pullDelay = .1f;
    [Tooltip("Distancia percorrida no puxao de combate: X = tempo do puxao (0 inicio, 1 fim; duracao = distancia / velocidade); Y = fracao do percurso (0 a 1). Reta de 0 a 1 = velocidade constante; inicio mais raso = arranque mais lento.")]
    [UnityEngine.Serialization.FormerlySerializedAs("pullSpeedCurve")]
    public AnimationCurve pullDistanceCurve = new(
        new Keyframe(0f, 0f, 0f, .4f), new Keyframe(1f, 1f, 1.2f, 0f));
    [Tooltip("Tempo, em segundos, que o inimigo fica em stagger depois do puxao.")]
    [Min(0f)] public float postPullStaggerDuration = .05f;
}

/// <summary>Gancho de movimento (swing, escadas, barras e o que mais o jogador agarrar): alcance, assistencia e velocidade.</summary>
[System.Serializable]
public sealed class MovementGrappleSettings
{
    [Header("Alcance e assistencia de mira")]
    [Tooltip("Alcance padrao, em metros, dos alvos de movimento: pontos de balanco (salvo Range Override na ancora) e degraus de escada/barras.")]
    [Min(.1f)] public float range = 14f;
    [Tooltip("Angulo maximo, em graus, entre a mira (camera) e um degrau de escada/barras para ele ser alvo.")]
    [Range(1f, 45f)] public float ladderAimAngle = 12f;
    [Tooltip("Angulo maximo, em graus, entre a mira (camera) e um ponto de balanco. 180 = sem limite (so precisa estar visivel).")]
    [Range(1f, 180f)] public float anchorAimAngle = 180f;

    [Header("Puxao")]
    [Tooltip("Velocidade media, em m/s, do puxao ate escadas, barras, ancoras PullTo e da entrada no balanco.")]
    [Min(.1f)] public float pullSpeed = 24f;
    [Tooltip("Pausa, em segundos, entre o gancho conectar e o puxao comecar. Da impacto a conexao.")]
    [Min(0f)] public float pullDelay = .1f;
    [Tooltip("Distancia percorrida no gancho de movimento: X = tempo do puxao (0 inicio, 1 fim; duracao = distancia / velocidade); Y = fracao do percurso (0 a 1). Reta de 0 a 1 = velocidade constante; inicio mais raso = arranque mais lento.")]
    [UnityEngine.Serialization.FormerlySerializedAs("pullSpeedCurve")]
    public AnimationCurve pullDistanceCurve = new(
        new Keyframe(0f, 0f, 0f, .4f), new Keyframe(1f, 1f, 1.2f, 0f));
}

/// <summary>
/// Configuracao global do gancho, separada em Combat (ataque) e Movement
/// (travessia). Fica em Resources/Player/GrappleSettings; sem o asset usa os padroes.
/// </summary>
[CreateAssetMenu(menuName = "Projeto PSX/Grapple Settings", fileName = "GrappleSettings")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class GrappleSettings : ScriptableObject
{
    private const string ResourcePath = "Player/GrappleSettings";
    private static GrappleSettings instance;

    [Tooltip("Gancho de combate: o ataque especial que puxa inimigos (ou puxa o jogador ate eles).")]
    [SerializeField] private CombatGrappleSettings combat = new();
    [Tooltip("Gancho de movimento: balanco, escadas, barras e outras travessias.")]
    [SerializeField] private MovementGrappleSettings movement = new();

    public static CombatGrappleSettings Combat => Instance.combat;
    public static MovementGrappleSettings Movement => Instance.movement;

    /// <summary>Duracao de um puxao pela distancia no disparo e a velocidade media.</summary>
    public static float PullDuration(float distance, float speed) =>
        Mathf.Max(.01f, distance / Mathf.Max(.1f, speed));

    /// <summary>Fracao (0 a 1) do percurso feita no tempo normalizado, lida direto da curva.</summary>
    public static float PullTravel(AnimationCurve curve, float time)
    {
        // No fim do tempo o puxao sempre chega, mesmo que a curva termine antes de 1.
        if (time >= 1f)
            return 1f;

        return Mathf.Clamp01(curve == null || curve.length == 0
            ? time : curve.Evaluate(time));
    }

    /// <summary>Fracao da distancia restante a percorrer neste passo para chegar exatamente em duration.</summary>
    public static float PullStep(AnimationCurve curve, float elapsed, float deltaTime,
        float duration)
    {
        if (elapsed + deltaTime >= duration)
            return 1f;

        float from = PullTravel(curve, elapsed / duration);
        float to = PullTravel(curve, (elapsed + deltaTime) / duration);
        return from >= 1f ? 1f : Mathf.Clamp01((to - from) / (1f - from));
    }

    private static GrappleSettings Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<GrappleSettings>(ResourcePath);
                if (instance == null)
                {
                    instance = CreateInstance<GrappleSettings>();
                    instance.hideFlags = HideFlags.HideAndDontSave;
                }
            }

            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;
}

