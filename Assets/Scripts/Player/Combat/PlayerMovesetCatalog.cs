using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Player/PlayerMovesetCatalog", menuName = "Projeto PSX/Player/Moveset Catalog")]
public sealed class PlayerMovesetCatalog : ScriptableObject
{
    [Tooltip("Moveset aplicado ao jogador ao iniciar uma sessão, antes de qualquer troca manual.")]
    public PlayerMovesetDefinition startingMoveset;
    [Tooltip("Moveset Human usado pelo botao Next Moveset do F4 para alternar com Mechanism.")]
    public PlayerMovesetDefinition humanMoveset;
    [Tooltip("Armas do modo Mechanism disponiveis para troca pelo jogador. A ordem define a sequencia da troca.")]
    public List<PlayerMovesetDefinition> availableMovesets = new();

    public static PlayerMovesetCatalog Load() =>
        Resources.Load<PlayerMovesetCatalog>("Player/PlayerMovesetCatalog");
}
