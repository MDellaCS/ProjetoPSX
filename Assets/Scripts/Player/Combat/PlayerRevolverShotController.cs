using UnityEngine;
using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHeat), typeof(PlayerAttackController),
    typeof(PlayerState))]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerCombatStatus))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerRevolverShotController : MonoBehaviour
{
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly RaycastHitDistanceComparer Instance = new();
        public int Compare(RaycastHit first, RaycastHit second) =>
            first.distance.CompareTo(second.distance);
    }

    private const string SettingsResourcePath = "Player/RevolverShotSettings";
    private static PlayerRevolverShotSettings sharedSettings;

    [Tooltip("Configuracao independente de carga, dano, alcance e assistencia de mira do revolver.")]
    [SerializeField] private PlayerRevolverShotSettings settings;

    private PlayerRevolverShotSettings Settings => settings != null
        ? settings : SharedSettings;
    private static PlayerRevolverShotSettings SharedSettings
    {
        get
        {
            if (sharedSettings == null)
            {
                sharedSettings = Resources.Load<PlayerRevolverShotSettings>(SettingsResourcePath);
                if (sharedSettings == null)
                {
                    sharedSettings = ScriptableObject.CreateInstance<PlayerRevolverShotSettings>();
                    sharedSettings.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return sharedSettings;
        }
    }

    private PlayerHeat heat;
    private PlayerAttackController attacks;
    private PlayerMovement movement;
    private PlayerState playerState;
    private PlayerCombatStatus combatStatus;
    private PlayerLockOn lockOn;
    private Camera gameplayCamera;
    private EnemyBase aimTarget;
    private Vector3 aimPoint;
    private float meter;
    private float fullChargeDelayRemaining;
    private float nextTargetRefresh;
    private bool shotPending;
    private readonly HashSet<EnemyBase> damagedEnemies = new();

    public float Meter => meter;
    public float MeterMaximum => Settings.meterMaximum;
    public float MeterNormalized => Mathf.Clamp01(meter / Mathf.Max(.01f, MeterMaximum));
    public bool IsReady => meter >= MeterMaximum && fullChargeDelayRemaining <= 0f;
    public EnemyBase AimTarget => aimTarget;
    public Vector3 AimPoint => aimPoint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSettings() => sharedSettings = null;

    private void Awake()
    {
        heat = GetComponent<PlayerHeat>();
        attacks = GetComponent<PlayerAttackController>();
        movement = GetComponent<PlayerMovement>();
        playerState = GetComponent<PlayerState>();
        combatStatus = GetComponent<PlayerCombatStatus>();
        lockOn = GetComponent<PlayerLockOn>();
        gameplayCamera = Camera.main;
    }

    private void OnEnable()
    {
        if (attacks == null)
            attacks = GetComponent<PlayerAttackController>();
        if (attacks != null)
        {
            attacks.AttackActiveStarted += HandleAttackActiveStarted;
            attacks.AttackFinished += HandleAttackFinished;
        }
        if (heat == null) heat = GetComponent<PlayerHeat>();
        if (heat != null)
        {
            heat.HeatReset += HandleHeatReset;
        }
        if (combatStatus == null)
            combatStatus = GetComponent<PlayerCombatStatus>();
        if (combatStatus != null)
            combatStatus.DamageDealtToEnemy += HandleDamageDealt;
    }

    private void OnDisable()
    {
        if (attacks != null)
        {
            attacks.AttackActiveStarted -= HandleAttackActiveStarted;
            attacks.AttackFinished -= HandleAttackFinished;
        }
        if (heat != null)
            heat.HeatReset -= HandleHeatReset;
        if (combatStatus != null)
            combatStatus.DamageDealtToEnemy -= HandleDamageDealt;
        aimTarget = null;
        aimPoint = default;
        shotPending = false;
    }

    private void Update()
    {
        if (GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this))
            return;

        if (meter >= MeterMaximum && fullChargeDelayRemaining > 0f)
            fullChargeDelayRemaining = Mathf.Max(0f,
                fullChargeDelayRemaining - Time.deltaTime);

        if (Time.unscaledTime >= nextTargetRefresh)
        {
            nextTargetRefresh = Time.unscaledTime + Mathf.Max(0f,
                Settings.targetRefreshInterval);
            RefreshAimTarget();
        }

        if (GameInput.RevolverShotPressed)
            TryFire();
    }

    private void HandleDamageDealt(int damage) => AddMeter(
        damage * Mathf.Max(0f, Settings.meterPerDamageDealt));

    private void HandleHeatReset()
    {
        meter = 0f;
        fullChargeDelayRemaining = 0f;
    }

    private void AddMeter(float amount)
    {
        if (Settings == null || amount <= 0f)
            return;
        float previousMeter = meter;
        meter = Mathf.Min(Settings.meterMaximum, meter + amount);

        float maximum = Mathf.Max(.01f, Settings.meterMaximum);
        if (previousMeter < maximum * .2f && meter >= maximum * .2f)
            SfxAudio.Play(Settings.meter20PercentSound, transform.position);
        if (previousMeter < maximum * .4f && meter >= maximum * .4f)
            SfxAudio.Play(Settings.meter40PercentSound, transform.position);
        if (previousMeter < maximum * .6f && meter >= maximum * .6f)
            SfxAudio.Play(Settings.meter60PercentSound, transform.position);
        if (previousMeter < maximum * .8f && meter >= maximum * .8f)
            SfxAudio.Play(Settings.meter80PercentSound, transform.position);
        if (previousMeter < maximum && meter >= maximum)
        {
            fullChargeDelayRemaining = Mathf.Max(0f,
                Settings.fullChargeFireDelay);
            SfxAudio.Play(Settings.meterFullSound, transform.position);
        }
    }

    private void RefreshAimTarget()
    {
        if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
            gameplayCamera = Camera.main;
        if (lockOn == null)
            lockOn = GetComponent<PlayerLockOn>();
        aimTarget = null;
        aimPoint = default;

        if (lockOn != null && lockOn.Target != null &&
            IsValidTarget(lockOn.Target))
        {
            aimTarget = lockOn.Target;
            aimPoint = aimTarget.LockOnAimPoint;
            return;
        }

        if (gameplayCamera == null)
            return;

        float radius = Mathf.Max(0f, Settings.centerAimRadius);
        float bestScore = float.PositiveInfinity;
        float rangeSqr = Settings.range * Settings.range;
        foreach (EnemyBase enemy in EnemyBase.ActiveEnemies)
        {
            if (!IsValidTarget(enemy))
                continue;

            Vector3 point = enemy.LockOnAimPoint;
            Vector3 viewport = gameplayCamera.WorldToViewportPoint(point);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f ||
                viewport.y < 0f || viewport.y > 1f)
                continue;

            float distanceSqr = (point - GetShotOrigin()).sqrMagnitude;
            if (distanceSqr > rangeSqr)
                continue;

            float centerDistance = Vector2.Distance(
                new Vector2(viewport.x, viewport.y), new Vector2(.5f, .5f));
            if (centerDistance > radius)
                continue;

            float score = centerDistance * Mathf.Max(0f,
                Settings.centerAimWeight) + Mathf.Sqrt(distanceSqr) /
                Mathf.Max(.1f, Settings.range);
            if (score >= bestScore)
                continue;

            bestScore = score;
            aimTarget = enemy;
            aimPoint = point;
        }
    }

    private bool IsValidTarget(EnemyBase enemy) => enemy != null &&
        enemy.CanBeCombatTarget && !enemy.IsSpawning;

    public bool TryFire()
    {
        if (!IsReady || heat == null || !heat.IsHeatModeActive ||
            attacks == null || Settings.attackDefinition == null ||
            playerState == null || movement == null ||
            !movement.AllowsAttacksInWater ||
            GamePauseController.IsPaused || CutsceneController.IsPlayerControlLocked ||
            CombatImpactSystem.IsGameplayFrozen(this) ||
            !attacks.CanStartAttack(Settings.attackDefinition))
            return false;

        bool cancelCurrentAttack = attacks.IsAttacking &&
            playerState.IsAttacking();
        if (attacks.IsAttacking && !cancelCurrentAttack)
            return false;
        if (!cancelCurrentAttack && !playerState.IsNormal())
            return false;

        if (cancelCurrentAttack)
        {
            if (!attacks.CanRequestCancel(PlayerAttackCancelAction.RevolverShot))
                return false;

            GetComponent<PlayerMovesetController>()?.ResetSequence();
            PlayerInputBuffer.GetOrAdd(gameObject)?.ClearBufferedInputs(
                ignoreNextFrame: true);
            if (!attacks.RequestCancel(PlayerAttackCancelAction.RevolverShot) ||
                attacks.IsAttacking || !playerState.IsNormal())
                return false;
        }

        RefreshAimTarget();
        if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
            gameplayCamera = Camera.main;
        if (gameplayCamera == null)
            return false;

        float previousMeter = meter;
        meter = 0f;
        fullChargeDelayRemaining = 0f;
        shotPending = true;
        if (!attacks.TryStartSpecialAttack(Settings.attackDefinition))
        {
            shotPending = false;
            meter = previousMeter;
            fullChargeDelayRemaining = 0f;
            return false;
        }

        GetComponent<PlayerMovesetController>()?.ResetSequence();

        return true;
    }

    private void HandleAttackActiveStarted(PlayerAttackRuntime runtime)
    {
        if (!shotPending || runtime == null ||
            runtime.Definition != Settings.attackDefinition)
            return;

        shotPending = false;
        RefreshAimTarget();
        FireHitscan(runtime);
    }

    private void HandleAttackFinished(PlayerAttackRuntime runtime)
    {
        if (shotPending && runtime != null &&
            runtime.Definition == Settings.attackDefinition)
            shotPending = false;
    }

    private void FireHitscan(PlayerAttackRuntime runtime)
    {
        if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
            gameplayCamera = Camera.main;
        Vector3 origin = GetShotOrigin();
        Vector3 direction = aimTarget != null && IsValidTarget(aimTarget)
            ? aimPoint - origin
            : gameplayCamera != null ? gameplayCamera.transform.forward : transform.forward;
        if (direction.sqrMagnitude <= .0001f)
            direction = gameplayCamera != null
                ? gameplayCamera.transform.forward : transform.forward;
        direction.Normalize();
        SfxAudio.Play(Settings.shotSound, transform.position);

        RaycastHit[] hits = Physics.RaycastAll(origin, direction,
            Settings.range, Settings.hitMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, RaycastHitDistanceComparer.Instance);
        damagedEnemies.Clear();
        EnemyBase intendedTarget = IsValidTarget(aimTarget) ? aimTarget : null;
        float piercingEndDistance = -1f;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            EnemyBase enemy = hit.collider != null
                ? hit.collider.GetComponentInParent<EnemyBase>() : null;
            if (!IsValidTarget(enemy))
                break;

            // Um inimigo entre o jogador e o alvo assistido recebe o tiro e
            // o bloqueia; a perfuracao comeca somente no alvo original.
            if (intendedTarget != null && enemy != intendedTarget &&
                piercingEndDistance < 0f)
            {
                if (damagedEnemies.Add(enemy))
                    ResolveHit(hit, direction, runtime);
                break;
            }

            if (piercingEndDistance < 0f)
                piercingEndDistance = Mathf.Min(Settings.range,
                    hit.distance + Mathf.Max(0f, Settings.piercingDistance));
            if (hit.distance > piercingEndDistance)
                break;

            if (!damagedEnemies.Add(enemy))
                continue;

            ResolveHit(hit, direction, runtime);
        }
    }

    private Vector3 GetShotOrigin()
    {
        PlayerCharacterController capsule = movement.EntityCharacterController;
        if (capsule != null)
            return transform.TransformPoint(capsule.center);
        return transform.position;
    }

    private void ResolveHit(RaycastHit hit, Vector3 direction,
        PlayerAttackRuntime runtime)
    {
        EnemyBase enemy = hit.collider != null
            ? hit.collider.GetComponentInParent<EnemyBase>() : null;
        if (enemy == null || !IsValidTarget(enemy))
            return;

        if (runtime == null)
            return;
        int damage = runtime.Damage;
        int poise = runtime.PoiseDamage;
        CombatReactionType reaction = GetRequestedReaction(
            runtime.Definition.effects);
        if (CombatImpactSystem.TrySchedulePlayerImpact(transform,
            enemy.transform, runtime.Kind == PlayerAttackKind.Heavy,
            damage, () =>
            {
                if (this != null && enemy != null && IsValidTarget(enemy))
                    ApplyEnemyHit(enemy, hit, direction, runtime, damage,
                        poise, reaction, true);
            }))
            return;

        ApplyEnemyHit(enemy, hit, direction, runtime, damage, poise,
            reaction, false);
    }

    private void ApplyEnemyHit(EnemyBase enemy, RaycastHit hit,
        Vector3 direction, PlayerAttackRuntime runtime, int damage, int poise,
        CombatReactionType reaction, bool skipHitstop)
    {
        if (!enemy.TakeDamage(damage, transform.position, poise,
            out int dealt, out CombatPoiseHitResult poiseHit,
            true, runtime.Kind == PlayerAttackKind.Heavy
                ? PlayerAttackType.Heavy : PlayerAttackType.Light,
            0f, direction, hit.point, true, transform,
            Vector3.ProjectOnPlane(direction, Vector3.up), reaction,
            movement.GetJumpLaunchSpeed(), runtime))
            return;

        SfxAudio.Play(Settings.enemyHitSound, hit.point);

        CombatImpactSystem.ReportPlayerAttackImpact(transform, enemy.transform,
            runtime.Kind == PlayerAttackKind.Heavy, dealt, true,
            skipHitstop);

        CombatPoiseSystem rules = CombatPoiseSystem.Instance;
        float launchForce = rules.CalculateLaunchForce(dealt);
        float launchSpeed = movement.GetJumpLaunchSpeed();
        Vector3 recoilDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (recoilDirection.sqrMagnitude <= .0001f)
            recoilDirection = Vector3.ProjectOnPlane(
                enemy.transform.position - transform.position, Vector3.up);
        if (recoilDirection.sqrMagnitude <= .0001f)
            recoilDirection = transform.forward;
        recoilDirection.Normalize();
        Vector3 recoilSourcePosition = enemy.transform.position - recoilDirection;
        enemy.ApplyPoiseReaction(poiseHit, new CombatReactionRequest(
            reaction, recoilSourcePosition, launchSpeed,
            movement.GetJumpLaunchGravity(), launchForce, launchForce,
            rules.LaunchForwardsDeceleration, rules.JuggleLiftSpeed,
            rules.JuggleGravityMultiplier, rules.JuggleDuration,
            movement.GetJumpLaunchDuration(),
            movement.GetJumpLaunchHoldGravityMultiplier()));

        combatStatus?.RegisterDamageDealtToEnemy();
    }

    private static CombatReactionType GetRequestedReaction(
        PlayerAttackEffectsDefinition effects)
    {
        if (effects == null)
            return CombatReactionType.DefaultStagger;
        if (effects.launchUp && effects.launchForwards)
            return CombatReactionType.LaunchUpForwards;
        if (effects.launchDown) return CombatReactionType.LaunchDown;
        if (effects.launchUp) return CombatReactionType.LaunchUp;
        if (effects.launchForwards) return CombatReactionType.LaunchForwards;
        if (effects.launchBackwards) return CombatReactionType.LaunchBackwards;
        if (effects.juggle) return CombatReactionType.Juggle;
        return CombatReactionType.DefaultStagger;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying ||
            !DebugGizmoSettings.Enabled(DebugGizmoGroup.PlayerCombat))
            return;
        if (aimTarget == null || !IsValidTarget(aimTarget))
            return;

#if UNITY_EDITOR
        Color previousColor = Handles.color;
        float lineWidth = Mathf.Max(1f, Settings.gizmoLineWidth);
        Vector3 shotOrigin = GetShotOrigin();
        Vector3 shotDirection = aimPoint - shotOrigin;
        Handles.color = Color.black;
        Handles.DrawAAPolyLine(lineWidth, shotOrigin, aimPoint);
        if (shotDirection.sqrMagnitude > .0001f &&
            Settings.piercingDistance > 0f)
        {
            Vector3 piercingEnd = aimPoint +
                shotDirection.normalized * Settings.piercingDistance;
            Handles.color = new Color(1f, .5f, 0f, 1f);
            Handles.DrawAAPolyLine(lineWidth, aimPoint, piercingEnd);
        }
        Handles.color = previousColor;
#endif
    }
}

