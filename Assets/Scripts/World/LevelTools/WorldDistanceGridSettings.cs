using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Level Tools/World Distance Grid", fileName = "WorldDistanceGridSettings")]
public sealed class WorldDistanceGridSettings : ScriptableObject
{
    [SerializeField, Tooltip("Distância entre linhas da grade próxima, em unidades do mundo.")]
    private float nearSpacing = 1f;
    [SerializeField, Tooltip("Distância entre linhas da grade distante, em unidades do mundo.")]
    private float farSpacing = 5f;
    [SerializeField, Tooltip("Extensão da grade para cada lado do centro, em unidades do mundo.")]
    private float extent = 100f;
    [SerializeField, Tooltip("Altura vertical do plano da grade no mundo.")]
    private float height;
    [SerializeField, Tooltip("Cor das linhas da grade próxima.")]
    private Color nearColor = new Color(0.25f, 0.8f, 1f, 0.35f);
    [SerializeField, Tooltip("Cor das linhas da grade distante.")]
    private Color farColor = new Color(1f, 0.65f, 0.2f, 0.7f);
    [SerializeField, Range(0f, 1f), Tooltip("Transparência das linhas da grade próxima: 0 fica invisível e 1 fica opaca.")]
    private float nearOpacity = 0.35f;
    [SerializeField, Range(0f, 1f), Tooltip("Transparência das linhas da grade distante: 0 fica invisível e 1 fica opaca.")]
    private float farOpacity = 0.7f;

    public float NearSpacing => Mathf.Max(0.01f, nearSpacing);
    public float FarSpacing => Mathf.Max(0.01f, farSpacing);
    public float Extent => Mathf.Max(0.1f, extent);
    public float Height => height;
    public Color NearColor => WithOpacity(nearColor, nearOpacity);
    public Color FarColor => WithOpacity(farColor, farOpacity);

    private static Color WithOpacity(Color color, float opacity)
    {
        color.a = Mathf.Clamp01(opacity);
        return color;
    }
}
