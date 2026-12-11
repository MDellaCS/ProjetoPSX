using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Settings/PlayerMovementSettings", fileName = "PlayerMovementSettings") ]
public sealed class PlayerMovementSettings : ScriptableObject
{
    [Tooltip("Multiplicador do raio da capsula de colisao enquanto o jogador escala. Reduza para evitar que a capsula se prenda aos degraus e trilhos; o valor original volta ao sair da escada.")]
    [Range(.2f, 1f)] public float ladderCollisionRadiusMultiplier = .55f;
    [Tooltip("Velocidade base maxima ao andar no chao.")]
    [Min(0f)] public float speed = 8f;
    [Tooltip("Rapidez para atingir a velocidade desejada ao comecar a andar.")]
    [Min(0f)] public float acceleration = 120f;
    [Tooltip("Desaceleracao ao soltar completamente o movimento.")]
    [Min(0f)] public float releaseDeceleration = 90f;
    [Tooltip("Desaceleracao ao segurar a direcao oposta ao movimento atual.")]
    [Min(0f)] public float reverseDeceleration = 220f;
    [Tooltip("Desaceleracao do momentum extra ao voltar para a Speed normal.")]
    [Min(0f)] public float momentumDeceleration = 61f;
    [Tooltip("Rapidez com que o visual gira para a direcao de movimento normal.")]
    [Min(0f)] public float rotationSpeed = 17f;
    [Tooltip("Quao rapido a velocidade de corrida restante desaparece ao iniciar um ataque.")]
    [Min(0f)] public float attackMomentumDeceleration = 80f;
    [Tooltip("Multiplicador da velocidade de movimento enquanto o jogador esta agachado.")]
    [Range(0f, 1f)] public float crouchSpeedMultiplier = 0.5f;
    [Tooltip("Multiplicador da altura da capsula de colisao ao agachar ou deslizar.")]
    [Range(0.2f, 1f)] public float crouchingHeightMultiplier = 0.6f;
    [Tooltip("Largura da capsula agachada como porcentagem do maximo fisicamente possivel para sua altura. 1 = o mais largo permitido.")]
    [Range(0.1f, 1f)] public float crouchingRadiusPercentOfHeight = 0.815f;
    [Tooltip("Velocidade de transicao da colisao entre em pe e agachado.")]
    [Min(0f)] public float colliderResizeSpeed = 15f;
    [Tooltip("Camadas que bloqueiam o retorno para a altura em pe.")]
    public LayerMask standingClearanceMask = Physics.DefaultRaycastLayers;
    [Tooltip("Folga extra acima da cabeca exigida antes de voltar a ficar em pe, em unidades do mundo.")]
    [Min(0f)] public float standingClearancePadding = 0.05f;
    [Tooltip("Multiplicador da Speed necessario para iniciar um slide. 1.1 significa 110% da velocidade base.")]
    [Min(0f)] public float slideStartSpeedPercent = 1.1f;
    [Tooltip("Velocidade abaixo da qual o slide termina.")]
    [Min(0f)] public float slideEndSpeed = 0f;
    [Tooltip("Quanto o slide perde de velocidade no chao plano.")]
    [Min(0f)] public float slideFriction = 16f;
    [Tooltip("Aceleracao adicional ao deslizar em uma descida.")]
    [Min(0f)] public float slideSlopeAcceleration = 24f;
    [Tooltip("Velocidade, em graus por segundo, para curvar Slide, Dash e Dash Jump.")]
    [Min(0f)] public float steeringStrength = 40f;
    [Tooltip("Aceleracao que puxa o player para baixo em inclinacoes acima do limite configurado no PlayerCharacterController.")]
    [Min(0f)] public float steepSlopeSlideAcceleration = 30f;
    [Tooltip("Velocidade maxima ao escorregar automaticamente por uma inclinacao muito alta.")]
    [Min(0f)] public float steepSlopeMaximumSlideSpeed = 10f;
    [Tooltip("Aceleracao vertical aplicada ao player. Deve ser negativa para puxar para baixo.")]
    public float gravity = -60f;
    [Tooltip("Velocidade maxima de queda, aplicada a gravidade e Launch Up.")]
    [Min(2f)] public float terminalFallSpeed = 30f;
    [Tooltip("Altura vertical global desejada para o pulo, em metros, antes do modificador do moveset. A curva de subida preserva esta altura em terreno plano.")]
    [Min(0f)] public float jumpHeight = 3.5f;
    [Tooltip("Tempo, em segundos, após sair de uma borda em que ainda é possível iniciar o pulo do chão.")]
    [Min(0f)] public float coyoteTime = 0.12f;
    [Tooltip("Janela maxima, em segundos, em que segurar o botao reduz a gravidade durante a subida. O apice ainda e resolvido pela velocidade e gravidade.")]
    [Min(.05f)] public float jumpDuration = .25f;
    [Tooltip("Multiplicador da gravidade enquanto o botao de pulo esta pressionado e o jogador ainda sobe. Valores abaixo de 1 prolongam e elevam o salto; 1 desativa a extensao por segurar.")]
    [Range(0.05f, 1f)] public float jumpHoldGravityMultiplier = .35f;
    [Tooltip("Duração global do estado de dash. Controla steering, dash-jump, cancelamentos e a troca para a animação seguinte; não altera o impulso inicial.")]
    [Min(0f)] public float dashDuration = .3f;
    [Tooltip("Aceleracao usada para mudar direcao e velocidade enquanto existe input no ar.")]
    [Min(0f)] public float airControl = 40f;
    [Tooltip("Multiplicador da Speed no chao que limita a velocidade no ar.")]
    [Min(0f)] public float airMaxSpeedMultiplier = 1f;
    [Tooltip("Desaceleracao passiva do momentum no ar quando nao existe input.")]
    [Min(0f)] public float airDrag = 8f;
    [Tooltip("Impulso horizontal que tira o player de cima de um inimigo.")]
    [Min(0f)] public float enemyHeadSeparationSpeed = 10f;
    [Tooltip("Peso relativo do jogador usado em grapple e outras interacoes de gameplay. Nao altera gravidade, queda ou movimento normal.")]
    [Min(.01f)] public float interactionWeight = 1f;
    private void OnValidate()
    {
        if (gravity > 0f) gravity = -gravity;
        terminalFallSpeed = Mathf.Max(2f, terminalFallSpeed);
        jumpHeight = Mathf.Max(0f, jumpHeight);
        coyoteTime = Mathf.Max(0f, coyoteTime);
        jumpDuration = Mathf.Max(.05f, jumpDuration);
        jumpHoldGravityMultiplier = Mathf.Clamp(jumpHoldGravityMultiplier, .05f, 1f);
    }
}

