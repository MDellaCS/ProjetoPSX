using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerHitboxController", fileName = "PlayerHitboxControllerSettings")]
public sealed class PlayerHitboxControllerSettings : ScriptableObject
{
    [Tooltip("Camadas consultadas pelas hitboxes de ataques. Inclua os inimigos e objetos interativos que podem receber golpes.")]
    public LayerMask hitboxQueryMask = Physics.DefaultRaycastLayers;
}
