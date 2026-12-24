using UnityEngine;

/// <summary>Configuracoes globais do texto usado nos gizmos de volume.</summary>
[CreateAssetMenu(menuName = "Projeto PSX/Debug/Texto de Gizmos de Volume", fileName = "VolumeGizmoTextSettings")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class VolumeGizmoTextSettings : ScriptableObject
{
    private static VolumeGizmoTextSettings instance;

    [Tooltip("Exibe textos animados nos gizmos de volume que usam este sistema.")]
    public bool enabled = true;
    [Tooltip("Largura maxima de cada palavra nas faces do volume.")]
    [Min(.05f)] public float wordWidth = 1.5f;
    [Tooltip("Espaco horizontal entre palavras, proporcional a sua largura.")]
    [Range(1f, 3f)] public float horizontalSpacing = 1.2f;
    [Tooltip("Espaco vertical entre linhas, proporcional a altura do texto.")]
    [Range(1f, 4f)] public float rowSpacing = 1.3f;
    [Tooltip("Inclinacao das palavras em graus sobre cada face.")]
    [Range(-45f, 45f)] public float tilt = 12f;
    [Tooltip("Velocidade do deslocamento horizontal em unidades locais por segundo.")]
    [Min(0f)] public float speed = .12f;
    [Tooltip("Espessura do contorno das letras em pixels da textura da fonte.")]
    [Range(.5f, 4f)] public float outline = 1.5f;
    [Tooltip("Opacidade do texto de debug nos volumes.")]
    [Range(0f, 1f)] public float opacity = .9f;

    internal static VolumeGizmoTextSettings Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<VolumeGizmoTextSettings>("Debug/VolumeGizmoTextSettings");
            if (instance == null)
            {
                instance = CreateInstance<VolumeGizmoTextSettings>();
                instance.hideFlags = HideFlags.HideAndDontSave;
            }
            return instance;
        }
    }
}

