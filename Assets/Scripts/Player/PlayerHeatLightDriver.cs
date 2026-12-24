using UnityEngine;

/// <summary>Adapta o Heat do jogador aos valores de um emissor local, sem acoplar combate a iluminacao.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Projeto PSX/Player/Player Heat Light Driver")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerHeatLightDriver : MonoBehaviour
{
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerHeatLightDriverSettings settings;
    private PlayerHeatLightDriverSettings Settings => settings != null ? settings : DefaultSettings;
    private static PlayerHeatLightDriverSettings defaultSettings;
    private static PlayerHeatLightDriverSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerHeatLightDriverSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    [Header("Referencias")]
    [Tooltip("Emissor retro controlado pelo Heat. Se vazio, procura um emissor neste objeto.")]
    [SerializeField] private LocalLightEmitter emitter;
    [Tooltip("Fonte do Heat. Se vazio, procura PlayerHeat neste objeto.")]
    [SerializeField] private PlayerHeat heat;

    private float minimumIntensityMultiplier => Settings.minimumIntensityMultiplier;
    private float maximumIntensityMultiplier => Settings.maximumIntensityMultiplier;
    private float minimumRangeMultiplier => Settings.minimumRangeMultiplier;
    private float maximumRangeMultiplier => Settings.maximumRangeMultiplier;
    private float responseTime => Settings.responseTime;
    private float maximumHeatPulse => Settings.maximumHeatPulse;
    private float pulseFrequency => Settings.pulseFrequency;

    private float intensityVelocity;
    private float rangeVelocity;
    private float currentIntensityMultiplier;
    private float currentRangeMultiplier;
    private PlayerMovesetController movesetController;
    private bool heatModifiersApplied;

    private void Awake() => ResolveReferences();

    private void OnEnable()
    {
        ResolveReferences();
        currentIntensityMultiplier = minimumIntensityMultiplier;
        currentRangeMultiplier = minimumRangeMultiplier;
        intensityVelocity = 0f;
        rangeVelocity = 0f;
        ResetModifiers();
    }

    private void OnDisable()
    {
        ResetModifiers();
    }

    private void Update()
    {
        ResolveReferences();
        if (emitter == null)
            return;

        if (heat == null || movesetController == null || movesetController.Moveset == null ||
            !heat.IsHeatModeActive)
        {
            if (heatModifiersApplied)
            {
                ResetModifiers();
                currentIntensityMultiplier = minimumIntensityMultiplier;
                currentRangeMultiplier = minimumRangeMultiplier;
                intensityVelocity = rangeVelocity = 0f;
            }
            return;
        }

        float normalizedHeat = Mathf.Clamp01(heat.CurrentHeat / Mathf.Max(1f, heat.MaxHeat));
        float targetIntensity = Mathf.Lerp(minimumIntensityMultiplier, maximumIntensityMultiplier, normalizedHeat);
        float targetRange = Mathf.Lerp(minimumRangeMultiplier, maximumRangeMultiplier, normalizedHeat);

        if (responseTime <= 0f)
        {
            currentIntensityMultiplier = targetIntensity;
            currentRangeMultiplier = targetRange;
        }
        else
        {
            currentIntensityMultiplier = Mathf.SmoothDamp(currentIntensityMultiplier, targetIntensity,
                ref intensityVelocity, responseTime, Mathf.Infinity, Time.deltaTime);
            currentRangeMultiplier = Mathf.SmoothDamp(currentRangeMultiplier, targetRange,
                ref rangeVelocity, responseTime, Mathf.Infinity, Time.deltaTime);
        }

        float pulse = normalizedHeat * maximumHeatPulse * Mathf.Sin(Time.time * pulseFrequency * Mathf.PI * 2f);
        Apply(currentIntensityMultiplier * (1f + pulse));
        heatModifiersApplied = true;
    }

    private void ResetModifiers()
    {
        if (emitter != null)
        {
            emitter.DynamicIntensityMultiplier = 1f;
            emitter.SetRangeMultiplier(1f);
        }
        heatModifiersApplied = false;
    }

    private void Apply(float intensityMultiplier)
    {
        if (emitter == null)
            return;
        emitter.DynamicIntensityMultiplier = Mathf.Max(0f, intensityMultiplier);
        emitter.SetRangeMultiplier(currentRangeMultiplier);
    }

    private void ResolveReferences()
    {
        if (emitter == null)
            emitter = GetComponent<LocalLightEmitter>();
        if (heat == null)
            heat = GetComponent<PlayerHeat>();
        if (movesetController == null)
            movesetController = GetComponent<PlayerMovesetController>();
    }
}

