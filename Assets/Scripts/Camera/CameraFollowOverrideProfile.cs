using UnityEngine;

/// <summary>Ajustes de Follow With Overrides usados pelos Camera Triggers.</summary>
[CreateAssetMenu(menuName = "Projeto PSX/Camera/Follow With Overrides Profile", fileName = "FollowWithOverridesProfile")]
public sealed class CameraFollowOverrideProfile : ScriptableObject
{
    [Tooltip("Deslocamento local em Follow With Overrides. Em On Rails soma-se ao offset da camera; cada eixo acompanha a orientacao da camera.")]
    [SerializeField] private Vector3 positionOffset;
    [Tooltip("Distancia da camera ao jogador. Em On Rails, define quanto a camera recua pelo spline a partir do ponto mais proximo do jogador.")]
    [Min(.1f)] [SerializeField] private float distance = 5.7f;
    [Tooltip("Direcao horizontal inicial da camera em graus no mundo, usada ao entrar na zona. 180 graus coloca a camera no lado oposto ao valor zero.")]
    [SerializeField] private float yaw = 180f;
    [Tooltip("Inclinacao vertical fixa da camera em graus. Valores positivos olham de cima para baixo.")]
    [Range(-89f, 89f)] [SerializeField] private float pitch = 18f;
    [Tooltip("Quando marcado, o mouse gira a camera horizontalmente enquanto o jogador estiver na zona. O Yaw e apenas a rotacao inicial ao entrar.")]
    [SerializeField] private bool allowMouseControl;

    public Vector3 PositionOffset => positionOffset;
    public float Distance => Mathf.Max(.1f, distance);
    public float Yaw => yaw;
    public float Pitch => Mathf.Clamp(pitch, -89f, 89f);
    public bool AllowMouseControl => allowMouseControl;
}
