using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Settings/Game Settings", fileName = "GameSettingsProfile")]
public sealed class GameSettingsProfile : ScriptableObject
{
    [Header("Defaults")]
    [Tooltip("Valores usados quando o jogador ainda não salvou preferências.")]
    [SerializeField] private GameSettingsData defaults = new GameSettingsData();

    public GameSettingsData CreateDefaults() => defaults.Copy();
}
