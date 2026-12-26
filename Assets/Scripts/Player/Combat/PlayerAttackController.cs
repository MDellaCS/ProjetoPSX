using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttackMovement), typeof(PlayerHitboxController), typeof(PlayerAttackResolver))]
[RequireComponent(typeof(PlayerAttackAudioController))]
public sealed class PlayerAttackController : MonoBehaviour
{
    private PlayerState playerState;
    private PlayerHeat heat;
    private PlayerAttackMovement attackMovement;
    private PlayerHitboxController hitboxes;
    private PlayerAttackResolver resolver;
    private PlayerAttackAudioController attackAudio;
    private PlayerMovesetController movesetController;
    private PlayerMovement movement;
    private readonly Dictionary<PlayerAttackDefinition, float> attackReadyAt = new();
    private float phaseTimer;
    private bool finishAfterActive;
    private bool isExternalAttack;
    private bool isSlideAttack;
    private bool groundedFollowupPending;

    public PlayerAttackRuntime CurrentAttack { get; private set; }
    public PlayerAttackPhase CurrentPhase { get; private set; }
    public bool IsAttacking => CurrentAttack != null;
    public bool IsExternalAttack => IsAttacking && isExternalAttack;
    public string CurrentAttackId => CurrentAttack?.Definition.attackId ?? string.Empty;
    public bool IsCurrentAttackHeavy => IsAttacking && CurrentAttack.Kind == PlayerAttackKind.Heavy;
    public float CurrentPhaseProgress
    {
        get
        {
            float duration = GetPhaseDuration(CurrentPhase);
            return duration <= 0f ? 1f : Mathf.Clamp01(1f - phaseTimer / duration);
        }
    }
    public float CurrentAttackProgress
    {
        get
        {
            if (CurrentAttack == null)
                return 0f;
            float windup = Mathf.Max(0f, CurrentAttack.WindupDuration);
            float active = Mathf.Max(0f, CurrentAttack.ActiveDuration);
            float recovery = Mathf.Max(0f, CurrentAttack.RecoveryDuration);
            float total = windup + active + recovery;
            if (total <= 0f)
                return 1f;

            float elapsed = CurrentPhase switch
            {
                PlayerAttackPhase.Windup => windup * CurrentPhaseProgress,
                PlayerAttackPhase.Active => windup + active * CurrentPhaseProgress,
                PlayerAttackPhase.Recovery => windup + active + recovery * CurrentPhaseProgress,
                _ => 0f
            };
            return Mathf.Clamp01(elapsed / total);
        }
    }

    public event Action<PlayerAttackRuntime> AttackStarted;
    public event Action<PlayerAttackRuntime> AttackActiveStarted;
    public event Action<PlayerAttackRuntime> AttackActiveEnded;
    public event Action<PlayerAttackRuntime> AttackFinished;

    private void Awake()
    {
        playerState = GetComponent<PlayerState>(); heat = GetComponent<PlayerHeat>();
        attackMovement = GetComponent<PlayerAttackMovement>(); hitboxes = GetComponent<PlayerHitboxController>();
        resolver = GetComponent<PlayerAttackResolver>();
        movesetController = GetComponent<PlayerMovesetController>();
        movement = GetComponent<PlayerMovement>();
        attackAudio = GetComponent<PlayerAttackAudioController>();
        if (attackAudio == null)
            attackAudio = gameObject.AddComponent<PlayerAttackAudioController>();
        attackAudio.Initialize(this);
    }

    private void Update()
    {
        if (playerState != null && playerState.IsDead())
        {
            CancelAttack();
            return;
        }
        if (!IsAttacking || GamePauseController.IsPaused ||
            CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this)) return;
        if (isSlideAttack)
        {
            PlayerSlideAttack slide = GetComponent<PlayerSlideAttack>();
            if (playerState == null || !playerState.IsSliding())
            {
                FinishAttack();
                return;
            }
            attackMovement.TickLockOnRotation(CurrentPhase, Time.deltaTime);
            attackMovement.Tick(CurrentPhase, Time.deltaTime, false);
            if (CurrentPhase == PlayerAttackPhase.Windup)
            {
                phaseTimer -= Time.deltaTime;
                if (phaseTimer <= 0f) ChangePhase(PlayerAttackPhase.Active);
            }
            else if (CurrentPhase == PlayerAttackPhase.Active && slide != null && slide.IsActive)
            {
                PlayerAttackRuntime activeSlide = CurrentAttack;
                hitboxes.Tick(CurrentPhaseProgress);
                if (CurrentAttack != activeSlide) return;
                phaseTimer = Mathf.Max(0f, phaseTimer - Time.deltaTime);
            }
            return;
        }
        PlayerAttackRuntime tickedAttack = CurrentAttack;
        attackMovement.Tick(CurrentPhase, Time.deltaTime);
        if (CurrentPhase == PlayerAttackPhase.Active)
        {
            hitboxes.Tick(CurrentPhaseProgress);
            // Um acerto (grapple, alvo interativo) pode encerrar o ataque, ou
            // iniciar outro via AttackFinished, durante o Tick. Nao avance as
            // fases de um ataque que ja nao e o deste frame.
            if (CurrentAttack != tickedAttack)
                return;
        }
        if (CurrentPhase == PlayerAttackPhase.Active && groundedFollowupPending &&
            movement != null && movement.IsGrounded)
        {
            groundedFollowupPending = false;
            StartGroundedFollowupAttack(
                CurrentAttack.Definition.groundedFollowupAttack);
            return;
        }
        phaseTimer -= Time.deltaTime;
        if (phaseTimer > 0f) return;
        if (CurrentPhase == PlayerAttackPhase.Active &&
            ShouldHoldActiveUntilGrounded())
        {
            return;
        }
        if (CurrentPhase == PlayerAttackPhase.Windup) ChangePhase(PlayerAttackPhase.Active);
        else if (CurrentPhase == PlayerAttackPhase.Active)
        {
            if (finishAfterActive)
            {
                AttackActiveEnded?.Invoke(CurrentAttack);
                FinishAttack();
            }
            else ChangePhase(PlayerAttackPhase.Recovery);
        }
        else FinishAttack();
    }

    public bool TryStartAttack(PlayerAttackDefinition definition,
        bool useBaseDamageHeatCost = false)
    {
        return TryStartAttackInternal(definition, false, true, false,
            useBaseDamageHeatCost: useBaseDamageHeatCost);
    }

    public bool PromoteCurrentAttackToHeavy(float heatCostMultiplier)
    {
        if (!IsAttacking || CurrentPhase != PlayerAttackPhase.Windup ||
            CurrentAttack.Kind != PlayerAttackKind.Light)
            return false;

        PlayerMovesetDefinition moveset = movesetController != null
            ? movesetController.Moveset : null;
        float rotationSpeed = moveset != null
            ? moveset.GetWindupActiveRotationSpeed(PlayerAttackKind.Heavy)
            : CurrentAttack.WindupActiveRotationSpeed;
        float windupProgress = CurrentPhaseProgress;
        if (!CurrentAttack.PromoteToHeavy(heat, rotationSpeed,
            heatCostMultiplier))
            return false;

        phaseTimer = CurrentAttack.WindupDuration * (1f - windupProgress);
        return true;
    }

    /// <summary>Inicia a definicao especial de grapple sem limitar o contexto ao chao/ar.</summary>
    public bool TryStartGrappleAttack(PlayerAttackDefinition definition)
    {
        return TryStartAttackInternal(definition, true, true, true);
    }

    /// <summary>Inicia um ataque especial pela timeline normal sem consumir Heat.</summary>
    public bool TryStartSpecialAttack(PlayerAttackDefinition definition)
    {
        return TryStartAttackInternal(definition, false, false, true);
    }

    private bool TryStartAttackInternal(PlayerAttackDefinition definition,
        bool isGrappleAttack, bool consumeHeat, bool ignoreGroundContext,
        bool ignoreCooldown = false, bool useBaseDamageHeatCost = false)
    {
        if (definition == null || IsAttacking || playerState == null ||
            CutsceneController.IsPlayerControlLocked || !playerState.IsNormal() ||
            (!ignoreCooldown && !CanStartAttack(definition))) return false;
        // Agua funda: sem ataques (configuravel no WaterProfile).
        if (movement != null && !movement.AllowsAttacksInWater) return false;
        if (!isGrappleAttack && !ignoreGroundContext &&
            definition.context == PlayerAttackContext.Ground &&
            movement != null && !movement.IsGrounded) return false;
        PlayerMovesetDefinition moveset = movesetController != null
            ? movesetController.Moveset : null;
        float rotationSpeed = moveset != null
            ? moveset.GetWindupActiveRotationSpeed(useBaseDamageHeatCost
                ? PlayerAttackKind.Heavy : definition.kind)
            : 0f;
        float extendedArmRadius = moveset != null
            ? moveset.extendedArmHitboxRadius
            : .25f;
        float extendedArmHeightOffset = moveset != null
            ? moveset.extendedArmHitboxHeightOffset
            : 0f;
        CurrentAttack = new PlayerAttackRuntime(definition,
            consumeHeat ? heat : null,
            rotationSpeed, extendedArmRadius, extendedArmHeightOffset,
            isGrappleAttack,
            moveset != null ? moveset.ExtendedArmHitboxDamagePercent : 100f,
            useBaseDamageHeatCost,
            moveset != null ? moveset.heavyInputHeatCostMultiplier : 1f);
        RecordAttackStart(definition);
        groundedFollowupPending = definition.holdActiveUntilGrounded &&
            definition.groundedFollowupAttack != null &&
            definition.groundedFollowupAttack != definition &&
            movement != null && !movement.IsGrounded;
        CurrentPhase = PlayerAttackPhase.Windup; phaseTimer = CurrentAttack.WindupDuration;
        finishAfterActive = false; isExternalAttack = false;
        playerState.ChangeState(PlayerState.State.Attacking);
        float distanceMultiplier = moveset != null
            ? moveset.attackMovementDistanceMultiplier : 1f;
        attackMovement.Begin(CurrentAttack, true, distanceMultiplier);
        hitboxes.Begin(CurrentAttack); resolver.BeginAttack();
        AttackStarted?.Invoke(CurrentAttack);
        if (phaseTimer <= 0f) ChangePhase(PlayerAttackPhase.Active);
        return true;
    }

    /// <summary>Encerra a fase de ataque apos o primeiro acerto que inicia um puxao.</summary>
    public void CompleteGrappleAttack(PlayerAttackRuntime runtime)
    {
        if (runtime == null || runtime != CurrentAttack ||
            !runtime.IsGrappleAttack)
        {
            return;
        }

        FinishAttack();
    }

    /// <summary>
    /// Executa uma definicao de ataque por um evento de gameplay, sem input,
    /// sem checar contexto/chao e sem trocar o estado atual do player.
    /// Burn, hazards e futuras habilidades usam a mesma timeline, Hitboxes e
    /// resolver dos ataques normais sem interromper seus estados proprios.
    /// </summary>
    public bool TryStartExternalAttack(PlayerAttackDefinition definition)
    {
        if (definition == null || IsAttacking ||
            CutsceneController.IsPlayerControlLocked ||
            !CanStartAttack(definition))
        {
            return false;
        }

        PlayerMovesetDefinition moveset = movesetController != null
            ? movesetController.Moveset : null;
        float rotationSpeed = moveset != null
            ? moveset.GetWindupActiveRotationSpeed(definition.kind)
            : 0f;
        float extendedArmRadius = moveset != null
            ? moveset.extendedArmHitboxRadius : .25f;
        float extendedArmHeightOffset = moveset != null
            ? moveset.extendedArmHitboxHeightOffset : 0f;
        // Somente a explosao de Burn recebe escala Heavy; sua carga especial
        // e capturada sem consumo. Outros eventos externos nao usam Heat.
        PlayerHeat attackHeat = definition.attackId == "BurnExplosion"
            ? heat : null;
        CurrentAttack = new PlayerAttackRuntime(definition, attackHeat,
            rotationSpeed, extendedArmRadius, extendedArmHeightOffset,
            false,
            moveset != null ? moveset.ExtendedArmHitboxDamagePercent : 100f);
        RecordAttackStart(definition);
        CurrentPhase = PlayerAttackPhase.Windup;
        phaseTimer = CurrentAttack.WindupDuration;
        finishAfterActive = false;
        isExternalAttack = true;
        attackMovement.Begin(CurrentAttack, false);
        hitboxes.Begin(CurrentAttack);
        resolver.BeginAttack();
        AttackStarted?.Invoke(CurrentAttack);
        if (phaseTimer <= 0f)
            ChangePhase(PlayerAttackPhase.Active);
        return true;
    }

    public bool TryStartSlideAttack(PlayerAttackDefinition definition)
    {
        if (definition == null || definition.activeDuration <= 0f ||
            playerState == null || !playerState.IsSliding() ||
            !TryStartExternalAttack(definition)) return false;
        isSlideAttack = true;
        return true;
    }

    public bool IsSlideAttack => isSlideAttack && IsAttacking;

    /// <summary>Indica se a definicao terminou seu cooldown individual.</summary>
    public bool CanStartAttack(PlayerAttackDefinition definition)
    {
        if (definition == null)
            return false;
        if (definition.cooldownDuration <= 0f)
            return true;
        return !attackReadyAt.TryGetValue(definition, out float readyAt) ||
            Time.time >= readyAt;
    }

    private void RecordAttackStart(PlayerAttackDefinition definition)
    {
        if (definition.cooldownDuration <= 0f)
        {
            attackReadyAt.Remove(definition);
            return;
        }

        // O cronometro comeca no inicio do ataque, junto ao primeiro frame do Windup.
        attackReadyAt[definition] = Time.time + definition.cooldownDuration;
    }

    public bool RequestCancel(PlayerAttackCancelAction action)
    {
        if (!IsAttacking) return true;
        if (!CanRequestCancel(action)) return false;

        PlayerMovesetDefinition moveset = movesetController != null
            ? movesetController.Moveset : null;
        System.Collections.Generic.List<PlayerAttackCancelRule> rules =
            moveset != null ? moveset.GetCancelRules(CurrentAttack.Kind) : null;
        PlayerAttackCancelRule rule = rules?.Find(candidate =>
            candidate != null && candidate.action == action);
        if (rule == null) return false;
        CurrentAttack.CancelRequested = true;
        if (CurrentPhase == PlayerAttackPhase.Active && rule.finishActiveBeforeCancelling)
        {
            finishAfterActive = true;
            return true;
        }
        FinishAttack(); return true;
    }

    /// <summary>Informa se a acao pode cancelar o ataque atual na fase presente.</summary>
    public bool CanRequestCancel(PlayerAttackCancelAction action)
    {
        if (!IsAttacking)
            return false;

        PlayerMovesetDefinition moveset = movesetController != null
            ? movesetController.Moveset : null;
        System.Collections.Generic.List<PlayerAttackCancelRule> rules =
            moveset != null
                ? moveset.GetCancelRules(CurrentAttack.Kind)
                : null;
        PlayerAttackCancelRule rule = rules?.Find(candidate =>
            candidate != null && candidate.action == action);
        return rule != null &&
            (rule.allowedPhases & ToFlag(CurrentPhase)) != 0;
    }

    public void CancelAttack()
    {
        if (IsAttacking) FinishAttack(false);
    }

    private void ChangePhase(PlayerAttackPhase phase)
    {
        if (CurrentPhase == PlayerAttackPhase.Active && phase == PlayerAttackPhase.Recovery)
            AttackActiveEnded?.Invoke(CurrentAttack);
        CurrentPhase = phase; phaseTimer = GetPhaseDuration(phase);
        if (phase == PlayerAttackPhase.Active)
        {
            if (CurrentAttack.Definition.context == PlayerAttackContext.Air &&
                CurrentAttack.Definition.effects != null &&
                CurrentAttack.Definition.effects.juggle)
            {
                resolver.ApplyJuggleToPlayer();
            }
            AttackActiveStarted?.Invoke(CurrentAttack);
        }
        if (phase == PlayerAttackPhase.Recovery) hitboxes.End();
        if (phaseTimer <= 0f && !(phase == PlayerAttackPhase.Active &&
            ShouldHoldActiveUntilGrounded()))
        {
            if (phase == PlayerAttackPhase.Active) ChangePhase(PlayerAttackPhase.Recovery);
            else if (phase == PlayerAttackPhase.Recovery) FinishAttack();
        }
    }

    private bool ShouldHoldActiveUntilGrounded() => CurrentAttack != null &&
        CurrentAttack.Definition.holdActiveUntilGrounded &&
        movement != null && !movement.IsGrounded;

    private void StartGroundedFollowupAttack(PlayerAttackDefinition followup)
    {
        PlayerAttackRuntime finished = CurrentAttack;
        if (finished == null || followup == null)
            return;

        AttackActiveEnded?.Invoke(finished);
        movesetController?.ClearPendingForGroundedFollowup();
        FinishAttack();
        TryStartAttackInternal(followup, false, true, true, true);
    }

    private float GetPhaseDuration(PlayerAttackPhase phase) => CurrentAttack == null ? 0f : phase switch
    {
        PlayerAttackPhase.Windup => CurrentAttack.WindupDuration,
        PlayerAttackPhase.Active => CurrentAttack.ActiveDuration,
        PlayerAttackPhase.Recovery => CurrentAttack.RecoveryDuration,
        _ => 0f
    };

    private void FinishAttack(bool notify = true)
    {
        PlayerAttackRuntime finished = CurrentAttack;
        bool finishedExternalAttack = isExternalAttack;
        if (!notify)
            attackAudio?.CancelAttackSounds(finished);
        CurrentAttack = null; CurrentPhase = PlayerAttackPhase.None; phaseTimer = 0f; finishAfterActive = false; isExternalAttack = false; isSlideAttack = false;
        groundedFollowupPending = false;
        hitboxes.End(); attackMovement.End();
        if (!finishedExternalAttack && playerState != null && playerState.IsAttacking()) playerState.ChangeState(PlayerState.State.Normal);
        if (notify && finished != null) AttackFinished?.Invoke(finished);
    }

    private static PlayerAttackCancelPhases ToFlag(PlayerAttackPhase phase) => phase switch
    {
        PlayerAttackPhase.Windup => PlayerAttackCancelPhases.Windup,
        PlayerAttackPhase.Active => PlayerAttackCancelPhases.Active,
        PlayerAttackPhase.Recovery => PlayerAttackCancelPhases.Recovery,
        _ => PlayerAttackCancelPhases.None
    };
}
