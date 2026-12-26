using System.Collections.Generic;
using UnityEngine;

/// <summary>Localiza pontos de balanco e aplica um movimento presetado no motor do jogador.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerState),
    typeof(PlayerGrappleAttackController))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSwingController : MonoBehaviour
{
    private const float BaseSwingRopeLength = 7f;
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerSwingControllerSettings settings;
    private PlayerSwingControllerSettings Settings => settings != null ? settings : DefaultSettings;
    private static PlayerSwingControllerSettings defaultSettings;
    private static PlayerSwingControllerSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerSwingControllerSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    private bool releaseOnJump => Settings.releaseOnJump;

    private float minimumAnchorHeight => Settings.minimumAnchorHeight;
    private float cameraViewportMargin => Settings.cameraViewportMargin;
    private LayerMask obstructionMask => Settings.obstructionMask;
    private float anchorSurfaceTolerance => Settings.anchorSurfaceTolerance;

    private float swingCycleDuration => Settings.swingCycleDuration;
    private AnimationCurve swingMotionCurve => Settings.swingMotionCurve;
    internal float SwingFigureEightOpening => Settings.swingFigureEightOpening;
    private float swingEntryPathWeight => Settings.swingEntryPathWeight;
    internal float SwingDebugGizmoRadius =>
        Mathf.Max(.01f, Settings.debugGizmoRadius);
    private float jumpReleaseForwardForce => Settings.jumpReleaseForwardForce;

    private bool faceSwingDirection => Settings.faceSwingDirection;
    private float swingRotationSpeed => Settings.swingRotationSpeed;
    private bool detachOnWorldCollision => Settings.detachOnWorldCollision;
    [Tooltip("Line Renderer opcional no jogador para desenhar a corda entre a mao e o ponto do mapa.")]
    [SerializeField] private LineRenderer ropeRenderer;
    private Vector3 ropeAttachOffset => Settings.ropeAttachOffset;
    private float ropeWidth => Settings.ropeWidth;
    private Color ropeColor => Settings.ropeColor;
    [Tooltip("Camera de gameplay usada para decidir se uma ancora esta visivel. Se vazio, usa Camera.main.")]
    [SerializeField] private Camera gameplayCamera;

    private PlayerMovement movement;
    private PlayerCharacterController characterController;
    private PlayerState playerState;
    private PlayerCombatStatus combatStatus;
    private PlayerAttackController attackController;
    private PlayerMovesetController movesetController;
    private PlayerGrappleAttackController grappleAttack;
    private IGrappleTargetProvider anchorProvider;
    private IGrappleTargetProvider ladderProvider;
    private PlayerSwingAnchor currentAnchor;
    private Vector3 swingPlaneForward;
    private float ropeLength;
    private float currentSwingCycleDuration;
    private float swingCycleProgress;
    private Vector3 lastSwingVelocity;
    private bool isSwinging;
    private bool isPullToMode;
    private bool isEnteringSwingPath;
    private float pullStartDistance;
    private float pullElapsed;
    private float pullDuration;
    private float pullDelayRemaining;
    private PlayerInputBuffer inputBuffer;

    public bool IsSwinging => isSwinging;
    public PlayerSwingAnchor CurrentAnchor => currentAnchor;
    public bool SwingPressedThisFrame => SwingPressed();


    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        characterController = movement.EntityCharacterController;
        playerState = GetComponent<PlayerState>();
        combatStatus = GetComponent<PlayerCombatStatus>();
        attackController = GetComponent<PlayerAttackController>();
        movesetController = GetComponent<PlayerMovesetController>();
        grappleAttack = GetComponent<PlayerGrappleAttackController>();
        inputBuffer = PlayerInputBuffer.GetOrAdd(gameObject);
        if (gameplayCamera == null)
            gameplayCamera = Camera.main;
        if (ropeRenderer != null)
        {
            ropeRenderer.useWorldSpace = true;
            ropeRenderer.positionCount = 2;
            ropeRenderer.startWidth = ropeWidth;
            ropeRenderer.endWidth = ropeWidth;
            ropeRenderer.startColor = ropeColor;
            ropeRenderer.endColor = ropeColor;
            ropeRenderer.enabled = false;
        }
    }

    private void Update()
    {
        if (!isSwinging)
        {
            if (!CanReadInput())
                return;

            bool swingPressed = SwingPressed();
            bool bufferedGrapple = playerState != null &&
                playerState.IsNormal() && inputBuffer != null &&
                inputBuffer.TryConsume(PlayerBufferedInput.Grapple);
            if (!swingPressed && !bufferedGrapple)
                return;

            if (attackController != null && attackController.IsAttacking)
            {
                TryCancelAttackForGrapple();
                return;
            }

            if (playerState == null || !playerState.IsNormal())
                return;

            ExecuteGrappleInput();
            return;
        }

        if (playerState == null || !playerState.IsSwinging())
        {
            ClearSwingState();
            return;
        }

        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this))
        {
            return;
        }

        if (GameInput.DashPressed)
        {
            Vector3 dashDirection = lastSwingVelocity;
            ReleaseSwing(false);
            movement.TryStartDashImmediately(dashDirection);
            return;
        }

        if (GameInput.CrouchPressed)
        {
            ReleaseSwing(false);
            return;
        }

        if (SwingPressed())
        {
            ReleaseSwing(false);
            return;
        }

        if (releaseOnJump && GameInput.JumpPressed)
        {
            ReleaseSwing(true);
            return;
        }

        // Pausa entre o gancho prender e o puxao comecar.
        if (pullDelayRemaining > 0f && (isPullToMode || isEnteringSwingPath))
        {
            pullDelayRemaining -= Time.deltaTime;
            UpdateRopeVisual();
            return;
        }

        if (isPullToMode)
            TickPullTo(Time.deltaTime);
        else
            TickPendulum(Time.deltaTime);
    }

    private void TryCancelAttackForGrapple()
    {
        if (attackController == null || inputBuffer == null ||
            grappleAttack == null ||
            (!grappleAttack.CanStartGrappleAttack &&
             FindBestAnchor(allowAttacking: true) == null) ||
            !attackController.CanRequestCancel(
                PlayerAttackCancelAction.Grapple) ||
            !inputBuffer.TryQueueGrappleUntilAttackEnds())
        {
            return;
        }

        if (movesetController != null)
            movesetController.ResetSequence();
        if (!attackController.RequestCancel(PlayerAttackCancelAction.Grapple))
        {
            inputBuffer.ClearBufferedInput(PlayerBufferedInput.Grapple);
            return;
        }

        if (!attackController.IsAttacking && playerState != null &&
            playerState.IsNormal() &&
            inputBuffer.TryConsume(PlayerBufferedInput.Grapple))
        {
            ExecuteGrappleInput();
        }
    }

    private void ExecuteGrappleInput()
    {
        PlayerSwingAnchor availableAnchor = FindBestAnchor();
        if (availableAnchor != null)
        {
            TryBeginSwing(availableAnchor);
            return;
        }

        // O gancho de movimento tem prioridade quando ha uma escada mirada.
        if (TryFindLadderTarget(out HandLadder ladder, out HandLadderGrip grip, out _) &&
            movement.TryBeginLadderClimb(ladder, grip, GrappleSettings.Pull.pullSpeed))
            return;

        grappleAttack?.TryFire();
    }

    // Provedores do indicador global: pontos de balanco e escadas. Mesma ordem de
    // prioridade do input (balanco > escada).
    private sealed class AnchorProvider : IGrappleTargetProvider
    {
        private readonly PlayerSwingController owner;
        public AnchorProvider(PlayerSwingController owner) => this.owner = owner;
        public int GrappleTargetPriority => 300;

        public bool TryGetGrappleTarget(out GrappleTarget target)
        {
            target = default;
            if (owner.playerState == null || !owner.playerState.IsNormal() || owner.isSwinging)
                return false;
            PlayerSwingAnchor anchor = owner.FindBestAnchor();
            if (anchor == null)
                return false;
            target = new GrappleTarget
            {
                kind = GrappleTargetKind.SwingAnchor,
                point = anchor.Position,
                source = anchor
            };
            return true;
        }
    }

    private sealed class LadderProvider : IGrappleTargetProvider
    {
        private readonly PlayerSwingController owner;
        public LadderProvider(PlayerSwingController owner) => this.owner = owner;
        public int GrappleTargetPriority => 100;

        public bool TryGetGrappleTarget(out GrappleTarget target)
        {
            target = default;
            if (owner.playerState == null || !owner.playerState.IsNormal() ||
                owner.isSwinging ||
                !owner.TryFindLadderTarget(out HandLadder ladder, out _, out Vector3 point))
                return false;
            target = new GrappleTarget
            {
                kind = GrappleTargetKind.Ladder,
                point = point,
                source = ladder
            };
            return true;
        }
    }

    // Degrau mais proximo da mira: raio do centro do jogador na direcao da camera.
    private bool TryFindLadderTarget(out HandLadder best, out HandLadderGrip bestGrip,
        out Vector3 bestPoint)
    {
        best = null;
        bestGrip = default;
        bestPoint = default;
        if (movement == null || !movement.CanBeginLadderClimb ||
            HandLadder.ActiveLadders.Count == 0)
            return false;

        if (gameplayCamera == null)
            gameplayCamera = Camera.main;
        Vector3 aim = gameplayCamera != null
            ? gameplayCamera.transform.forward : transform.forward;
        Vector3 center = GetPlayerCenter();
        float bestAngle = float.MaxValue;
        IReadOnlyList<HandLadder> ladders = HandLadder.ActiveLadders;
        for (int i = 0; i < ladders.Count; i++)
        {
            HandLadder ladder = ladders[i];
            if (ladder == null || !ladder.isActiveAndEnabled ||
                !ladder.TryGetGrappleTarget(center, aim, center,
                    out HandLadderGrip grip, out Vector3 point, out float angle) ||
                angle >= bestAngle || IsBlockedToPoint(center, point, ladder))
                continue;

            best = ladder;
            bestGrip = grip;
            bestPoint = point;
            bestAngle = angle;
        }

        return best != null;
    }

    private bool IsBlockedToPoint(Vector3 from, Vector3 point, HandLadder ladder)
    {
        Vector3 toPoint = point - from;
        float distance = toPoint.magnitude;
        if (distance < .01f || !Physics.Raycast(from, toPoint / distance,
            out RaycastHit hit, distance, obstructionMask, QueryTriggerInteraction.Ignore))
            return false;
        return hit.collider != null &&
            hit.collider.GetComponentInParent<HandLadder>() != ladder &&
            hit.distance < distance - anchorSurfaceTolerance;
    }

    private void OnEnable()
    {
        anchorProvider ??= new AnchorProvider(this);
        ladderProvider ??= new LadderProvider(this);
        GrappleTargetSystem.Register(anchorProvider);
        GrappleTargetSystem.Register(ladderProvider);
    }

    private void OnDisable()
    {
        GrappleTargetSystem.Unregister(anchorProvider);
        GrappleTargetSystem.Unregister(ladderProvider);
        if (isSwinging && movement != null && playerState != null &&
            playerState.IsSwinging())
        {
            movement.EndSwingMotion(lastSwingVelocity);
        }
        ClearSwingState();
    }

    private bool CanReadInput() => !GamePauseController.IsPaused &&
        !CutsceneController.IsPlayerControlLocked &&
        !CombatImpactSystem.IsGameplayFrozen(this);

    private bool SwingPressed()
    {
        return GameInput.SwingPressed;
    }

    private PlayerSwingAnchor FindBestAnchor(bool allowAttacking = false)
    {
        bool validPlayerState = playerState != null &&
            (playerState.IsNormal() ||
             (allowAttacking && playerState.IsAttacking()));
        if (movement == null || playerState == null ||
            !validPlayerState || characterController == null ||
            !characterController.enabled)
        {
            return null;
        }

        bool allowOffscreenAnchors = combatStatus != null &&
            combatStatus.IsOutOfCombat;
        if (!allowOffscreenAnchors && gameplayCamera == null)
            gameplayCamera = Camera.main;
        if (!allowOffscreenAnchors && gameplayCamera == null)
            return null;

        Vector3 playerCenter = GetPlayerCenter();
        Vector3 playerForward = Vector3.ProjectOnPlane(transform.forward,
            Vector3.up).normalized;
        PlayerSwingAnchor bestAnchor = null;
        float bestDistance = float.PositiveInfinity;
        float bestFacingAngle = float.PositiveInfinity;
        float bestCameraAngle = float.PositiveInfinity;
        const float cameraAngleTieTolerance = .5f;
        const float distanceTieTolerance = .05f;

        foreach (PlayerSwingAnchor anchor in PlayerSwingAnchor.ActiveAnchors)
        {
            if (anchor == null || !anchor.CanAttach)
                continue;

            Vector3 toAnchor = anchor.Position - playerCenter;
            float distance = toAnchor.magnitude;
            if (distance > anchor.InteractionRange ||
                anchor.Position.y - playerCenter.y < minimumAnchorHeight ||
                !IsWithinAnchorAimAngle(anchor) ||
                IsBlocked(playerCenter, anchor) ||
                (!allowOffscreenAnchors &&
                    !IsVisibleToCamera(anchor, gameplayCamera)))
            {
                continue;
            }

            Vector3 horizontalDirection = Vector3.ProjectOnPlane(toAnchor,
                Vector3.up);
            float facingAngle = horizontalDirection.sqrMagnitude > .0001f
                ? Vector3.Angle(playerForward, horizontalDirection)
                : 180f;
            float cameraAngle = facingAngle;
            if (gameplayCamera != null)
            {
                Vector3 cameraDirection = anchor.Position -
                    gameplayCamera.transform.position;
                cameraAngle = cameraDirection.sqrMagnitude > .0001f
                    ? Vector3.Angle(gameplayCamera.transform.forward,
                        cameraDirection)
                    : 180f;
            }

            bool isBetterCameraAlignment = cameraAngle <
                bestCameraAngle - cameraAngleTieTolerance;
            bool isCameraAlignmentTie = Mathf.Abs(cameraAngle -
                bestCameraAngle) <= cameraAngleTieTolerance;
            bool isCloser = distance < bestDistance -
                distanceTieTolerance;
            bool isDistanceTie = Mathf.Abs(distance - bestDistance) <=
                distanceTieTolerance;
            bool isBetterBodyAlignment = facingAngle < bestFacingAngle;
            if (!isBetterCameraAlignment &&
                !(isCameraAlignmentTie && (isCloser ||
                    (isDistanceTie && isBetterBodyAlignment))))
            {
                continue;
            }

            bestAnchor = anchor;
            bestDistance = distance;
            bestFacingAngle = facingAngle;
            bestCameraAngle = cameraAngle;
        }

        return bestAnchor;
    }

    /// <summary>Inicia o balanco em um ponto previamente selecionado pelo roteador de grapple.</summary>
    public bool TryBeginSwing(PlayerSwingAnchor anchor)
    {
        if (anchor == null || !anchor.CanAttach || movement == null ||
            playerState == null || !playerState.IsNormal())
        {
            return false;
        }

        Vector3 playerCenter = GetPlayerCenter();
        float distance = Vector3.Distance(playerCenter, anchor.Position);
        if (distance > anchor.InteractionRange ||
            anchor.Position.y - playerCenter.y < minimumAnchorHeight ||
            IsBlocked(playerCenter, anchor))
        {
            return false;
        }

        BeginSwing(anchor, playerCenter);
        return isSwinging;
    }

    // Assistencia de mira do gancho de movimento (GrappleSettings.Movement).
    private bool IsWithinAnchorAimAngle(PlayerSwingAnchor anchor)
    {
        float limit = GrappleSettings.Movement.anchorAimAngle;
        if (limit >= 179f)
            return true;
        if (gameplayCamera == null)
            gameplayCamera = Camera.main;
        if (gameplayCamera == null)
            return true;
        Vector3 toAnchor = anchor.Position - GetPlayerCenter();
        return toAnchor.sqrMagnitude < .0001f ||
            Vector3.Angle(gameplayCamera.transform.forward, toAnchor) <= limit;
    }

    private bool IsVisibleToCamera(PlayerSwingAnchor anchor, Camera camera)
    {
        Vector3 viewport = camera.WorldToViewportPoint(anchor.Position);
        if (viewport.z <= 0f || viewport.x < cameraViewportMargin ||
            viewport.x > 1f - cameraViewportMargin ||
            viewport.y < cameraViewportMargin ||
            viewport.y > 1f - cameraViewportMargin)
        {
            return false;
        }

        Vector3 toAnchor = anchor.Position - camera.transform.position;
        if (!Physics.Raycast(camera.transform.position, toAnchor.normalized,
            out RaycastHit hit, toAnchor.magnitude, obstructionMask,
            QueryTriggerInteraction.Ignore))
        {
            return true;
        }

        if (hit.collider == null ||
            hit.collider.GetComponentInParent<PlayerSwingAnchor>() == anchor)
        {
            return true;
        }

        return hit.distance >= toAnchor.magnitude - anchorSurfaceTolerance;
    }

    private bool IsBlocked(Vector3 playerCenter, PlayerSwingAnchor anchor)
    {
        Vector3 toAnchor = anchor.Position - playerCenter;
        if (!Physics.Raycast(playerCenter, toAnchor.normalized,
            out RaycastHit hit, toAnchor.magnitude, obstructionMask,
            QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (hit.collider == null ||
            hit.collider.GetComponentInParent<PlayerSwingAnchor>() == anchor)
        {
            return false;
        }

        return hit.distance < toAnchor.magnitude - anchorSurfaceTolerance;
    }

    private void BeginSwing(PlayerSwingAnchor anchor, Vector3 playerCenter)
    {
        if (!movement.BeginSwingMotion())
            return;

        Vector3 entryDirection = anchor.Position - playerCenter;
        entryDirection.y = 0f;
        if (entryDirection.sqrMagnitude < .0001f)
            entryDirection = anchor.SwingForward;
        if (entryDirection.sqrMagnitude > .0001f)
        {
            transform.rotation = Quaternion.LookRotation(entryDirection.normalized);
            playerCenter = GetPlayerCenter();
        }

        currentAnchor = anchor;
        isPullToMode = anchor.Mode == PlayerSwingAnchor.SwingMode.PullTo;
        if (!isPullToMode)
        {
            swingPlaneForward = anchor.SwingForward;
            ropeLength = anchor.RopeLength;
            currentSwingCycleDuration = swingCycleDuration *
                (ropeLength / BaseSwingRopeLength);
            swingCycleProgress = FindClosestSwingPathProgress(anchor,
                playerCenter);
            isEnteringSwingPath = true;
            pullStartDistance = Vector3.Distance(playerCenter,
                anchor.GetSwingPathPosition(
                    GetSwingPathProgress(swingCycleProgress),
                    SwingFigureEightOpening));
        }
        else
        {
            isEnteringSwingPath = false;
            pullStartDistance = Vector3.Distance(playerCenter, anchor.Position);
        }
        lastSwingVelocity = Vector3.zero;
        pullElapsed = 0f;
        pullDuration = GrappleSettings.PullDuration(pullStartDistance,
            GrappleSettings.Pull.pullSpeed);
        pullDelayRemaining = GrappleSettings.Pull.pullDelay;

        isSwinging = true;
        UpdateRopeVisual();
    }

    private float FindClosestSwingPathProgress(PlayerSwingAnchor anchor,
        Vector3 playerCenter)
    {
        const int samples = 128;
        float bestProgress = 0f;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < samples; i++)
        {
            float progress = i / (float)samples;
            float distance = (anchor.GetSwingPathPosition(
                GetSwingPathProgress(progress), SwingFigureEightOpening) - playerCenter)
                .sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            bestProgress = progress;
        }

        float step = 1f / samples;
        float left = bestProgress - step;
        float right = bestProgress + step;
        for (int i = 0; i < 8; i++)
        {
            float first = (2f * left + right) / 3f;
            float second = (left + 2f * right) / 3f;
            float firstDistance = (anchor.GetSwingPathPosition(
                GetSwingPathProgress(Mathf.Repeat(first, 1f)),
                SwingFigureEightOpening) -
                playerCenter).sqrMagnitude;
            float secondDistance = (anchor.GetSwingPathPosition(
                GetSwingPathProgress(Mathf.Repeat(second, 1f)),
                SwingFigureEightOpening) -
                playerCenter).sqrMagnitude;
            if (firstDistance < secondDistance)
                right = second;
            else
                left = first;
        }

        return Mathf.Repeat((left + right) * .5f, 1f);
    }

    private void TickPullTo(float deltaTime)
    {
        if (currentAnchor == null || deltaTime <= 0f)
        {
            ReleaseSwing(false);
            return;
        }

        Vector3 playerCenter = GetPlayerCenter();
        Vector3 targetCenter = currentAnchor.Position;
        float remainingDistance = Vector3.Distance(playerCenter, targetCenter);
        bool arrived = remainingDistance <= .12f ||
            pullElapsed >= pullDuration;
        Vector3 displacement = AdvancePull(playerCenter, targetCenter, deltaTime);
        lastSwingVelocity = arrived || displacement.sqrMagnitude < .0001f
            ? Vector3.zero
            : GetPullVelocity(displacement, deltaTime);
        movement.MoveDuringSwing(displacement);
        UpdateRopeVisual();
    }

    private void TickPendulum(float deltaTime)
    {
        if (currentAnchor == null || deltaTime <= 0f)
        {
            ReleaseSwing(false);
            return;
        }

        Vector3 playerCenter = GetPlayerCenter();
        Vector3 targetCenter;
        if (isEnteringSwingPath)
        {
            float pathWeight = swingEntryPathWeight * .01f;
            swingCycleProgress = Mathf.Repeat(swingCycleProgress +
                deltaTime / Mathf.Max(.1f, currentSwingCycleDuration) *
                pathWeight, 1f);
            targetCenter = currentAnchor.GetSwingPathPosition(
                GetSwingPathProgress(swingCycleProgress),
                SwingFigureEightOpening);
            float remainingDistance = Vector3.Distance(playerCenter,
                targetCenter);
            isEnteringSwingPath = remainingDistance > .12f &&
                pullElapsed < pullDuration;
            Vector3 entryDisplacement = AdvancePull(playerCenter, targetCenter,
                deltaTime);
            lastSwingVelocity = !isEnteringSwingPath ||
                entryDisplacement.sqrMagnitude < .0001f
                    ? Vector3.zero
                    : GetPullVelocity(entryDisplacement, deltaTime);
            movement.MoveDuringSwing(entryDisplacement);
            UpdateRopeVisual();
            return;
        }

        swingCycleProgress = Mathf.Repeat(swingCycleProgress + deltaTime /
            Mathf.Max(.1f, currentSwingCycleDuration), 1f);
        targetCenter = currentAnchor.GetSwingPathPosition(
            GetSwingPathProgress(swingCycleProgress), SwingFigureEightOpening);
        Vector3 displacement = targetCenter - playerCenter;
        lastSwingVelocity = displacement / deltaTime;
        movement.MoveDuringSwing(displacement);

        if (faceSwingDirection)
        {
            Vector3 facing = displacement;
            facing.y = 0f;
            if (facing.sqrMagnitude > .0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(facing);
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    targetRotation, swingRotationSpeed * deltaTime);
            }
        }
        UpdateRopeVisual();
    }

    private Vector3 AdvancePull(Vector3 from, Vector3 target, float deltaTime)
    {
        float step = GrappleSettings.PullStep(GrappleSettings.Pull.pullDistanceCurve,
            pullElapsed, deltaTime, pullDuration);
        pullElapsed += deltaTime;
        Vector3 toTarget = target - from;
        return toTarget * step + GrappleSettings.PullSteer(
            movement.ReadMovementDirection(), toTarget,
            GrappleSettings.Pull.pullSteerSpeed, pullElapsed / pullDuration,
            deltaTime);
    }

    // Limita o embalo herdado: um puxao obstruido concentra a distancia no fim do tempo.
    private Vector3 GetPullVelocity(Vector3 displacement, float deltaTime) =>
        Vector3.ClampMagnitude(displacement / deltaTime,
            3f * pullStartDistance / pullDuration);

    internal void OnMovementCommitted(CollisionFlags collision)
    {
        if (isSwinging && !isPullToMode && detachOnWorldCollision &&
            collision != CollisionFlags.None)
            ReleaseSwing(false);
    }

    private float GetSwingPathProgress(float cycleProgress)
    {
        float pathProgress = swingMotionCurve != null &&
            swingMotionCurve.length > 0
            ? swingMotionCurve.Evaluate(cycleProgress)
            : cycleProgress;
        return Mathf.Clamp01(pathProgress);
    }

    private Vector3 GetPlayerCenter()
    {
        Vector3 centerOffset = characterController != null
            ? characterController.center
            : Vector3.zero;
        return transform.position + transform.rotation * centerOffset;
    }

    private void UpdateRopeVisual()
    {
        if (ropeRenderer == null || currentAnchor == null)
            return;

        ropeRenderer.startWidth = ropeWidth;
        ropeRenderer.endWidth = ropeWidth;
        ropeRenderer.startColor = ropeColor;
        ropeRenderer.endColor = ropeColor;
        ropeRenderer.SetPosition(0, currentAnchor.Position);
        ropeRenderer.SetPosition(1, transform.TransformPoint(ropeAttachOffset));
        ropeRenderer.enabled = true;
    }

    private void ReleaseSwing(bool releasedByJump)
    {
        if (!isSwinging)
            return;

        Vector3 releaseVelocity = lastSwingVelocity;
        if (releasedByJump && jumpReleaseForwardForce > 0f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward,
                Vector3.up);
            if (forward.sqrMagnitude < .0001f)
                forward = Vector3.ProjectOnPlane(lastSwingVelocity, Vector3.up);
            if (forward.sqrMagnitude < .0001f)
                forward = swingPlaneForward;
            releaseVelocity += forward.normalized * jumpReleaseForwardForce;
        }

        bool wasPulling = isPullToMode || isEnteringSwingPath;
        isSwinging = false;
        isPullToMode = false;
        isEnteringSwingPath = false;
        currentAnchor = null;
        if (ropeRenderer != null)
            ropeRenderer.enabled = false;
        movement.EndSwingMotion(releaseVelocity, releasedByJump, wasPulling);
    }

    private void ClearSwingState()
    {
        isSwinging = false;
        isPullToMode = false;
        isEnteringSwingPath = false;
        currentAnchor = null;
        if (ropeRenderer != null)
            ropeRenderer.enabled = false;
    }

    private void OnDrawGizmos()
    {
        if (!DebugGizmoSettings.Enabled(DebugGizmoGroup.SwingRope) || !isSwinging ||
            currentAnchor == null)
        {
            return;
        }

        Vector3 start = currentAnchor.Position;
        Vector3 rope = GetPlayerCenter() - start;
        float ropeLength = rope.magnitude;
        if (ropeLength > .001f)
        {
            Gizmos.color = new Color(.48f, .015f, .025f, 1f);
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(start,
                Quaternion.LookRotation(rope / ropeLength), Vector3.one);
            Gizmos.DrawCube(new Vector3(0f, 0f, ropeLength * .5f),
                new Vector3(.18f, .18f, ropeLength));
            Gizmos.matrix = previousMatrix;
        }
        Gizmos.DrawWireSphere(currentAnchor.GetSwingPathPosition(
            GetSwingPathProgress(swingCycleProgress),
            SwingFigureEightOpening), .12f);
    }
}

