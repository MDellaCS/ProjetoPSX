using UnityEngine;

/// <summary>Esmaecimento compartilhado por todas as particulas e partes do corpo.</summary>
[CreateAssetMenu(menuName = "Projeto PSX/Combat Particles/Fade Profile", fileName = "CombatFadeProfile")]
public sealed class CombatFadeProfile : ScriptableObject
{
    public const float DefaultFadeDuration = .5f;

    [Tooltip("Segundos extras, somados ao tempo de vida normal, em que particulas e partes do corpo esmaecem ate sumir. 0 desativa o fade. Nao afeta a currency, que pisca.")]
    [Min(0f)] public float fadeDuration = DefaultFadeDuration;
    [Tooltip("Forma do esmaecimento. X vai de 0 (fim do fade, desaparecimento) a 1 (inicio do fade); Y e a opacidade (0 invisivel, 1 opaco).")]
    public AnimationCurve fadeOutCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
}
