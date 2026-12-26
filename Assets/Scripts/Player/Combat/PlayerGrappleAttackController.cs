using UnityEngine;

/// <summary>
/// Impacto e puxao do ataque especial de grapple. No disparo escolhe o alvo (um
/// inimigo ou, sem ele, a parede/chao a frente), aponta o braco e puxa ao conectar.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttackController), typeof(PlayerMovement),
    typeof(PlayerState))]
public sealed class PlayerGrappleAttackController : MonoBehaviour
{
    private readonly struct CapsuleSeparation
    {
        public readonly float SurfaceDistance;
        public readonly Vector3 PlayerToEnemyDirection;

        public CapsuleSeparation(float surfaceDistance,
            Vector3 playerToEnemyDirection)
        {
            SurfaceDistance = surfaceDistance;
            PlayerToEnemyDirection = playerToEnemyDirection;
        }
    }

    [Header("Attack")]
    [Tooltip("Definicao normal de ataque usada pelo grapple. Configure seus tempos e hitboxes como qualquer outro ataque do jogador.")]
    [SerializeField] private PlayerAttackDefinition attackDefinition;

    private float pullStopDistance => GrappleSettings.Combat.pullStopDistance;
    private float lighterEnemyPullSpeed => GrappleSettings.Combat.lighterEnemyPullSpeed;
    private float heavierEnemyPullSpeed => GrappleSettings.Combat.heavierEnemyPullSpeed;
    private float postPullStaggerDuration => GrappleSettings.Combat.postPullStaggerDuration;

    private PlayerAttackController attacks;
    private PlayerMovement movement;
    private PlayerCharacterController characterController;
    private PlayerState playerState;
    private PlayerHeat heat;
    private PlayerCombatStatus combatStatus;
    private PlayerMovesetController movesetController;
    private EnemyBase pulledEnemy;
    private EnemyMovement pulledEnemyMovement;
    private bool isPulling;
    private bool playerMovesToEnemy;
    private bool bothEntitiesMove;
    private Vector3 previousPlayerPullPosition;
    private Vector3 previousEnemyPullPosition;
    private int consecutiveStationaryPullFrames;
    private float pullElapsed;
    private Vector3 playerPullVelocity;
    private PlayerInputBuffer inputBuffer;
    private bool pullingToPoint;
    private PlayerLockOn lockOn;
    private Camera aimCamera;
    // Alvo decidido no disparo, valido somente para este ataque.
    private PlayerAttackRuntime aimedRuntime;
    private EnemyBase aimedEnemy;
    private Vector3 aimPoint;
    private Vector3 armDirection;
    private bool aimsAtWorld;
    private bool aimsAtFloor;
    private const float SightTolerance = .25f;
    private IGrappleTargetProvider targetProvider;

    // Indicador global do alvo. Prioridade abaixo de balanco e escada, como no input.
    private sealed class AttackTargetProvider : IGrappleTargetProvider
    {
        private readonly PlayerGrappleAttackController owner;
        public AttackTargetProvider(PlayerGrappleAttackController owner) => this.owner = owner;
        public int GrappleTargetPriority => 50;

        public bool TryGetGrappleTarget(out GrappleTarget target) =>
            owner.TryGetCurrentTarget(out target);
    }

    // O alvo em uso (puxao ou braco estendido) ou o que um disparo agora escolheria.
    private bool TryGetCurrentTarget(out GrappleTarget target)
    {
        target = default;
        if (isPulling)
        {
            if (pullingToPoint)
                return SetPointTarget(pullDestination, out target);
            return SetEnemyTarget(pulledEnemy, out target);
        }

        if (aimedRuntime != null && attacks.CurrentAttack == aimedRuntime)
        {
            return aimsAtWorld ? SetPointTarget(aimPoint, out target)
                : SetEnemyTarget(aimedEnemy, out target);
        }

        if (playerState == null || !playerState.IsNormal() || !CanStartGrappleAttack)
            return false;

        EnemyBase enemy = FindAimedEnemy();
        if (enemy != null)
            return SetEnemyTarget(enemy, out target);
        return TryFindWorldAim(out Vector3 point, out _) &&
            SetPointTarget(point, out target);
    }

    private static bool SetEnemyTarget(EnemyBase enemy, out GrappleTarget target)
    {
        target = default;
        if (enemy == null)
            return false;

        target = new GrappleTarget
        {
            kind = GrappleTargetKind.Enemy,
            point = enemy.LockOnAimPoint,
            source = enemy
        };
        return true;
    }

    private static bool SetPointTarget(Vector3 point, out GrappleTarget target)
    {
        target = new GrappleTarget { kind = GrappleTargetKind.Custom, point = point };
        return true;
    }

    // Debug (F3): alvo atual do gancho, alcance do braco e a direcao dele.
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || attacks == null ||
            !DebugGizmoSettings.Enabled(DebugGizmoGroup.GrappleTarget))
            return;

        Vector3 center = GetPlayerCenter();
        Gizmos.color = new Color(1f, 1f, 1f, .15f);
        Gizmos.DrawWireSphere(center, GetArmReach());

        GrappleTarget target = GrappleTargetSystem.Current;
        if (!target.IsValid)
            return;

        Gizmos.color = target.kind switch
        {
            GrappleTargetKind.Enemy => Color.red,
            GrappleTargetKind.SwingAnchor => Color.cyan,
            GrappleTargetKind.Ladder => Color.yellow,
            _ => Color.magenta
        };
        Gizmos.DrawLine(center, target.point);
        Gizmos.DrawWireSphere(target.point, .35f);

        if (aimedRuntime != null && attacks.CurrentAttack == aimedRuntime)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawRay(GetArmOrigin(), armDirection *
                Vector3.Distance(GetArmOrigin(), target.point));
        }
    }
    private Vector3 pullDestination;
    private readonly RaycastHit[] worldHits = new RaycastHit[16];
    private const float WallClearance = .05f;
    private const float MinWorldPullDistance = .5f;
    private const float FloorSearchStep = 1f;
    private float pullDuration;
    private float pullDelayRemaining;
    private float requestedPullDistance;
    private const float PullMovementEpsilonSqr = .00000001f;
    private const int StationaryPullFramesBeforeAbort = 3;

    public bool IsPulling => isPulling;
    public bool CanStartGrappleAttack => attackDefinition != null &&
        attacks != null && attacks.CanStartAttack(attackDefinition);

    private void Awake()
    {
        attacks = GetComponent<PlayerAttackController>();
        movement = GetComponent<PlayerMovement>();
        characterController = movement.EntityCharacterController;
        playerState = GetComponent<PlayerState>();
        heat = GetComponent<PlayerHeat>();
        combatStatus = GetComponent<PlayerCombatStatus>();
        movesetController = GetComponent<PlayerMovesetController>();
        inputBuffer = PlayerInputBuffer.GetOrAdd(gameObject);
        lockOn = GetComponent<PlayerLockOn>();
    }

    private void Update()
    {
        if (!isPulling)
            return;

        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this))
        {
            return;
        }

        if (playerState == null || !playerState.IsGrapplePulling())
        {
            EndPull();
            return;
        }

        // Pausa entre conectar e puxar; ja da para sair com pulo, dash ou agachar.
        if (pullDelayRemaining > 0f)
        {
            if (!pullingToPoint && (pulledEnemy == null || pulledEnemy.IsDead))
                EndPull();
            else if (!TryLeavePull())
                pullDelayRemaining -= Time.deltaTime;
            return;
        }

        if (pullingToPoint)
        {
            TickWorldPull();
            return;
        }

        if (pulledEnemy == null || pulledEnemy.IsDead)
        {
            EndPull();
            return;
        }

        if (TryLeavePull())
            return;

        // O tempo do puxao acabou (mesmo que algo tenha impedido a chegada).
        if (pullElapsed >= pullDuration || BothPullEntitiesAreStationary())
        {
            EndPull();
            return;
        }

        // O ciclo do grapple e governado pela distancia, nao pelo
        // temporizador normal de stagger. Reaplica o estado de tracao se outro
        // sistema tiver liberado o stagger antes do fim do puxao.
        if (!pulledEnemy.IsGrapplePulled)
            pulledEnemy.BeginGrappleStagger();

        CapsuleSeparation separation = GetCapsuleSeparation(pulledEnemy);
        if (separation.SurfaceDistance <= pullStopDistance)
        {
            EndPull();
            return;
        }

        float safeDeltaTime = Mathf.Max(.0001f, Time.deltaTime);
        float usefulDistance = separation.SurfaceDistance - pullStopDistance;
        float stepDistance = usefulDistance * GrappleSettings.PullStep(
            GrappleSettings.Combat.pullDistanceCurve, pullElapsed, safeDeltaTime,
            pullDuration);
        pullElapsed += safeDeltaTime;
        requestedPullDistance = stepDistance;
        float pullSpeed = stepDistance / safeDeltaTime;
        Vector3 playerToEnemy = separation.PlayerToEnemyDirection;
        if (playerToEnemy.sqrMagnitude <= .0001f)
            playerToEnemy = transform.forward;
        Vector3 direction = playerToEnemy.normalized;
        if (playerMovesToEnemy)
        {
            playerPullVelocity = direction * pullSpeed;
            movement.MoveDuringGrapplePull(playerPullVelocity * Time.deltaTime);
        }
        else if (bothEntitiesMove)
        {
            // Com pesos iguais, ambos percorrem a mesma distancia por frame
            // para se encontrarem no meio sem cruzar um pelo outro.
            float sharedSpeed = pullSpeed * .5f;
            playerPullVelocity = direction * sharedSpeed;
            movement.MoveDuringGrapplePull(playerPullVelocity * Time.deltaTime);
            pulledEnemyMovement.SetGrapplePullVelocity(-direction *
                sharedSpeed);
        }
        else
        {
            pulledEnemyMovement.SetGrapplePullVelocity(-direction * pullSpeed);
        }
    }

    // Pulo, dash ou agachar cancela o puxao: o inimigo e solto (entra no stagger) e
    // o jogador sai com a velocidade que tinha. Sem dash disponivel, o puxao segue.
    private bool TryLeavePull()
    {
        // O buffer guarda o comando apertado durante o hitstop.
        PlayerMovement.PullExit exit;
        if ((inputBuffer.TryConsume(PlayerBufferedInput.Jump) ||
                GameInput.JumpPressed) &&
            movement.CanLeavePull(PlayerMovement.PullExit.Jump))
            exit = PlayerMovement.PullExit.Jump;
        else if ((inputBuffer.TryConsume(PlayerBufferedInput.Dash) ||
                GameInput.DashPressed) &&
            movement.CanLeavePull(PlayerMovement.PullExit.Dash))
            exit = PlayerMovement.PullExit.Dash;
        else if (GameInput.CrouchPressed)
            exit = PlayerMovement.PullExit.Drop;
        else
            return false;

        Vector3 pullVelocity = playerPullVelocity;
        EndPull();
        movement.LeavePull(pullVelocity, exit);
        return true;
    }

    // Ponto de cenario no limite do alcance: o ataque acaba antes do ultimo teste da ponta.
    private void HandleAttackFinished(PlayerAttackRuntime runtime)
    {
        if (runtime != aimedRuntime || !aimsAtWorld || runtime.HitConfirmed ||
            runtime.GrappleTargetFound || runtime.CancelRequested ||
            attacks.IsAttacking || playerState == null || !playerState.IsNormal())
        {
            return;
        }

        PullToAimedWorld(runtime);
    }

    // Puxao de movimento ate um ponto, encerrando o ataque que o originou.
    private void PullToPoint(PlayerAttackRuntime runtime, Vector3 destination)
    {
        if (isPulling || runtime.CancelRequested ||
            (attacks.IsAttacking && attacks.CurrentAttack != runtime) ||
            !movement.BeginGrapplePullMotion())
        {
            return;
        }

        ClearPullExitBuffer();
        aimedRuntime = null;
        isPulling = true;
        pullingToPoint = true;
        pullDestination = destination;
        pullElapsed = 0f;
        requestedPullDistance = 0f;
        pullDuration = GrappleSettings.PullDuration(
            Vector3.Distance(transform.position, destination), heavierEnemyPullSpeed);
        pullDelayRemaining = GrappleSettings.Combat.pullDelay;
        playerPullVelocity = Vector3.zero;
        previousPlayerPullPosition = transform.position;
        consecutiveStationaryPullFrames = 0;
        movesetController?.ResetSequence();
        attacks.CompleteGrappleAttack(runtime);
    }

    private void ClearPullExitBuffer()
    {
        inputBuffer.ClearBufferedInput(PlayerBufferedInput.Jump);
        inputBuffer.ClearBufferedInput(PlayerBufferedInput.Dash);
    }

    // Mesmo puxao de combate ate um inimigo mais pesado, mas ate um ponto do mapa.
    private void TickWorldPull()
    {
        if (TryLeavePull())
            return;

        Vector3 position = transform.position;
        if (!ExpectedToMove() ||
            (position - previousPlayerPullPosition).sqrMagnitude >=
            PullMovementEpsilonSqr)
            consecutiveStationaryPullFrames = 0;
        else
            consecutiveStationaryPullFrames++;
        previousPlayerPullPosition = position;

        Vector3 remaining = pullDestination - position;
        if (pullElapsed >= pullDuration || remaining.sqrMagnitude <= .0025f ||
            consecutiveStationaryPullFrames >= StationaryPullFramesBeforeAbort)
        {
            EndPull();
            return;
        }

        float deltaTime = Mathf.Max(.0001f, Time.deltaTime);
        Vector3 displacement = remaining * GrappleSettings.PullStep(
            GrappleSettings.Combat.pullDistanceCurve, pullElapsed, deltaTime,
            pullDuration);
        pullElapsed += deltaTime;
        requestedPullDistance = displacement.magnitude;
        playerPullVelocity = displacement / deltaTime;
        movement.MoveDuringGrapplePull(displacement);
    }

    // Parede a frente dentro do alcance do braco; sem ela, o chao mais distante.
    private bool TryFindWorldAim(out Vector3 point, out bool isFloor)
    {
        point = default;
        isFloor = false;
        float reach = GetArmReach();
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (characterController == null || reach <= 0f || forward == Vector3.zero)
            return false;

        Vector3 center = GetPlayerCenter();
        if (TryRaycastWorld(center, forward, reach, out RaycastHit wall))
        {
            point = wall.point;
            isFloor = wall.normal.y > .7f;
            return wall.distance >= MinWorldPullDistance + characterController.radius;
        }

        // Recua do alcance maximo ate achar chao (evita puxar para um buraco).
        for (float distance = reach; distance >= FloorSearchStep; distance -= FloorSearchStep)
        {
            if (!TryRaycastWorld(center + forward * distance, Vector3.down, reach,
                out RaycastHit floor))
                continue;

            point = floor.point;
            isFloor = true;
            return true;
        }

        return false;
    }

    private PlayerHitboxTrackDefinition GetArmTrack() => attackDefinition.hitboxes[0];

    private Vector3 GetArmOrigin()
    {
        Vector3 offset = attackDefinition.hitboxes != null && attackDefinition.hitboxes.Count > 0
            ? GetArmTrack().startLocalPosition : Vector3.zero;
        return GetPlayerCenter() + transform.rotation * offset;
    }

    // Primeiro collider do cenario no raio, ignorando jogador, inimigos e particulas.
    private bool TryRaycastWorld(Vector3 origin, Vector3 direction, float distance,
        out RaycastHit nearest)
    {
        nearest = default;
        nearest.distance = float.PositiveInfinity;
        int count = Physics.RaycastNonAlloc(origin, direction, worldHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider collider = worldHits[i].collider;
            if (worldHits[i].distance >= nearest.distance ||
                collider.transform.IsChildOf(transform) ||
                collider.GetComponentInParent<EnemyBase>() != null ||
                collider.GetComponentInParent<CombatVisualParticle>() != null)
                continue;

            nearest = worldHits[i];
        }

        return nearest.collider != null;
    }

    // Alcance do braco: o ponto mais a frente das hitboxes do ataque de grapple.
    private float GetArmReach()
    {
        float reach = 0f;
        if (attackDefinition == null || attackDefinition.hitboxes == null)
            return reach;

        foreach (PlayerHitboxTrackDefinition track in attackDefinition.hitboxes)
        {
            if (track != null)
                reach = Mathf.Max(reach, track.startLocalPosition.z, track.endLocalPosition.z);
        }

        return reach;
    }

    private void OnEnable()
    {
        attacks.AttackFinished += HandleAttackFinished;
        targetProvider ??= new AttackTargetProvider(this);
        GrappleTargetSystem.Register(targetProvider);
    }

    private void OnDisable()
    {
        attacks.AttackFinished -= HandleAttackFinished;
        GrappleTargetSystem.Unregister(targetProvider);
        if (isPulling)
            EndPull();
    }

    /// <summary>Dispara o ataque especial na direcao do jogador.</summary>
    public bool TryFire()
    {
        if (attackDefinition == null || attacks == null ||
            attacks.IsAttacking || playerState == null ||
            !playerState.IsNormal() || isPulling)
        {
            return false;
        }

        movesetController?.ResetSequence();
        if (!attacks.TryStartGrappleAttack(attackDefinition))
            return false;

        PlanAim(attacks.CurrentAttack);
        return true;
    }

    // Decide antes do movimento do braco se ele vai a um inimigo ou ao cenario.
    private void PlanAim(PlayerAttackRuntime runtime)
    {
        aimedRuntime = null;
        aimsAtWorld = false;
        aimsAtFloor = false;
        aimedEnemy = FindAimedEnemy();
        if (aimedEnemy != null)
            aimPoint = aimedEnemy.LockOnAimPoint;
        else if (TryFindWorldAim(out aimPoint, out aimsAtFloor))
            aimsAtWorld = true;
        else
            return;

        Vector3 facing = Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up);
        if (facing.sqrMagnitude > .0001f)
            transform.rotation = Quaternion.LookRotation(facing);
        armDirection = (aimPoint - GetArmOrigin()).normalized;
        aimedRuntime = runtime;
    }

    // Lock-on primeiro; sem ele, o inimigo visivel mais proximo do centro da camera.
    private EnemyBase FindAimedEnemy()
    {
        float reach = GetArmReach();
        if (lockOn != null && IsReachableEnemy(lockOn.Target, reach))
            return lockOn.Target;

        if (aimCamera == null)
            aimCamera = Camera.main;
        if (aimCamera == null)
            return null;

        Transform view = aimCamera.transform;
        float bestAngle = GrappleSettings.Combat.enemyAimAngle;
        EnemyBase best = null;
        foreach (EnemyBase enemy in EnemyBase.ActiveEnemies)
        {
            if (enemy == null)
                continue;
            float angle = Vector3.Angle(view.forward, enemy.LockOnAimPoint - view.position);
            if (angle > bestAngle || !IsReachableEnemy(enemy, reach))
                continue;
            best = enemy;
            bestAngle = angle;
        }

        return best;
    }

    private bool IsReachableEnemy(EnemyBase enemy, float reach)
    {
        if (enemy == null || !enemy.CanBeCombatTarget)
            return false;

        Vector3 center = GetPlayerCenter();
        Vector3 toEnemy = enemy.LockOnAimPoint - center;
        float distance = toEnemy.magnitude;
        return distance <= reach && (distance <= SightTolerance ||
            !TryRaycastWorld(center, toEnemy / distance, distance - SightTolerance, out _));
    }

    /// <summary>Curva o braco em direcao ao inimigo mirado, no limite configurado.</summary>
    internal void SteerArm(PlayerAttackRuntime runtime, float deltaTime)
    {
        if (runtime != aimedRuntime || aimedEnemy == null || aimedEnemy.IsDead)
            return;

        float turnSpeed = GrappleSettings.Combat.armTurnSpeed;
        if (turnSpeed <= 0f)
            return;

        armDirection = Vector3.RotateTowards(armDirection,
            (aimedEnemy.LockOnAimPoint - GetArmOrigin()).normalized,
            turnSpeed * Mathf.Deg2Rad * deltaTime, 0f);
    }

    internal bool TryGetArmDirection(PlayerAttackRuntime runtime, out Vector3 direction)
    {
        direction = armDirection;
        return runtime != null && runtime == aimedRuntime;
    }

    /// <summary>Puxa o jogador quando a ponta do braco chega ao ponto de cenario mirado.</summary>
    internal void TryConnectWorld(PlayerAttackRuntime runtime, float activeProgress)
    {
        if (runtime != aimedRuntime || !aimsAtWorld || runtime.HitConfirmed ||
            runtime.GrappleTargetFound || runtime.CancelRequested)
            return;

        PlayerHitboxTrackDefinition arm = GetArmTrack();
        float length = Mathf.Lerp(arm.startLocalPosition.z, arm.endLocalPosition.z,
            Mathf.InverseLerp(arm.activeStartNormalized, arm.activeEndNormalized,
                activeProgress));
        if (length >= Vector3.Distance(GetArmOrigin(), aimPoint))
            PullToAimedWorld(runtime);
    }

    // Rampa/chao: o destino e o proprio ponto. Parede: a capsula para antes dela.
    private void PullToAimedWorld(PlayerAttackRuntime runtime)
    {
        Vector3 destination = aimPoint;
        if (!aimsAtFloor)
        {
            Vector3 toWall = Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up);
            float distance = Mathf.Max(0f, toWall.magnitude -
                characterController.radius - WallClearance);
            destination = transform.position + toWall.normalized * distance;
        }

        if ((destination - transform.position).sqrMagnitude >=
            MinWorldPullDistance * MinWorldPullDistance)
            PullToPoint(runtime, destination);
    }

    /// <summary>Resolve o impacto da hitbox e inicia a interacao de massa no primeiro alvo valido.</summary>
    internal bool ResolveHit(PlayerAttackRuntime runtime,
        PlayerAttackDefinition strike, EnemyBase enemy,
        float attackReach, Vector3 impactPosition, Vector3 impactDirection,
        PlayerHitboxTrackDefinition hitboxTrack, Collider impactCollider,
        bool skipHitstop = false, int delayedHitCycle = -1,
        int? contactDamage = null, Vector3? contactAttackerPosition = null,
        float attackDamageMultiplier = 1f)
    {
        if (runtime == null || !runtime.IsGrappleAttack || strike == null ||
            enemy == null || enemy.IsDead || isPulling)
        {
            return false;
        }

        float distanceFromPlayer = Vector3.Distance(transform.position,
            impactPosition);
        float falloff = strike.damageFalloff != null
            ? strike.damageFalloff.Evaluate(distanceFromPlayer)
            : 1f;
        int damage = contactDamage ?? Mathf.RoundToInt(runtime.Damage *
            falloff * attackDamageMultiplier);
        Vector3 attackerPosition = contactAttackerPosition ?? transform.position;
        int hitCycle = !skipHitstop
            ? GetComponent<PlayerAttackAudioController>()?.GetHitCycle(hitboxTrack) ?? -1
            : delayedHitCycle;
        Vector3 enemyPosition = enemy.transform.position;
        if (!skipHitstop && CombatImpactSystem.TrySchedulePlayerImpact(
            transform, enemy.transform, runtime.Kind == PlayerAttackKind.Heavy,
            damage, () =>
            {
                if (this == null)
                    return;
                if (enemy != null && !enemy.IsDead)
                    ResolveHit(runtime, strike, enemy, attackReach, impactPosition,
                        impactDirection, hitboxTrack, impactCollider, true, hitCycle,
                        damage, attackerPosition, attackDamageMultiplier);
                else
                    PullToPoint(runtime, enemyPosition);
            }))
        {
            runtime.GrappleTargetFound = true;
            return true;
        }
        int poiseDamage = runtime.PoiseDamage;
        PlayerAttackType type = runtime.Kind == PlayerAttackKind.Heavy
            ? PlayerAttackType.Heavy : PlayerAttackType.Light;

        bool connected = enemy.TakeDamage(damage, attackerPosition,
            poiseDamage, out int damageDealt, out _, true, type, attackReach,
            impactDirection, impactPosition, true, transform,
            playerAttackRuntime: runtime);
        // Esquiva ou invulnerabilidade: sem dano, mas o braco tocou, entao puxa.
        if (!connected)
        {
            runtime.GrappleTargetFound = true;
            BeginPull(enemy, runtime);
            return true;
        }

        runtime.HitConfirmed = true;
        PlayerAttackAudioController attackAudio = GetComponent<PlayerAttackAudioController>();
        Component audioTarget = impactCollider != null ? impactCollider : enemy;
        if (skipHitstop)
            attackAudio?.NotifyDeferredHit(runtime, hitboxTrack, hitCycle, audioTarget, impactPosition);
        else
            attackAudio?.NotifyHit(runtime, hitboxTrack, audioTarget, impactPosition);
        CombatImpactSystem.ReportPlayerAttackImpact(transform, enemy.transform,
            runtime.Kind == PlayerAttackKind.Heavy, damageDealt, true,
            skipHitstop);

        if (heat != null && heat.IsHeatModeActive &&
            runtime.Kind == PlayerAttackKind.Light &&
            strike.generatesHeatOnHit)
        {
            heat.AddHeat(damageDealt * heat.heatGeneratedPerDamageDealt);
        }
        if (runtime.Definition.excludeFromRevolverMeter)
            combatStatus?.RegisterDamageDealtToEnemy();
        else
            combatStatus?.RegisterDamageDealtToEnemy(damageDealt);

        if (enemy.IsDead)
        {
            PullToPoint(runtime, enemyPosition);
            attacks.CompleteGrappleAttack(runtime);
            return true;
        }

        BeginPull(enemy, runtime);
        return true;
    }

    private void BeginPull(EnemyBase enemy, PlayerAttackRuntime runtime)
    {
        if (!movement.BeginGrapplePullMotion())
        {
            enemy.BeginGrappleStagger();
            enemy.EndGrappleStagger(postPullStaggerDuration);
            attacks.CompleteGrappleAttack(runtime);
            return;
        }

        ClearPullExitBuffer();
        pulledEnemy = enemy;
        pulledEnemyMovement = enemy.GetComponent<EnemyMovement>();
        float enemyWeight = enemy.ImpactWeight;
        float playerWeight = movement.InteractionWeight;
        bothEntitiesMove = Mathf.Approximately(enemyWeight, playerWeight);
        playerMovesToEnemy = enemyWeight > playerWeight && !bothEntitiesMove;
        isPulling = true;
        previousPlayerPullPosition = transform.position;
        previousEnemyPullPosition = enemy.transform.position;
        consecutiveStationaryPullFrames = 0;
        pullElapsed = 0f;
        requestedPullDistance = 0f;
        playerPullVelocity = Vector3.zero;
        // Com pesos iguais os dois andam, entao a distancia fecha no dobro da velocidade.
        float closingSpeed = bothEntitiesMove
            ? Mathf.Min(lighterEnemyPullSpeed, heavierEnemyPullSpeed) * 2f
            : playerMovesToEnemy ? heavierEnemyPullSpeed : lighterEnemyPullSpeed;
        pullDuration = GrappleSettings.PullDuration(
            GetCapsuleSeparation(enemy).SurfaceDistance - pullStopDistance,
            closingSpeed);
        pullDelayRemaining = GrappleSettings.Combat.pullDelay;

        enemy.BeginGrappleStagger();
        if (pulledEnemyMovement == null)
        {
            EndPull();
            attacks.CompleteGrappleAttack(runtime);
            return;
        }

        movesetController?.ResetSequence();
        attacks.CompleteGrappleAttack(runtime);
    }

    private Vector3 GetPlayerCenter()
    {
        Vector3 centerOffset = characterController != null
            ? characterController.center
            : Vector3.zero;
        return transform.position + transform.rotation * centerOffset;
    }

    private CapsuleSeparation GetCapsuleSeparation(EnemyBase enemy)
    {
        Collider playerCollider = characterController != null
            ? characterController.Collider
            : null;
        EnemyMovement enemyMovement = enemy != null
            ? enemy.GetComponent<EnemyMovement>()
            : null;
        Collider enemyCollider = enemyMovement != null
            ? enemyMovement.EntityCharacterController
            : null;

        if (playerCollider == null || enemyCollider == null ||
            !playerCollider.enabled || !enemyCollider.enabled)
        {
            Vector3 fallbackOffset = enemy != null
                ? enemy.AttackOrigin - GetPlayerCenter()
                : transform.forward;
            float fallbackDistance = fallbackOffset.magnitude;
            Vector3 fallbackDirection = fallbackDistance > .0001f
                ? fallbackOffset / fallbackDistance
                : transform.forward;
            return new CapsuleSeparation(fallbackDistance,
                fallbackDirection);
        }

        // As entidades usam capsulas verticais. Encontramos os pontos mais
        // proximos dos segmentos centrais; a direcao entre eles tambem e a
        // direcao que reduz a separacao das superficies.
        Bounds first = playerCollider.bounds;
        Bounds second = enemyCollider.bounds;
        float firstRadius = Mathf.Max(first.extents.x, first.extents.z);
        float secondRadius = Mathf.Max(second.extents.x, second.extents.z);
        float firstSegmentHalfHeight = Mathf.Max(0f,
            first.extents.y - firstRadius);
        float secondSegmentHalfHeight = Mathf.Max(0f,
            second.extents.y - secondRadius);

        float firstMinY = first.center.y - firstSegmentHalfHeight;
        float firstMaxY = first.center.y + firstSegmentHalfHeight;
        float secondMinY = second.center.y - secondSegmentHalfHeight;
        float secondMaxY = second.center.y + secondSegmentHalfHeight;
        float firstAxisY;
        float secondAxisY;

        if (firstMaxY < secondMinY)
        {
            firstAxisY = firstMaxY;
            secondAxisY = secondMinY;
        }
        else if (secondMaxY < firstMinY)
        {
            firstAxisY = firstMinY;
            secondAxisY = secondMaxY;
        }
        else
        {
            float sharedY = (Mathf.Max(firstMinY, secondMinY) +
                Mathf.Min(firstMaxY, secondMaxY)) * .5f;
            firstAxisY = sharedY;
            secondAxisY = sharedY;
        }

        Vector3 firstAxisPoint = new(first.center.x, firstAxisY,
            first.center.z);
        Vector3 secondAxisPoint = new(second.center.x, secondAxisY,
            second.center.z);
        Vector3 axisOffset = secondAxisPoint - firstAxisPoint;
        float axisDistance = axisOffset.magnitude;
        Vector3 direction = axisDistance > .0001f
            ? axisOffset / axisDistance
            : Vector3.ProjectOnPlane(second.center - first.center,
                Vector3.up).normalized;
        if (direction.sqrMagnitude <= .0001f)
            direction = transform.forward;

        float surfaceDistance = Mathf.Max(0f,
            axisDistance - firstRadius - secondRadius);
        return new CapsuleSeparation(surfaceDistance, direction);
    }

    private bool BothPullEntitiesAreStationary()
    {
        Vector3 playerPosition = transform.position;
        Vector3 enemyPosition = pulledEnemy.transform.position;
        bool playerMoved = (playerPosition - previousPlayerPullPosition)
            .sqrMagnitude >= PullMovementEpsilonSqr;
        bool enemyMoved = (enemyPosition - previousEnemyPullPosition)
            .sqrMagnitude >= PullMovementEpsilonSqr;

        previousPlayerPullPosition = playerPosition;
        previousEnemyPullPosition = enemyPosition;

        if (!ExpectedToMove() || playerMoved || enemyMoved)
            consecutiveStationaryPullFrames = 0;
        else
            consecutiveStationaryPullFrames++;

        return consecutiveStationaryPullFrames >=
            StationaryPullFramesBeforeAbort;
    }

    // Trechos quase parados da curva nao contam como obstrucao.
    private bool ExpectedToMove() =>
        requestedPullDistance * requestedPullDistance > PullMovementEpsilonSqr * 4f;

    private void EndPull()
    {
        if (!isPulling)
            return;

        EnemyBase enemy = pulledEnemy;
        isPulling = false;
        pullingToPoint = false;
        playerMovesToEnemy = false;
        bothEntitiesMove = false;
        pulledEnemy = null;
        pulledEnemyMovement = null;
        consecutiveStationaryPullFrames = 0;

        if (playerState != null && playerState.IsGrapplePulling())
        {
            if (movement != null)
                movement.EndGrapplePullMotion();
            else
                playerState.ChangeState(PlayerState.State.Normal);
        }

        // A recuperacao do stagger do inimigo comeca depois de liberar o player;
        // ela nunca determina quanto tempo o player permanece em GrapplePulling.
        if (enemy != null)
            enemy.EndGrappleStagger(postPullStaggerDuration);
    }
}
