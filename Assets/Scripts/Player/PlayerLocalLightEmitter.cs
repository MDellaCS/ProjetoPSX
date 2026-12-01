using UnityEngine;

[AddComponentMenu("Projeto PSX/Player/Local Light Emitter")]
public sealed class PlayerLocalLightEmitter : LocalLightEmitter
{
    [Tooltip("Arquivo com os ajustes da luz local do jogador.")]
    [SerializeField] private PlayerLocalLightEmitterSettings settings;
    private Vector3 lastPositionOffset;
    private Vector3 lastRotationOffset;
    private float lastIntensityMultiplier;
    private bool lastPreviewFlicker;

    protected override Vector3 EffectivePositionOffset => settings != null ? settings.positionOffset : base.EffectivePositionOffset;
    protected override Vector3 EffectiveRotationOffset => settings != null ? settings.rotationOffset : base.EffectiveRotationOffset;
    protected override float EffectiveIntensityMultiplier => settings != null ? settings.intensityMultiplier : base.EffectiveIntensityMultiplier;
    protected override bool EffectivePreviewFlickerInEditor => settings != null ? settings.previewFlickerInEditor : base.EffectivePreviewFlickerInEditor;

    protected override void OnEnable()
    {
        PlayerMovesetController movesetController = Application.isPlaying
            ? GetComponent<PlayerMovesetController>() : null;
        if (movesetController != null)
            Profile = movesetController.Moveset != null
                ? movesetController.Moveset.LightProfile : null;
        else if (settings != null)
            Profile = settings.profile;
        base.OnEnable();
    }

    protected override void Update()
    {
        if (lastPositionOffset != EffectivePositionOffset ||
            lastRotationOffset != EffectiveRotationOffset ||
            !Mathf.Approximately(lastIntensityMultiplier, EffectiveIntensityMultiplier) ||
            lastPreviewFlicker != EffectivePreviewFlickerInEditor)
        {
            lastPositionOffset = EffectivePositionOffset;
            lastRotationOffset = EffectiveRotationOffset;
            lastIntensityMultiplier = EffectiveIntensityMultiplier;
            lastPreviewFlicker = EffectivePreviewFlickerInEditor;
            base.OnValidate();
        }
        base.Update();
    }
}
