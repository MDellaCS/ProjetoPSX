using UnityEngine;

/// <summary>Retencao temporaria compartilhada pelos ataques inimigos de grab.</summary>
[DisallowMultipleComponent]
public sealed class EnemyGrabController : MonoBehaviour
{
    private EnemyBase owner;
    private EnemyGrabSettings settings;
    private PlayerHealth victim;
    private PlayerState victimState;
    private float elapsed;
    private float nextDamageTime;
    private float progress;
    private Vector2 previousMove;
    public bool IsActive { get; private set; }
    public float EscapeProgress => progress;
    public float EscapeTarget => settings != null ? Mathf.Max(.01f, settings.escapeTarget) : 1f;

    internal bool TryBegin(EnemyBase enemy, PlayerHealth player, EnemyAttackRuntime runtime)
    {
        if (IsActive || enemy == null || enemy.IsDead || player == null ||
            runtime?.Definition?.grab == null || !runtime.Definition.grab.enabled ||
            !player.CanReceiveCombatDamage) return false;
        PlayerState state = player.GetComponent<PlayerState>();
        if (state == null || state.IsGrabbed() || state.IsSwinging() ||
            state.IsClimbingLadder() || state.IsGrapplePulling() ||
            state.IsBurnStunned() || state.IsBurnWalking()) return false;

        if (!player.TakeDamage(runtime.Damage, enemy.AttackOrigin, runtime.PoiseDamage,
                runtime.Definition.reaction, true, enemy.transform,
                runtime.Definition.causesHeavyStagger)) return false;
        runtime.HitConfirmed = true;
        if (state.IsDead()) return true;

        owner = enemy;
        victim = player;
        victimState = state;
        settings = runtime.Definition.grab;
        elapsed = progress = 0f;
        nextDamageTime = Mathf.Max(0f, settings.damageDelay);
        previousMove = GameInput.Move;
        player.GetComponent<PlayerInputBuffer>()?.ClearBufferedInputs(ignoreNextFrame: true);
        player.GetComponent<PlayerAttackController>()?.CancelAttack();
        player.GetComponent<PlayerMovesetController>()?.ResetSequence();
        player.GetComponent<PlayerMovement>()?.InterruptForBurn();
        IsActive = true;
        victimState.BeginEnemyGrab(this);
        return true;
    }

    internal void TickGrab()
    {
        if (!IsActive) return;
        if (owner == null || owner.IsDead || victim == null || !victim.isActiveAndEnabled || victimState == null ||
            victimState.IsDead() || !victimState.IsGrabbed())
        {
            CancelGrab();
            return;
        }
        float delta = Mathf.Max(0f, Time.deltaTime);
        progress = Mathf.Max(0f, progress - Mathf.Max(0f, settings.progressDecayPerSecond) * delta);
        int presses = GameInput.MovementButtonsPressed();
        Vector2 move = GameInput.Move;
        float threshold = Mathf.Clamp(settings.stickThreshold, .01f, 1f);
        if (presses == 0 && NewDirection(move, previousMove, threshold)) presses = 1;
        previousMove = move;
        progress = Mathf.Min(EscapeTarget, progress + presses * Mathf.Max(0f, settings.progressPerPress));
        if (progress >= EscapeTarget)
        {
            CancelGrab();
            return;
        }
        elapsed += delta;
        float duration = Mathf.Max(.1f, settings.duration);
        while (nextDamageTime < duration && nextDamageTime <= elapsed)
        {
            ApplyDamage(settings.damagePerSecond);
            nextDamageTime += 1f;
            if (victim == null || victimState.IsDead()) { CancelGrab(); return; }
        }
        if (elapsed >= duration)
        {
            ApplyDamage(settings.failureDamage);
            CancelGrab();
        }
    }

    private static bool NewDirection(Vector2 current, Vector2 previous, float threshold) =>
        (current.x >= threshold && previous.x < threshold) ||
        (current.x <= -threshold && previous.x > -threshold) ||
        (current.y >= threshold && previous.y < threshold) ||
        (current.y <= -threshold && previous.y > -threshold);

    private void ApplyDamage(int units)
    {
        if (units <= 0 || victim == null || owner == null) return;
        int damage = CombatUnitSettings.EnemyDamage(units);
        victim.TakeDamage(damage, owner.AttackOrigin, 0, CombatReactionType.DefaultStagger,
            true, owner.transform, false, true);
    }

    internal void CancelGrab()
    {
        if (!IsActive) return;
        IsActive = false;
        if (victimState != null) victimState.EndEnemyGrab(this);
        victim = null;
        victimState = null;
        settings = null;
    }

    private void OnDisable() => CancelGrab();
}
