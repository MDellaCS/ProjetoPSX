using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerBufferedInput
{
    LightAttack,
    HeavyAttack,
    Jump,
    Dash,
    Grapple
}

/// <summary>
/// Armazena uma unica acao recente ate que ela possa ser executada.
/// A primeira acao valida ocupa o buffer; presses adicionais aguardam a proxima
/// janela, evitando que varias acoes sejam enfileiradas ao mesmo tempo.
/// </summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public class PlayerInputBuffer : MonoBehaviour
{
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerInputBufferSettings settings;
    private PlayerInputBufferSettings Settings => settings != null ? settings : DefaultSettings;
    private static PlayerInputBufferSettings defaultSettings;
    private static PlayerInputBufferSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerInputBufferSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    public float bufferDuration => Settings.bufferDuration;

    private PlayerBufferedInput bufferedInput;
    private float expirationTime = -1f;
    private float capturedTime = -1f;
    private int bufferedAttackPressSequence;
    private int lightAttackPressSequence;
    private int heavyAttackPressSequence;
    private int lastCapturedFrame = -1;
    private int ignoreInputThroughFrame = -1;
    private float ignoreAttackInputsUntil;
    private bool bufferedWeaponSwitch;
    private PlayerState playerState;
    private PlayerSwingController swingController;
    private PlayerAttackController attackController;

    public bool HasMouseDevice => Mouse.current != null;
    private float GameplayTime => CombatImpactSystem.GetGameplayTime(this);
    public int LightPressesDetected { get; private set; }
    public int HeavyPressesDetected { get; private set; }

    public bool TryGetBufferedAttackGesture(PlayerBufferedInput input,
        out int pressSequence, out float pressedAt)
    {
        if ((input != PlayerBufferedInput.LightAttack &&
             input != PlayerBufferedInput.HeavyAttack) ||
            !HasBuffered(input))
        {
            pressSequence = 0;
            pressedAt = -1f;
            return false;
        }

        pressSequence = bufferedAttackPressSequence;
        pressedAt = capturedTime;
        return pressSequence > 0;
    }

    public int GetLatestAttackPressSequence(PlayerAttackInput input) =>
        input == PlayerAttackInput.Light
            ? lightAttackPressSequence
            : heavyAttackPressSequence;

    public bool IsAttackButtonHeld(PlayerAttackInput input) =>
        (input == PlayerAttackInput.Light
            ? GameInput.LightHeld
            : GameInput.HeavyHeld);

    private void OnEnable() => GamePauseController.PauseChanged += OnPauseChanged;
    private void OnDisable() => GamePauseController.PauseChanged -= OnPauseChanged;

    private void Awake()
    {
        playerState = GetComponent<PlayerState>();
        swingController = GetComponent<PlayerSwingController>();
        attackController = GetComponent<PlayerAttackController>();
    }

    private void OnPauseChanged(bool _) => ClearBufferedInputs(ignoreNextFrame: true);

    private void Update()
    {
        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked)
        {
            ClearBufferedInputs();
            return;
        }
        if (playerState != null && (playerState.IsSwinging() || playerState.IsGrabbed()))
        {
            ClearBufferedInputs();
            return;
        }
        if (playerState != null && playerState.IsClimbingLadder())
        {
            ClearBufferedInputs();
            return;
        }
        if (playerState != null && playerState.IsGrapplePulling())
        {
            CaptureInputsForCurrentFrame();
            KeepBufferedInputAliveDuringGrapplePull();
            return;
        }
        if (DialogueController.BlocksPlayerAttacks)
            ClearBufferedAttackInputs();
        if (CombatImpactSystem.IsGameplayFrozen(this))
            return;

        CaptureInputsForCurrentFrame();
        KeepBufferedGrappleAliveDuringAttack();
    }

    public bool HasBuffered(PlayerBufferedInput input)
    {
        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked)
        {
            ClearBufferedInputs();
            return false;
        }
        if (playerState != null && (playerState.IsSwinging() || playerState.IsGrabbed()))
        {
            ClearBufferedInputs();
            return false;
        }
        if ((input == PlayerBufferedInput.LightAttack ||
            input == PlayerBufferedInput.HeavyAttack) &&
            DialogueController.BlocksPlayerAttacks)
        {
            ClearBufferedAttackInputs();
            return false;
        }
        CaptureInputsForCurrentFrame();
        ClearExpiredInput();
        return expirationTime >= GameplayTime && bufferedInput == input;
    }

    public bool TryConsume(PlayerBufferedInput input)
    {
        if (!HasBuffered(input))
            return false;

        expirationTime = -1f;
        capturedTime = -1f;
        bufferedAttackPressSequence = 0;
        return true;
    }

    public bool HasBufferedWeaponSwitch
    {
        get
        {
            CaptureInputsForCurrentFrame();
            return bufferedWeaponSwitch;
        }
    }

    public bool TryConsumeWeaponSwitch()
    {
        if (!HasBufferedWeaponSwitch)
            return false;
        bufferedWeaponSwitch = false;
        return true;
    }

    public void ClearBufferedWeaponSwitch() => bufferedWeaponSwitch = false;

    /// <summary>Reserva o unico espaco do buffer para executar Grapple ao terminar um cancelamento adiado.</summary>
    public bool TryQueueGrappleUntilAttackEnds()
    {
        if (GamePauseController.IsPaused ||
            CutsceneController.IsPlayerControlLocked ||
            attackController == null || !attackController.IsAttacking)
        {
            return false;
        }

        ClearExpiredInput();
        if (expirationTime >= GameplayTime)
            return false;

        bufferedInput = PlayerBufferedInput.Grapple;
        capturedTime = GameplayTime;
        expirationTime = GameplayTime + bufferDuration;
        return true;
    }

    /// <summary>Remove do buffer apenas a acao indicada, sem descartar outra acao pendente.</summary>
    public void ClearBufferedInput(PlayerBufferedInput input)
    {
        if (expirationTime < 0f || bufferedInput != input)
            return;

        expirationTime = -1f;
        capturedTime = -1f;
        bufferedAttackPressSequence = 0;
        if (input == PlayerBufferedInput.LightAttack)
            lightAttackPressSequence++;
        else if (input == PlayerBufferedInput.HeavyAttack)
            heavyAttackPressSequence++;
    }

    public bool TryGetBufferedTimestamp(PlayerBufferedInput input,
        out float timestamp)
    {
        if (!HasBuffered(input))
        {
            timestamp = -1f;
            return false;
        }

        timestamp = capturedTime;
        return true;
    }

    public static PlayerInputBuffer GetOrAdd(GameObject player)
    {
        PlayerInputBuffer buffer =
            player.GetComponent<PlayerInputBuffer>();

        if (buffer == null)
            return player.AddComponent<PlayerInputBuffer>();

        if (!buffer.enabled)
            buffer.enabled = true;

        return buffer;
    }

    /// <summary>Descarta o buffer e o input do frame atual, usado ao pausar ou retomar.</summary>
    public void ClearBufferedInputs(bool ignoreNextFrame = false)
    {
        bufferedWeaponSwitch = false;
        expirationTime = -1f;
        capturedTime = -1f;
        bufferedAttackPressSequence = 0;
        lightAttackPressSequence++;
        heavyAttackPressSequence++;
        lastCapturedFrame = Time.frameCount;
        if (ignoreNextFrame)
            ignoreInputThroughFrame = Time.frameCount + 1;
    }

    /// <summary>Remove somente ataques pendentes, preservando pulo e dash.</summary>
    public void ClearBufferedAttackInputs()
    {
        bufferedAttackPressSequence = 0;
        lightAttackPressSequence++;
        heavyAttackPressSequence++;
        ClearExpiredInput();
        if (bufferedInput != PlayerBufferedInput.LightAttack &&
            bufferedInput != PlayerBufferedInput.HeavyAttack)
        {
            return;
        }

        expirationTime = -1f;
        capturedTime = -1f;
    }

    public void IgnoreAttackInputsFor(float duration)
    {
        ignoreAttackInputsUntil = Mathf.Max(ignoreAttackInputsUntil,
            Time.unscaledTime + Mathf.Max(0f, duration));
        ClearBufferedAttackInputs();
    }

    private void CaptureInputsForCurrentFrame()
    {
        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            Time.frameCount <= ignoreInputThroughFrame)
            return;
        if (lastCapturedFrame == Time.frameCount)
            return;

        lastCapturedFrame = Time.frameCount;

        if (GameInput.WeaponSwitchPressed && playerState != null &&
            (playerState.IsNormal() ||
             (playerState.IsAttacking() && attackController != null &&
              (attackController.CurrentPhase == PlayerAttackPhase.Active ||
               attackController.CurrentPhase == PlayerAttackPhase.Recovery))))
        {
            bufferedWeaponSwitch = true;
        }

        bool ignoreAttackInputs = Time.unscaledTime < ignoreAttackInputsUntil;
        if (!ignoreAttackInputs && !DialogueController.BlocksPlayerAttacks &&
            GameInput.LightPressed)
        {
            lightAttackPressSequence++;
            LightPressesDetected++;
            Buffer(PlayerBufferedInput.LightAttack, lightAttackPressSequence);
        }

        if (!ignoreAttackInputs && !DialogueController.BlocksPlayerAttacks &&
            GameInput.HeavyPressed)
        {
            heavyAttackPressSequence++;
            HeavyPressesDetected++;
            Buffer(PlayerBufferedInput.HeavyAttack, heavyAttackPressSequence);
        }

        if (GameInput.JumpPressed)
            Buffer(PlayerBufferedInput.Jump);

        if (GameInput.DashPressed)
            Buffer(PlayerBufferedInput.Dash);

        if (playerState != null && playerState.IsGrapplePulling() &&
            swingController != null && swingController.SwingPressedThisFrame)
        {
            Buffer(PlayerBufferedInput.Grapple);
        }

    }

    private void Buffer(PlayerBufferedInput input, int attackPressSequence = 0)
    {
        ClearExpiredInput();
        if (expirationTime >= GameplayTime)
            return;

        bufferedInput = input;
        capturedTime = GameplayTime;
        bufferedAttackPressSequence = attackPressSequence;
        expirationTime = GameplayTime + bufferDuration;
    }

    private void ClearExpiredInput()
    {
        if (playerState != null && playerState.IsGrapplePulling() &&
            expirationTime >= 0f)
        {
            KeepBufferedInputAliveDuringGrapplePull();
            return;
        }

        if (bufferedInput == PlayerBufferedInput.Grapple &&
            attackController != null && attackController.IsAttacking &&
            expirationTime >= 0f)
        {
            KeepBufferedGrappleAliveDuringAttack();
            return;
        }

        if (expirationTime < GameplayTime)
        {
            expirationTime = -1f;
            capturedTime = -1f;
            bufferedAttackPressSequence = 0;
        }
    }

    private void KeepBufferedInputAliveDuringGrapplePull()
    {
        if (expirationTime >= 0f)
            expirationTime = GameplayTime + bufferDuration;
    }

    private void KeepBufferedGrappleAliveDuringAttack()
    {
        if (bufferedInput == PlayerBufferedInput.Grapple &&
            attackController != null && attackController.IsAttacking &&
            expirationTime >= 0f)
        {
            expirationTime = GameplayTime + bufferDuration;
        }
    }
}

