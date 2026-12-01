using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerInputBuffer", fileName = "PlayerInputBufferSettings")]
public sealed class PlayerInputBufferSettings : ScriptableObject
{
    [Tooltip("Por quanto tempo um input pressionado permanece valido.")]
    [Min(0f)] public float bufferDuration = 0.22f;
}
