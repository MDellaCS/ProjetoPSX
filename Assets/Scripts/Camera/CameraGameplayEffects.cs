using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Converte estados do gameplay em camadas da camera. Nao calcula Follow,
/// orbita, colisao ou shake.
/// </summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraGameplayEffects : MonoBehaviour
{
    [Tooltip("Arquivo com os ajustes de efeitos de combate e Heat da camera.")]
    [SerializeField] private CameraGameplayEffectsSettings settings;
    private CameraGameplayEffectsSettings Settings => settings != null ? settings : DefaultSettings;
    private static CameraGameplayEffectsSettings defaultSettings;
    private static CameraGameplayEffectsSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<CameraGameplayEffectsSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    private const string CombatModifierId = "Gameplay.Combat";

    private float combatDistanceOffset => Settings.combatDistanceOffset;
    private float combatPitchOffset => Settings.combatPitchOffset;
    private float combatBlendTime => Settings.combatBlendTime;

    private AnimationCurve positiveHeatEffectsCurve => Settings.positiveHeatEffectsCurve;
    private float heatBlendTime => Settings.heatBlendTime;

    private float maximumHeatPeripheralBlur => Settings.maximumHeatPeripheralBlur;

    [Header("Heat - Ajuste termico de cores")]
    [Tooltip("Global Volume que recebera uma copia runtime do Profile para o grading termico. Se vazio, encontra o primeiro Volume global ativo.")]
    [SerializeField] private Volume thermalVolume;
    private float maximumHeatTemperature => Settings.maximumHeatTemperature;
    private float maximumHeatSaturation => Settings.maximumHeatSaturation;
    private float maximumHeatContrast => Settings.maximumHeatContrast;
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

