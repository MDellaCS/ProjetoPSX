using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Camada central de apresentacao para impactos de combate.
/// Oferece hitstop local, Timejump e pausa global do tempo de gameplay,
/// mantendo a apresentacao da camera e da interface independentes.
/// </summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public class CombatImpactSystem : MonoBehaviour
{
    private sealed class PendingImpact
    {
        public float resolveAt;
        public Action resolve;
    }

    private sealed class FrozenAnimator
    {
        public Animator animator;
        public float restoreAt;
        public float originalSpeed;
    }

    private sealed class FrozenGameplay
    {
        public Transform combatantRoot;
        public float restoreAt;
        public float gameplayElapsed;
    }

    private static readonly System.Random shakeRandom = new();
    private static CombatImpactSystem instance;
    private float globalHitstopEndsAt;
    private CombatTimejumpVisuals timejumpVisuals;
    private readonly List<PendingImpact> pendingImpacts = new();
    private static readonly List<FrozenAnimator> frozenAnimators = new();
    private static readonly List<FrozenGameplay> frozenGameplay = new();
    private static readonly Dictionary<Transform, float> completedGameplayFreezeTime = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        foreach (FrozenAnimator frozen in frozenAnimators)
            if (frozen.animator != null)
                frozen.animator.speed = frozen.originalSpeed;
        frozenAnimators.Clear();
        frozenGameplay.Clear();
        completedGameplayFreezeTime.Clear();
        instance = null;
    }

    private CombatHitstopSettings hitstopSettings;
    private CombatHitstopSettings HitstopSettings
    {
        get
        {
            if (hitstopSettings == null)
            {
                hitstopSettings = Resources.Load<CombatHitstopSettings>("Systems/Combat/CombatHitstopSettings");
                if (hitstopSettings == null)
                {
                    hitstopSettings = ScriptableObject.CreateInstance<CombatHitstopSettings>();
                    hitstopSettings.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return hitstopSettings;
        }
    }

    private CombatImpactSystemSettings settings;
    private CombatImpactSystemSettings Settings
    {
        get
        {
            if (settings == null)
            {
                settings = Resources.Load<CombatImpactSystemSettings>("Systems/Combat/CombatImpactSystemSettings");
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<CombatImpactSystemSettings>();
                    settings.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return settings;
        }
    }

    public static CombatImpactSystem Instance
    {
        get
        {
            if (instance != null)
                return instance;

            instance = FindAnyObjectByType<CombatImpactSystem>();
            if (instance != null)
                return instance;

            GameObject systemObject = new GameObject("CombatImpactSystem");
            instance = systemObject.AddComponent<CombatImpactSystem>();
            DontDestroyOnLoad(systemObject);
            return instance;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (globalHitstopEndsAt > 0f && now >= globalHitstopEndsAt)
        {
            globalHitstopEndsAt = 0f;
            GameTimeScaleEffects.EndGlobalHitstop();
        }
        for (int index = frozenAnimators.Count - 1; index >= 0; index--)
        {
            FrozenAnimator frozen = frozenAnimators[index];
            if (frozen.animator == null)
            {
                frozenAnimators.RemoveAt(index);
                continue;
            }

            if (now >= frozen.restoreAt)
            {
                frozenAnimators.RemoveAt(index);
                frozen.animator.speed = frozen.originalSpeed;
                continue;
            }

            // LateUpdate vence qualquer presenter que ajuste Animator.speed
            // durante Update enquanto o hitstop estiver ativo.
            frozen.animator.speed = 0f;
        }

        for (int index = frozenGameplay.Count - 1; index >= 0; index--)
        {
            FrozenGameplay frozen = frozenGameplay[index];
            if (frozen.combatantRoot == null)
            {
                frozenGameplay.RemoveAt(index);
                continue;
            }

            if (now < frozen.restoreAt)
            {
                frozen.gameplayElapsed += Time.deltaTime;
                continue;
            }

            completedGameplayFreezeTime.TryGetValue(frozen.combatantRoot,
                out float elapsed);
            completedGameplayFreezeTime[frozen.combatantRoot] =
                elapsed + frozen.gameplayElapsed;
            frozenGameplay.RemoveAt(index);
        }

        if (GamePauseController.IsPaused) return;
        for (int index = 0; index < pendingImpacts.Count;)
        {
            if (now < pendingImpacts[index].resolveAt) { index++; continue; }
            Action resolve = pendingImpacts[index].resolve;
            pendingImpacts.RemoveAt(index);
            resolve?.Invoke();
        }
    }

    private void OnDisable()
    {
        if (globalHitstopEndsAt > 0f)
        {
            globalHitstopEndsAt = 0f;
            GameTimeScaleEffects.EndGlobalHitstop();
        }
        foreach (FrozenAnimator frozen in frozenAnimators)
        {
            if (frozen.animator != null)
                frozen.animator.speed = frozen.originalSpeed;
        }
        frozenAnimators.Clear();
        frozenGameplay.Clear();
        completedGameplayFreezeTime.Clear();
        pendingImpacts.Clear();
    }

    internal static bool TrySchedulePlayerImpact(Transform attacker, Transform target,
        bool heavy, int damage, Action resolve)
    {
        CombatImpactSystem system = Instance;
        return system.TryScheduleImpact(attacker, target, heavy
            ? system.HitstopSettings.heavyAttack : system.HitstopSettings.lightAttack,
            damage, resolve);
    }

    internal static bool TryScheduleEnemyImpact(Transform attacker, Transform target,
        int damage, Action resolve)
    {
        CombatImpactSystem system = Instance;
        return system.TryScheduleImpact(attacker, target,
            system.HitstopSettings.receivedDamage, damage, resolve);
    }

    internal static bool TryScheduleEnvironmentalImpact(Transform target,
        int damage, Action resolve)
    {
        CombatImpactSystem system = Instance;
        return system.TryScheduleImpact(null, target,
            system.HitstopSettings.heavyAttack, damage, resolve);
    }

    private bool TryScheduleImpact(Transform attacker, Transform target,
        CombatHitstopSettings.HitstopProfile profile, int damage, Action resolve)
    {
        if (HitstopSettings.timing != CombatHitstopSettings.HitstopTiming.Antes || resolve == null)
            return false;
        float duration = GetHitstopDuration(profile, damage);
        if (duration <= 0f) return false;
        StartHitstop(attacker, target, profile, duration);
        pendingImpacts.Add(new PendingImpact { resolveAt = Time.unscaledTime + duration, resolve = resolve });
        return true;
    }

    public static void ReportPlayerAttackImpact(
        Transform attacker,
        Transform target,
        bool isHeavy,
        int damageDealt,
        bool requestCameraShake = true,
        bool skipHitstop = false)
    {
        CombatImpactSystem system = Instance;
        CombatHitstopSettings.HitstopProfile hitstop = isHeavy
            ? system.HitstopSettings.heavyAttack : system.HitstopSettings.lightAttack;
        float shakeDuration = isHeavy
            ? system.Settings.heavyShakeDuration : system.Settings.lightShakeDuration;
        system.PlayImpact(
            attacker,
            target,
            hitstop,
            shakeDuration,
            damageDealt,
            null,
            requestCameraShake,
            skipHitstop
        );
    }

    /// <summary>
    /// Permite que apresentadores que controlam Animator.Play manualmente
    /// parem de sobrescrever o Animator.speed durante um hitstop.
    /// </summary>
    public static bool IsPresentationFrozen(Animator animator)
    {
        if (animator == null)
            return false;

        float now = Time.unscaledTime;
        for (int i = 0; i < frozenAnimators.Count; i++)
        {
            FrozenAnimator frozen = frozenAnimators[i];
            if (frozen.animator == animator && now < frozen.restoreAt)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Retorna se este participante esta em hitstop real. Sistemas de
    /// movimento e combate devem interromper sua simulacao enquanto for true.
    /// </summary>
    public static bool IsGameplayFrozen(Component participant)
    {
        if (participant == null)
            return false;

        Transform combatantRoot = GetCombatantRoot(participant.transform);
        float now = Time.unscaledTime;
        for (int i = 0; i < frozenGameplay.Count; i++)
        {
            FrozenGameplay frozen = frozenGameplay[i];
            if (frozen.combatantRoot == combatantRoot &&
                now < frozen.restoreAt)
                return true;
        }
        return false;
    }

    /// <summary>Relogio local que nao avanca durante hitstop do participante.</summary>
    public static float GetGameplayTime(Component participant)
    {
        if (participant == null)
            return Time.time;

        Transform root = GetCombatantRoot(participant.transform);
        completedGameplayFreezeTime.TryGetValue(root, out float frozenElapsed);
        for (int i = 0; i < frozenGameplay.Count; i++)
        {
            FrozenGameplay entry = frozenGameplay[i];
            if (entry.combatantRoot != root ||
                Time.unscaledTime >= entry.restoreAt)
                continue;
            frozenElapsed += entry.gameplayElapsed;
            break;
        }
        return Time.time - frozenElapsed;
    }

    public static void ReportEnemyAttackImpact(
        Transform attacker,
        Transform target,
        Vector3 attackerPosition,
        int damage,
        bool skipHitstop = false)
    {
        CombatImpactSystem system = Instance;
        CombatHitstopSettings.HitstopProfile hitstop = system.HitstopSettings.receivedDamage;
        system.PlayImpact(
            attacker,
            target,
            hitstop,
            system.Settings.heavyShakeDuration,
            damage,
            attackerPosition,
            true,
            skipHitstop
        );
    }

    /// <summary>
    /// Impacto contra o cenario, como Wall Splat e Floor Splat. Usa
    /// exatamente o perfil visual de um ataque pesado do player, mas congela
    /// apenas a vitima porque nao existe um combatente atacante.
    /// </summary>
    public static void ReportHeavyEnvironmentalImpact(Transform target,
        Vector3 impactDirection, int damageDealt, bool skipHitstop = false)
    {
        if (target == null)
            return;

        CombatImpactSystem system = Instance;
        impactDirection.y = 0f;
        if (impactDirection.sqrMagnitude <= .0001f)
        {
            impactDirection = target.forward;
            impactDirection.y = 0f;
        }

        if (impactDirection.sqrMagnitude <= .0001f)
            impactDirection = Vector3.forward;

        impactDirection.Normalize();
        system.PlayImpact(
            null,
            target,
            system.HitstopSettings.heavyAttack,
            system.Settings.heavyShakeDuration,
            damageDealt,
            target.position - impactDirection,
            true,
            skipHitstop
        );
    }

    private void PlayImpact(
        Transform attacker,
        Transform target,
        CombatHitstopSettings.HitstopProfile hitstop,
        float shakeDuration,
        int damageDealt,
        Vector3? explicitAttackerPosition,
        bool requestCameraShake,
        bool skipHitstop)
    {
        if (!skipHitstop)
            StartHitstop(attacker, target, hitstop, GetHitstopDuration(hitstop, damageDealt));

        if (target == null || !requestCameraShake)
            return;

        Vector3 origin = explicitAttackerPosition ??
            (attacker != null ? attacker.position : target.position);
        PlayCameraShake(target.position - origin, damageDealt, shakeDuration);
    }

    private static float GetHitstopDuration(CombatHitstopSettings.HitstopProfile hitstop, int damage)
    {
        float bonus = Mathf.Clamp01(Mathf.Max(0, damage) /
            Mathf.Max(1f, hitstop.damageForMaximumBonus)) *
            Mathf.Max(0f, hitstop.maximumDamageBonus);
        return Mathf.Max(0f, hitstop.duration) + bonus;
    }

    private void StartHitstop(Transform attacker, Transform target,
        CombatHitstopSettings.HitstopProfile hitstop, float duration)
    {
        if (HitstopSettings.timejump)
        {
            CombatTimejumpVisuals visuals = GetTimejumpVisuals();
            if (visuals != null)
            {
                if (HitstopSettings.mode == CombatHitstopSettings.HitstopMode.Global)
                    visuals.HoldGlobal(duration);
                else
                {
                    if (hitstop.affectAttacker) visuals.HoldParticipant(attacker, duration);
                    if (hitstop.affectTarget && target != attacker) visuals.HoldParticipant(target, duration);
                }
            }
        }
        else if (HitstopSettings.mode == CombatHitstopSettings.HitstopMode.Global)
        {
            if (duration > 0f)
            {
                GameTimeScaleEffects.BeginGlobalHitstop();
                globalHitstopEndsAt = Mathf.Max(globalHitstopEndsAt, Time.unscaledTime + duration);
            }
        }
        else
        {
            if (hitstop.affectAttacker) ApplyHitstop(attacker, duration);
            if (hitstop.affectTarget && target != attacker) ApplyHitstop(target, duration);
        }

    }

    private void PlayCameraShake(Vector3 attackDirection, int damageDealt, float shakeDuration)
    {
        attackDirection.y = 0f;
        if (CameraEffectStack.Instance != null)
        {
            float normalizedDamage = Mathf.Clamp01(
                Mathf.Max(0, damageDealt) /
                Mathf.Max(1f, Settings.damageForMaximumShake)
            );
            float exponent = Settings.damageShakeScaling switch
            {
                CombatImpactSystemSettings.DamageShakeScaling.Quadratic => 2f,
                CombatImpactSystemSettings.DamageShakeScaling.Cubic => 3f,
                CombatImpactSystemSettings.DamageShakeScaling.Exponential =>
                    Mathf.Max(.01f, Settings.shakeDamageExponent),
                _ => 1f
            };
            float strength = Mathf.Pow(normalizedDamage, exponent);
            float variation = Mathf.Clamp01(Settings.shakeAmplitudeVariation);
            strength *= (1f - variation + 2f * variation * (float)shakeRandom.NextDouble());
            float directionVariation = Mathf.Clamp(Settings.shakeDirectionVariation, 0f, 180f);
            attackDirection = Quaternion.AngleAxis(
                ((float)shakeRandom.NextDouble() * 2f - 1f) * directionVariation,
                Vector3.up) * attackDirection;
            CameraEffectStack.Instance.AddDirectionalImpulse(
                attackDirection,
                Settings.maximumShakeDistance * strength,
                Settings.maximumShakeYaw * strength,
                shakeDuration,
                Settings.impactShakeIntensity,
                Settings.shakeOscillation,
                Settings.shakeOscillationFrequency
            );
        }
    }

    private CombatTimejumpVisuals GetTimejumpVisuals()
    {
        if (timejumpVisuals != null) return timejumpVisuals;
        GameObject host = new("Combat Timejump Visuals");
        host.SetActive(false);
        host.transform.SetParent(transform, false);
        host.AddComponent<PanelRenderer>();
        timejumpVisuals = host.AddComponent<CombatTimejumpVisuals>();
        if (!timejumpVisuals.Initialize())
        {
            Debug.LogError("Timejump: assets de interface nao encontrados em Resources/TimejumpHUD.");
            Destroy(host);
            timejumpVisuals = null;
            return null;
        }
        host.SetActive(true);
        return timejumpVisuals;
    }

    private static void ApplyHitstop(Transform participant, float duration)
    {
        FreezePresentation(participant, duration);
        FreezeGameplay(participant, duration);
    }

    private static void FreezePresentation(Transform root, float duration)
    {
        if (root == null || duration <= 0f)
            return;

        Animator[] animators = root.GetComponentsInChildren<Animator>(true);
        float restoreAt = Time.unscaledTime + duration;
        foreach (Animator animator in animators)
        {
            if (animator == null)
                continue;

            FrozenAnimator existing = null;
            for (int i = 0; i < frozenAnimators.Count; i++)
                if (frozenAnimators[i].animator == animator)
                {
                    existing = frozenAnimators[i];
                    break;
                }
            if (existing != null)
            {
                existing.restoreAt = Mathf.Max(existing.restoreAt, restoreAt);
                continue;
            }

            frozenAnimators.Add(new FrozenAnimator
            {
                animator = animator,
                originalSpeed = animator.speed,
                restoreAt = restoreAt
            });
        }
    }

    private static void FreezeGameplay(Transform participant, float duration)
    {
        if (participant == null || duration <= 0f)
            return;

        Transform combatantRoot = GetCombatantRoot(participant);
        float freezeUntil = Time.unscaledTime + duration;
        FrozenGameplay existing = null;
        for (int i = 0; i < frozenGameplay.Count; i++)
            if (frozenGameplay[i].combatantRoot == combatantRoot)
            {
                existing = frozenGameplay[i];
                break;
            }
        if (existing != null)
            existing.restoreAt = Mathf.Max(existing.restoreAt, freezeUntil);
        else
        {
            frozenGameplay.Add(new FrozenGameplay
            {
                combatantRoot = combatantRoot,
                restoreAt = freezeUntil,
                gameplayElapsed = 0f
            });
        }
    }

    private static Transform GetCombatantRoot(Transform transform)
    {
        EnemyBase enemy = transform.GetComponentInParent<EnemyBase>();
        if (enemy != null)
            return enemy.transform;

        PlayerHealth player = transform.GetComponentInParent<PlayerHealth>();
        if (player != null)
            return player.transform;

        return transform.root;
    }
}

