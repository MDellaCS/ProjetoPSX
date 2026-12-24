using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/PlayerSwingController", fileName = "PlayerSwingControllerSettings")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSwingControllerSettings : ScriptableObject
{
#if UNITY_EDITOR
    private static PlayerSwingControllerSettings editorDefaultSettings;
    internal static PlayerSwingControllerSettings EditorDefaultSettings
    {
        get
        {
            if (editorDefaultSettings == null)
                editorDefaultSettings = AssetDatabase.LoadAssetAtPath<
                    PlayerSwingControllerSettings>(
                    "Assets/GameData/Player/Config/PlayerSwingControllerSettings.asset");
            return editorDefaultSettings;
        }
    }
#endif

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
    [Tooltip("DuraÃ§Ã£o base de um ciclo completo para corda de 7 metros. Cordas mais longas aumentam proporcionalmente a duraÃ§Ã£o.")]
    [Min(.1f)] public float swingCycleDuration = 2.5f;
    [Tooltip("Abertura lateral global do percurso em oito como proporÃ§Ã£o da corda; 0,25 abre cada lado em atÃ© 25% do comprimento.")]
    [Range(0f, .75f)] public float swingFigureEightOpening = .25f;
    [Tooltip("Velocidade global com que o jogador Ã© puxado atÃ© o ponto no modo Pull To ou atÃ© o percurso Pendulum.")]
    [Min(.1f)] public float swingPullSpeed = 12f;
    [Tooltip("Peso de 0 a 100 para o avanÃ§o do percurso enquanto o jogador Ã© puxado. 0 mantÃ©m o ponto de entrada parado; 100 avanÃ§a no ritmo normal do ciclo.")]
    [Range(0f, 100f)] public float swingEntryPathWeight = 35f;
    [Tooltip("Raio global dos gizmos que marcam os pontos de swing.")]
    [Min(.01f)] public float debugGizmoRadius = .18f;
    [HideInInspector] [Range(0f, 85f)]
    public float swingAngleAmplitude = 35f; // Mantido para preservar assets antigos; configurado por ponto de swing.
    [Tooltip("Curva do ciclo: X Ã© o progresso de 0 a 1 e Y percorre o oito de 0 a 1 uma vez. O prÃ³prio percurso jÃ¡ alterna entre ida e volta.")]
    public AnimationCurve swingMotionCurve = new(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));
    [Tooltip("Impulso horizontal somado Ã  velocidade do jogador ao saltar para fora do swing, na direÃ§Ã£o para a qual estÃ¡ virado.")]
    [Min(0f)] public float jumpReleaseForwardForce = 3f;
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
        swingFigureEightOpening = Mathf.Clamp(swingFigureEightOpening, 0f, .75f);
        swingPullSpeed = Mathf.Max(.1f, swingPullSpeed);
        swingEntryPathWeight = Mathf.Clamp(swingEntryPathWeight, 0f, 100f);
        debugGizmoRadius = Mathf.Max(.01f, debugGizmoRadius);
        ropeWidth = Mathf.Max(.001f, ropeWidth);
    }
}

