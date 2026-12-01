using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerSwingController", fileName = "PlayerSwingControllerSettings")]
public sealed class PlayerSwingControllerSettings : ScriptableObject
{
    [Tooltip("Permite soltar a corda ao pressionar o input normal de pulo.")]
    public bool releaseOnJump = true;
    [Tooltip("O ponto precisa estar pelo menos esta altura acima do centro do jogador.")]
    [Min(0f)] public float minimumAnchorHeight = .75f;
    [Tooltip("Margem interna da tela usada para considerar um ponto de balanco visivel pela camera.")]
    [Range(0f, .4f)] public float cameraViewportMargin = .03f;
    [Tooltip("Camadas que podem bloquear a linha de alcance ate o ponto.")]
    public LayerMask obstructionMask = Physics.DefaultRaycastLayers;
    [Tooltip("Distancia final antes da ancora em que um collider pode ser tratado como a superficie onde o ponto foi colocado.")]
    [Min(0f)] public float anchorSurfaceTolerance = .25f;
    [Tooltip("Duracao de um ciclo completo do movimento configurado pela curva.")]
    [Min(.1f)] public float swingCycleDuration = 2.5f;
    [Tooltip("Angulo maximo para cada lado em torno da posicao inicial do jogador, em graus.")]
    [Range(0f, 85f)] public float swingAngleAmplitude = 35f;
    [Tooltip("Curva repetida a cada ciclo. O eixo X e o progresso de 0 a 1; o eixo Y vai de -1 a 1 e define o deslocamento entre os lados do arco.")]
    public AnimationCurve swingMotionCurve = new(
        new Keyframe(0f, 0f, 6.283f, 6.283f),
        new Keyframe(.25f, 1f, 0f, 0f),
        new Keyframe(.5f, 0f, -6.283f, -6.283f),
        new Keyframe(.75f, -1f, 0f, 0f),
        new Keyframe(1f, 0f, 6.283f, 6.283f));
    [Tooltip("Impulso vertical extra somado ao pulo normal ao soltar o balanco com o input de pulo.")]
    [Min(0f)] public float jumpReleaseUpwardSpeed = 2f;
    [Tooltip("Faz o corpo acompanhar gradualmente a direcao horizontal do balanco.")]
    public bool faceSwingDirection = true;
    [Tooltip("Rapidez de rotacao do corpo enquanto balanca, em graus por segundo.")]
    [Min(0f)] public float swingRotationSpeed = 540f;
    [Tooltip("Solta o jogador se o motor detectar colisao com parede, teto ou chao durante o arco.")]
    public bool detachOnWorldCollision = true;
    [Tooltip("Ponto local do jogador onde a corda visual se conecta, normalmente perto da mao.")]
    public Vector3 ropeAttachOffset = new(0f, 1.5f, 0f);
    [Tooltip("Largura da corda visual em unidades do mundo.")]
    [Min(.001f)] public float ropeWidth = .035f;
    [Tooltip("Cor aplicada a corda visual durante o balanco.")]
    public Color ropeColor = Color.white;
    private void OnValidate()
    {
        swingCycleDuration = Mathf.Max(.1f, swingCycleDuration);
        swingAngleAmplitude = Mathf.Clamp(swingAngleAmplitude, 0f, 85f);
        ropeWidth = Mathf.Max(.001f, ropeWidth);
    }
}
