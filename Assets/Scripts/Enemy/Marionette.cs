using UnityEngine;

/// <summary>Apresentacao de aviso do mergulho da Marionette.</summary>
public sealed class Marionette : EnemyBase, IFlyingEnemyCollision
{
    private const string TeleportDiveTag = "TeleportDive";
    private enum TeleportDivePhase { None, Rising, HiddenWindup, Descending, GroundedRecovery }

    [Header("Mergulho")]
    [Tooltip("Camadas consideradas como chao ao marcar o ponto de impacto.")]
    [SerializeField] private LayerMask flightGroundLayers = ~0;
    [Tooltip("Distancia maxima da busca pelo chao para o mergulho.")]
    [Min(.01f)] [SerializeField] private float groundProbeDistance = 20f;
    [Tooltip("Altura adicional da origem da busca pelo chao.")]
    [Min(0f)] [SerializeField] private float groundProbeStartOffset = 2f;
    [Tooltip("Intervalo minimo entre mergulhos.")]
    [Min(0f)] [SerializeField] private float teleportDiveCooldown = 3f;
    [Tooltip("Chance de iniciar o mergulho em cada decisao.")]
    [Range(0f, 100f)] [SerializeField] private float teleportDiveDecisionChance = 80f;
    [Tooltip("Duracao da subida invisivel antes de marcar o alvo.")]
    [Min(0f)] [SerializeField] private float teleportDiveRiseDuration = .45f;
    [Tooltip("Velocidade da subida invisivel antes de marcar o alvo.")]
    [Min(0f)] [SerializeField] private float teleportDiveRiseSpeed = 9f;
    [Tooltip("Altura acima do ponto marcado de onde a Marionette mergulha.")]
    [Min(.1f)] [SerializeField] private float teleportDiveHeight = 9f;
    [Tooltip("Intervalo de duracao do aviso antes da queda.")]
    [SerializeField] private EnemyFloatRange teleportDiveWindup = new() { min = 1.2f, max = 1.2f };
    [Tooltip("Velocidade da queda durante o mergulho.")]
    [Min(.1f)] [SerializeField] private float teleportDiveDescentSpeed = 14f;
    [Tooltip("Tempo maximo de queda antes de posicionar a Marionette no chao.")]
    [Min(.1f)] [SerializeField] private float teleportDiveMaximumDescentDuration = 5f;

    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private TeleportDivePhase teleportDivePhase;
    private float teleportDivePhaseTimer;
    private float teleportDiveCooldownTimer;
    private float teleportDiveDescentTimer;
    private float preparedTeleportDiveWindup;
    private Vector3 teleportDiveLandingPoint;
    private Renderer[] teleportDiveRenderers;
    private bool[] teleportDiveRendererStates;
    private Collider[] teleportDiveColliders;
    private bool[] teleportDiveColliderStates;
    private readonly System.Collections.Generic.List<IgnoredEnemyCollision> teleportDiveIgnoredCollisions = new();
    private bool isIgnoringOtherEnemyCollisions;
    private struct IgnoredEnemyCollision { public Collider first; public Collider second; public bool wasIgnored; }
    public bool IgnoresPlayerCollision => teleportDivePhase == TeleportDivePhase.Rising ||
        teleportDivePhase == TeleportDivePhase.HiddenWindup || teleportDivePhase == TeleportDivePhase.Descending;
    internal override bool FloatsInWater => false;
    internal override bool AllowsStagger => false;
    internal override bool AllowsPoiseReaction => CurrentState != State.Recovery;

    [Header("Aviso do mergulho")]
    [Tooltip("Som tocado quando a Marionette desaparece; deixe vazio ate escolher um som.")]
    [SerializeField] private AudioClip diveWarningSound;
    [Tooltip("Volume do aviso sonoro do mergulho.")]
    [Range(0f, 1f)] [SerializeField] private float diveWarningVolume = 1f;
    [Tooltip("Raio do circulo que marca o local do mergulho, em metros.")]
    [Min(.05f)] [SerializeField] private float warningRadius = 1.3f;
    [Tooltip("Espessura do circulo de aviso no chao, em metros.")]
    [Min(.01f)] [SerializeField] private float warningWidth = .12f;
    [Tooltip("Cor do circulo de aviso visivel ao jogador.")]
    [SerializeField] private Color warningColor = new(1f, .15f, .05f, 1f);

    [Header("Posicao fora de campo")]
    [Tooltip("Altura acima do jogador em que a Marionette aguarda entre mergulhos.")]
    [Min(0f)] [SerializeField] private float offscreenHeight = 30f;
    [Tooltip("Distancia horizontal do jogador enquanto aguarda fora de campo.")]
    [Min(0f)] [SerializeField] private float offscreenDistanceFromPlayer = 10f;
    [Tooltip("Intervalo entre tentativas de iniciar um mergulho enquanto aguarda.")]
    [Min(0f)] [SerializeField] private float offscreenDecisionInterval = 1.5f;
    [Tooltip("Tempo que a Marionette leva para subir apos a recuperacao do mergulho.")]
    [Min(0f)] [SerializeField] private float returnRiseDuration = 1f;
    [Tooltip("Velocidade de subida apos a recuperacao do mergulho, em metros por segundo.")]
    [Min(0f)] [SerializeField] private float returnRiseSpeed = 9f;

    [Tooltip("Multiplica a velocidade de retorno ao ceu conforme o tempo da subida: 0 e o inicio e 1 e o fim.")]
    [SerializeField] private AnimationCurve returnRiseCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

    [Header("Subida durante o recovery")]
    [Tooltip("Altura acima do ponto de aterrissagem que a Marionette deve atingir antes de terminar o recovery.")]
    [Min(0f)] [SerializeField] private float recoveryRiseHeight = 2f;
    [Tooltip("Altura relativa ao longo do recovery: o eixo horizontal representa o tempo e o vertical a fracao da altura alvo.")]
    [SerializeField] private AnimationCurve recoveryRiseCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Tempo de progresso do recovery removido pelo primeiro golpe que causar dano.")]
    [Min(0f)] [SerializeField] private float recoveryTimePerHit = 0.35f;
    [Tooltip("Reducao proporcional do efeito de cada golpe seguinte no mesmo recovery. A resistencia desaparece quando a Marionette retorna ao ceu.")]
    [Range(0f, 1f)] [SerializeField] private float recoveryResistancePerHit = 0.15f;

    private float recoveryTargetY;
    private float recoveryStartY;
    private float recoveryResistanceMultiplier = 1f;

    private Renderer[] offscreenRenderers;
    private bool[] rendererStates;
    private Collider[] offscreenColliders;
    private bool[] colliderStates;
    private bool offscreen;
    private bool returning;
    private float returnTimer;
    private float decisionTimer;

    protected override void OnEnable()
    {
        base.OnEnable();
        offscreen = false;
        returning = false;
        decisionTimer = 0f;
        EnterOffscreen();
    }

    private void EnterOffscreen()
    {
        if (!offscreen)
        {
            offscreenRenderers = GetComponentsInChildren<Renderer>(true);
            rendererStates = new bool[offscreenRenderers.Length];
            for (int i = 0; i < offscreenRenderers.Length; i++)
                rendererStates[i] = offscreenRenderers[i].enabled;
            offscreenColliders = GetComponentsInChildren<Collider>(true);
            colliderStates = new bool[offscreenColliders.Length];
            for (int i = 0; i < offscreenColliders.Length; i++)
                colliderStates[i] = offscreenColliders[i].enabled;
        }
        offscreen = true;
        recoveryResistanceMultiplier = 1f;
        for (int i = 0; i < offscreenRenderers.Length; i++)
            if (offscreenRenderers[i] != null) offscreenRenderers[i].enabled = false;
        for (int i = 0; i < offscreenColliders.Length; i++)
            if (offscreenColliders[i] != null) offscreenColliders[i].enabled = false;
        SetTemporarilyUntargetable(true);
        Movement?.SetVerticalVelocity(0f);
        Movement?.SetTemporaryGroundEntitySeparationIgnored(true);
        UpdateOffscreenPosition();
    }

    private void RestoreRenderers()
    {
        if (offscreenRenderers == null) return;
        for (int i = 0; i < offscreenRenderers.Length; i++)
            if (offscreenRenderers[i] != null) offscreenRenderers[i].enabled = rendererStates[i];
    }

    private void RestoreColliders()
    {
        if (offscreenColliders == null) return;
        for (int i = 0; i < offscreenColliders.Length; i++)
            if (offscreenColliders[i] != null) offscreenColliders[i].enabled = colliderStates[i];
    }

    private void UpdateOffscreenPosition()
    {
        if (Brain == null || Brain.Target == null) return;
        Vector3 direction = Vector3.ProjectOnPlane(Brain.Target.forward, Vector3.up).normalized;
        if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
        transform.position = Brain.Target.position - direction * offscreenDistanceFromPlayer +
            Vector3.up * offscreenHeight;
    }

    protected override bool CanUseAttack(EnemyAttackDefinition attack) =>
        attack != null && attack.HasTag("TeleportDive") && offscreen && !returning &&
        (CurrentState == State.SpecialAttackQueue || teleportDiveCooldownTimer <= 0f) &&
        base.CanUseAttack(attack);

    protected override bool TickSpecificCombat()
    {
        if (returning)
        {
            Movement.Move(Vector3.zero);
            returnTimer += Time.deltaTime;
            if (returnTimer >= returnRiseDuration)
            {
                returning = false;
                EnterOffscreen();
            }
            return true;
        }
        if (!offscreen) return base.TickSpecificCombat();
        UpdateOffscreenPosition();
        decisionTimer -= Time.deltaTime;
        if (decisionTimer <= 0f)
        {
            decisionTimer = offscreenDecisionInterval;
            TryChooseSpecialCombatAction();
        }
        return true;
    }

    protected override void UpdateVerticalMovement(EnemyMovement movement)
    {
        if (teleportDivePhase == TeleportDivePhase.Rising)
            movement.SetVerticalVelocity(teleportDiveRiseSpeed);
        else if (teleportDivePhase == TeleportDivePhase.HiddenWindup)
            movement.SetVerticalVelocity(0f);
        else if (teleportDivePhase == TeleportDivePhase.Descending)
            movement.SetVerticalVelocity(-teleportDiveDescentSpeed);
        else if (CurrentState == State.Recovery && CurrentAttack != null &&
            CurrentAttack.HasTag("TeleportDive") && !IsLaunched && !movement.IsLaunchedForwards)
        {
            float duration = Mathf.Max(0f, AttackController.CurrentAttack.RecoveryDuration);
            float progress = duration > 0f
                ? Mathf.Clamp01((AttackController.RecoveryElapsed + Time.deltaTime) / duration) : 1f;
            float height = recoveryRiseCurve != null && recoveryRiseCurve.length > 0
                ? Mathf.Clamp01(recoveryRiseCurve.Evaluate(progress)) : progress;
            float targetY = recoveryStartY + recoveryRiseHeight * height;
            // O controlador de ataque e EnemyBase movem ambos durante o recovery.
            movement.SetVerticalVelocity((targetY - transform.position.y) /
                Mathf.Max(Time.deltaTime * 2f, .0001f));
        }
        else if (returning && CurrentState == State.Combat && !IsLaunched)
        {
            float progress = returnRiseDuration > 0f
                ? Mathf.Clamp01(returnTimer / returnRiseDuration) : 1f;
            float multiplier = returnRiseCurve != null && returnRiseCurve.length > 0
                ? Mathf.Max(0f, returnRiseCurve.Evaluate(progress)) : 1f;
            movement.SetVerticalVelocity(returnRiseSpeed * multiplier);
        }
        else if (offscreen && !IsInAttackSequence)
            movement.SetVerticalVelocity(0f);
        else
            base.UpdateVerticalMovement(movement);
    }

    protected override void OnAttackStarted(EnemyAttackDefinition attack)
    {
        if (offscreen && attack != null && attack.HasTag("TeleportDive"))
            RestoreColliders();
        if (attack != null && attack.HasTag(TeleportDiveTag))
        {
            IgnoreOtherEnemiesDuringTeleportDive();
            teleportDivePhase = TeleportDivePhase.Rising;
            teleportDivePhaseTimer = teleportDiveRiseDuration;
        }
    }

    protected override void OnAttackActiveStarted(EnemyAttackDefinition attack)
    {
        if (attack == null || !attack.HasTag(TeleportDiveTag)) return;
        RestoreTeleportDivePresentation();
        teleportDivePhase = TeleportDivePhase.Descending;
        teleportDiveDescentTimer = teleportDiveMaximumDescentDuration;
        Movement?.SetVerticalVelocity(-teleportDiveDescentSpeed);
        offscreen = false;
    }

    protected override void OnAttackRecoveryStarted(EnemyAttackDefinition attack)
    {
        if (attack != null && attack.HasTag(TeleportDiveTag))
        {
            RestoreOtherEnemyCollisionsAfterTeleportDive();
            teleportDivePhase = TeleportDivePhase.GroundedRecovery;
            Movement?.SetVerticalVelocity(-2f);
            recoveryStartY = transform.position.y;
            float finalHeight = recoveryRiseCurve != null && recoveryRiseCurve.length > 0
                ? Mathf.Clamp01(recoveryRiseCurve.Evaluate(1f)) : 1f;
            recoveryTargetY = recoveryStartY + recoveryRiseHeight * finalHeight;
        }
    }

    protected override bool ShouldHoldAttackRecovery(EnemyAttackRuntime attack) =>
        attack?.Definition != null && attack.Definition.HasTag("TeleportDive") &&
        transform.position.y < recoveryTargetY - .01f &&
        (Movement.EntityCharacterController.collisionFlags & CollisionFlags.Above) == 0;

    protected override void OnDamageReceived(int damageDealt)
    {
        if (CurrentState != State.Recovery || CurrentAttack == null ||
            !CurrentAttack.HasTag("TeleportDive")) return;
        AttackController.RewindRecoveryTime(recoveryTimePerHit * recoveryResistanceMultiplier);
        recoveryResistanceMultiplier *= 1f - Mathf.Clamp01(recoveryResistancePerHit);
    }

    protected override void OnAttackEnded(EnemyAttackDefinition attack)
    {
        if (attack == null || !attack.HasTag(TeleportDiveTag)) return;
        RestoreOtherEnemyCollisionsAfterTeleportDive();
        RestoreTeleportDivePresentation();
        if (offscreen)
            EnterOffscreen();
        else
        {
            returning = true;
            returnTimer = 0f;
        }
    }

    protected override void TickEnemySpecificSystems()
    {
        if (teleportDivePhase != TeleportDivePhase.None &&
            (CurrentAttack == null || !CurrentAttack.HasTag(TeleportDiveTag)))
        {
            RestoreTeleportDivePresentation();
            RestoreOtherEnemyCollisionsAfterTeleportDive();
            return;
        }

        if (teleportDiveCooldownTimer > 0f && !GamePauseController.IsPaused &&
            !CombatImpactSystem.IsGameplayFrozen(this))
            teleportDiveCooldownTimer = Mathf.Max(0f,
                teleportDiveCooldownTimer - Time.deltaTime);

        if (teleportDivePhase == TeleportDivePhase.Rising)
        {
            teleportDivePhaseTimer -= Time.deltaTime;
            if (teleportDivePhaseTimer <= 0f)
                BeginHiddenTeleportDive();
        }
        else if (teleportDivePhase == TeleportDivePhase.HiddenWindup)
        {
            teleportDivePhaseTimer -= Time.deltaTime;
        }
        else if (teleportDivePhase == TeleportDivePhase.Descending)
        {
            teleportDiveDescentTimer = Mathf.Max(0f,
                teleportDiveDescentTimer - Time.deltaTime);
        }
    }

    protected override bool TryChooseSpecialCombatAction()
    {
        if (teleportDiveCooldownTimer > 0f || Brain == null ||
            Brain.Target == null || AttackController == null ||
            !AttackController.HasAvailableAttackWithTag(TeleportDiveTag) ||
            teleportDiveDecisionChance <= 0f ||
            (teleportDiveDecisionChance < 100f &&
                Random.value * 100f >= teleportDiveDecisionChance))
            return false;

        preparedTeleportDiveWindup = Mathf.Max(0f,
            teleportDiveWindup.RandomValue());
        float totalWindup = teleportDiveRiseDuration +
            preparedTeleportDiveWindup;
        if (!AttackController.TryBeginAttackWithTag(TeleportDiveTag,
            totalWindup))
            return false;

        teleportDiveCooldownTimer = teleportDiveCooldown;
        return true;
    }

    private bool IsAtWaterSurface()
    {
        if (Water != null && Water.Immune)
            return false;
        Vector3 position = transform.position;
        if (!WaterVolume.TryGetSurfaceAt(position.x, position.z,
                position.y + groundProbeStartOffset, out float surfaceY))
            return false;
        CharacterController body = Movement != null
            ? Movement.EntityCharacterController : null;
        float feetY = body != null ? body.bounds.min.y : position.y;
        return feetY <= surfaceY + .05f;
    }

    private bool ApplyWaterSurface(Vector3 position, ref float groundHeight,
        bool foundGround)
    {
        if (Water != null && Water.Immune)
            return foundGround;
        if (WaterVolume.TryGetSurfaceAt(position.x, position.z,
                position.y + groundProbeStartOffset, out float surfaceY) &&
            (!foundGround || surfaceY > groundHeight))
        {
            groundHeight = surfaceY;
            return true;
        }

        return foundGround;
    }

    protected override bool ShouldHoldAttackActive(EnemyAttackRuntime attack)
    {
        if (attack?.Definition == null ||
            !attack.Definition.HasTag(TeleportDiveTag) ||
            teleportDivePhase != TeleportDivePhase.Descending)
            return false;

        if (Movement != null && (Movement.IsGrounded || IsAtWaterSurface()))
            return false;
        if (teleportDiveDescentTimer > 0f)
            return true;

        SnapTeleportDiveToGround();
        return false;
    }

    protected override bool ShouldEndAttackActiveEarly(EnemyAttackRuntime attack)
    {
        return attack?.Definition != null &&
            attack.Definition.HasTag(TeleportDiveTag) &&
            teleportDivePhase == TeleportDivePhase.Descending &&
            Movement != null && (Movement.IsGrounded || IsAtWaterSurface());
    }

    private void IgnoreOtherEnemiesDuringTeleportDive()
    {
        if (isIgnoringOtherEnemyCollisions)
            return;

        isIgnoringOtherEnemyCollisions = true;
        Movement?.SetTemporaryGroundEntitySeparationIgnored(true);
        Collider[] ownColliders = GetComponentsInChildren<Collider>(true);
        foreach (EnemyBase otherEnemy in EnemyBase.ActiveEnemies)
        {
            if (otherEnemy == null || otherEnemy == this ||
                !otherEnemy.gameObject.activeInHierarchy)
                continue;

            Collider[] otherColliders =
                otherEnemy.GetComponentsInChildren<Collider>(true);
            foreach (Collider ownCollider in ownColliders)
            {
                if (ownCollider == null || !ownCollider.gameObject.activeInHierarchy)
                    continue;
                foreach (Collider otherCollider in otherColliders)
                {
                    if (otherCollider == null ||
                        !otherCollider.gameObject.activeInHierarchy ||
                        ownCollider == otherCollider)
                        continue;

                    bool wasIgnored = Physics.GetIgnoreCollision(ownCollider,
                        otherCollider);
                    teleportDiveIgnoredCollisions.Add(new IgnoredEnemyCollision
                    {
                        first = ownCollider,
                        second = otherCollider,
                        wasIgnored = wasIgnored
                    });
                    Physics.IgnoreCollision(ownCollider, otherCollider, true);
                }
            }
        }
    }

    private void RestoreOtherEnemyCollisionsAfterTeleportDive()
    {
        foreach (IgnoredEnemyCollision pair in teleportDiveIgnoredCollisions)
        {
            if (pair.first != null && pair.second != null)
                Physics.IgnoreCollision(pair.first, pair.second,
                    pair.wasIgnored);
        }
        teleportDiveIgnoredCollisions.Clear();
        isIgnoringOtherEnemyCollisions = false;
        Movement?.SetTemporaryGroundEntitySeparationIgnored(false);
    }

    private void SnapTeleportDiveToGround()
    {
        if (!TryGetGroundHeightAt(transform.position, out float groundHeight))
            groundHeight = teleportDiveLandingPoint.y;

        CharacterController characterController = GetComponent<CharacterController>();
        bool controllerWasEnabled = characterController != null &&
            characterController.enabled;
        if (characterController != null)
            characterController.enabled = false;
        Vector3 position = transform.position;
        position.y = groundHeight;
        transform.position = position;
        if (characterController != null)
            characterController.enabled = controllerWasEnabled;
        Movement?.SetVerticalVelocity(-2f);
    }

    private void BeginHiddenTeleportDive()
    {
        if (Brain == null || Brain.Target == null)
        {
            AttackController?.CancelAttack();
            return;
        }

        Vector3 targetPosition = Brain.Target.position;
        teleportDiveLandingPoint = targetPosition;
        if (TryGetGroundHeightAt(targetPosition, out float groundHeight))
            teleportDiveLandingPoint.y = groundHeight;

        if (offscreen) RestoreRenderers();
        CacheTeleportDivePresentation();
        SetTeleportDivePresentation(false);
        OnTeleportDiveWarningStarted(teleportDiveLandingPoint);

        Vector3 spawnPosition = teleportDiveLandingPoint +
            Vector3.up * teleportDiveHeight;
        CharacterController characterController = GetComponent<CharacterController>();
        bool controllerWasEnabled = characterController != null &&
            characterController.enabled;
        if (characterController != null)
            characterController.enabled = false;
        transform.position = spawnPosition;
        if (characterController != null)
            characterController.enabled = controllerWasEnabled;

        teleportDivePhase = TeleportDivePhase.HiddenWindup;
        teleportDivePhaseTimer = preparedTeleportDiveWindup;
        SetTemporarilyUntargetable(true);
        if (Movement != null)
            Movement.SetVerticalVelocity(0f);
    }

    private bool TryGetGroundHeightAt(Vector3 position, out float groundHeight)
    {
        Vector3 origin = position + Vector3.up * groundProbeStartOffset;
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits,
            groundProbeDistance + groundProbeStartOffset, flightGroundLayers,
            QueryTriggerInteraction.Ignore);
        float closestDistance = float.MaxValue;
        groundHeight = position.y;
        bool foundGround = false;
        for (int index = 0; index < hitCount; index++)
        {
            Collider hitCollider = groundHits[index].collider;
            if (hitCollider == null ||
                hitCollider.GetComponentInParent<EnemyBase>() != null ||
                hitCollider.GetComponentInParent<PlayerHealth>() != null)
                continue;
            if (groundHits[index].distance >= closestDistance)
                continue;
            closestDistance = groundHits[index].distance;
            groundHeight = groundHits[index].point.y;
            foundGround = true;
        }
        return ApplyWaterSurface(position, ref groundHeight, foundGround);
    }

    private void CacheTeleportDivePresentation()
    {
        if (teleportDiveRenderers == null)
            teleportDiveRenderers = GetComponentsInChildren<Renderer>(true);
        if (teleportDiveRendererStates == null ||
            teleportDiveRendererStates.Length != teleportDiveRenderers.Length)
            teleportDiveRendererStates = new bool[teleportDiveRenderers.Length];
        for (int i = 0; i < teleportDiveRenderers.Length; i++)
            teleportDiveRendererStates[i] = teleportDiveRenderers[i] != null &&
                teleportDiveRenderers[i].enabled;

        if (teleportDiveColliders == null)
            teleportDiveColliders = GetComponentsInChildren<Collider>(true);
        if (teleportDiveColliderStates == null ||
            teleportDiveColliderStates.Length != teleportDiveColliders.Length)
            teleportDiveColliderStates = new bool[teleportDiveColliders.Length];
        for (int i = 0; i < teleportDiveColliders.Length; i++)
            teleportDiveColliderStates[i] = teleportDiveColliders[i] != null &&
                teleportDiveColliders[i].enabled;
    }

    private void SetTeleportDivePresentation(bool visible)
    {
        if (teleportDiveRenderers != null)
            for (int i = 0; i < teleportDiveRenderers.Length; i++)
                if (teleportDiveRenderers[i] != null)
                    teleportDiveRenderers[i].enabled = visible &&
                        teleportDiveRendererStates[i];
        if (teleportDiveColliders != null)
            for (int i = 0; i < teleportDiveColliders.Length; i++)
                if (teleportDiveColliders[i] != null)
                    teleportDiveColliders[i].enabled = visible &&
                        teleportDiveColliderStates[i];
    }

    private void RestoreTeleportDivePresentation()
    {
        OnTeleportDiveWarningEnded();
        if (teleportDiveRenderers != null)
            for (int i = 0; i < teleportDiveRenderers.Length; i++)
                if (teleportDiveRenderers[i] != null)
                    teleportDiveRenderers[i].enabled = teleportDiveRendererStates[i];
        if (teleportDiveColliders != null)
            for (int i = 0; i < teleportDiveColliders.Length; i++)
                if (teleportDiveColliders[i] != null)
                    teleportDiveColliders[i].enabled = teleportDiveColliderStates[i];
        SetTemporarilyUntargetable(false);
        teleportDivePhase = TeleportDivePhase.None;
    }

    private GameObject warningObject;
    private Material warningMaterial;

    private void OnTeleportDiveWarningStarted(Vector3 landingPoint)
    {
        if (diveWarningSound != null)
            AudioSource.PlayClipAtPoint(diveWarningSound, landingPoint, diveWarningVolume);
        if (warningObject == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;
            warningObject = new GameObject("Marionette Dive Warning");
            warningObject.transform.SetParent(transform, true);
            LineRenderer line = warningObject.AddComponent<LineRenderer>();
            warningMaterial = new Material(shader);
            line.sharedMaterial = warningMaterial;
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 48;
            line.startColor = line.endColor = warningColor;
            line.startWidth = line.endWidth = warningWidth;
        }
        LineRenderer marker = warningObject.GetComponent<LineRenderer>();
        marker.enabled = true;
        for (int i = 0; i < marker.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / marker.positionCount;
            marker.SetPosition(i, landingPoint + new Vector3(Mathf.Cos(angle) * warningRadius,
                .04f, Mathf.Sin(angle) * warningRadius));
        }
        warningObject.SetActive(true);
    }

    private void OnTeleportDiveWarningEnded()
    {
        if (warningObject != null) warningObject.SetActive(false);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        RestoreTeleportDivePresentation();
        RestoreOtherEnemyCollisionsAfterTeleportDive();
        if (offscreen)
        {
            RestoreRenderers();
            RestoreColliders();
        }
        Movement?.SetTemporaryGroundEntitySeparationIgnored(false);
        if (warningObject != null) Destroy(warningObject);
        if (warningMaterial != null) Destroy(warningMaterial);
    }
}
