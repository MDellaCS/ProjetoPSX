using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/Local Light Emitter", fileName = "PlayerLocalLightEmitterSettings")]
public sealed class PlayerLocalLightEmitterSettings : ScriptableObject
{
    [Tooltip("Perfil inicial de luz do jogador. O moveset ativo pode substitui-lo durante o jogo.")]
    public LocalLightProfile profile;
    [Tooltip("Deslocamento local aplicado as luzes do jogador, em metros.")]
    public Vector3 positionOffset;
    [Tooltip("Rotacao local das luzes do jogador, em graus.")]
    public Vector3 rotationOffset;
    [Tooltip("Multiplica a intensidade base das luzes do jogador.")]
    [Min(0f)] public float intensityMultiplier = 1f;
    [Tooltip("Mostra a oscilacao das luzes do jogador tambem no editor.")]
    public bool previewFlickerInEditor;
}
