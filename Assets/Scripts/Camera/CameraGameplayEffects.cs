using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Converte estados do gameplay em camadas da camera. Nao calcula Follow,
/// orbita, colisao ou shake.
/// </summary>
[DisallowMultipleComponent]
public sealed class CameraGameplayEffects : MonoBehaviour
{
    private const string CombatModifierId = "Gameplay.Combat";

    [Header("Combat")]
    [Tooltip("Metros somados a distancia base da camera enquanto o player esta em combate. Use valor negativo para aproximar.")]
    [SerializeField] private float combatDistanceOffset = 1.15f;
    [Tooltip("Graus somados ao Pitch da camera enquanto o player esta em combate. Valores positivos mostram o player mais de cima.")]
    [SerializeField] private float combatPitchOffset = 10f;
    [Tooltip("Tempo de transicao para entrar e sair do enquadramento de combate.")]
    [Min(0f)] [SerializeField] private float combatBlendTime = .75f;

    [Header("Heat - Transicao dos efeitos")]
    [Tooltip("Controla a intensidade do blur e do ajuste termico de cores conforme o Heat positivo. X e o Heat normalizado (0 a 1); Y e a intensidade dos efeitos, limitada entre 0 e 1.")]
    [SerializeField] private AnimationCurve positiveHeatEffectsCurve =
        AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Tempo de suavizacao das mudancas de intensidade do blur e do ajuste termico de cores.")]
    [Min(0f)] [SerializeField] private float heatBlendTime = .2f;

    [Header("Heat - Blur periferico")]
    [Tooltip("Forca maxima do blur periferico no Heat positivo. Zero desliga o efeito; valores maiores desfocam mais os cantos.")]
    [Range(0f, 8f)] [SerializeField] private float maximumHeatPeripheralBlur = 1f;

    [Header("Heat - Ajuste termico de cores")]
    [Tooltip("Global Volume que recebera uma copia runtime do Profile para o grading termico. Se vazio, encontra o primeiro Volume global ativo.")]
    [SerializeField] private Volume thermalVolume;
    [Tooltip("Temperatura adicionada ao valor base do Volume na intensidade maxima do Heat. Valores positivos deixam a imagem mais quente.")]
    [Range(-100f, 100f)] [SerializeField] private float maximumHeatTemperature = 35f;
    [Tooltip("Saturacao adicionada ao valor base do Volume na intensidade maxima do Heat.")]
    [Range(-100f, 100f)] [SerializeField] private float maximumHeatSaturation = 8f;
    [Tooltip("Contraste adicionado ao valor base do Volume na intensidade maxima do Heat.")]
    [Range(-100f, 100f)] [SerializeField] private float maximumHeatContrast = 8f;
    private static readonly int HeatPeripheralBlurId =
        Shader.PropertyToID("_HeatPeripheralBlur");
    private Transform player;
    private CameraEffectStack effects;
    private PlayerCombatStatus combatStatus;
    private PlayerHeat playerHeat;
    private float combatWeight;
    private float combatVelocity;
    private float heatWeight;
    private float heatVelocity;
    private WhiteBalance whiteBalance;
    private ColorAdjustments colorAdjustments;
    private float baseTemperature;
    private float baseSaturation;
    private float baseContrast;
    private bool thermalProfileInitialized;
    private static Volume cachedGlobalVolume;
    private static bool hasSearchedGlobalVolume;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGlobalVolumeCache()
    {
        cachedGlobalVolume = null;
        hasSearchedGlobalVolume = false;
    }

    private void OnEnable()
    {
        if (!TryGetComponent(out CameraRain rain))
            rain = gameObject.AddComponent<CameraRain>();
        rain.enabled = true;
        rain.Initialize();
    }

    internal void Initialize(Transform playerTarget, CameraEffectStack stack)
    {
        player = playerTarget;
        FogRuntime.Player = playerTarget;
        effects = stack;
        // Uma troca de cena destroi o Volume global antigo; sem isso a busca em
        // cache nunca seria refeita e o grading termico pararia silenciosamente.
        if (cachedGlobalVolume == null)
            hasSearchedGlobalVolume = false;
        ResolvePlayerComponents();
        EnsureThermalProfile();
    }

    private void Update()
    {
        if (player == null || effects == null)
            return;
        ResolvePlayerComponents();
        EnsureThermalProfile();
        UpdateCombatEffect();
        UpdateHeatEffect();
    }

    private void OnDisable()
    {
        if (TryGetComponent(out CameraRain rain))
            rain.enabled = false;
        if (FogRuntime.Player == player)
            FogRuntime.Player = null;
        if (effects != null)
        {
            effects.RemoveModifier(CombatModifierId);
        }
        Shader.SetGlobalFloat(HeatPeripheralBlurId, 0f);
    }

    private void OnValidate()
    {
        if (positiveHeatEffectsCurve == null ||
            positiveHeatEffectsCurve.length == 0)
        {
            positiveHeatEffectsCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }

    private void ResolvePlayerComponents()
    {
        if (combatStatus == null)
            combatStatus = player.GetComponent<PlayerCombatStatus>();
        if (playerHeat == null)
            playerHeat = player.GetComponent<PlayerHeat>();
    }

    private void UpdateCombatEffect()
    {
        float targetWeight = combatStatus != null &&
            !combatStatus.IsOutOfCombat ? 1f : 0f;
        combatWeight = Damp(combatWeight, targetWeight,
            ref combatVelocity, combatBlendTime);
        CameraModifier modifier = CameraModifier.Identity;
        modifier.distanceOffset = combatDistanceOffset * combatWeight;
        modifier.pitchOffset = combatPitchOffset * combatWeight;
        effects.SetModifier(CombatModifierId, modifier);
    }

    private void UpdateHeatEffect()
    {
        float normalizedHeat = playerHeat != null && playerHeat.IsHeatModeActive && playerHeat.InitialMaxHeat > 0f
            ? Mathf.Clamp01(playerHeat.CurrentHeat / playerHeat.InitialMaxHeat) : 0f;
        float targetWeight = Mathf.Clamp01(positiveHeatEffectsCurve != null
            ? positiveHeatEffectsCurve.Evaluate(normalizedHeat)
            : normalizedHeat);
        heatWeight = Damp(heatWeight, targetWeight,
            ref heatVelocity, heatBlendTime);
        Shader.SetGlobalFloat(HeatPeripheralBlurId,
            maximumHeatPeripheralBlur * heatWeight);

        ApplyThermalColorGrading();
    }

    private void ApplyThermalColorGrading()
    {
        if (whiteBalance == null || colorAdjustments == null)
            return;

        whiteBalance.temperature.value = baseTemperature +
            maximumHeatTemperature * heatWeight;
        colorAdjustments.saturation.value = baseSaturation +
            maximumHeatSaturation * heatWeight;
        colorAdjustments.contrast.value = baseContrast +
            maximumHeatContrast * heatWeight;
    }

    private void EnsureThermalProfile()
    {
        if (thermalProfileInitialized)
        {
            // Volume/profile destruidos (troca de cena): descarta o estado e
            // procura o novo Volume global.
            if (thermalVolume != null && whiteBalance != null &&
                colorAdjustments != null)
                return;

            thermalProfileInitialized = false;
            whiteBalance = null;
            colorAdjustments = null;
            if (cachedGlobalVolume == null)
                hasSearchedGlobalVolume = false;
        }

        if (thermalVolume == null)
        {
            if (cachedGlobalVolume == null && !hasSearchedGlobalVolume)
            {
                hasSearchedGlobalVolume = true;
                foreach (Volume volume in FindObjectsByType<Volume>(
                             FindObjectsInactive.Exclude))
                {
                    if (volume != null && volume.isGlobal)
                    {
                        cachedGlobalVolume = volume;
                        break;
                    }
                }
            }
            thermalVolume = cachedGlobalVolume;
        }
        if (thermalVolume == null)
            return;

        // Volume.profile instancia uma copia do sharedProfile em runtime;
        // portanto o Profile asset original nunca recebe estas alteracoes.
        VolumeProfile runtimeProfile = thermalVolume.profile;
        if (!runtimeProfile.TryGet(out whiteBalance))
            whiteBalance = runtimeProfile.Add<WhiteBalance>(true);
        if (!runtimeProfile.TryGet(out colorAdjustments))
            colorAdjustments = runtimeProfile.Add<ColorAdjustments>(true);

        baseTemperature = whiteBalance.temperature.value;
        baseSaturation = colorAdjustments.saturation.value;
        baseContrast = colorAdjustments.contrast.value;
        whiteBalance.temperature.overrideState = true;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.contrast.overrideState = true;
        thermalProfileInitialized = true;
    }

    private static float Damp(float current, float target,
        ref float velocity, float smoothTime)
    {
        return smoothTime <= 0f ? target : Mathf.SmoothDamp(
            current, target, ref velocity, smoothTime,
            Mathf.Infinity, Time.unscaledDeltaTime
        );
    }
}
