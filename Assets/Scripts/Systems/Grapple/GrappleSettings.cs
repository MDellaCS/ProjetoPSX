using UnityEngine;

/// <summary>Gancho de combate (ataque de grapple em inimigo): mira e fim do puxao.</summary>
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
    [Tooltip("Tempo, em segundos, que o inimigo fica em stagger depois do puxao.")]
    [Min(0f)] public float postPullStaggerDuration = .05f;
}

/// <summary>Puxao do gancho, igual para o combate e o movimento.</summary>
[System.Serializable]
public sealed class PullGrappleSettings
{
    [Tooltip("Velocidade media, em m/s, de todos os puxoes: inimigo, parede, chao, escadas, barras, ancoras PullTo e entrada no balanco.")]
    [Min(.1f)] public float pullSpeed = 24f;
    [Tooltip("Forca lateral, em m/s, que o movimento (WASD) aplica durante o puxao. Curva a trajetoria sem mudar o destino. 0 puxa em linha reta.")]
    [Min(0f)] public float pullSteerSpeed = 8f;
    [Tooltip("Pausa, em segundos, entre o gancho conectar e o puxao comecar. Da impacto a conexao.")]
    [Min(0f)] public float pullDelay = .1f;
    [Tooltip("Distancia percorrida no puxao: X = tempo do puxao (0 inicio, 1 fim; duracao = distancia / velocidade); Y = fracao do percurso (0 a 1). Reta de 0 a 1 = velocidade constante; inicio mais raso = arranque mais lento.")]
    public AnimationCurve pullDistanceCurve = new(
        new Keyframe(0f, 0f, 0f, .4f), new Keyframe(1f, 1f, 1.2f, 0f));
}

/// <summary>Gancho de movimento (swing, escadas, barras e o que mais o jogador agarrar): alcance e assistencia.</summary>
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
}

/// <summary>
/// Configuracao global do gancho: Pull (puxao de todos os ganchos), Combat
/// (ataque) e Movement (travessia). Fica em Resources/Player/GrappleSettings; sem o asset usa os padroes.
/// </summary>
[CreateAssetMenu(menuName = "Projeto PSX/Grapple Settings", fileName = "GrappleSettings")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class GrappleSettings : ScriptableObject
{
    private const string ResourcePath = "Player/GrappleSettings";
    private static GrappleSettings instance;

    [Tooltip("Puxao de todos os ganchos, de combate e de movimento.")]
    [SerializeField] private PullGrappleSettings pull = new();
    [Tooltip("Gancho de combate: o ataque especial que puxa inimigos (ou puxa o jogador ate eles).")]
    [SerializeField] private CombatGrappleSettings combat = new();
    [Tooltip("Gancho de movimento: balanco, escadas, barras e outras travessias.")]
    [SerializeField] private MovementGrappleSettings movement = new();

    public static PullGrappleSettings Pull => Instance.pull;
    public static CombatGrappleSettings Combat => Instance.combat;
    public static MovementGrappleSettings Movement => Instance.movement;

    /// <summary>
    /// Desvio lateral que o input soma a um passo do puxao. Some ao longo do puxao e
    /// e corrigido pelo proprio puxao, entao o destino continua o mesmo.
    /// </summary>
    public static Vector3 PullSteer(Vector3 input, Vector3 toTarget, float speed,
        float progress, float deltaTime)
    {
        // So o que e de lado: andar a favor ou contra nao muda o ritmo do puxao.
        Vector3 forward = Vector3.ProjectOnPlane(toTarget, Vector3.up).normalized;
        return Vector3.ProjectOnPlane(input, forward) *
            (speed * (1f - Mathf.Clamp01(progress)) * deltaTime);
    }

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

