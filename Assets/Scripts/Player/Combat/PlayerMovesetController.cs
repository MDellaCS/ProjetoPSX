using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttackController))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerMovesetController : MonoBehaviour
{
    private static PlayerMovesetDefinition lastRuntimeMoveset;
    private static PlayerMovesetDefinition lastMechanismMoveset;
    private const string DebugWeaponPreferenceKey = "ProjetoPSX.Debug.LastMechanismWeapon.v1";
    private readonly struct AttackGesture
    {
        public readonly PlayerAttackInput Input;
        public readonly int PressSequence;
        public readonly float PressedAt;
        public readonly bool HeldBranchConsumed;

        public AttackGesture(PlayerAttackInput input, int pressSequence,
            float pressedAt, bool heldBranchConsumed = false)
        {
            Input = input;
            PressSequence = pressSequence;
            PressedAt = pressedAt;
            HeldBranchConsumed = heldBranchConsumed;
        }

        public AttackGesture ConsumeHeldBranch() =>
            new(Input, PressSequence, PressedAt, true);
    }

    [Tooltip("Asset que contem os ataques, entradas e futuras transicoes do moveset.")]
    [SerializeField] private PlayerMovesetDefinition moveset;
    private PlayerInputBuffer inputBuffer;
    private PlayerAttackController attacks;
    private PlayerMovement movement;
    private PlayerState playerState;
    private PlayerHealth playerHealth;
    private PlayerHeat heat;
    private PlayerMovesetCatalog catalog;
    private LocalLightEmitter lightEmitter;
    private string currentNodeId;
    private float activeStartedAt;
    private float comboExpiresAt = float.PositiveInfinity;
    private PlayerMoveNode pendingNode;
    private AttackGesture currentGesture;
    private AttackGesture pendingGesture;
    private bool startingMovesetNode;
    private bool aerialLightComboUsed;
    private bool aerialHeavyComboUsed;
    private bool weaponSwitchAttackInProgress;
    private PlayerAttackDefinition weaponSwitchAttackDefinition;
    private bool weaponSwitchCameraTransitionStarted;
    private float GameplayTime => CombatImpactSystem.GetGameplayTime(this);

    public PlayerMovesetDefinition Moveset => moveset;
    public bool UsesHealth => (moveset != null && moveset.usesHealthInsteadOfHeat) ||
        (playerHealth != null && playerHealth.ResourceMode == PlayerResourceMode.Health);
    public bool UsesHeat => !UsesHealth;
    public string CurrentMovesetName => moveset == null
        ? "NONE"
        : string.IsNullOrWhiteSpace(moveset.displayName)
            ? moveset.name
            : moveset.displayName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeMoveset()
    {
        lastRuntimeMoveset = null;
        lastMechanismMoveset = null;
    }

    private void Awake()
    {
        inputBuffer = PlayerInputBuffer.GetOrAdd(gameObject);
        attacks = GetComponent<PlayerAttackController>();
        movement = GetComponent<PlayerMovement>();
        playerState = GetComponent<PlayerState>();
        playerHealth = GetComponent<PlayerHealth>();
        heat = GetComponent<PlayerHeat>();
        catalog = PlayerMovesetCatalog.Load();
        if (catalog != null && catalog.availableMovesets != null &&
            lastRuntimeMoveset != null &&
            (catalog.availableMovesets.Contains(lastRuntimeMoveset) ||
             lastRuntimeMoveset == catalog.humanMoveset))
            moveset = lastRuntimeMoveset;
        else if (Debug.isDebugBuild && catalog != null &&
            TryGetSavedMechanismMoveset(out PlayerMovesetDefinition savedWeapon))
            moveset = savedWeapon;
        else if (catalog != null && catalog.startingMoveset != null)
            moveset = catalog.startingMoveset;
        if (IsMechanismMoveset(moveset))
            SetLastMechanismMoveset(moveset, Debug.isDebugBuild);
        lastRuntimeMoveset = moveset;
        ApplyMovesetLight();
        attacks.AttackStarted += OnAttackStarted;
        attacks.AttackActiveEnded += OnAttackActiveEnded;
        attacks.AttackFinished += OnAttackFinished;
    }
    private void OnDestroy()
    {
        if (attacks == null) return;
        attacks.AttackStarted -= OnAttackStarted;
        attacks.AttackActiveEnded -= OnAttackActiveEnded;
        attacks.AttackFinished -= OnAttackFinished;
    }
    private void Update()
    {
        if (playerState != null && playerState.IsDead()) return;

        if (GamePauseController.IsPaused ||
            CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this)) return;
        if (moveset == null) return;
        UpdateWeaponSwitchCameraTransition();
        if (currentNodeId != null && pendingNode == null && GameplayTime >= comboExpiresAt)
            ResetSequence();
        TryStartBufferedWeaponSwitch();
        // Ataque externo (explosao de Burn) nao pertence ao moveset: um input
        // de ataque nao pode cancela-lo nem enfileirar continuacoes.
        if (attacks.IsAttacking && playerState != null &&
            !playerState.IsAttacking()) return;
        if (inputBuffer.HasBuffered(PlayerBufferedInput.HeavyAttack)) TryInput(PlayerAttackInput.Heavy);
        else if (inputBuffer.HasBuffered(PlayerBufferedInput.LightAttack)) TryInput(PlayerAttackInput.Light);
        TryHeldContinuation();
    }

    public void DebugCycleMoveset()
    {
        if (!Debug.isDebugBuild) return;
        if (catalog == null)
            catalog = PlayerMovesetCatalog.Load();
        if (catalog == null)
            return;

        PlayerMovesetDefinition next = IsHumanMoveset(moveset)
            ? GetLastMechanismMoveset()
            : catalog.humanMoveset;
        if (next == null || next == moveset)
            return;

        pendingNode = null;
        pendingGesture = default;
        currentNodeId = null;
        currentGesture = default;
        inputBuffer?.ClearBufferedInputs(ignoreNextFrame: true);
        attacks?.CancelAttack();
        SetMoveset(next);
        if (IsMechanismMoveset(moveset))
            SetLastMechanismMoveset(moveset, true);
        ApplyMovesetLight();
        lastRuntimeMoveset = moveset;
        if (TryGetComponent(out PlayerHealth health))
            health.ResetHealthForResourceMode();
        if (TryGetComponent(out PlayerHeat heat))
            heat.ResetHeatForResourceMode();
    }

    public string GetLastMechanismWeaponId() => GetLastMechanismMoveset()?.displayName;

    public void RestoreMechanismWeapon(string weaponId)
    {
        if (catalog == null)
            catalog = PlayerMovesetCatalog.Load();
        PlayerMovesetDefinition weapon = FindMechanismMoveset(weaponId);
        if (weapon == null)
            return;
        SetLastMechanismMoveset(weapon, Debug.isDebugBuild);
        SetMoveset(weapon);
        lastRuntimeMoveset = moveset;
        ApplyMovesetLight();
        if (TryGetComponent(out PlayerHealth health))
            health.ResetHealthForResourceMode();
        if (TryGetComponent(out PlayerHeat heat))
            heat.ResetHeatForResourceMode();
    }

    private PlayerMovesetDefinition GetLastMechanismMoveset()
    {
        if (catalog?.availableMovesets == null)
            return null;
        if (IsMechanismMoveset(lastMechanismMoveset) &&
            catalog.availableMovesets.Contains(lastMechanismMoveset))
            return lastMechanismMoveset;
        if (TryGetSavedMechanismMoveset(out PlayerMovesetDefinition savedWeapon))
            return savedWeapon;
        if (IsMechanismMoveset(catalog.startingMoveset))
            return catalog.startingMoveset;
        return catalog.availableMovesets.Find(IsMechanismMoveset);
    }

    private bool TryGetSavedMechanismMoveset(
        out PlayerMovesetDefinition savedWeapon)
    {
        savedWeapon = null;
        return catalog != null && Debug.isDebugBuild &&
            PlayerPrefs.HasKey(DebugWeaponPreferenceKey) &&
            (savedWeapon = FindMechanismMoveset(
                PlayerPrefs.GetString(DebugWeaponPreferenceKey))) != null;
    }

    private PlayerMovesetDefinition FindMechanismMoveset(string weaponId)
    {
        if (catalog?.availableMovesets == null ||
            string.IsNullOrWhiteSpace(weaponId))
            return null;
        return catalog.availableMovesets.Find(candidate =>
            IsMechanismMoveset(candidate) && candidate.displayName == weaponId);
    }

    private void SetLastMechanismMoveset(PlayerMovesetDefinition weapon,
        bool persistDebugPreference)
    {
        if (!IsMechanismMoveset(weapon))
            return;
        lastMechanismMoveset = weapon;
        if (!persistDebugPreference || !Debug.isDebugBuild)
            return;
        PlayerPrefs.SetString(DebugWeaponPreferenceKey, weapon.displayName);
        PlayerPrefs.Save();
    }

    private bool IsHumanMoveset(PlayerMovesetDefinition candidate) =>
        candidate != null && (candidate == catalog?.humanMoveset ||
            candidate.usesHealthInsteadOfHeat);

    private bool IsMechanismMoveset(PlayerMovesetDefinition candidate) =>
        candidate != null && !IsHumanMoveset(candidate);

    private void ApplyMovesetLight()
    {
        if (lightEmitter == null)
            lightEmitter = GetComponent<LocalLightEmitter>();
        LocalLightProfile lightProfile = moveset != null ? moveset.LightProfile : null;
        if (lightEmitter == null && lightProfile != null)
            lightEmitter = gameObject.AddComponent<PlayerLocalLightEmitter>();
        if (lightEmitter != null && lightEmitter.Profile != lightProfile)
            lightEmitter.Profile = lightProfile;
    }

    private void TryInput(PlayerAttackInput input)
    {
        PlayerBufferedInput buffered = input == PlayerAttackInput.Heavy
            ? PlayerBufferedInput.HeavyAttack
            : PlayerBufferedInput.LightAttack;
        if (!inputBuffer.TryGetBufferedAttackGesture(buffered,
            out int pressSequence, out float pressedAt))
        {
            return;
        }

        TryInput(input, new AttackGesture(input, pressSequence, pressedAt),
            false);
    }

    private void TryInput(PlayerAttackInput input, AttackGesture gesture,
        bool heldBranch)
    {
        if (DialogueController.BlocksPlayerAttacks)
        {
            if (!heldBranch)
                inputBuffer?.ClearBufferedAttackInputs();
            return;
        }

        PlayerBufferedInput buffered = input == PlayerAttackInput.Heavy
            ? PlayerBufferedInput.HeavyAttack
            : PlayerBufferedInput.LightAttack;
        if (!heldBranch && !inputBuffer.HasBuffered(buffered))
            return;

        // Enquanto um Node ja esta esperando o fim do ataque atual, deixa o
        // buffer guardar uma acao para o proximo Node. Ela sera resolvida
        // contra o ataque correto assim que este comecar.
        if (pendingNode != null && (heldBranch ||
            input == PlayerAttackInput.Light))
            return;

        bool isGroundDash = movement != null && movement.IsGroundDash;
        PlayerAttackInput routeInput = moveset.HeavyInputUsesLightComboGraph
            ? PlayerAttackInput.Light : input;
        PlayerMoveNode continuation = isGroundDash ? null :
            FindContinuation(routeInput, heldBranch, heldBranch);
        PlayerMoveNode requestedNode = continuation ??
            (heldBranch ? null : FindEntry(routeInput));
        if (input == PlayerAttackInput.Heavy && attacks.IsAttacking &&
            moveset.HeavyInputUsesLightComboGraph &&
            attacks.CurrentPhase == PlayerAttackPhase.Windup &&
            attacks.CurrentAttack.Kind == PlayerAttackKind.Light)
        {
            if (!HasHeatForHeavyInput(attacks.CurrentAttack.Definition))
            {
                SfxAudio.PlayInvalidAction(transform.position);
                PlayerHUDToolkit.ShakeHeatForInsufficientResource();
                if (!heldBranch)
                    inputBuffer.TryConsume(buffered);
                return;
            }
            if (attacks.PromoteCurrentAttackToHeavy(
                moveset.heavyInputHeatCostMultiplier))
            {
                currentGesture = gesture;
                if (!heldBranch)
                    inputBuffer.TryConsume(buffered);
                return;
            }
        }
        if (requestedNode == null)
            return;
        if (attacks.IsAttacking && requestedNode?.attack != null &&
            requestedNode.attack == attacks.CurrentAttack.Definition)
        {
            // Um mesmo asset nao pode criar um cancelamento/loop para si proprio,
            // mesmo que a regra global de cancel permita Light ou Heavy Attack.
            return;
        }

        // Nao interrompe o ataque atual nem consome o input se o proximo
        // ataque ainda estiver no cooldown individual.
        if (requestedNode != null &&
            !attacks.CanStartAttack(requestedNode.attack))
        {
            return;
        }
        bool requestsHeatHeavy = moveset.HeavyInputUsesLightComboGraph &&
            input == PlayerAttackInput.Heavy &&
            requestedNode?.attack != null &&
            !HasHeatForHeavyInput(requestedNode.attack);
        if (requestsHeatHeavy)
        {
            SfxAudio.PlayInvalidAction(transform.position);
            PlayerHUDToolkit.ShakeHeatForInsufficientResource();
            if (!heldBranch)
                inputBuffer.TryConsume(buffered);
            return;
        }
        if (heldBranch && attacks.IsAttacking)
        {
            // Branch segurada aguarda o fim natural do ataque atual.
            pendingNode = requestedNode;
            pendingGesture = gesture.ConsumeHeldBranch();
            return;
        }
        if (attacks.IsAttacking)
        {
            PlayerAttackCancelAction cancel = input == PlayerAttackInput.Heavy ? PlayerAttackCancelAction.HeavyAttack : PlayerAttackCancelAction.LightAttack;
            // O cancelamento pesado pode encerrar o ataque sincronicamente e
            // disparar OnAttackFinished. Limpa antes o leve que ja estava
            // pendente, para ele nao iniciar entre o ataque cancelado e o
            // pesado solicitado pelo jogador.
            PlayerMoveNode pendingBeforeHeavyCancel = null;
            AttackGesture gestureBeforeHeavyCancel = default;
            bool replacesPendingContinuation = input == PlayerAttackInput.Heavy &&
                attacks.CanRequestCancel(cancel);
            if (replacesPendingContinuation)
            {
                pendingBeforeHeavyCancel = pendingNode;
                gestureBeforeHeavyCancel = pendingGesture;
                pendingNode = null;
                pendingGesture = default;
            }
            if (!attacks.RequestCancel(cancel))
            {
                if (replacesPendingContinuation)
                {
                    pendingNode = pendingBeforeHeavyCancel;
                    pendingGesture = gestureBeforeHeavyCancel;
                }
                if (continuation == null) return;
                pendingNode = continuation;
                pendingGesture = heldBranch
                    ? gesture.ConsumeHeldBranch()
                    : gesture;
                if (!heldBranch)
                    inputBuffer.TryConsume(buffered);
                return;
            }

            if (attacks.IsAttacking)
            {
                pendingNode = continuation ??
                    (heldBranch ? null : FindEntry(input));
                if (pendingNode != null)
                {
                    pendingGesture = heldBranch
                        ? gesture.ConsumeHeldBranch()
                        : gesture;
                    if (!heldBranch)
                        inputBuffer.TryConsume(buffered);
                }
                return;
            }
        }
        PlayerMoveNode node = requestedNode;
        if (node?.attack != null &&
            (node.attack.kind == PlayerAttackKind.Heavy ||
             (moveset.HeavyInputUsesLightComboGraph &&
              input == PlayerAttackInput.Heavy)) &&
            node.attack.context != PlayerAttackContext.Dash)
            movement?.InterruptForHeavyAttack();
        if (!StartNode(node, heldBranch
            ? gesture.ConsumeHeldBranch()
            : gesture))
        {
            return;
        }
        if (!heldBranch)
            inputBuffer.TryConsume(buffered);
    }

    private void TryHeldContinuation()
    {
        if (DialogueController.BlocksPlayerAttacks || pendingNode != null ||
            currentNodeId == null)
        {
            return;
        }

        if (!PlayerHeldBranchRules.IsEligible(
            currentGesture.PressSequence,
            inputBuffer.GetLatestAttackPressSequence(currentGesture.Input),
            inputBuffer.IsAttackButtonHeld(currentGesture.Input),
            currentGesture.HeldBranchConsumed,
            GameplayTime - currentGesture.PressedAt,
            moveset.heldAttackBranchThreshold))
            return;

        TryInput(currentGesture.Input, currentGesture, true);
    }

    private PlayerMoveNode FindContinuation(PlayerAttackInput input,
        bool heldBranch, bool allowOutsideContinuationWindow = false)
    {
        PlayerMoveNode current = moveset.FindNode(currentNodeId);
        if (current == null || current.attack == null) return null;
        PlayerAttackKind currentKind = attacks != null && attacks.IsAttacking
            ? attacks.CurrentAttack.Kind : current.attack.kind;
        PlayerTransitionTimingSettings timing = moveset.GetTransitionTiming(
            currentKind);
        if (timing == null) return null;

        // O buffer pode ter capturado o clique durante o Windup ou enquanto
        // o Node anterior ainda aguardava sua continuacao. Avalia a janela no
        // instante em que o input pode ser resolvido contra o ataque atual.
        float sinceActive = GameplayTime - activeStartedAt;
        if (!allowOutsideContinuationWindow &&
            (sinceActive < timing.minimumDelayAfterWindup ||
             sinceActive > timing.continuationWindow))
        {
            return null;
        }

        PlayerMoveTransition transition = PlayerMovesetDefinition.FindTransition(
            current.transitions, input, heldBranch);
        return transition != null
            ? moveset.FindNode(transition.targetNodeId)
            : null;
    }

    private PlayerMoveNode FindEntry(PlayerAttackInput input)
    {
        PlayerAttackContext context = movement != null && movement.IsGroundDash
            ? PlayerAttackContext.Dash
            : movement != null && !movement.IsGrounded
                ? PlayerAttackContext.Air
                : PlayerAttackContext.Ground;
        if (context == PlayerAttackContext.Air &&
            (input == PlayerAttackInput.Heavy ? aerialHeavyComboUsed : aerialLightComboUsed))
            return null;
        foreach (PlayerMovesetEntry entry in moveset.entries)
            if (entry != null && entry.input == input && entry.context == context) return moveset.FindNode(entry.targetNodeId);
        return null;
    }
    private void OnAttackStarted(PlayerAttackRuntime _)
    {
        if (!startingMovesetNode)
        {
            currentNodeId = null;
            currentGesture = default;
            pendingNode = null;
            pendingGesture = default;
        }
        activeStartedAt = GameplayTime + (_.WindupDuration);
    }
    private void OnAttackActiveEnded(PlayerAttackRuntime _)
    {
        if (currentNodeId != null || startingMovesetNode)
            comboExpiresAt = GameplayTime + Mathf.Max(0f, moveset != null ? moveset.comboResetDelay : 0f);
    }

    private void OnAttackFinished(PlayerAttackRuntime runtime)
    {
        if (weaponSwitchAttackInProgress && runtime != null &&
            runtime.Definition == weaponSwitchAttackDefinition)
            FinishWeaponSwitchAttack();
        if (inputBuffer != null && inputBuffer.HasBufferedWeaponSwitch)
        {
            pendingNode = null;
            pendingGesture = default;
            return;
        }
        if (pendingNode == null) return;
        PlayerMoveNode next = pendingNode;
        AttackGesture gesture = pendingGesture;
        pendingNode = null;
        pendingGesture = default;
        StartNode(next, gesture);
    }

    internal void ClearPendingForGroundedFollowup()
    {
        pendingNode = null;
        pendingGesture = default;
    }

    private void TryStartBufferedWeaponSwitch()
    {
        if (inputBuffer == null || !inputBuffer.HasBufferedWeaponSwitch)
            return;

        if (weaponSwitchAttackInProgress)
        {
            inputBuffer.ClearBufferedWeaponSwitch();
            return;
        }

        if (attacks == null || playerState == null || moveset == null ||
            DialogueController.BlocksPlayerAttacks || GameInput.InteractHeld ||
            GameInput.InteractPressed ||
            (movement != null && !movement.AllowsAttacksInWater))
        {
            inputBuffer.ClearBufferedWeaponSwitch();
            return;
        }

        if (attacks.IsAttacking)
        {
            if (attacks.IsExternalAttack || attacks.CurrentAttack.IsGrappleAttack ||
                attacks.IsSlideAttack || attacks.CurrentPhase == PlayerAttackPhase.Windup)
            {
                inputBuffer.ClearBufferedWeaponSwitch();
                return;
            }

            if (attacks.CurrentPhase == PlayerAttackPhase.Active)
                return;

            if (attacks.CurrentPhase != PlayerAttackPhase.Recovery)
            {
                inputBuffer.ClearBufferedWeaponSwitch();
                return;
            }
        }
        else if (!playerState.IsNormal())
        {
            inputBuffer.ClearBufferedWeaponSwitch();
            return;
        }

        if (catalog == null)
            catalog = PlayerMovesetCatalog.Load();
        PlayerMovesetDefinition next = GetNextWeaponMoveset();
        PlayerAttackDefinition switchAttack = moveset.WeaponSwitchAttack;
        if (next == null || switchAttack == null ||
            next == moveset || !attacks.CanStartAttack(switchAttack))
        {
            inputBuffer.ClearBufferedWeaponSwitch();
            return;
        }

        if (!inputBuffer.TryConsumeWeaponSwitch())
            return;

        pendingNode = null;
        pendingGesture = default;
        currentNodeId = null;
        currentGesture = default;
        comboExpiresAt = float.PositiveInfinity;
        inputBuffer.ClearBufferedAttackInputs();

        if (attacks.IsAttacking)
            attacks.CancelAttack();

        if (!attacks.TryStartSpecialAttack(switchAttack))
            return;

        SetMoveset(next, notifyCamera: false);
        weaponSwitchAttackInProgress = attacks.CurrentAttack != null &&
            attacks.CurrentAttack.Definition == switchAttack;
        weaponSwitchAttackDefinition = weaponSwitchAttackInProgress
            ? switchAttack : null;
        weaponSwitchCameraTransitionStarted = false;
        if (!weaponSwitchAttackInProgress)
            CameraFollow.Instance?.NotifyMovesetChanged(moveset);
        else
            TryStartWeaponSwitchCameraTransition();
        SetLastMechanismMoveset(moveset, Debug.isDebugBuild);
        lastRuntimeMoveset = moveset;
        ApplyMovesetLight();
    }

    private void SetMoveset(PlayerMovesetDefinition nextMoveset,
        bool notifyCamera = true)
    {
        if (!notifyCamera)
            CameraFollow.Instance?.DeferMovesetChange();
        moveset = nextMoveset;
        if (notifyCamera)
            CameraFollow.Instance?.NotifyMovesetChanged(nextMoveset);
    }

    private void UpdateWeaponSwitchCameraTransition()
    {
        if (!weaponSwitchAttackInProgress)
            return;
        if (attacks == null || attacks.CurrentAttack == null ||
            attacks.CurrentAttack.Definition != weaponSwitchAttackDefinition)
        {
            FinishWeaponSwitchAttack();
            return;
        }
        TryStartWeaponSwitchCameraTransition();
    }

    private void TryStartWeaponSwitchCameraTransition()
    {
        if (weaponSwitchCameraTransitionStarted || attacks == null)
            return;
        float startPercent = moveset != null
            ? Mathf.Clamp(moveset.CameraProfileTransitionStartPercent, 0f, 100f)
            : 100f;
        if (startPercent >= 100f || attacks.CurrentAttackProgress * 100f < startPercent)
            return;
        weaponSwitchCameraTransitionStarted = true;
        CameraFollow.Instance?.NotifyMovesetChanged(moveset);
    }

    private void FinishWeaponSwitchAttack()
    {
        if (!weaponSwitchCameraTransitionStarted)
        {
            weaponSwitchCameraTransitionStarted = true;
            CameraFollow.Instance?.NotifyMovesetChanged(moveset);
        }
        weaponSwitchAttackInProgress = false;
        weaponSwitchAttackDefinition = null;
    }

    private PlayerMovesetDefinition GetNextWeaponMoveset()
    {
        if (catalog == null || catalog.availableMovesets == null ||
            catalog.availableMovesets.Count < 2)
            return null;

        int currentIndex = catalog.availableMovesets.IndexOf(moveset);
        if (currentIndex < 0)
            return null;

        for (int offset = 1; offset < catalog.availableMovesets.Count; offset++)
        {
            int index = (currentIndex + offset) % catalog.availableMovesets.Count;
            PlayerMovesetDefinition candidate = catalog.availableMovesets[index];
            if (candidate != null && candidate != moveset)
                return candidate;
        }

        return null;
    }

    private bool StartNode(PlayerMoveNode node, AttackGesture gesture)
    {
        if (node == null || node.attack == null)
            return false;

        if (node.attack.context == PlayerAttackContext.Dash &&
            (movement == null || !movement.InterruptGroundDashForAttack()))
            return false;

        float previousExpiry = comboExpiresAt;
        comboExpiresAt = float.PositiveInfinity;
        startingMovesetNode = true;
        bool heavyInput = moveset != null &&
            moveset.HeavyInputUsesLightComboGraph &&
            gesture.Input == PlayerAttackInput.Heavy;
        bool started = attacks.TryStartAttack(node.attack, heavyInput);
        startingMovesetNode = false;
        if (!started)
        {
            comboExpiresAt = previousExpiry;
            return false;
        }
        currentNodeId = node.nodeId;
        if (node.attack.context == PlayerAttackContext.Air ||
            (movement != null && !movement.IsGrounded))
        {
            if (gesture.Input == PlayerAttackInput.Heavy)
                aerialHeavyComboUsed = true;
            else
                aerialLightComboUsed = true;
        }
        currentGesture = gesture;
        return true;
    }

    private bool HasHeatForHeavyInput(PlayerAttackDefinition attack)
    {
        if (attack == null || heat == null || !heat.IsHeatModeActive ||
            heat.IsRaging)
            return true;

        float requiredHeat = Mathf.Max(0f, attack.baseDamage) *
            Mathf.Max(0f, moveset.heavyInputHeatCostMultiplier);
        return heat.CurrentHeat >= requiredHeat;
    }

    public void ResetSequence()
    {
        currentNodeId = null;
        pendingNode = null;
        currentGesture = default;
        pendingGesture = default;
        comboExpiresAt = float.PositiveInfinity;
    }

    /// <summary>Libera um novo combo aereo ao pular ou aterrissar.</summary>
    public void ResetAerialCombo()
    {
        aerialLightComboUsed = false;
        aerialHeavyComboUsed = false;
        BreakSequence();
    }

    /// <summary>Encerra a sequencia e descarta entradas anteriores ao evento.</summary>
    public void BreakSequence()
    {
        ResetSequence();
        inputBuffer?.ClearBufferedAttackInputs();
    }
}

