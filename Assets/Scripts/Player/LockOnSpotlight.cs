using UnityEngine;

/// <summary>Apresentacao do foco, separada da selecao de alvo.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerLockOn))]
public sealed class LockOnSpotlight : MonoBehaviour
{
    [Header("Transicao")]
    [Tooltip("Tempo, em segundos, da troca de alvo e do movimento de antecipacao da luz. Zero responde imediatamente.")]
    [Min(0f)] [SerializeField] private float transitionDuration = .3f;
    [Tooltip("Curva da troca de alvo: tempo de 0 a 1; valores acima de 1 ultrapassam o alvo. Termine em 1 para evitar saltos.")]
    [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Tempo de entrada e saida da luz e do escurecimento, em segundos.")]
    [Min(0f)] [SerializeField] private float fadeDuration = .2f;
    [Header("Acompanhamento humano")]
    [Tooltip("Atraso suavizado, em segundos, para a luz acompanhar o movimento do inimigo. Zero acompanha imediatamente.")]
    [Min(0f)] [SerializeField] private float followDelay = .15f;
    [Tooltip("Desvio maximo aproximado da luz em cada eixo horizontal, em metros. Zero remove a imprecisao.")]
    [Min(0f)] [SerializeField] private float imprecisionAmplitude = .12f;
    [Tooltip("Rapidez da variacao suave e irregular da luz. Zero desativa a variacao.")]
    [Min(0f)] [SerializeField] private float imprecisionFrequency = .8f;
    [Tooltip("Distancia maxima, em metros, que a luz se desloca na direcao do comando de troca antes de atingir o limiar.")]
    [Min(0f)] [SerializeField] private float switchPreviewDistance = .8f;
    [Header("Luz")]
    [Tooltip("Cor da luz e do cone visivel sobre o alvo.")]
    [SerializeField] private Color lightColor = Color.red;
    [Tooltip("Intensidade da luz projetada sobre os objetos.")]
    [Min(0f)] [SerializeField] private float lightIntensity = 3f;
    [Tooltip("Altura da origem da luz acima do ponto de mira do inimigo, em metros.")]
    [Min(.1f)] [SerializeField] private float lightHeight = 6f;
    [Tooltip("Alcance da luz a partir de sua origem, em metros.")]
    [Min(.1f)] [SerializeField] private float lightRange = 12f;
    [Tooltip("Abertura total do cone de luz, em graus.")]
    [Range(1f, 170f)] [SerializeField] private float coneAngle = 40f;
    [Tooltip("Opacidade do feixe de luz visivel no ar. Zero deixa o feixe invisivel.")]
    [Range(0f, 1f)] [SerializeField] private float beamOpacity = .12f;
    [Header("Escurecimento")]
    [Tooltip("Quanto o restante da cena escurece durante o foco. Zero desativa o escurecimento.")]
    [Range(0f, 1f)] [SerializeField] private float darkness = .55f;
    [Tooltip("Largura da transicao suave entre a area iluminada e o restante da cena, em metros.")]
    [Min(.01f)] [SerializeField] private float edgeSoftness = .8f;

    private static readonly int SpotlightPosition = Shader.PropertyToID("_LockSpotPosition");
    private static readonly int SpotlightParameters = Shader.PropertyToID("_LockSpotParameters");
    private static readonly int SpotlightColor = Shader.PropertyToID("_LockSpotColor");
    private static readonly int ProtectedBoundsMin = Shader.PropertyToID("_LockSpotProtectedMin");
    private static readonly int ProtectedBoundsMax = Shader.PropertyToID("_LockSpotProtectedMax");
    private PlayerLockOn lockOn;
    private EnemyBase currentTarget;
    private Renderer[] targetRenderers;
    private GameObject lightObject;
    private Light spot;
    private RetroLight retroSpot;
    private Vector3 displayedPoint, trackingPoint, trackingVelocity, transitionStart;
    private Vector3 previewOffset, previewVelocity, previewReturnStart;
    private float previewReturnElapsed;
    private bool previewReturning;
    private float noiseSeed;
    private float transitionElapsed, visibility;
    private bool hasPoint, overrideActive;
    private Vector3 overridePoint;
    private float intensityMultiplier = 1f, darknessMultiplier = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShader()
    {
        Shader.SetGlobalVector(SpotlightParameters, Vector4.zero);
        Shader.SetGlobalVector(ProtectedBoundsMin, Vector4.zero);
        Shader.SetGlobalColor(SpotlightColor, Color.clear);
    }

    private void Awake()
    {
        lockOn = GetComponent<PlayerLockOn>();
        noiseSeed = (GetHashCode() & 0xffff) * .01f;
        CreateVisuals();
    }

    private void OnEnable()
    {
        if (retroSpot != null) RetroLightSystem.Register(retroSpot);
    }

    private void OnDisable()
    {
        if (retroSpot != null) RetroLightSystem.Unregister(retroSpot);
        if (spot != null) spot.enabled = false;
        Shader.SetGlobalVector(SpotlightParameters, Vector4.zero);
        Shader.SetGlobalVector(ProtectedBoundsMin, Vector4.zero);
        Shader.SetGlobalColor(SpotlightColor, Color.clear);
        currentTarget = null; visibility = 0f; hasPoint = false;
        trackingVelocity = previewOffset = previewVelocity = Vector3.zero;
        previewReturning = false;
        targetRenderers = null;
    }

    private void OnDestroy()
    {
        if (lightObject != null) Destroy(lightObject);
    }

    /// <summary>Permite que outro mecanismo substitua temporariamente a posicao do foco.</summary>
    public void SetFocusOverride(Vector3 worldPoint)
    {
        if (!overrideActive) { transitionStart = trackingPoint; transitionElapsed = 0f; }
        overridePoint = worldPoint; overrideActive = true;
    }
    /// <summary>Devolve o controle do foco ao lock-on.</summary>
    public void ClearFocusOverride()
    {
        if (overrideActive) { transitionStart = trackingPoint; transitionElapsed = 0f; }
        overrideActive = false;
    }
    /// <summary>Multiplica a luz e o escurecimento sem alterar as configuracoes do Inspector.</summary>
    public void SetEffectMultipliers(float lightMultiplier, float sceneDarknessMultiplier)
    {
        intensityMultiplier = Mathf.Max(0f, lightMultiplier);
        darknessMultiplier = Mathf.Max(0f, sceneDarknessMultiplier);
    }

    /// <summary>Ajusta a cor, a abertura e a intensidade base do foco em execucao.</summary>
    public void SetLightAppearance(Color color, float intensity, float angle)
    {
        lightColor = color;
        lightIntensity = Mathf.Max(0f, intensity);
        coneAngle = Mathf.Clamp(angle, 1f, 170f);
    }

    private void LateUpdate()
    {
        EnemyBase target = lockOn != null ? lockOn.Target : null;
        bool active = overrideActive || target != null;
        if (target != currentTarget)
        {
            targetRenderers = target != null
                ? target.GetComponentsInChildren<Renderer>() : null;
            if (!overrideActive)
            {
                transitionStart = displayedPoint;
                transitionElapsed = 0f;
                previewOffset = previewVelocity = Vector3.zero;
                previewReturning = false;
            }
        }
        currentTarget = target;
        if (active)
        {
            Vector3 destination = overrideActive ? overridePoint : target.LockOnAimPoint;
            if (!hasPoint)
            {
                trackingPoint = destination;
                trackingVelocity = Vector3.zero;
                hasPoint = true;
                transitionElapsed = transitionDuration;
            }
            else if (transitionElapsed < transitionDuration)
            {
                transitionElapsed = Mathf.Min(transitionDuration, transitionElapsed + Time.deltaTime);
                float t = transitionDuration > 0f ? transitionElapsed / transitionDuration : 1f;
                float eased = transitionCurve != null && transitionCurve.length > 0 ? transitionCurve.Evaluate(t) : t;
                trackingPoint = Vector3.LerpUnclamped(transitionStart, destination, eased);
                trackingVelocity = Vector3.zero;
            }
            else if (overrideActive || followDelay <= 0f)
            {
                trackingPoint = destination;
                trackingVelocity = Vector3.zero;
            }
            else if (Time.deltaTime > 0f)
                trackingPoint = Vector3.SmoothDamp(trackingPoint, destination,
                    ref trackingVelocity, followDelay, Mathf.Infinity, Time.deltaTime);

            Vector3 desiredPreview = overrideActive ? Vector3.zero : GetSwitchPreviewOffset();
            UpdatePreviewOffset(desiredPreview);
            displayedPoint = overrideActive ? trackingPoint :
                trackingPoint + previewOffset + GetImprecisionOffset();
        }
        float step = fadeDuration > 0f ? Time.deltaTime / fadeDuration : 1f;
        visibility = Mathf.MoveTowards(visibility, active ? 1f : 0f, step);
        if (visibility <= 0f)
        {
            if (spot != null) spot.enabled = false;
            if (retroSpot != null) retroSpot.enabled = false;
            Shader.SetGlobalVector(SpotlightParameters, Vector4.zero);
            Shader.SetGlobalColor(SpotlightColor, Color.clear);
            hasPoint = false;
            return;
        }
        ApplyVisuals();
    }

    private void UpdatePreviewOffset(Vector3 desired)
    {
        if (transitionDuration <= 0f)
        {
            previewOffset = desired;
            previewVelocity = Vector3.zero;
            previewReturning = false;
            return;
        }
        if (Time.deltaTime <= 0f) return;
        if (desired.sqrMagnitude > .000001f)
        {
            previewReturning = false;
            previewOffset = Vector3.SmoothDamp(previewOffset, desired,
                ref previewVelocity, transitionDuration, Mathf.Infinity, Time.deltaTime);
            return;
        }
        if (!previewReturning)
        {
            previewReturning = true;
            previewReturnStart = previewOffset;
            previewReturnElapsed = 0f;
            previewVelocity = Vector3.zero;
        }
        previewReturnElapsed = Mathf.Min(transitionDuration,
            previewReturnElapsed + Time.deltaTime);
        float progress = previewReturnElapsed / transitionDuration;
        // A velocidade cresce ao longo do retorno ate alcancar o centro.
        previewOffset = Vector3.LerpUnclamped(previewReturnStart,
            Vector3.zero, progress * progress);
    }

    private Vector3 GetSwitchPreviewOffset()
    {
        if (lockOn == null || switchPreviewDistance <= 0f)
            return Vector3.zero;
        Vector2 input = lockOn.SwitchPreviewInput;
        if (input.sqrMagnitude <= .000001f)
            return Vector3.zero;
        Camera camera = Camera.main;
        if (camera == null)
            return Vector3.zero;
        Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        Vector3 up = Vector3.ProjectOnPlane(camera.transform.up, Vector3.up).normalized;
        if (right.sqrMagnitude <= .000001f) right = Vector3.right;
        if (up.sqrMagnitude <= .000001f)
            up = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
        if (up.sqrMagnitude <= .000001f) up = Vector3.Cross(right, Vector3.up);
        return (right * input.x + up * input.y) * switchPreviewDistance;
    }

    private Vector3 GetImprecisionOffset()
    {
        if (imprecisionAmplitude <= 0f || imprecisionFrequency <= 0f)
            return Vector3.zero;
        float time = Time.time * imprecisionFrequency;
        float x = Mathf.PerlinNoise(noiseSeed + time, noiseSeed) * 2f - 1f;
        float z = Mathf.PerlinNoise(noiseSeed, noiseSeed + time) * 2f - 1f;
        return new Vector3(x, 0f, z) * imprecisionAmplitude;
    }

    private void CreateVisuals()
    {
        lightObject = new GameObject("Lock-on Spotlight (Runtime)");
        lightObject.transform.SetParent(transform, false);
        spot = lightObject.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.shadows = LightShadows.None;
        spot.enabled = false;
        retroSpot = new RetroLight { owner = lightObject.transform, spot = true, enabled = false, exclusive = true };
        RetroLightSystem.Register(retroSpot);

    }

    private void ApplyVisuals()
    {
        float height = Mathf.Max(.1f, lightHeight);
        float range = Mathf.Max(.1f, lightRange);
        float angle = Mathf.Clamp(coneAngle, 1f, 170f);
        Vector3 origin = displayedPoint + Vector3.up * height;
        Quaternion down = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        lightObject.transform.SetPositionAndRotation(origin, down);
        spot.enabled = true; spot.color = lightColor; spot.intensity = lightIntensity * intensityMultiplier * visibility;
        spot.range = range; spot.spotAngle = angle; spot.innerSpotAngle = angle * .8f;
        retroSpot.enabled = true; retroSpot.color = lightColor; retroSpot.intensity = spot.intensity;
        retroSpot.exclusiveVisibility = intensityMultiplier > 0f && lightIntensity > 0f ? visibility : 0f;
        retroSpot.range = range; retroSpot.spotAngle = angle; retroSpot.innerSpotAngle = angle * .8f;
        Shader.SetGlobalVector(SpotlightPosition, new Vector4(origin.x, origin.y, origin.z, range));
        Shader.SetGlobalVector(SpotlightParameters, new Vector4(Mathf.Clamp01(darkness * darknessMultiplier) * visibility,
            Mathf.Tan(angle * .5f * Mathf.Deg2Rad), Mathf.Max(.01f, edgeSoftness),
            Mathf.Clamp01(beamOpacity) * visibility));
        Color edgeColor = lightColor;
        edgeColor.a = visibility;
        Shader.SetGlobalColor(SpotlightColor, edgeColor);
        UpdateProtectedBounds();
    }

    private void UpdateProtectedBounds()
    {
        Bounds bounds = default;
        bool hasBounds = false;
        if (targetRenderers != null)
        {
            foreach (Renderer renderer in targetRenderers)
            {
                if (renderer == null || !renderer.enabled ||
                    !renderer.gameObject.activeInHierarchy ||
                    (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer))
                    continue;
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }
        if (!hasBounds)
        {
            Shader.SetGlobalVector(ProtectedBoundsMin, Vector4.zero);
            return;
        }

        bounds.Expand(.1f);
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        Shader.SetGlobalVector(ProtectedBoundsMin, new Vector4(min.x, min.y, min.z, 1f));
        Shader.SetGlobalVector(ProtectedBoundsMax, new Vector4(max.x, max.y, max.z, 0f));
    }

}
