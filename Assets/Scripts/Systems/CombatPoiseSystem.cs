using UnityEngine;

public enum CombatReactionType
{
    [InspectorName("Default (Stagger)")]
    DefaultStagger = 0,
    Juggle = 2,
    LaunchUp = 3,
    LaunchDown = 4,
    LaunchForwards = 5,
    // Mantido no fim para nÃ£o alterar os valores serializados das reaÃ§Ãµes antigas.
    LaunchUpForwards = 6,
    [InspectorName("Launch Backwards")]
    LaunchBackwards = 7
}

public readonly struct CombatPoiseHitResult
{
    public readonly bool CanReact;
    public readonly bool JustBroke;
    public readonly bool IsSuperStagger;

    public CombatPoiseHitResult(bool canReact, bool justBroke,
        bool isSuperStagger)
    {
        CanReact = canReact;
        JustBroke = justBroke;
        IsSuperStagger = isSuperStagger;
    }
}

public readonly struct CombatReactionRequest
{
    public readonly CombatReactionType Type;
    public readonly Vector3 SourcePosition;
    public readonly float LaunchSpeed;
    public readonly float Gravity;
    public readonly float LaunchDownSpeed;
    public readonly float LaunchForwardsForce;
    public readonly float LaunchForwardsDeceleration;
    public readonly float JuggleLiftSpeed;
    public readonly float JuggleGravityMultiplier;
    public readonly float JuggleDuration;
    public readonly float LaunchHoldDuration;
    public readonly float LaunchHoldGravityMultiplier;

    public CombatReactionRequest(CombatReactionType type, Vector3 sourcePosition,
        float launchSpeed, float gravity, float launchDownSpeed,
        float launchForwardsForce, float launchForwardsDeceleration,
        float juggleLiftSpeed, float juggleGravityMultiplier,
        float juggleDuration, float launchHoldDuration = 0f,
        float launchHoldGravityMultiplier = 1f)
    {
        Type = type;
        SourcePosition = sourcePosition;
        LaunchSpeed = launchSpeed;
        Gravity = gravity;
        LaunchDownSpeed = launchDownSpeed;
        LaunchForwardsForce = launchForwardsForce;
        LaunchForwardsDeceleration = launchForwardsDeceleration;
        JuggleLiftSpeed = juggleLiftSpeed;
        JuggleGravityMultiplier = juggleGravityMultiplier;
        JuggleDuration = juggleDuration;
        LaunchHoldDuration = launchHoldDuration;
        LaunchHoldGravityMultiplier = launchHoldGravityMultiplier;
    }
}

/// <summary>Resultado fisico simplificado de uma colisao entre duas massas.</summary>
public readonly struct CombatMassImpact
{
    public readonly float SourcePostImpactSpeed;
    public readonly float TargetPostImpactSpeed;
    public readonly float SourceImpactIntensity;
    public readonly float TargetImpactIntensity;

    public CombatMassImpact(float sourcePostImpactSpeed,
        float targetPostImpactSpeed, float sourceImpactIntensity,
        float targetImpactIntensity)
    {
        SourcePostImpactSpeed = sourcePostImpactSpeed;
        TargetPostImpactSpeed = targetPostImpactSpeed;
        SourceImpactIntensity = sourceImpactIntensity;
        TargetImpactIntensity = targetImpactIntensity;
    }
}

/// <summary>Estado reutilizavel de Poise para Player e inimigos.</summary>
public sealed class CombatPoiseState
{
    private float current;
    private float timeSinceLastHit;

    public float Current => current;

    public void Initialize(float maxPoise)
    {
        current = Mathf.Max(1f, maxPoise);
        timeSinceLastHit = 0f;
    }

    public void SetCurrent(float value, float maxPoise)
    {
        current = Mathf.Clamp(value, 0f, Mathf.Max(1f, maxPoise));
        timeSinceLastHit = 0f;
    }

    public CombatPoiseHitResult ReceiveHit(int poiseDamage, float maxPoise)
    {
        float safeMax = Mathf.Max(1f, maxPoise);
        float before = current;
        float rawAfterHit = before - Mathf.Max(0, poiseDamage);
        timeSinceLastHit = 0f;

        // Poise e um recurso de 0 ate Max Poise: a quebra nunca cria uma
        // "divida" negativa que precisaria ser regenerada depois. Ainda
        // usamos o resultado bruto deste golpe para reconhecer um
        // Superstagger, antes de limitar o valor armazenado.
        current = Mathf.Clamp(rawAfterHit, 0f, safeMax);
        bool justBroke = before > 0f && rawAfterHit <= 0f;
        return new CombatPoiseHitResult(
            rawAfterHit <= 0f,
            justBroke,
            justBroke && rawAfterHit <= -safeMax
        );
    }

    public void Tick(float maxPoise, bool canRegenerate)
    {
        float safeMax = Mathf.Max(1f, maxPoise);

        // Tambem protege a regeneracao de qualquer estado invalido criado
        // por alteracoes futuras: ela sempre comeca, no minimo, em zero.
        current = Mathf.Clamp(current, 0f, safeMax);
        if (current >= safeMax)
        {
            current = safeMax;
            return;
        }

        timeSinceLastHit += Time.deltaTime;
        CombatPoiseSystem rules = CombatPoiseSystem.Instance;
        if (!canRegenerate || timeSinceLastHit < rules.RegenDelay)
            return;

        current = Mathf.Min(safeMax, current +
            (safeMax * rules.RegenMaxPercentPerSecond +
             rules.RegenFlatPerSecond) * Time.deltaTime);
    }
}

/// <summary>Regras globais compartilhadas por todo o sistema de Poise.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CombatPoiseSystem : MonoBehaviour
{
    /// <summary>Massa virtual de paredes e chao: superficies imoveis.</summary>
    public const float StaticSurfaceMass = 999999f;
    private static CombatPoiseSystem instance;

    private CombatPoiseSystemSettings settings;
    private CombatPoiseSystemSettings Settings
    {
        get
        {
            if (settings == null)
            {
                settings = Resources.Load<CombatPoiseSystemSettings>("Systems/Combat/CombatPoiseSystemSettings");
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<CombatPoiseSystemSettings>();
                    settings.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return settings;
        }
    }

    public float RegenDelay => Settings.poiseRegenDelay;
    public float RegenMaxPercentPerSecond => Settings.poiseRegenMaxPercentPerSecond;
    public float RegenFlatPerSecond => Settings.poiseRegenFlatPerSecond;
    public float LaunchForwardsDeceleration =>
        Mathf.Max(.01f, Settings.launchForwardsDeceleration);
    public float MinimumImpactSpeed => Settings.minimumImpactSpeed;
    public float EnemyCollisionDamageProtectionDuration =>
        Settings.enemyCollisionDamageProtectionDuration;
    public float StaticImpactStunDuration => Settings.staticImpactStunDuration;
    public LayerMask StaticImpactLayers => Settings.staticImpactLayers;
    public float LaunchForce => Mathf.Max(0f, Settings.launchForce);
    public float JuggleLiftSpeed => Settings.juggleLiftSpeed;
    public float JuggleGravityMultiplier => Settings.juggleGravityMultiplier;
    public float JuggleDuration => Settings.juggleDuration;

    public static CombatPoiseSystem Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<CombatPoiseSystem>();
            if (instance != null) return instance;
            GameObject systemObject = new("CombatPoiseSystem");
            instance = systemObject.AddComponent<CombatPoiseSystem>();
            DontDestroyOnLoad(systemObject);
            return instance;
        }
    }

    /// <summary>Calcula a forca compartilhada por Launch Forwards e Launch Down.</summary>
    public float CalculateLaunchForce(int damageDealt)
    {
        // Em 25 de dano, a curva chega ao ponto medio entre os percentuais.
        float damage = Mathf.Max(0, damageDealt);
        float normalizedDamage = damage / (damage + 25f);
        float minimumPercent = Mathf.Max(0f, Settings.minimumLaunchForcePercent);
        float maximumPercent = Mathf.Max(minimumPercent,
            Settings.maximumLaunchForcePercent);
        return LaunchForce * Mathf.Lerp(minimumPercent, maximumPercent,
            normalizedDamage) * .01f;
    }

    /// <summary>
    /// Resolve uma colisao elastica 1D. A intensidade recebida e o impulso
    /// dividido pela massa de quem recebeu.
    /// </summary>
    public CombatMassImpact ResolveMassImpact(float sourceMass,
        float targetMass, float sourceSpeed, float targetSpeed = 0f)
    {
        float safeSourceMass = Mathf.Max(.01f, sourceMass);
        float safeTargetMass = Mathf.Max(.01f, targetMass);
        float sourceVelocity = Mathf.Max(0f, sourceSpeed);
        // O alvo pode estar vindo na direcao contraria; nesse caso a
        // velocidade assinada aumenta corretamente a colisao frontal.
        float targetVelocity = targetSpeed;
        float totalMass = safeSourceMass + safeTargetMass;
        float relativeSpeed = Mathf.Max(0f, sourceVelocity - targetVelocity);
        float impulse = relativeSpeed * safeSourceMass * safeTargetMass /
            totalMass;
        return new CombatMassImpact(
            ((safeSourceMass - safeTargetMass) * sourceVelocity +
             2f * safeTargetMass * targetVelocity) / totalMass,
            (2f * safeSourceMass * sourceVelocity +
             (safeTargetMass - safeSourceMass) * targetVelocity) / totalMass,
            impulse / safeSourceMass, impulse / safeTargetMass);
    }

    /// <summary>Converte intensidade de impacto em dano e Poise globais.</summary>
    public void CalculateImpactDamage(float intensity, out int damage,
        out int poiseDamage)
    {
        float safeIntensity = Mathf.Max(0f, intensity);
        damage = Mathf.Max(0, Mathf.RoundToInt(safeIntensity *
            Settings.impactDamagePerIntensity));
        poiseDamage = Mathf.Max(0, Mathf.RoundToInt(safeIntensity *
            Settings.impactPoisePerIntensity));
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }
}

