using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "Projeto PSX/Weather/Rain Profile", fileName = "RainProfile")]
public sealed class RainProfile : ScriptableObject, ISerializationCallbackReceiver
{
    [Header("Camada adicional")]
    [Tooltip("Perfil opcional misturado a esta chuva, com emissao e aparencia independentes. A camada adicional nao cria outras camadas.")]
    public RainProfile secondaryProfile;
    [Tooltip("Intensidade da turbulencia que desvia as gotas durante a queda. Zero mantem trajetorias retas.")]
    [Min(0f)] public float windTurbulence;
    [Tooltip("Escala espacial da turbulencia: valores maiores criam desvios mais variados.")]
    [Min(.01f)] public float windFrequency = .3f;
    [Tooltip("Velocidade de mudanca da turbulencia do vento ao longo do tempo.")]
    [Min(0f)] public float windScrollSpeed = .3f;

    [Header("Emissao")]
    [Tooltip("Liga a chuva enquanto este perfil de ambiente estiver ativo.")]
    public bool enabled = true;
    [Tooltip("Quantidade de gotas emitidas por segundo. Valores altos aumentam o custo da chuva.")]
    [Min(0f)] public float emissionRate = 350f;
    [Tooltip("Limite de gotas simultaneas para controlar o custo da chuva.")]
    [Range(1, 10000)] public int maxParticles = 1200;
    [Tooltip("Tempo em segundos para aumentar ou reduzir a emissao ao mudar de ambiente.")]
    [Min(0f)] public float transitionTime = 2f;
    [Tooltip("Largura, altura e profundidade do volume de emissao ao redor da camera, em metros.")]
    public Vector3 volumeSize = new(18f, 12f, 18f);
    [Tooltip("Deslocamento vertical do volume em relacao a camera, em metros.")]
    public float heightOffset = 1f;
    [Tooltip("Distancia maxima em metros para antecipar o volume na direcao do movimento da camera.")]
    [Min(0f)] public float movementLead = 2f;
    [Tooltip("Tempo de vida minimo e maximo das gotas, em segundos.")]
    public Vector2 lifetime = new(.5f, 1.1f);
    [Tooltip("Velocidade minima e maxima de queda das gotas, em metros por segundo.")]
    public Vector2 speed = new(12f, 18f);
    [Tooltip("Inclinacao minima e maxima de cada gota em graus a partir da vertical. Zero significa chuva vertical.")]
    public Vector2 angleRange = new(8f, 8f);
    [Tooltip("Direcao horizontal minima e maxima de cada gota, em graus no mundo; zero aponta para o eixo Z positivo. Para cruzar zero, use valores como 350 e 370.")]
    public Vector2 directionRange = Vector2.zero;
    [SerializeField, HideInInspector, FormerlySerializedAs("angle")] private float legacyAngle = -1f;
    [SerializeField, HideInInspector, FormerlySerializedAs("direction")] private float legacyDirection = -1f;
    [Header("Aparencia")]
    [Tooltip("Largura minima e maxima de cada gota em metros.")]
    public Vector2 dropWidth = new(.012f, .025f);
    [Tooltip("Comprimento do rastro como multiplicador da largura da gota.")]
    [Min(.01f)] public float lengthScale = 12f;
    [Tooltip("Cor e transparencia das gotas. Menor alfa deixa a chuva mais discreta.")]
    public Color color = new(.72f, .8f, .88f, .38f);
    [Tooltip("Transparencia adicional das gotas: zero preserva o alfa da cor e um torna as gotas invisiveis.")]
    [Range(0f, 1f)] public float transparency;
    [Tooltip("Raio em metros da area sem gotas ao redor da camera. Zero desativa a area segura.")]
    [Min(0f)] public float cameraSafeRadius = .5f;
    [Tooltip("Largura em metros da transicao suave entre a area segura e as gotas visiveis.")]
    [Min(0f)] public float cameraSafeFade = .4f;
    [Tooltip("Faz os rastros manterem largura visivel quando vistos de frente, inclusive com a camera inclinada.")]
    public bool freeformStretching = true;

    [Header("Influencia das luzes locais")]
    [Tooltip("Opacidade das gotas sob luz local intensa. Zero deixa as gotas invisiveis e um as deixa opacas; a iluminacao fraca interpola a partir da opacidade normal.")]
    [FormerlySerializedAs("lightVisibilityBoost")]
    [FormerlySerializedAs("lightOpacityReduction")]
    [Range(0f, 1f)] public float lightOpacity = .5f;
    [Tooltip("Quanto a cor das luzes locais colore as gotas. Zero preserva a cor da chuva; um aplica a cor da luz em areas intensamente iluminadas.")]
    [Range(0f, 1f)] public float lightColorInfluence = 1f;
    [Tooltip("Intensidade do brilho e do halo das gotas iluminadas por luzes locais. Zero desativa o brilho; o halo tambem depende do Retro Bloom global estar ativo.")]
    [Min(0f)] public float lightGlowIntensity = 1f;
    [Tooltip("Limite de luzes locais calculadas para cada gota, escolhidas entre as luzes visiveis mais proximas da camera. Zero desativa a influencia da luz na chuva.")]
    [Range(0, RetroLightSystem.MaxLights)] public int maxRainLights = 4;

    [Header("Visibilidade e cobertura")]
    [Tooltip("Emite gotas apenas dentro do campo de visao da camera de jogo. Gotas ja emitidas continuam sua simulacao ate desaparecerem.")]
    public bool onlyVisibleEmission = true;
    [Tooltip("Margem em metros ao redor do campo de visao para evitar falhas nas bordas da tela.")]
    [Min(0f)] public float visibilityMargin = 1f;
    [Tooltip("Distancia maxima em metros para emitir gotas em relacao a camera. Zero desativa o limite; valores menores reduzem particulas e processamento.")]
    [Min(0f)] public float maxEmissionDistance;
    [Tooltip("Exige abertura para o ceu em cada regiao antes de emitir gotas e ativa colisao para impedir que atravessem coberturas com collider.")]
    public bool requireSkyExposure = true;
    [Tooltip("Camadas dos colliders que bloqueiam a chuva, como telhados, tetos e terreno. Exclua as camadas do jogador e dos inimigos.")]
    public LayerMask shelterLayers = Physics.DefaultRaycastLayers;
    [Tooltip("Qualidade da colisao com coberturas. High e mais precisa; Medium e Low usam cache e podem ser imprecisas com objetos moveis.")]
    public ParticleSystemCollisionQuality collisionQuality = ParticleSystemCollisionQuality.High;
    [Tooltip("Fracao da vida total removida da gota ao colidir com uma cobertura. Um elimina a gota imediatamente; valores proximos de um deixam no maximo um breve tempo de vida apos o impacto.")]
    [Range(0f, 1f)] public float collisionLifetimeLoss = .95f;
    [Tooltip("Distancia maxima, em metros, para procurar coberturas acima das gotas. Coberturas mais distantes nao bloqueiam a chuva.")]
    [Min(.1f)] public float skyCheckDistance = 60f;
    [Tooltip("Raio em metros da abertura examinada no fim da verificacao. Zero verifica apenas diretamente acima.")]
    [Min(0f)] public float skyOpeningRadius = 3f;
    [Tooltip("Fracao minima das cinco direcoes que deve estar livre para o ceu. Um exige todas livres; valores menores permitem aberturas parciais.")]
    [Range(0f, 1f)] public float minimumSkyOpenness = .6f;
    [Tooltip("Tamanho em metros das regioes que compartilham uma verificacao de cobertura. Valores menores detectam detalhes menores, mas aumentam o custo.")]
    [Min(.25f)] public float skyCellSize = 2f;
    [Tooltip("Intervalo em segundos para atualizar a verificacao de cada regiao, permitindo acompanhar coberturas moveis.")]
    [Min(.05f)] public float skyCacheDuration = 1f;
    [Tooltip("Maximo de regioes de cobertura verificadas por quadro; cada regiao usa ate cinco raios. Valores maiores atualizam a chuva mais rapido e custam mais CPU.")]
    [Range(1, 256)] public int skyChecksPerFrame = 32;

    private void OnValidate()
    {
        volumeSize = new Vector3(Mathf.Max(.1f, volumeSize.x), Mathf.Max(.1f, volumeSize.y), Mathf.Max(.1f, volumeSize.z));
        lifetime = Ordered(lifetime, .01f);
        speed = Ordered(speed, .01f);
        dropWidth = Ordered(dropWidth, .001f);
        angleRange.x = Mathf.Clamp(angleRange.x, 0f, 80f);
        angleRange.y = Mathf.Clamp(angleRange.y, angleRange.x, 80f);
        directionRange.y = Mathf.Max(directionRange.x, directionRange.y);
        cameraSafeRadius = Mathf.Max(0f, cameraSafeRadius);
        cameraSafeFade = Mathf.Max(0f, cameraSafeFade);
        maxParticles = Mathf.Clamp(maxParticles, 1, 10000);
        maxRainLights = Mathf.Clamp(maxRainLights, 0, RetroLightSystem.MaxLights);
        maxEmissionDistance = Mathf.Max(0f, maxEmissionDistance);
        skyCheckDistance = Mathf.Max(.1f, skyCheckDistance);
        skyOpeningRadius = Mathf.Max(0f, skyOpeningRadius);
        minimumSkyOpenness = Mathf.Clamp01(minimumSkyOpenness);
        skyCellSize = Mathf.Max(.25f, skyCellSize);
        skyCacheDuration = Mathf.Max(.05f, skyCacheDuration);
        skyChecksPerFrame = Mathf.Clamp(skyChecksPerFrame, 1, 256);
        visibilityMargin = Mathf.Max(0f, visibilityMargin);
        CameraRain.ProfileChanged();
    }

    public void OnBeforeSerialize() { }

    public void OnAfterDeserialize()
    {
        if (legacyAngle >= 0f) { angleRange = new Vector2(legacyAngle, legacyAngle); legacyAngle = -1f; }
        if (legacyDirection >= 0f) { directionRange = new Vector2(legacyDirection, legacyDirection); legacyDirection = -1f; }
    }

    private static Vector2 Ordered(Vector2 range, float min)
    {
        range.x = Mathf.Max(min, range.x);
        range.y = Mathf.Max(range.x, range.y);
        return range;
    }
}
