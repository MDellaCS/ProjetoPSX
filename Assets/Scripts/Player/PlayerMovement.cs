using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-1000)]
[RequireComponent(typeof(PlayerState))]
public partial class PlayerMovement : MonoBehaviour
{
    private const float DefaultDashImpulse = 12.8f;
    private const float DefaultDashCooldown = 1.3f;
    private const float DashJumpDescentDragMultiplier = 2.375f;
    private const float GroundedDownwardBias = -2f;
    private const float EnemyGroundContactGracePeriod = .12f;
    private const float FloatContactTolerance = .4f;

    private enum RecoveryCancelAction
    {
        None,
        Jump,
        Dash
    }

    private float speed => settings.speed;
    private PlayerMovesetDefinition CurrentMoveset => movesetController != null
        ? movesetController.Moveset
        : null;
    private float acceleration => settings.acceleration *
        (CurrentMoveset != null ? Mathf.Max(0f, CurrentMoveset.accelerationMultiplier) : 1f);
    private float releaseDeceleration => settings.releaseDeceleration *
        (CurrentMoveset != null ? Mathf.Max(0f, CurrentMoveset.releaseDecelerationMultiplier) : 1f);
    private float reverseDeceleration => settings.reverseDeceleration *
        (CurrentMoveset != null ? Mathf.Max(0f, CurrentMoveset.reverseDecelerationMultiplier) : 1f);
    private float momentumDeceleration => settings.momentumDeceleration *
        (CurrentMoveset != null ? Mathf.Max(0f, CurrentMoveset.momentumDecelerationMultiplier) : 1f);
    private float rotationSpeed => settings.rotationSpeed *
        (movesetController != null && movesetController.Moveset != null
            ? Mathf.Max(0f, movesetController.Moveset.rotationSpeedMultiplier)
            : 1f);

    private float attackMomentumDeceleration => settings.attackMomentumDeceleration;

    private float crouchSpeedMultiplier => settings.crouchSpeedMultiplier;
    private float crouchingHeightMultiplier => settings.crouchingHeightMultiplier;
    private float crouchingRadiusPercentOfHeight => settings.crouchingRadiusPercentOfHeight;
    private LayerMask standingClearanceMask => settings.standingClearanceMask;
    private float standingClearancePadding => settings.standingClearancePadding;

    private float slideStartSpeedPercent => settings.slideStartSpeedPercent;
    private float slideEndSpeed => settings.slideEndSpeed;
    private float slideFriction => settings.slideFriction;
    private float slideSlopeAcceleration => settings.slideSlopeAcceleration;

    private float steeringStrength => settings.steeringStrength;

    private float steepSlopeSlideAcceleration => settings.steepSlopeSlideAcceleration;
    private float steepSlopeMaximumSlideSpeed => settings.steepSlopeMaximumSlideSpeed;

    private float gravity => settings.gravity *
        (movesetController != null && movesetController.Moveset != null
            ? Mathf.Max(0f, movesetController.Moveset.gravityMultiplier)
            : 1f);
    private float terminalFallSpeed => settings.terminalFallSpeed;

    private float jumpHeight => settings.jumpHeight;
    private float coyoteTime => settings.coyoteTime;
    private float jumpDuration => settings.jumpDuration;
    private float jumpHoldGravityMultiplier => settings.jumpHoldGravityMultiplier;

    private float dashDuration => settings.dashDuration;

    private float airControl => settings.airControl;
    private float airMaxSpeedMultiplier => settings.airMaxSpeedMultiplier;
    private float airDrag => settings.airDrag;

    private float enemyHeadSeparationSpeed => settings.enemyHeadSeparationSpeed;
    private float interactionWeight => settings.interactionWeight;

    [Header("References")]
    [Tooltip("Camera usada para converter o input de movimento em direcoes do mundo.")]
    [SerializeField] private Transform cameraTransform;

    public Vector3 DesiredDirection { get; private set; }
    internal PlayerLockOn LockOn => lockOn;
    public float Speed => speed;
    public float EnemyHeadSeparationSpeed => enemyHeadSeparationSpeed;
    public float HorizontalSpeed => horizontalVelocity.magnitude;
    public float VerticalSpeed => verticalVelocity;
    /// <summary>Velocidade realmente percorrida no ultimo Move (equivale a CharacterController.velocity).</summary>
    public Vector3 CurrentVelocity { get; private set; }
    public int MovementCommitsInLastFrame => movementCommitsThisFrame;
    public int MovementCommitFrame => movementCommitFrame;
    public bool IsGrounded => (controller != null && controller.isGrounded &&
        !IsStandingOnEnemy) || IsFloatingOnWater;
    /// <summary>Nadando na superficie de agua funda (sem tocar o chao).</summary>
    public bool IsSwimming => waterSensor != null && waterSensor.IsSwimming;
    public bool IsInWater => waterSensor != null && waterSensor.IsInWater;
    /// <summary>Falso na agua funda quando o perfil proibe ataques.</summary>
    public bool AllowsAttacksInWater => waterSensor == null ||
        waterSensor.AllowsAttacks || !IsFloatingOnWater;
    private bool WaterAllowsDash => waterSensor == null ||
        waterSensor.AllowsDash || !IsFloatingOnWater;
    private float WaterSpeedMultiplier => waterSensor != null ? waterSensor.SpeedMultiplier : 1f;
    // Flutuando: na agua funda, sem pulo/launch em andamento e com os pes na
    // altura de flutuacao. Conta como chao para pular e resetar acoes aereas.
    private bool IsFloatingOnWater => IsSwimming && controller != null &&
        !isJumpAscending && !isLaunched && !isAerialDiving &&
        Mathf.Abs(waterSensor.FloatTargetFeetY - controller.bounds.min.y) <
            FloatContactTolerance;
    /// <summary>
    /// Altura da capsula em pe dividida pela altura atual. Vale 1 em pe e
    /// aumenta ao agachar/deslizar; a camera usa para ignorar o encolhimento.
    /// </summary>
    public float StandingHeightRatio => controller != null &&
        hasCachedStandingControllerShape && controller.height > .01f
            ? Mathf.Max(1f, standingControllerHeight / controller.height) : 1f;
    public float DashCooldownRemaining => dashCooldownTimer;
    public bool IsDashReady =>
        CanDash &&
        dashCooldownTimer <= 0f &&
        playerState != null &&
        playerState.IsNormal() &&
        WaterAllowsDash &&
        (IsGrounded || (CanAirDash && !hasUsedAirDash));
    public bool IsCrouching => isCrouching;
    public bool IsLaunched => isLaunched;
    public bool IsLaunchedForwards => launchForwardsVelocity.sqrMagnitude > .0001f;
    public bool IsAerialDiving => isAerialDiving;
    public bool IsGroundDash =>
        playerState != null &&
        playerState.IsDashing() &&
        dashStartedGrounded;
    /// <summary>Motor de colisao exposto para a separacao central de entidades terrestres.</summary>
    public PlayerCharacterController EntityCharacterController => controller;
    /// <summary>Peso relativo usado apenas para comparar forcas em interacoes de gameplay.</summary>
    public float InteractionWeight => Mathf.Max(.01f, interactionWeight);

    private PlayerCharacterController controller;
    private PlayerSwingController swingController;
    private PlayerState playerState;
    private PlayerAttackController attackController;
    private PlayerHealth playerHealth;
    private PlayerHeat playerHeat;
    private PlayerMovesetController movesetController;
    private PlayerInputBuffer inputBuffer;

    private Vector3 horizontalVelocity;
    private Vector3 pendingLocomotionDisplacement;
    private Vector3 pendingExternalDisplacement;
    private Vector3 launchForwardsVelocity;
    private Vector3 staggerPushVelocity;
    private Vector3 slideDirection;
    private Vector2 previousMoveInput;
    private Vector3 previousMoveWorldDirection;
    private Vector2 cameraSwitchLockedInput;
    private Vector3 cameraSwitchLockedWorldDirection;
    private int previousMovementCameraVersion = int.MinValue;
    private bool movementDirectionLockedAcrossCameraSwitch;
    private bool hasPendingMovementCommit;
    private bool swingMovementQueued;
    private CollisionFlags lastSwingMovementCollisionFlags;
    private int movementCommitFrame = -1;
    private int movementCommitsThisFrame;

    private float verticalVelocity;
    private float verticalDisplacementThisFrame;
    private float jumpHoldElapsed;
    private float jumpHoldDurationForCurrentJump;
    private float coyoteTimeRemaining;
    private float launchHoldElapsed;
    private float launchHoldDuration;
    private float launchHoldGravityMultiplier = 1f;
    private float launchForwardsDeceleration;
    private float staggerPushDeceleration;
    private float dashTimer;
    private float dashCooldownTimer;
    private float aerialLightTimer;
    private float aerialGravityMultiplier = 1f;
    private float aerialDiveFallSpeed;
    private float enemyGroundContactTimer;
    private int jumpsUsed;
    private bool hasUsedAirDash;
    private bool dashStartedGrounded;
    private bool isCrouching;
    private bool isLaunched;
    private bool isAerialDiving;
    private bool isDashJump;
    private WaterSensor waterSensor;
    private bool isStandardJump;
    private bool debugFlyNoclip;
    private bool debugFlyColliderWasEnabled;
    private bool isJumpAscending;
    private bool wasAirborne;
    private RecoveryCancelAction queuedRecoveryCancelAction;

    private float standingControllerHeight;
    private float standingControllerRadius;
    private Vector3 standingControllerCenter;
    private bool hasCachedStandingControllerShape;
    private Collider[] standingOverlapBuffer = new Collider[16];

    private bool IsStandingOnEnemy => enemyGroundContactTimer > 0f;
    private bool CanAirJump => movesetController == null ||
        movesetController.Moveset == null ||
        movesetController.Moveset.allowAirJump;
    private bool CanAirDash => movesetController == null ||
        movesetController.Moveset == null ||
        movesetController.Moveset.allowAirDash;
    private bool CanDash => movesetController == null ||
        movesetController.Moveset == null ||
        movesetController.Moveset.allowDash;

    private PlayerLockOn lockOn;

    [Tooltip("Arquivo com os ajustes de movimento usados pelo jogador.")]
    [SerializeField] private PlayerMovementSettings settings;

    private void Awake()
    {
        lockOn = GetComponent<PlayerLockOn>();
        if (lockOn == null) lockOn = gameObject.AddComponent<PlayerLockOn>();
        if (GetComponent<PlayerLockOnSpotlight>() == null)
            gameObject.AddComponent<PlayerLockOnSpotlight>();
        controller = PlayerCharacterController.GetOrAdd(gameObject);
        playerState = GetComponent<PlayerState>();
        swingController = GetComponent<PlayerSwingController>();
        if (GetComponent<PlayerSwingController>() == null)
            swingController = gameObject.AddComponent<PlayerSwingController>();
        if (GetComponent<PlayerRevolverShotController>() == null)
            gameObject.AddComponent<PlayerRevolverShotController>();
    }

    void Start()
    {
        CacheStandingControllerShape();
        playerState = GetComponent<PlayerState>();
        attackController = GetComponent<PlayerAttackController>();
        playerHealth = GetComponent<PlayerHealth>();
        playerHeat = GetComponent<PlayerHeat>();
        waterSensor = WaterSensor.GetOrAdd(gameObject);
        movesetController = GetComponent<PlayerMovesetController>();
        inputBuffer = PlayerInputBuffer.GetOrAdd(gameObject);
        PlayerSlideAttack.GetOrAdd(gameObject);
        if (GetComponent<GameplayFootstepEmitter>() == null)
            gameObject.AddComponent<GameplayFootstepEmitter>();
        wasAirborne = !IsGrounded;

    }

    void Update()
    {
        // Este temporizador precisa continuar avancando durante stagger e
        // hitstop. Caso contrario o player pode ficar marcado como apoiado em
        // um inimigo para sempre quando a simulacao for interrompida.
        enemyGroundContactTimer = Mathf.Max(
            0f,
            enemyGroundContactTimer - Time.deltaTime
        );

        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this))
            return;

        if (debugFlyNoclip)
        {
            UpdateDebugFlyNoclip();
            return;
        }

        if (playerState != null && playerState.IsGrabbed())
            return;

        if (playerState != null && playerState.IsClimbingLadder())
        {
            DesiredDirection = ReadMovementDirection();
            if (HandleLadderClimb()) return;
        }

        // Stagger (leve ou pesado) encerra o dash-jump em qualquer entrada,
        // com ou sem empurrao, devolvendo o controle aereo ao player.
        if (isDashJump && playerState != null &&
            (playerState.IsStaggered() || playerState.IsHeavyStaggered()))
            isDashJump = false;

        // Um cancelamento de ataque enfileirado nao pode sobreviver a um
        // stagger, morte, Burn, swing ou grapple: dispararia um dash/pulo
        // fantasma quando o player voltasse ao estado Normal.
        if (queuedRecoveryCancelAction != RecoveryCancelAction.None &&
            playerState != null && !playerState.IsNormal() &&
            !playerState.IsAttacking() && !playerState.IsDashing() &&
            !playerState.IsSliding())
        {
            queuedRecoveryCancelAction = RecoveryCancelAction.None;
        }

        // O PlayerSwingController calcula e aplica o deslocamento enquanto
        // esse estado estÃ¡ ativo, usando o mesmo motor de colisao do jogador.
        if (playerState != null && (playerState.IsSwinging() ||
            playerState.IsGrapplePulling()))
        {
            UpdateCharacterControllerShape();
            return;
        }

        if (!CanDash && playerState != null && playerState.IsDashing())
        {
            dashTimer = 0f;
            dashStartedGrounded = false;
            playerState.ChangeState(PlayerState.State.Normal);
        }

        DesiredDirection = ReadMovementDirection();

        TryCancelGroundDashWithCrouch();
        UpdateCrouchState();
        UpdateCoyoteTime();
        ResetAirActionsWhenGrounded();
        UpdateDashCooldown();
        TryStartSlide();
        TryStartDash();
        TryStartJump();
        UpdateCharacterControllerShape();
        UpdateVerticalVelocity();
        if (wasAirborne && IsFloatingOnWater && verticalVelocity <= 0f)
        {
            CompletePlayerJumpHeightLog();
            if (movesetController != null)
                movesetController.ResetAerialCombo();
            wasAirborne = false;
        }

        horizontalVelocity = CalculateHorizontalVelocity();
        RotateTowardsMovement();

        MoveCharacter();
        SampleJumpDistanceLog();
    }

    public void DebugSetFlyNoclip(bool enabled)
    {
        if (!Debug.isDebugBuild || controller == null || enabled == debugFlyNoclip)
            return;

        debugFlyNoclip = enabled;
        if (controller.Collider != null)
        {
            if (enabled)
            {
                debugFlyColliderWasEnabled = controller.Collider.enabled;
                controller.Collider.enabled = false;
            }
            else
            {
                controller.Collider.enabled = debugFlyColliderWasEnabled;
                verticalVelocity = 0f;
                wasAirborne = !IsGrounded;
            }
        }

        pendingLocomotionDisplacement = Vector3.zero;
        pendingExternalDisplacement = Vector3.zero;
        hasPendingMovementCommit = false;
        swingMovementQueued = false;
    }

    public bool DebugFlyNoclipEnabled => debugFlyNoclip;

    private void UpdateDebugFlyNoclip()
    {
        Vector2 input = GameInput.Move;
        Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();
        Vector3 direction = right * input.x + forward * input.y;
        if (direction.sqrMagnitude > 1f) direction.Normalize();
        float vertical = (GameInput.JumpHeld ? 1f : 0f) -
            (GameInput.CrouchHeld ? 1f : 0f);
        transform.position += (direction + Vector3.up * vertical) *
            (speed * 2f) * Time.deltaTime;
        DesiredDirection = direction;
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    private void LateUpdate()
    {
        // O contador pertence ao ultimo frame que fez commit (CommitMovement o
        // reinicia ao mudar de frame). Zera-lo aqui fazia frames sem commit,
        // como hitstop ou pausa, parecerem uma violacao de 'um Move por frame'.
        CommitMovement();
        SamplePlayerJumpHeightLog();
    }

    private void OnDisable()
    {
        if (debugFlyNoclip)
        {
            debugFlyNoclip = false;
            if (controller != null && controller.Collider != null)
                controller.Collider.enabled = debugFlyColliderWasEnabled;
        }
        pendingLocomotionDisplacement = Vector3.zero;
        pendingExternalDisplacement = Vector3.zero;
        hasPendingMovementCommit = false;
        swingMovementQueued = false;
        lastSwingMovementCollisionFlags = CollisionFlags.None;
        movementCommitFrame = -1;
        movementCommitsThisFrame = 0;
        CurrentVelocity = Vector3.zero;
        if (playerState != null && playerState.IsClimbingLadder())
            playerState.ChangeState(PlayerState.State.Normal);
        ResetLadderState();
    }

    private void ClearTraversalInputBuffer()
    {
        if (inputBuffer != null)
            inputBuffer.ClearBufferedInputs(ignoreNextFrame: true);
    }

    /// <summary>Deslocamento planejado deste frame, usado na separacao antes do commit.</summary>
    internal Vector3 PendingMovementDisplacement =>
        PlayerMovementFrameMath.CombineDisplacements(
            pendingLocomotionDisplacement, pendingExternalDisplacement);

    internal Bounds GetPredictedBounds(Bounds currentBounds)
    {
        currentBounds.center += PendingMovementDisplacement;
        return currentBounds;
    }

    internal Vector3 ReadMovementDirection()
    {
        Vector2 input = GameInput.Move;
        Vector2 normalizedInput = input.sqrMagnitude > .0001f
            ? input.normalized : Vector2.zero;
        int cameraVersion = CameraFollow.Instance != null
            ? CameraFollow.Instance.MovementCameraVersion : 0;

        if (normalizedInput == Vector2.zero)
        {
            movementDirectionLockedAcrossCameraSwitch = false;
            cameraSwitchLockedInput = Vector2.zero;
            cameraSwitchLockedWorldDirection = Vector3.zero;
            previousMoveInput = Vector2.zero;
            previousMoveWorldDirection = Vector3.zero;
            previousMovementCameraVersion = cameraVersion;
            return Vector3.zero;
        }

        bool inputUnchanged = IsSameMoveDirection(normalizedInput,
            previousMoveInput);
        if (cameraVersion != previousMovementCameraVersion &&
            inputUnchanged &&
            previousMoveWorldDirection.sqrMagnitude > .0001f)
        {
            cameraSwitchLockedInput = previousMoveInput;
            cameraSwitchLockedWorldDirection = previousMoveWorldDirection;
            movementDirectionLockedAcrossCameraSwitch = true;
        }

        if (movementDirectionLockedAcrossCameraSwitch &&
            IsSameMoveDirection(normalizedInput, cameraSwitchLockedInput))
        {
            previousMoveInput = normalizedInput;
            previousMoveWorldDirection = cameraSwitchLockedWorldDirection;
            previousMovementCameraVersion = cameraVersion;
            return cameraSwitchLockedWorldDirection;
        }

        movementDirectionLockedAcrossCameraSwitch = false;
        Vector3 worldDirection = Vector3.zero;
        if (cameraTransform != null)
        {
            // O eixo up projetado troca de sinal quando a camera passa do
            // horizonte. Use o forward da camera para manter W apontando para
            // o que esta a frente na tela, independente da inclinacao.
            Vector3 cameraForwardOnGround = Vector3.ProjectOnPlane(
                cameraTransform.forward, Vector3.up);
            if (cameraForwardOnGround.sqrMagnitude > .0001f)
            {
                cameraForwardOnGround.Normalize();
                Vector3 cameraRightOnGround = Vector3.Cross(Vector3.up,
                    cameraForwardOnGround).normalized;
                worldDirection = (cameraRightOnGround * normalizedInput.x +
                    cameraForwardOnGround * normalizedInput.y).normalized;
            }
            else
            {
                // Se a camera olha quase exatamente para cima/baixo, derive
                // a frente do eixo right para evitar uma direcao degenerada.
                Vector3 cameraRightOnGround = Vector3.ProjectOnPlane(
                    cameraTransform.right, Vector3.up);
                if (cameraRightOnGround.sqrMagnitude > .0001f)
                {
                    cameraRightOnGround.Normalize();
                    Vector3 cameraForwardFallback = Vector3.Cross(
                        cameraRightOnGround, Vector3.up).normalized;
                    worldDirection = (cameraRightOnGround * normalizedInput.x +
                        cameraForwardFallback * normalizedInput.y).normalized;
                }
            }
        }

        previousMoveInput = normalizedInput;
        previousMoveWorldDirection = worldDirection;
        previousMovementCameraVersion = cameraVersion;
        return worldDirection;
    }

    private static bool IsSameMoveDirection(Vector2 first, Vector2 second)
    {
        return first.sqrMagnitude > .0001f && second.sqrMagnitude > .0001f &&
            Vector2.Dot(first.normalized, second.normalized) >= .999f;
    }

    private void TryStartDash()
    {
        TryStartDash(immediateInput: false);
    }

    internal bool TryStartDashImmediately(Vector3 fallbackDirection)
    {
        DesiredDirection = ReadMovementDirection();
        if (DesiredDirection.sqrMagnitude < .0001f)
        {
            fallbackDirection.y = 0f;
            if (fallbackDirection.sqrMagnitude < .0001f)
                fallbackDirection = transform.forward;
            DesiredDirection = fallbackDirection.normalized;
        }

        inputBuffer?.ClearBufferedInput(PlayerBufferedInput.Dash);
        return TryStartDash(immediateInput: true);
    }

    private bool TryStartDash(bool immediateInput)
    {
        if (!CanDash || !WaterAllowsDash)
        {
            if (inputBuffer != null)
                inputBuffer.TryConsume(PlayerBufferedInput.Dash);
            if (queuedRecoveryCancelAction == RecoveryCancelAction.Dash)
                queuedRecoveryCancelAction = RecoveryCancelAction.None;
            return false;
        }

        if (playerState.IsAttacking())
        {
            if (dashCooldownTimer <= 0f &&
                (IsGrounded || (CanAirDash && !hasUsedAirDash)) &&
                DesiredDirection.sqrMagnitude > 0.0001f)
            {
                TryQueueRecoveryCancel(
                    PlayerBufferedInput.Dash,
                    RecoveryCancelAction.Dash
                );
            }

            return false;
        }

        bool isQueuedDash = queuedRecoveryCancelAction ==
            RecoveryCancelAction.Dash;
        bool heavyStaggerExit = playerState.IsHeavyStaggered() &&
            playerHealth != null && playerHealth.CanExitHeavyStaggerEarly;
        bool canStartDash = playerState.IsNormal() ||
            playerState.IsSliding() || heavyStaggerExit;

        if (!canStartDash ||
            dashCooldownTimer > 0f ||
            (!IsGrounded && (!CanAirDash || hasUsedAirDash)) ||
            DesiredDirection.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        if (!immediateInput && !isQueuedDash &&
            !inputBuffer.TryConsume(PlayerBufferedInput.Dash))
            return false;

        if (heavyStaggerExit && !playerHealth.TryExitHeavyStaggerEarly())
            return false;

        queuedRecoveryCancelAction = RecoveryCancelAction.None;
        SetCrouching(false);
        dashStartedGrounded = IsGrounded;
        playerState.ChangeState(PlayerState.State.Dashing);
        dashTimer = dashDuration;
        dashCooldownTimer = GetDashCooldown();

        if (!dashStartedGrounded)
        {
            hasUsedAirDash = true;
            MarkAirDashInDistanceLog();
        }

        isDashJump = false;
        BreakMomentumIfDashingOpposite();

        // O ataque desacelera o movimento: garanta a velocidade de caminhada
        // na direcao do dash antes de somar o impulso, sem limitar momentum maior.
        float forwardSpeed = Vector3.Dot(horizontalVelocity, DesiredDirection);
        float minimumForwardSpeed = Mathf.Max(0f, GetMovementSpeed());
        if (forwardSpeed < minimumForwardSpeed)
            horizontalVelocity += DesiredDirection * (minimumForwardSpeed - forwardSpeed);

        // O impulso continua acumulando com o momentum existente e respeita a agua.
        horizontalVelocity += DesiredDirection * GetDashImpulse() *
            (waterSensor != null ? waterSensor.DashDistanceMultiplier : 1f);
        return true;
    }

    private void UpdateDashCooldown()
    {
        if (dashCooldownTimer <= 0f)
            return;

        dashCooldownTimer = Mathf.Max(
            0f,
            dashCooldownTimer - Time.deltaTime
        );
    }

    private void TryStartJump()
    {
        if (movesetController != null && movesetController.Moveset != null &&
            !movesetController.Moveset.allowJump)
        {
            inputBuffer.TryConsume(PlayerBufferedInput.Jump);
            return;
        }

        // Contato com uma rampa acima do limite nao conta como chão nem como
        // oportunidade para consumir o pulo aéreo enquanto o jogador ainda
        // está apoiado nela.
        if (controller != null && controller.HasGroundContact && !IsGrounded)
            return;

        if (playerState.IsAttacking())
        {
            if (jumpsUsed < GetMaximumJumpCount())
            {
                TryQueueRecoveryCancel(
                    PlayerBufferedInput.Jump,
                    RecoveryCancelAction.Jump
                );
            }

            return;
        }

        bool isQueuedJump = queuedRecoveryCancelAction ==
            RecoveryCancelAction.Jump;

        bool wasDashing = playerState.IsDashing();
        if (wasDashing && !dashStartedGrounded)
        {
            inputBuffer.TryConsume(PlayerBufferedInput.Jump);
            return;
        }

        bool heavyStaggerExit = playerState.IsHeavyStaggered() &&
            playerHealth != null && playerHealth.CanExitHeavyStaggerEarly;
        bool canStartJump = (playerState.IsNormal() || playerState.IsSliding() ||
            wasDashing || heavyStaggerExit) &&
            !IsStandingOnEnemy;

        bool usesCoyoteTime = !IsGrounded && coyoteTimeRemaining > 0f &&
            jumpsUsed == 1;
        if (!canStartJump ||
            (jumpsUsed >= GetMaximumJumpCount() && !usesCoyoteTime))
        {
            return;
        }

        if (!isQueuedJump &&
            !inputBuffer.TryConsume(PlayerBufferedInput.Jump))
            return;

        if (heavyStaggerExit && !playerHealth.TryExitHeavyStaggerEarly())
            return;

        queuedRecoveryCancelAction = RecoveryCancelAction.None;
        coyoteTimeRemaining = 0f;
        // Pular e deslizar sao acoes mutuamente exclusivas. O pulo encerra o slide antes de aplicar o impulso vertical.
        EndSlide();
        SetCrouching(false);

        if (wasDashing)
        {
            // Dash Jump encerra o Dash mais cedo, mas conserva seu impulso
            // inteiro ate o player realizar outra acao relevante.
            playerState.ChangeState(PlayerState.State.Normal);
            dashTimer = 0f;
            dashStartedGrounded = false;
            isDashJump = true;
            BeginJumpDistanceLog(JumpDistanceKind.DashJump);
        }
        else if (!IsGrounded)
        {
            // O pulo duplo preserva o momentum horizontal para evitar uma
            // freada brusca; CalculateAirVelocity ainda permite corrigir a direcao.
            isDashJump = false;
            if (playerJumpHeightLogActive)
                RegisterSecondJumpHeightLog();
            if (jumpDistanceLogActive)
                MarkSecondJumpInDistanceLog();
            else if (usesCoyoteTime)
            {
                BeginPlayerJumpHeightLog(PlayerJumpHeightKind.SingleJump);
                BeginJumpDistanceLog(JumpDistanceKind.SingleJump);
            }
        }
        else
        {
            BeginPlayerJumpHeightLog(PlayerJumpHeightKind.SingleJump);
            BeginJumpDistanceLog(JumpDistanceKind.SingleJump);
        }

        // Pulo para fora da agua funda: impulso horizontal extra na direcao do
        // movimento (nao altera a altura do pulo).
        float jumpHeightBonus = 0f;
        if (waterSensor != null && waterSensor.IsSwimming)
        {
            if (waterSensor.Profile.deepJumpCompensatesDepth)
                jumpHeightBonus = waterSensor.Profile.floatFeetDepth;
            if (waterSensor.JumpExitBoost > 0f &&
                DesiredDirection.sqrMagnitude > 0.0001f)
            {
                horizontalVelocity += DesiredDirection.normalized *
                    waterSensor.JumpExitBoost;
                // O impulso e preservado como num Dash Jump; sem isso o
                // controle aereo o reduz ao limite de velocidade na agua.
                isDashJump = true;
            }
        }

        movesetController?.ResetAerialCombo();
        BeginJumpAscent(GetJumpHeight() + jumpHeightBonus);
        isStandardJump = true;
        isLaunched = false;
        if (wasDashing)
            jumpsUsed = GetMaximumJumpCount();
        else if (!usesCoyoteTime)
            jumpsUsed++;
    }

    private void UpdateCoyoteTime()
    {
        if (IsGrounded && verticalVelocity <= 0f && !isJumpAscending)
            coyoteTimeRemaining = coyoteTime;
        else if (!IsGrounded)
            coyoteTimeRemaining = Mathf.Max(0f,
                coyoteTimeRemaining - Time.deltaTime);
    }

    private void TryQueueRecoveryCancel(
        PlayerBufferedInput input,
        RecoveryCancelAction action)
    {
        PlayerAttackCancelAction cancelAction = action == RecoveryCancelAction.Jump
            ? PlayerAttackCancelAction.Jump : PlayerAttackCancelAction.Dash;
        if (!inputBuffer.HasBuffered(input) || attackController == null ||
            !attackController.CanRequestCancel(cancelAction))
        {
            return;
        }

        // O cancelamento pode encerrar o golpe e disparar AttackFinished imediatamente.
        movesetController?.ResetSequence();
        if (!attackController.RequestCancel(cancelAction)) return;
        inputBuffer.TryConsume(input);
        queuedRecoveryCancelAction = action;
    }

    private void ResetAirActionsWhenGrounded()
    {
        if (!IsGrounded)
        {
            wasAirborne = true;
            // Sair de uma borda nao concede dois pulos extras. Se o player
            // ja esta no ar sem ter pulado, consideramos o primeiro pulo
            // gasto e mantemos somente o pulo aereo disponivel.
            if (jumpsUsed == 0)
                jumpsUsed = 1;

            return;
        }

        // Enquanto o player sobe, o CharacterController pode ainda reportar
        // grounded por um frame. A velocidade vertical evita resetar o pulo
        // que acabou de começar.
        if (verticalVelocity > 0f && !IsFloatingOnWater)
        {
            wasAirborne = true;
            return;
        }

        if (wasAirborne)
        {
            CompletePlayerJumpHeightLog();
            CompleteJumpDistanceLog();
            if (movesetController != null)
                movesetController.ResetAerialCombo();
        }
        wasAirborne = false;
        if (verticalVelocity <= 0f && !isLaunched)
            isStandardJump = false;

        jumpsUsed = 0;
        coyoteTimeRemaining = coyoteTime;
        hasUsedAirDash = false;
        isDashJump = false;
    }

    private void UpdateCrouchState()
    {
        bool wantsToCrouch = GameInput.CrouchHeld;

        bool canCrouch = IsGrounded && !IsSwimming &&
            (playerState.IsNormal() || playerState.IsSliding());

        SetCrouching(wantsToCrouch && canCrouch);
    }

    private void TryCancelGroundDashWithCrouch()
    {
        if (!IsGroundDash || !IsCrouchHeld())
            return;

        // O cancelamento acontece antes de atualizar crouch/slide no mesmo
        // frame, permitindo converter o impulso do Dash em um Slide.
        playerState.ChangeState(PlayerState.State.Normal);
        dashTimer = 0f;
        dashStartedGrounded = false;
    }

    private void TryStartSlide()
    {
        bool hasEnoughSpeed = horizontalVelocity.magnitude >=
            GetMovementSpeed() * slideStartSpeedPercent;
        bool isMovingDownhill = IsMovingDownhill(horizontalVelocity);

        if (!playerState.IsNormal() ||
            !IsGrounded ||
            !isCrouching ||
            (!hasEnoughSpeed && !isMovingDownhill))
        {
            return;
        }

        slideDirection = Vector3.ProjectOnPlane(
            horizontalVelocity,
            Vector3.up
        ).normalized;
        playerState.ChangeState(PlayerState.State.Sliding);
    }

    private void SetCrouching(bool value)
    {
        if (isCrouching == value)
            return;

        if (!value && !CanStandUp())
            return;

        isCrouching = value;
    }

    private void CacheStandingControllerShape()
    {
        if (controller == null || hasCachedStandingControllerShape)
            return;

        standingControllerHeight = controller.height;
        standingControllerRadius = controller.radius;
        standingControllerCenter = controller.center;
        hasCachedStandingControllerShape = true;
    }

    private void UpdateCharacterControllerShape()
    {
        CacheStandingControllerShape();
        if (!hasCachedStandingControllerShape)
            return;

        bool lowProfile = isCrouching || playerState.IsSliding();
        float targetHeight = lowProfile
            ? standingControllerHeight * crouchingHeightMultiplier
            : standingControllerHeight;
        // CharacterController exige raio <= metade da altura. Em vez de
        // multiplicar o raio original e bater nesse limite silenciosamente,
        // configuramos diretamente uma porcentagem do maximo permitido.
        float maximumRadius = targetHeight * .5f;
        float targetRadius = lowProfile
            ? maximumRadius * crouchingRadiusPercentOfHeight
            : standingControllerRadius;

        // Mantem a base da capsula no mesmo Y local. Com o setup atual
        // (Height 2.5, Center Y 1.25), ela continua exatamente no chao.
        // O Center nao pode ter uma interpolacao independente: para cada
        // mudanca de Height ele precisa acompanhar exatamente metade dela,
        // ou a capsula flutua/perde o chao durante a transicao.
        float standingBottom = standingControllerCenter.y -
            standingControllerHeight * .5f;

        controller.height = targetHeight;
        controller.radius = targetRadius;
        controller.center = new Vector3(
            standingControllerCenter.x,
            standingBottom + targetHeight * .5f,
            standingControllerCenter.z
        );
    }

    private bool CanStandUp()
    {
        CacheStandingControllerShape();
        if (!hasCachedStandingControllerShape || controller == null)
            return true;

        float radius = Mathf.Min(
            standingControllerRadius,
            standingControllerHeight * .5f
        );
        float halfStraightSection = Mathf.Max(
            0f,
            standingControllerHeight * .5f - radius
        );
        Vector3 worldCenter = transform.TransformPoint(standingControllerCenter);
        Vector3 worldUp = transform.up;
        Vector3 bottom = worldCenter - worldUp * halfStraightSection;
        // A margem e aplicada somente acima da cabeca. Isso exige alguns
        // centimetros extras livres sem tornar paredes laterais mais largas.
        Vector3 top = worldCenter + worldUp *
            (halfStraightSection + standingClearancePadding);

        int overlapCount;
        while (true)
        {
            overlapCount = Physics.OverlapCapsuleNonAlloc(bottom, top, radius,
                standingOverlapBuffer, standingClearanceMask,
                QueryTriggerInteraction.Ignore);
            if (overlapCount < standingOverlapBuffer.Length)
                break;
            System.Array.Resize(ref standingOverlapBuffer,
                standingOverlapBuffer.Length * 2);
        }

        for (int index = 0; index < overlapCount; index++)
        {
            Collider overlap = standingOverlapBuffer[index];
            if (overlap == null || overlap == controller ||
                overlap.transform.IsChildOf(transform) ||
                overlap.GetComponentInParent<CombatVisualParticle>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void UpdateVerticalVelocity()
    {
        UpdateAerialLightTimer();
        if (playerState.IsDashing() && dashStartedGrounded)
        {
            // Dash iniciado no chao mantem uma pequena pressao para baixo,
            // preservando o contato com o solo.
            verticalVelocity = GroundedDownwardBias;
            verticalDisplacementThisFrame = verticalVelocity * Time.deltaTime;
            isStandardJump = false;
            return;
        }

        // Dash aereo nao congela a vertical: a gravidade e o salto seguem
        // normalmente durante o impulso horizontal.

        // Caindo (launch ou dive) dentro da agua funda: a trajetoria termina
        // na superficie, onde a flutuacao assume.
        if (IsSwimming && verticalVelocity <= 0f && (isLaunched || isAerialDiving))
        {
            isLaunched = false;
            isAerialDiving = false;
            aerialDiveFallSpeed = 0f;
        }

        if (isLaunched)
        {
            AdvanceJumpPhysics(Time.deltaTime,
                launchHoldElapsed < launchHoldDuration,
                ref launchHoldElapsed, launchHoldDuration,
                launchHoldGravityMultiplier);
            return;
        }

        if (isJumpAscending)
        {
            AdvanceJumpPhysics(Time.deltaTime, GameInput.JumpHeld,
                ref jumpHoldElapsed, jumpHoldDurationForCurrentJump,
                jumpHoldGravityMultiplier);
            return;
        }

        if (isAerialDiving)
        {
            // O Dive controla a queda diretamente ate o CharacterController
            // confirmar o contato com o chao.
            if (controller.isGrounded)
            {
                isAerialDiving = false;
                aerialDiveFallSpeed = 0f;
                verticalVelocity = GroundedDownwardBias;
                verticalDisplacementThisFrame = verticalVelocity *
                    Time.deltaTime;
                return;
            }

            verticalVelocity = -aerialDiveFallSpeed;
            verticalDisplacementThisFrame = verticalVelocity *
                Time.deltaTime;
            isStandardJump = false;
            return;
        }

        // Agua funda: sem gravidade. Os pes seguem suavemente a altura de
        // flutuacao (mola de primeira ordem, sem oscilacao). Absorve a queda.
        if (IsSwimming && !playerState.IsDead())
        {
            WaterProfile profile = waterSensor.Profile;
            float error = waterSensor.FloatTargetFeetY - controller.bounds.min.y;
            verticalVelocity = Mathf.Clamp(error * profile.floatSpringFrequency,
                -profile.floatMaxVerticalSpeed, profile.floatMaxVerticalSpeed) +
                waterSensor.FloatBobSpeedBoost;
            verticalDisplacementThisFrame = verticalVelocity * Time.deltaTime;
            isStandardJump = false;
            return;
        }

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = GroundedDownwardBias;
            isLaunched = false;
            isStandardJump = false;
            isJumpAscending = false;
        }

        IntegrateVerticalAcceleration(gravity *
            aerialGravityMultiplier, Time.deltaTime);
    }

    /// <summary>
    /// Integra aceleracao vertical analiticamente para que o deslocamento do
    /// frame corresponda a velocidade e gravidade configuradas, mesmo com
    /// variacoes grandes no deltaTime.
    /// </summary>
    private void IntegrateVerticalAcceleration(float acceleration,
        float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            verticalDisplacementThisFrame = 0f;
            return;
        }

        float initialVelocity = verticalVelocity;
        float finalVelocity = initialVelocity + acceleration * deltaTime;
        if (acceleration < 0f && finalVelocity < -terminalFallSpeed)
        {
            float timeUntilTerminal = Mathf.Clamp(
                (-terminalFallSpeed - initialVelocity) / acceleration,
                0f, deltaTime);
            verticalDisplacementThisFrame =
                initialVelocity * timeUntilTerminal +
                .5f * acceleration * timeUntilTerminal * timeUntilTerminal -
                terminalFallSpeed * (deltaTime - timeUntilTerminal);
            verticalVelocity = -terminalFallSpeed;
            return;
        }

        verticalDisplacementThisFrame = initialVelocity * deltaTime +
            .5f * acceleration * deltaTime * deltaTime;
        verticalVelocity = finalVelocity;
    }

    private void UpdateAerialLightTimer()
    {
        if (aerialLightTimer <= 0f)
        {
            aerialGravityMultiplier = 1f;
            return;
        }

        aerialLightTimer = Mathf.Max(
            0f,
            aerialLightTimer - Time.deltaTime
        );

        if (aerialLightTimer <= 0f)
            aerialGravityMultiplier = 1f;
    }

    private Vector3 CalculateHorizontalVelocity()
    {
        if (launchForwardsVelocity.sqrMagnitude > .0001f)
        {
            Vector3 forcedVelocity = launchForwardsVelocity;
            launchForwardsVelocity = Vector3.MoveTowards(
                launchForwardsVelocity, Vector3.zero,
                launchForwardsDeceleration * Time.deltaTime);
            return forcedVelocity;
        }

        if (staggerPushVelocity.sqrMagnitude > .0001f)
        {
            Vector3 forcedVelocity = staggerPushVelocity;
            staggerPushVelocity = Vector3.MoveTowards(staggerPushVelocity,
                Vector3.zero, staggerPushDeceleration * Time.deltaTime);
            return forcedVelocity;
        }

        if (playerState.IsStaggered())
        {
            return Vector3.zero;
        }

        if (playerState.IsDead())
            return horizontalVelocity;

        if (playerState.IsBurnStunned())
            return Vector3.zero;

        if (playerState.IsBurnWalking())
            return CalculateBurnWalkVelocity();

        if (playerState.IsAttacking())
        {
            isDashJump = false;
            if (attackController != null && attackController.CurrentAttack != null &&
                attackController.CurrentAttack.Definition.allowMovementWhileAttacking)
            {
                float percent = movesetController != null && movesetController.Moveset != null
                    ? movesetController.Moveset.attackMovementSpeedPercent : 50f;
                return CalculateWalkVelocity(Mathf.Clamp01(percent / 100f));
            }
            // O avanco proprio do ataque e aplicado por PlayerAttackMovement. Aqui desaceleramos o movimento que ja existia para evitar um corte brusco de velocidade ao atacar enquanto corre.
            return Vector3.MoveTowards(
                horizontalVelocity,
                Vector3.zero,
                attackMomentumDeceleration * Time.deltaTime
            );
        }

        if (playerState.IsDashing())
        {
            if (UpdateDash())
            {
                // A duracao controla somente o state/altura do Dash. O
                // impulso foi aplicado uma vez ao iniciar e agora preserva
                // o momentum acumulado.
                return SteerHorizontalVelocity(horizontalVelocity);
            }
        }

        if (isDashJump)
        {
            Vector3 dashJumpVelocity = horizontalVelocity;
            if (!isJumpAscending)
            {
                dashJumpVelocity = Vector3.MoveTowards(
                    dashJumpVelocity,
                    Vector3.zero,
                    airDrag * DashJumpDescentDragMultiplier * Time.deltaTime
                );
            }

            return SteerHorizontalVelocity(dashJumpVelocity);
        }

        if (playerState.IsSliding())
            return CalculateSlideVelocity();

        if (!playerState.IsNormal())
        {
            return Vector3.zero;
        }

        return CalculateWalkVelocity();
    }

    private Vector3 CalculateBurnWalkVelocity()
    {
        float multiplier = playerHeat != null
            ? playerHeat.BurnMovementSpeedMultiplier
            : 0f;
        Vector3 targetVelocity = DesiredDirection * GetMovementSpeed() * multiplier;

        return Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            acceleration * Time.deltaTime
        );
    }

    private Vector3 CalculateSlideVelocity()
    {
        bool onSteepSlope = TryGetSteepSlopeDownhillDirection(
            out Vector3 steepDownhillDirection);
        if ((!IsGrounded && !onSteepSlope) || !IsCrouchHeld() || IsSwimming)
        {
            EndSlide();
            return horizontalVelocity;
        }

        if (onSteepSlope)
        {
            slideDirection = steepDownhillDirection;
        }
        else if (DesiredDirection.sqrMagnitude > 0.0001f)
        {
            slideDirection = Vector3.RotateTowards(
                slideDirection,
                DesiredDirection,
                steeringStrength * Mathf.Deg2Rad * Time.deltaTime,
                0f
            ).normalized;
        }

        // Em uma inclinacao acima do limite, o Slide manual continua
        // permitido, mas a direcao e obrigatoriamente a da descida. Isso
        // impede subir a rampa usando momentum e garante a descida.
        float slideSpeed = horizontalVelocity.magnitude;
        slideSpeed = Mathf.Max(
            0f,
            slideSpeed - slideFriction * Time.deltaTime
        );
        slideSpeed += GetDownhillSlideAcceleration(slideDirection) *
            Time.deltaTime;

        if (slideSpeed <= slideEndSpeed)
        {
            EndSlide();
            return horizontalVelocity;
        }

        return GetGroundAlignedVelocity(slideDirection * slideSpeed);
    }

    private Vector3 SteerHorizontalVelocity(Vector3 velocity)
    {
        if (velocity.sqrMagnitude <= 0.0001f ||
            DesiredDirection.sqrMagnitude <= 0.0001f)
        {
            return velocity;
        }

        float speedMagnitude = velocity.magnitude;
        Vector3 steeredDirection = Vector3.RotateTowards(
            velocity.normalized,
            DesiredDirection.normalized,
            steeringStrength * Mathf.Deg2Rad * Time.deltaTime,
            0f
        );

        return steeredDirection.normalized * speedMagnitude;
    }

    private float GetDownhillSlideAcceleration(Vector3 direction)
    {
        if (!TryGetGroundNormal(out Vector3 groundNormal))
            return 0f;

        Vector3 downhillDirection = Vector3.ProjectOnPlane(
            Vector3.down,
            groundNormal
        );

        if (downhillDirection.sqrMagnitude <= 0.0001f)
            return 0f;

        return Mathf.Max(
            0f,
            Vector3.Dot(direction, downhillDirection.normalized)
        ) * slideSlopeAcceleration;
    }

    private bool IsMovingDownhill(Vector3 velocity)
    {
        if (velocity.sqrMagnitude <= 0.0001f ||
            !TryGetGroundNormal(out Vector3 groundNormal))
        {
            return false;
        }

        Vector3 downhillDirection = Vector3.ProjectOnPlane(
            Vector3.down,
            groundNormal
        );

        return downhillDirection.sqrMagnitude > 0.0001f &&
            Vector3.Dot(
                velocity.normalized,
                downhillDirection.normalized
            ) > 0.1f;
    }

    private Vector3 GetGroundAlignedVelocity(Vector3 velocity)
    {
        if (velocity.sqrMagnitude <= 0.0001f ||
            controller == null || !controller.HasGroundContact ||
            !TryGetGroundNormal(out Vector3 groundNormal))
        {
            return velocity;
        }

        Vector3 alignedVelocity = Vector3.ProjectOnPlane(
            velocity,
            groundNormal
        );

        if (alignedVelocity.sqrMagnitude <= 0.0001f)
            return Vector3.zero;

        return alignedVelocity.normalized * velocity.magnitude;
    }

    private bool TryGetGroundNormal(out Vector3 groundNormal)
    {
        groundNormal = controller != null
            ? controller.GroundNormal
            : Vector3.up;
        return controller != null && controller.HasGroundContact;
    }

    private bool IsCrouchHeld()
    {
        return GameInput.CrouchHeld;
    }

    private void EndSlide()
    {
        if (!playerState.IsSliding())
            return;

        playerState.ChangeState(PlayerState.State.Normal);
        SetCrouching(IsGrounded && IsCrouchHeld());
    }

    private Vector3 CalculateWalkVelocity(float speedMultiplier = 1f)
    {
        // Flutuando, o bobbing e a mola geram velocidade vertical positiva sem
        // que o jogador esteja no ar: continua valendo o movimento de "chao".
        if (verticalVelocity > 0f && !IsFloatingOnWater)
        {
            return CalculateAirVelocity(speedMultiplier);
        }

        // O Slide manual tem prioridade em CalculateHorizontalVelocity. Aqui
        // tratamos somente o movimento normal: acima do Slope Limit, o player
        // nao consegue caminhar/subir e escorrega na direcao da descida.
        if (TryGetSteepSlopeDownhillDirection(out Vector3 downhillDirection))
            return CalculateSteepSlopeVelocity(downhillDirection);

        if (!IsGrounded)
            return CalculateAirVelocity(speedMultiplier);

        float movementSpeed = GetMovementSpeed() * speedMultiplier;
        float currentSpeed = isCrouching
            ? movementSpeed * crouchSpeedMultiplier
            : movementSpeed;
        Vector3 targetVelocity = DesiredDirection * currentSpeed;
        float rate = GetGroundMovementRate(targetVelocity);

        // Na agua a aceleracao e a desaceleracao tem limite proprio (inercia).
        // So vale para a faixa de velocidade de caminhada/natacao: o momentum
        // acima disso (dash, impulsos) segue a desaceleracao normal do chao.
        if (waterSensor != null && waterSensor.IsInWater &&
            horizontalVelocity.magnitude <= currentSpeed * 1.05f)
        {
            float waterRate = targetVelocity.sqrMagnitude <= 0.0001f
                ? waterSensor.DecelerationLimit : waterSensor.AccelerationLimit;
            if (waterRate > 0f)
                rate = Mathf.Min(rate, waterRate);
        }

        Vector3 walkVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            rate * Time.deltaTime
        );

        return GetGroundAlignedVelocity(walkVelocity);
    }

    private float GetGroundMovementRate(Vector3 targetVelocity)
    {
        if (targetVelocity.sqrMagnitude <= 0.0001f)
            return releaseDeceleration;

        if (horizontalVelocity.sqrMagnitude <= 0.0001f)
            return acceleration;

        float directionDot = Vector3.Dot(
            horizontalVelocity.normalized,
            targetVelocity.normalized
        );

        if (directionDot < 0f)
            return reverseDeceleration;

        // Continua na mesma direcao, mas acima da Speed normal: perde apenas
        // o momentum excedente, sem parecer uma freada brusca.
        if (horizontalVelocity.magnitude > targetVelocity.magnitude)
            return momentumDeceleration;

        return acceleration;
    }

    private void BreakMomentumIfDashingOpposite()
    {
        if (horizontalVelocity.sqrMagnitude <= 0.0001f ||
            DesiredDirection.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        if (Vector3.Dot(horizontalVelocity.normalized,
            DesiredDirection.normalized) < 0f)
        {
            horizontalVelocity = Vector3.zero;
        }
    }

    private Vector3 CalculateSteepSlopeVelocity(Vector3 downhillDirection)
    {
        // O slide automatico precisa existir mesmo sem input. O limite e uma
        // velocidade-alvo minima; um impulso de queda mais forte e preservado.
        Vector3 downhillHorizontal = Vector3.ProjectOnPlane(
            downhillDirection,
            Vector3.up
        );
        if (downhillHorizontal.sqrMagnitude <= 0.0001f)
            return horizontalVelocity;

        downhillHorizontal.Normalize();
        float currentDownhillSpeed = Mathf.Max(
            0f,
            Vector3.Dot(horizontalVelocity, downhillHorizontal)
        );
        float targetSpeed = Mathf.Max(
            steepSlopeMaximumSlideSpeed,
            currentDownhillSpeed
        );
        Vector3 targetVelocity = downhillHorizontal * targetSpeed;

        return Vector3.MoveTowards(
            horizontalVelocity,
            targetVelocity,
            steepSlopeSlideAcceleration * Time.deltaTime
        );
    }

    private bool TryGetSteepSlopeDownhillDirection(
        out Vector3 downhillDirection)
    {
        downhillDirection = Vector3.zero;

        if (controller == null || !TryGetGroundNormal(out Vector3 groundNormal))
            return false;

        float slopeAngle = Vector3.Angle(groundNormal, Vector3.up);
        if (slopeAngle <= controller.slopeLimit)
            return false;

        downhillDirection = Vector3.ProjectOnPlane(
            Vector3.down,
            groundNormal
        );

        if (downhillDirection.sqrMagnitude <= 0.0001f)
            return false;

        downhillDirection.Normalize();
        return true;
    }

    private Vector3 CalculateAirVelocity(float speedMultiplier)
    {
        if (DesiredDirection.sqrMagnitude > 0.0001f)
        {
            float maximumAirSpeed = GetMovementSpeed() *
                airMaxSpeedMultiplier * speedMultiplier;
            Vector3 targetVelocity =
                DesiredDirection * maximumAirSpeed;

            return Vector3.MoveTowards(
                horizontalVelocity,
                targetVelocity,
                airControl * Time.deltaTime
            );
        }

        return Vector3.MoveTowards(
            horizontalVelocity,
            Vector3.zero,
            airDrag * Time.deltaTime
        );
    }

    private bool UpdateDash()
    {
        dashTimer -= Time.deltaTime;

        if (dashTimer > 0f)
            return true;

        playerState.ChangeState(PlayerState.State.Normal);
        dashStartedGrounded = false;
        return false;
    }

    private float GetDashImpulse()
    {
        return movesetController != null &&
            movesetController.Moveset != null
            ? movesetController.Moveset.dashImpulse
            : DefaultDashImpulse;
    }

    private float GetMovementSpeed() => speed * WaterSpeedMultiplier *
        (movesetController != null && movesetController.Moveset != null
            ? movesetController.Moveset.movementSpeedMultiplier
            : 1f);

    private float GetJumpHeight() => Mathf.Max(0f, jumpHeight) *
        (movesetController != null && movesetController.Moveset != null
            ? Mathf.Max(0f, movesetController.Moveset.jumpHeightMultiplier)
            : 1f);

    private float GetJumpDuration() => Mathf.Max(.05f, jumpDuration) *
        (movesetController != null && movesetController.Moveset != null
            ? Mathf.Max(.01f, movesetController.Moveset.jumpDurationMultiplier)
            : 1f);

    private float GetJumpInitialSpeed() => CalculateJumpInitialSpeed(
        GetJumpHeight(), gravity, GetJumpDuration(),
        jumpHoldGravityMultiplier);

    private void BeginJumpAscent(float height)
    {
        jumpHoldElapsed = 0f;
        jumpHoldDurationForCurrentJump = GetJumpDuration();
        verticalVelocity = CalculateJumpInitialSpeed(height, gravity,
            jumpHoldDurationForCurrentJump, jumpHoldGravityMultiplier);
        verticalDisplacementThisFrame = 0f;
        isJumpAscending = verticalVelocity > 0f;
    }

    private void AdvanceJumpPhysics(float deltaTime, bool holdRequested,
        ref float holdElapsed, float holdDuration, float holdGravityMultiplier)
    {
        float heldTime = holdRequested && verticalVelocity > 0f
            ? Mathf.Min(deltaTime, Mathf.Max(0f, holdDuration - holdElapsed))
            : 0f;
        float totalDisplacement = 0f;
        if (heldTime > 0f)
        {
            IntegrateVerticalAcceleration(gravity *
                Mathf.Clamp(holdGravityMultiplier, .05f, 1f) *
                aerialGravityMultiplier, heldTime);
            totalDisplacement = verticalDisplacementThisFrame;
            holdElapsed += heldTime;
        }

        float remainingTime = deltaTime - heldTime;
        if (remainingTime > 0f)
        {
            IntegrateVerticalAcceleration(gravity * aerialGravityMultiplier,
                remainingTime);
            totalDisplacement += verticalDisplacementThisFrame;
        }
        verticalDisplacementThisFrame = totalDisplacement;
        isJumpAscending = verticalVelocity > 0f;
    }

    public static float CalculateJumpInitialSpeed(float height,
        float gravityAcceleration, float holdDuration,
        float holdGravityMultiplier)
    {
        float safeHeight = Mathf.Max(0f, height);
        float downGravity = Mathf.Max(.01f, -gravityAcceleration);
        float heldGravity = Mathf.Clamp(holdGravityMultiplier, .05f, 1f);
        float safeHoldDuration = Mathf.Max(0f, holdDuration);
        float speedAtHeldApex = Mathf.Sqrt(2f * downGravity * heldGravity *
            safeHeight);
        float heldApexTime = speedAtHeldApex /
            (downGravity * heldGravity);
        if (safeHoldDuration >= heldApexTime)
            return speedAtHeldApex;

        float linearTerm = downGravity * safeHoldDuration *
            (1f - heldGravity);
        float discriminant = downGravity * downGravity *
            safeHoldDuration * safeHoldDuration * (1f - heldGravity) +
            2f * downGravity * safeHeight;
        return Mathf.Max(0f, Mathf.Sqrt(discriminant) - linearTerm);
    }

    private float GetDashCooldown() => movesetController != null &&
        movesetController.Moveset != null
        ? movesetController.Moveset.dashCooldown
        : DefaultDashCooldown;

    private int GetMaximumJumpCount() => CanAirJump ? 2 : 1;

    private void RotateTowardsMovement()
    {
        // Pre-Explosion e Burn liberam somente caminhada lenta, mas o corpo
        // ainda precisa acompanhar a direcao desse movimento.
        if (!playerState.IsNormal() && !playerState.IsBurnWalking())
        {
            return;
        }

        Vector3 facing = lockOn != null && lockOn.Target != null
            ? Vector3.ProjectOnPlane(lockOn.Target.LockOnAimPoint - transform.position, Vector3.up)
            : DesiredDirection;
        if (facing.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(facing);

        float blend = 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation,
            targetRotation, blend);
    }

    private void MoveCharacter()
    {
        Vector3 displacement = horizontalVelocity * Time.deltaTime;
        displacement.y = verticalDisplacementThisFrame;
        pendingLocomotionDisplacement += displacement;
        hasPendingMovementCommit = true;
    }

    private void CommitMovement()
    {
        if ((playerState != null && playerState.IsGrabbed()) ||
            !hasPendingMovementCommit || controller == null ||
            !controller.enabled || !gameObject.activeInHierarchy)
        {
            // Preso por um agarrao o player nao tem velocidade propria. Frames
            // sem commit (hitstop, pausa) preservam a ultima velocidade.
            if (playerState != null && playerState.IsGrabbed())
                CurrentVelocity = Vector3.zero;
            pendingLocomotionDisplacement = Vector3.zero;
            pendingExternalDisplacement = Vector3.zero;
            hasPendingMovementCommit = false;
            swingMovementQueued = false;
            return;
        }

        Vector3 displacement = PlayerMovementFrameMath.CombineDisplacements(
            pendingLocomotionDisplacement, pendingExternalDisplacement);
        bool committedSwingMovement = swingMovementQueued;
        pendingLocomotionDisplacement = Vector3.zero;
        pendingExternalDisplacement = Vector3.zero;
        hasPendingMovementCommit = false;
        swingMovementQueued = false;

        Vector3 positionBeforeMove = transform.position;
        CollisionFlags collisionFlags = controller.Move(displacement);
        if (Time.deltaTime > 0f)
            CurrentVelocity = (transform.position - positionBeforeMove) / Time.deltaTime;
        if (movementCommitFrame != Time.frameCount)
        {
            movementCommitFrame = Time.frameCount;
            movementCommitsThisFrame = 0;
        }
        movementCommitsThisFrame++;
        ProcessMovementCollision(collisionFlags);
        if (committedSwingMovement)
        {
            lastSwingMovementCollisionFlags = collisionFlags;
            if (swingController == null)
                swingController = GetComponent<PlayerSwingController>();
            if (swingController != null)
                swingController.OnMovementCommitted(collisionFlags);
        }
    }

    private void ProcessMovementCollision(CollisionFlags collisionFlags)
    {

        if ((collisionFlags & CollisionFlags.Above) != 0 &&
            verticalVelocity > 0f && isJumpAscending)
        {
            isJumpAscending = false;
            verticalVelocity = 0f;
            isStandardJump = false;
        }

        // Usa o contato confirmado pelo Move para encerrar o Launch Up. A
        // propriedade controller.isGrounded pode refletir o contato anterior
        // por um frame e cortar a trajetoria antes de o player realmente
        // aterrissar, diferente do latch de contato usado pelos inimigos.
        if (isLaunched && verticalVelocity <= 0f &&
            (collisionFlags & CollisionFlags.Below) != 0)
        {
            isLaunched = false;
            verticalVelocity = GroundedDownwardBias;
        }

        if (isStandardJump && verticalVelocity <= 0f &&
            (collisionFlags & CollisionFlags.Below) != 0)
        {
            isStandardJump = false;
            verticalVelocity = GroundedDownwardBias;
        }

        // CharacterController so confirma o chao depois deste Move. Encerrar
        // aqui evita que um clique capturado no mesmo frame do pouso seja
        // usado para continuar uma rota aerea.
        if (wasAirborne && verticalVelocity <= 0f &&
            (collisionFlags & CollisionFlags.Below) != 0)
        {
            CompletePlayerJumpHeightLog();
            if (movesetController != null)
                movesetController.ResetAerialCombo();
            wasAirborne = false;
        }

        if (playerState.IsSliding() &&
            (collisionFlags & CollisionFlags.Sides) != 0)
        {
            EndSlide();
        }

    }

    /// <summary>
    /// Chamado pelo sistema global para remover sobreposicao horizontal com
    /// entidades terrestres. Nao altera input, estado de ataque ou velocidade.
    /// </summary>
    public void ApplyGroundEntitySeparation(Vector3 displacement)
    {
        if (!isActiveAndEnabled || controller == null || !controller.enabled ||
            !gameObject.activeInHierarchy ||
            (playerState != null && playerState.IsClimbingLadder()))
        {
            return;
        }

        displacement.y = 0f;
        if (displacement.sqrMagnitude > .0000001f)
        {
            pendingExternalDisplacement += displacement;
            hasPendingMovementCommit = true;
        }
    }

    /// <summary>
    /// Correcao de contato aplicada pelo sistema central quando o jogador cai
    /// sobre a cabeca de outra entidade. Inclui a componente vertical e limita
    /// a velocidade de queda para o jogador deslizar pelo domo em vez de
    /// atravessa-lo. Nao altera input, ataque nem estado.
    /// </summary>
    public void ApplyEntityDomeContact(Vector3 correction, float maxFallSpeed)
    {
        if (!isActiveAndEnabled || controller == null || !controller.enabled ||
            !gameObject.activeInHierarchy ||
            (playerState != null && playerState.IsClimbingLadder()))
        {
            return;
        }

        pendingExternalDisplacement += correction;
        hasPendingMovementCommit = true;
        enemyGroundContactTimer = Mathf.Max(enemyGroundContactTimer,
            EnemyGroundContactGracePeriod);
        if (verticalVelocity < -maxFallSpeed)
            verticalVelocity = -maxFallSpeed;
    }

    /// <summary>Inicia movimento externo controlado pelo sistema de balanco.</summary>
    public bool BeginSwingMotion()
    {
        if (playerState == null || !playerState.IsNormal() ||
            controller == null || !controller.enabled)
        {
            return false;
        }

        EndSlide();
        SetCrouching(false);
        horizontalVelocity = Vector3.zero;
        launchForwardsVelocity = Vector3.zero;
        staggerPushVelocity = Vector3.zero;
        verticalVelocity = 0f;
        isLaunched = false;
        isAerialDiving = false;
        isDashJump = false;
        isStandardJump = false;
        playerState.ChangeState(PlayerState.State.Swinging);
        return true;
    }

    /// <summary>Aplica um passo do balanco pelo motor cinemÃ¡tico existente.</summary>
    public CollisionFlags MoveDuringSwing(Vector3 displacement)
    {
        if (!isActiveAndEnabled || controller == null || !controller.enabled)
            return CollisionFlags.None;

        pendingExternalDisplacement += displacement;
        hasPendingMovementCommit = true;
        swingMovementQueued = true;
        return lastSwingMovementCollisionFlags;
    }

    /// <summary>Devolve a velocidade tangencial ao movimento normal ao soltar a corda.</summary>
    public void EndSwingMotion(Vector3 releaseVelocity,
        bool releasedByJump = false)
    {
        if (playerState == null || !playerState.IsSwinging())
            return;

        horizontalVelocity = new Vector3(releaseVelocity.x, 0f,
            releaseVelocity.z);
        if (releasedByJump)
            BeginJumpAscent(GetJumpHeight());
        else
        {
            isJumpAscending = false;
            verticalVelocity = releaseVelocity.y;
        }
        isStandardJump = releasedByJump;
        if (releasedByJump)
            jumpsUsed = Mathf.Max(jumpsUsed, 1);
        isLaunched = false;
        isAerialDiving = false;
        wasAirborne = true;
        playerState.ChangeState(PlayerState.State.Normal);
    }

    /// <summary>Trava locomocao manual durante o puxao da habilidade de grapple.</summary>
    public bool BeginGrapplePullMotion()
    {
        if (playerState == null || controller == null || !controller.enabled ||
            (!playerState.IsNormal() && !playerState.IsAttacking()))
        {
            return false;
        }

        SetCrouching(false);
        horizontalVelocity = Vector3.zero;
        launchForwardsVelocity = Vector3.zero;
        staggerPushVelocity = Vector3.zero;
        verticalVelocity = 0f;
        isStandardJump = false;
        isLaunched = false;
        isAerialDiving = false;
        isDashJump = false;
        playerState.ChangeState(PlayerState.State.GrapplePulling);
        return true;
    }

    /// <summary>Move o jogador durante o puxao usando o controller com colisao.</summary>
    public CollisionFlags MoveDuringGrapplePull(Vector3 displacement)
    {
        if (!isActiveAndEnabled || controller == null || !controller.enabled)
            return CollisionFlags.None;

        pendingExternalDisplacement += displacement;
        hasPendingMovementCommit = true;
        return CollisionFlags.None;
    }

    /// <summary>Libera o jogador do puxao e volta a aceitar movimento normal.</summary>
    public void EndGrapplePullMotion()
    {
        if (playerState == null || !playerState.IsGrapplePulling())
            return;

        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        wasAirborne = !IsGrounded;
        playerState.ChangeState(PlayerState.State.Normal);
    }

    /// <summary>Impede que um inimigo seja tratado como chao valido pelo player.</summary>
    public void MarkEntityAsInvalidGround()
    {
        enemyGroundContactTimer = Mathf.Max(enemyGroundContactTimer,
            EnemyGroundContactGracePeriod);

        // O contato invalido serve para impedir que o topo de uma entidade
        // vire uma plataforma. Ele nao deve cancelar um impulso que ja esteja
        // levando o jogador para cima (por exemplo, o self-launch do D1).
        if (verticalVelocity <= 0f)
            verticalVelocity = Mathf.Min(verticalVelocity,
                GroundedDownwardBias);
    }

    public void ApplyLaunchForwards(
        Vector3 direction,
        float force,
        float deceleration
    )
    {
        launchForwardsVelocity = direction * Mathf.Max(0f, force);
        launchForwardsDeceleration = Mathf.Max(.01f, deceleration);
    }

    /// <summary>Aplica o deslocamento horizontal padronizado de um stagger, independente do golpe recebido.</summary>
    public void ApplyStaggerPush(Vector3 direction, float distance,
        float duration)
    {
        CancelStaggerPush();
        isDashJump = false;
        launchForwardsVelocity = Vector3.zero;
        launchForwardsDeceleration = 0f;
        horizontalVelocity = Vector3.zero;
        direction.y = 0f;
        duration = Mathf.Max(0f, duration);
        if (distance <= 0f || duration <= 0f || direction.sqrMagnitude <= .0001f)
            return;

        float initialSpeed = 2f * distance / duration;
        staggerPushVelocity = direction.normalized * initialSpeed;
        staggerPushDeceleration = initialSpeed / duration;
    }

    /// <summary>Cancela o empurrao temporario aplicado exclusivamente por Stagger.</summary>
    public void CancelStaggerPush()
    {
        staggerPushVelocity = Vector3.zero;
        staggerPushDeceleration = 0f;
    }

    /// <summary>Interrompe traversal ao iniciar Burn, sem alterar o estado.</summary>
    public void InterruptForBurn()
    {
        if (activeLadder != null)
            FinishLadderClimb();
        dashTimer = 0f;
        dashStartedGrounded = false;
        isDashJump = false;
        isStandardJump = false;
        isLaunched = false;
        isAerialDiving = false;
        isJumpAscending = false;
        aerialDiveFallSpeed = 0f;
        verticalVelocity = Mathf.Min(verticalVelocity, 0f);
        SetCrouching(false);
        aerialLightTimer = 0f;
        aerialGravityMultiplier = 1f;
        horizontalVelocity = Vector3.zero;
        launchForwardsVelocity = Vector3.zero;
        CancelStaggerPush();
        launchForwardsDeceleration = 0f;
    }

    /// <summary>Remove velocidades e acoes em andamento ao reiniciar apos Game Over.</summary>
    public void ResetForNewGame()
    {
        DesiredDirection = Vector3.zero;
        previousMoveInput = Vector2.zero;
        previousMoveWorldDirection = Vector3.zero;
        cameraSwitchLockedInput = Vector2.zero;
        cameraSwitchLockedWorldDirection = Vector3.zero;
        previousMovementCameraVersion = CameraFollow.Instance != null
            ? CameraFollow.Instance.MovementCameraVersion : 0;
        movementDirectionLockedAcrossCameraSwitch = false;
        horizontalVelocity = Vector3.zero;
        launchForwardsVelocity = Vector3.zero;
        CancelStaggerPush();
        slideDirection = Vector3.zero;
        verticalVelocity = 0f;
        verticalDisplacementThisFrame = 0f;
        jumpHoldElapsed = 0f;
        jumpHoldDurationForCurrentJump = 0f;
        launchHoldElapsed = 0f;
        launchHoldDuration = 0f;
        launchHoldGravityMultiplier = 1f;
        launchForwardsDeceleration = 0f;
        staggerPushDeceleration = 0f;
        dashTimer = 0f;
        dashCooldownTimer = 0f;
        aerialLightTimer = 0f;
        aerialGravityMultiplier = 1f;
        aerialDiveFallSpeed = 0f;
        enemyGroundContactTimer = 0f;
        jumpsUsed = 0;
        hasUsedAirDash = false;
        dashStartedGrounded = false;
        isCrouching = false;
        isLaunched = false;
        isAerialDiving = false;
        isDashJump = false;
        isStandardJump = false;
        isJumpAscending = false;
        wasAirborne = false;
        queuedRecoveryCancelAction = RecoveryCancelAction.None;
        ResetLadderState();
        pendingLocomotionDisplacement = Vector3.zero;
        pendingExternalDisplacement = Vector3.zero;
        hasPendingMovementCommit = false;
        swingMovementQueued = false;
        lastSwingMovementCollisionFlags = CollisionFlags.None;
        if (inputBuffer != null)
            inputBuffer.ClearBufferedInputs(ignoreNextFrame: true);
        if (movesetController != null)
            movesetController.ResetSequence();
        if (attackController != null)
            attackController.CancelAttack();
    }

    /// <summary>
    /// Encerra traversal que pode ser substituida por um ataque pesado. Nao
    /// interfere em stun, Burn ou morte, que continuam bloqueando ataques.
    /// </summary>
    public void InterruptForHeavyAttack()
    {
        if (playerState == null)
            return;

        if (playerState.IsDashing())
        {
            dashTimer = 0f;
            dashStartedGrounded = false;
            isDashJump = false;
            playerState.ChangeState(PlayerState.State.Normal);
            return;
        }

        if (playerState.IsSliding())
            EndSlide();
    }

    /// <summary>
    /// Encerra exclusivamente um Dash terrestre para que um Dash Attack possa
    /// assumir o controle no mesmo frame. Nao inicia nenhum ataque por conta
    /// propria e nao interfere em Dash aereo.
    /// </summary>
    public bool InterruptGroundDashForAttack()
    {
        if (!IsGroundDash || playerState == null)
            return false;

        dashTimer = 0f;
        dashStartedGrounded = false;
        isDashJump = false;
        playerState.ChangeState(PlayerState.State.Normal);
        return true;
    }

    public void ApplyAttackMovement(Vector3 displacement)
    {
        if (!isActiveAndEnabled || controller == null ||
            displacement.sqrMagnitude <= 0.000001f ||
            (playerState != null && playerState.IsClimbingLadder()))
            return;

        if (waterSensor != null)
            displacement *= waterSensor.AttackMovementMultiplier;
        pendingExternalDisplacement += displacement;
        hasPendingMovementCommit = true;
    }

    public void BeginAerialLight(
        float liftSpeed,
        float gravityMultiplier,
        float duration)
    {
        if (IsGrounded)
            return;

        isLaunched = false;
        // O leve aereo substitui o momentum vertical do pulo e aplica apenas
        // o lift configurado para o ataque.
        verticalVelocity = liftSpeed;
        isJumpAscending = verticalVelocity > 0f;
        isStandardJump = false;
        aerialGravityMultiplier = Mathf.Clamp01(gravityMultiplier);
        aerialLightTimer = Mathf.Max(aerialLightTimer, duration);
    }

    /// <summary>
    /// Inicia uma queda controlada para um ataque Dive. O movimento termina
    /// somente ao tocar o chao ou quando o ataque for cancelado.
    /// </summary>
    public void BeginAerialDive(float fallSpeed)
    {
        if (IsGrounded)
            return;

        isLaunched = false;
        aerialLightTimer = 0f;
        aerialGravityMultiplier = 1f;
        aerialDiveFallSpeed = Mathf.Max(0f, fallSpeed);
        verticalVelocity = -aerialDiveFallSpeed;
        isStandardJump = false;
        isJumpAscending = false;
        isAerialDiving = true;
    }

    public void StopAerialAttackMovement()
    {
        isAerialDiving = false;
        aerialDiveFallSpeed = 0f;
        aerialLightTimer = 0f;
        aerialGravityMultiplier = 1f;
    }

    public float GetJumpLaunchSpeed()
    {
        return GetJumpInitialSpeed();
    }

    public float GetJumpLaunchGravity() => gravity;

    public float GetJumpLaunchDuration() => GetJumpDuration();

    public float GetJumpLaunchHoldGravityMultiplier() =>
        jumpHoldGravityMultiplier;

    public void ApplyLaunchUpReaction()
    {
        // Igual ao Launch Up do inimigo, limpa forças concorrentes e mantém
        // o estado aereo ate o CharacterController confirmar o pouso.
        horizontalVelocity = Vector3.zero;
        launchForwardsVelocity = Vector3.zero;
        launchForwardsDeceleration = 0f;
        CancelStaggerPush();
        aerialLightTimer = 0f;
        aerialGravityMultiplier = 1f;
        isAerialDiving = false;
        aerialDiveFallSpeed = 0f;
        BeginJumpAscent(GetJumpHeight());
        launchHoldElapsed = 0f;
        launchHoldDuration = GetJumpDuration();
        launchHoldGravityMultiplier = jumpHoldGravityMultiplier;
        isLaunched = true;
        isStandardJump = false;
        wasAirborne = true;
    }
}
