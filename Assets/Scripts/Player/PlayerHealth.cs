using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerState))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerHealthSettings settings;
    private PlayerHealthSettings Settings => settings != null ? settings : DefaultSettings;
    public PlayerResourceMode ResourceMode => Settings.resourceMode;
    private static PlayerHealthSettings defaultSettings;
    private static PlayerHealthSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerHealthSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    private const string DebugGodModeKey = "ProjetoPSX.Debug.GodMode.v1";
    private const int DebugKillDamage = 99999;
    public int maxHealth => Settings.maxHealth;
    private int currentHealth;
    private int maxVitalOil => Settings.maxVitalOil;
    private int currentVitalOil;
    private float pityCooldownRemaining;

    public int maxPoise => Settings.maxPoise;

    public float lightStaggerDuration => Settings.lightStaggerDuration;
    public float lightStaggerDistance => Settings.lightStaggerDistance;
    public float lightStaggerPushDuration => Settings.lightStaggerPushDuration;

    public float heavyStaggerDuration => Settings.heavyStaggerDuration;
    public float heavyStaggerDistance => Settings.heavyStaggerDistance;
    public float heavyStaggerPushDuration => Settings.heavyStaggerPushDuration;
    public float heavyStaggerMinimumDurationPercent => Settings.heavyStaggerMinimumDurationPercent;
    public bool canBeLaunchedUp => Settings.canBeLaunchedUp;
    public bool canBeLaunchedDown => Settings.canBeLaunchedDown;
    public bool canBeLaunchedForwards => Settings.canBeLaunchedForwards;
    public bool canBeJuggled => Settings.canBeJuggled;

    private Material[] playerMaterials = System.Array.Empty<Material>();
    private Renderer particleRenderer;
    private readonly System.Collections.Generic.List<Renderer> bodyPartScratch = new();
    private readonly System.Collections.Generic.List<Renderer> hiddenBodyRenderers = new();
    private bool bodyHidden;

    private PlayerState playerState;
    private PlayerAttackController attackController;
    private PlayerCombatStatus combatStatus;
    private PlayerMovement playerMovement;
    private PlayerMovesetController movesetController;

    private PlayerHeat playerHeat;
    private bool godMode;

    private float staggerTimer;
    private float activeStaggerDuration;
    private bool waitingForForcedReactionEnd;
    private readonly CombatPoiseState poise = new();
    private Color normalColor;

    public bool IsGodMode => godMode;
    public event System.Action<float, int, int> ResourcesLostToDamage;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => Mathf.Max(1, maxHealth);
    public float HealthPercent => MaxHealth > 0 ? Mathf.Clamp01((float)currentHealth / MaxHealth) : 0f;
    public int CurrentVitalOil => currentVitalOil;
    public int MaxVitalOil => Mathf.Max(1, maxVitalOil);
    public float VitalOilPercent => (float)currentVitalOil / MaxVitalOil;
    public float CurrentPoise => poise.Current;
    public float CurrentStaggerRemaining => playerState != null && playerState.IsStaggered()
        ? Mathf.Max(0f, staggerTimer) : 0f;
    public bool IsHeavyStaggered => playerState != null && playerState.IsHeavyStaggered();
    public bool IsDamageImmune => IsHeavyStaggered;
    internal bool CanReceiveCombatDamage => playerState != null && !playerState.IsDead() && !playerState.IsHeavyStaggered();
    public bool CanExitHeavyStaggerEarly => IsHeavyStaggered &&
        staggerTimer <= activeStaggerDuration *
            (1f - Mathf.Clamp01(heavyStaggerMinimumDurationPercent)) + .0001f;

    private void Awake()
    {
        godMode = Debug.isDebugBuild && PlayerPrefs.GetInt(DebugGodModeKey, 0) == 1;
        currentHealth = MaxHealth;
        currentVitalOil = MaxVitalOil;
    }

    void Start()
    {
        // O renderer pertence ao VisualRoot/filho, nao a raiz que concentra
        // a simulacao. Esta referencia e apenas feedback visual opcional.
        CachePlayerMaterials();
        particleRenderer = GetComponentInChildren<Renderer>(true);
        playerState = GetComponent<PlayerState>();
        attackController = GetComponent<PlayerAttackController>();
        combatStatus = GetComponent<PlayerCombatStatus>();
        playerMovement = GetComponent<PlayerMovement>();
        movesetController = GetComponent<PlayerMovesetController>();
        playerHeat = GetComponent<PlayerHeat>();
        poise.Initialize(maxPoise);

        if (playerMaterials.Length > 0)
            normalColor = playerMaterials[0].color;
    }

    void Update()
    {
        // Restaura o modelo ocultado pela morte quando o player volta a ficar vivo sem recarregar a cena.
        if (bodyHidden && playerState != null && !playerState.IsDead())
            ShowBody();

        if (CombatImpactSystem.IsGameplayFrozen(this))
            return;

        if (!GamePauseController.IsPaused && !CutsceneController.IsPlayerControlLocked)
            pityCooldownRemaining = Mathf.Max(0f, pityCooldownRemaining - Time.deltaTime);

        bool blocksPoiseRegen = playerState.IsStaggered() ||
            playerState.IsBurnStunned() || playerState.IsBurnWalking() ||
            playerMovement.IsLaunched;
        poise.Tick(maxPoise, !blocksPoiseRegen);

        if (playerState.IsStaggered())
        {
            if (waitingForForcedReactionEnd)
            {
                bool forcedReactionActive = !playerMovement.IsGrounded ||
                    playerMovement.IsLaunched ||
                    playerMovement.IsAerialDiving ||
                    playerMovement.IsLaunchedForwards;
                if (forcedReactionActive)
                    return;

                waitingForForcedReactionEnd = false;
                EndStagger();
                return;
            }

            staggerTimer -= Time.deltaTime;

            if (staggerTimer <= 0f)
            {
                EndStagger();
            }
        }
    }

    public void DebugSetStatus(bool maximize)
    {
        if (!Debug.isDebugBuild) return;
        currentHealth = maximize ? MaxHealth : 0;
        currentVitalOil = maximize ? MaxVitalOil : 0;
        poise.SetCurrent(maximize ? maxPoise : 0f, maxPoise);
        if (!maximize && playerState != null)
            playerState.ChangeState(PlayerState.State.Dead);
    }

    public void DebugToggleGodMode()
    {
        if (!Debug.isDebugBuild) return;
        godMode = !godMode;
        if (!godMode && currentVitalOil == 0 && playerState != null &&
            !playerState.IsDead() && movesetController != null && !movesetController.UsesHealth)
            playerState.ChangeState(PlayerState.State.Dead);
        PlayerPrefs.SetInt(DebugGodModeKey, godMode ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>Mata pelo caminho real de dano, ignorando HeavyStagger, Heat, piedade e GodMode.</summary>
    public void DebugKillPlayer()
    {
        if (!Debug.isDebugBuild || playerState == null || playerState.IsDead())
            return;

        ApplyDamage(DebugKillDamage, transform.position + transform.forward, 0,
            CombatReactionType.DefaultStagger, forced: true);
    }

    public float DebugMaxChargeSeconds => Settings.DebugChargeMaxSeconds;

    /// <summary>Golpe de debug com dano e forca proporcionais a carga (0 a 1), pelo caminho normal de dano.</summary>
    public bool DebugApplyChargedHit(float charge)
    {
        if (!Debug.isDebugBuild || playerState == null)
            return false;

        charge = Mathf.Clamp01(charge);
        PlayerHealthSettings config = Settings;
        int damage = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(
            config.DebugChargeMinDamage, config.DebugChargeMaxDamage, charge)));
        bool launch = charge >= config.DebugChargeLaunchThreshold && canBeLaunchedForwards;
        // Origem a frente do player: o golpe sempre empurra para tras.
        Vector3 pushDirection = -transform.forward;
        // Poise maximo garante a quebra, para que ate o toque rapido tenha reacao.
        // Conta como dano de inimigo (combate, hitstop, impacto e som); sem atacante real, o proprio player e a origem.
        if (!TakeDamage(damage, transform.position - pushDirection, maxPoise,
            launch ? CombatReactionType.LaunchForwards : CombatReactionType.DefaultStagger,
            causedByEnemy: true, attacker: transform))
            return false;

        // O lancamento usa a forca global por dano; o stagger usa a distancia escalada pela carga.
        if (!launch && playerMovement != null && playerState.IsStaggered() &&
            !playerState.IsHeavyStaggered())
        {
            playerMovement.ApplyStaggerPush(pushDirection,
                Mathf.Lerp(config.DebugChargeMinKnockback, config.DebugChargeMaxKnockback, charge),
                Mathf.Min(activeStaggerDuration, Mathf.Max(.01f, lightStaggerPushDuration)));
        }
        return true;
    }

    /// <summary>Retorna estados temporarios de dano ao estado inicial de uma nova campanha.</summary>
    public void ResetForNewGame()
    {
        staggerTimer = 0f;
        activeStaggerDuration = 0f;
        waitingForForcedReactionEnd = false;
        poise.Initialize(maxPoise);
        currentHealth = MaxHealth;
        currentVitalOil = MaxVitalOil;
        pityCooldownRemaining = 0f;
        if (playerState != null)
            playerState.ResetForNewGame();
        SetPlayerColor(normalColor);
    }

    /// <summary>Restaura Health ao trocar o modo de recurso do moveset.</summary>
    public void ResetHealthForResourceMode()
    {
        currentHealth = MaxHealth;
    }

    /// <summary>Restaura a vida persistida e limpa uma morte anterior.</summary>
    public void RestoreSaveHealth(int health)
    {
        currentHealth = Mathf.Clamp(health, 1, MaxHealth);
        if (playerState != null && playerState.IsDead())
            playerState.ChangeState(PlayerState.State.Normal);
    }

    public void RestoreSaveVitalOil(int vitalOil)
    {
        currentVitalOil = Mathf.Clamp(vitalOil, 1, MaxVitalOil);
        pityCooldownRemaining = 0f;
    }

    public void RestoreVitalOil(int amount)
    {
        if (Settings.allowVitalOilRecovery && amount > 0 && playerState != null && !playerState.IsDead())
            currentVitalOil = (int)System.Math.Min(MaxVitalOil, (long)currentVitalOil + amount);
    }

    private void StartStagger(bool heavyStagger, Vector3 attackerPosition,
        bool applyStandardPush = true)
    {
        if (playerState == null || playerState.IsDead())
            return;

        playerState.ChangeState(heavyStagger
            ? PlayerState.State.HeavyStagger
            : PlayerState.State.Stagger);

        activeStaggerDuration = heavyStagger
            ? Mathf.Max(0f, heavyStaggerDuration)
            : Mathf.Max(0f, lightStaggerDuration);
        staggerTimer = activeStaggerDuration;
        waitingForForcedReactionEnd = false;
        if (playerMovement != null)
            playerMovement.CancelStaggerPush();

        if (applyStandardPush)
        {
            Vector3 pushDirection = transform.position - attackerPosition;
            pushDirection.y = 0f;
            if (pushDirection.sqrMagnitude <= .0001f)
                pushDirection = -transform.forward;
            float distance = heavyStagger
                ? heavyStaggerDistance : lightStaggerDistance;
            float pushDuration = heavyStagger
                ? heavyStaggerPushDuration : lightStaggerPushDuration;
            if (playerMovement != null)
                playerMovement.ApplyStaggerPush(pushDirection, distance,
                    Mathf.Min(activeStaggerDuration, Mathf.Max(.01f, pushDuration)));
        }

        SetPlayerColor(Color.yellow);

        if (attackController != null)
            attackController.CancelAttack();
        if (movesetController != null)
            movesetController.ResetSequence();
    }

    void EndStagger()
    {
        // Se o dano levou o jogador Ã  morte,
        // nÃ£o podemos voltar para Normal.
        if (playerState.IsDead())
            return;

        staggerTimer = 0f;
        activeStaggerDuration = 0f;
        waitingForForcedReactionEnd = false;
        if (playerMovement != null)
            playerMovement.CancelStaggerPush();

        SetPlayerColor(normalColor);

        playerState.ChangeState(
            PlayerState.State.Normal
        );
    }

    /// <summary>Encerra HeavyStagger quando dash ou pulo e permitido como cancelamento antecipado.</summary>
    public bool TryExitHeavyStaggerEarly()
    {
        if (!CanExitHeavyStaggerEarly)
            return false;

        EndStagger();
        return true;
    }

    /// <summary>Aplica o LightStagger padrao quando o jogador acerta uma defesa refletiva.</summary>
    public void ApplyReflectedLightAttackStagger(Vector3 defenderPosition)
    {
        if (playerState == null || playerState.IsDead() ||
            playerState.IsHeavyStaggered() || playerState.IsBurnStunned() ||
            playerState.IsBurnWalking())
        {
            return;
        }

        StartStagger(false, defenderPosition);
    }

    public bool TakeDamage(
        int damage,
        Vector3 attackerPosition,
        int poiseDamage,
        CombatReactionType requestedReaction,
        bool causedByEnemy = false,
        Transform attacker = null,
        bool causesHeavyStagger = false,
        bool skipHitstop = false
    )
    {
        return ApplyDamage(damage, attackerPosition, poiseDamage, requestedReaction,
            causedByEnemy, attacker, causesHeavyStagger, skipHitstop);
    }

    /// <summary>Implementacao do dano. <paramref name="forced"/> e exclusivo do kill de debug.</summary>
    private bool ApplyDamage(
        int damage,
        Vector3 attackerPosition,
        int poiseDamage,
        CombatReactionType requestedReaction,
        bool causedByEnemy = false,
        Transform attacker = null,
        bool causesHeavyStagger = false,
        bool skipHitstop = false,
        bool forced = false
    )
    {
        if (playerState.IsDead() || (!forced && playerState.IsHeavyStaggered()))
            return false;


        if (damage > 0)
            movesetController?.BreakSequence();

        // Um ataque inimigo conectado mantÃ©m o jogador em combate.
        if (causedByEnemy)
        {
            if (combatStatus != null)
                combatStatus.RegisterDamageTakenFromEnemy();
            EnemyBase.NotifyPlayerDamagedByEnemy();
            if (damage > 0 && attacker != null)
            {
                EnemyBase enemy = attacker.GetComponentInParent<EnemyBase>();
                if (enemy != null)
                    enemy.OnDamageDealtToPlayer();
            }
            SfxAudio.Play(SfxCueId.PlayerHurt,
                transform.position);
        }

        PlayerMovesetController activeMoveset = movesetController != null
            ? movesetController : GetComponent<PlayerMovesetController>();
        bool usesHealth = activeMoveset != null
            ? activeMoveset.UsesHealth
            : ResourceMode == PlayerResourceMode.Health;
        // GodMode permite receber dano normalmente, mas impede a morte por Vital Oil zerado.
        float previousHeat = playerHeat != null ? playerHeat.CurrentHeat : 0f;
        int previousHealth = currentHealth;
        int previousVitalOil = currentVitalOil;
        int reducedDamage = Mathf.Max(0, damage);
        DamageNumberSpawner.ShowPlayerDamage(transform, reducedDamage);
        float remaining = reducedDamage;
        if (!forced && !usesHealth && playerHeat != null)
        {
            remaining *= playerHeat.ReceivedDamageMultiplier;
            float absorbed = Mathf.Min(playerHeat.CurrentHeat, remaining);
            playerHeat.RemoveHeat(absorbed);
            remaining -= absorbed;
        }
        // Escalas altas podem ultrapassar o limite representavel pelo dano inteiro.
        int finalDamage = remaining >= int.MaxValue ? int.MaxValue : Mathf.CeilToInt(remaining);
        if (usesHealth)
            currentHealth = Mathf.Max(0, currentHealth - finalDamage);
        else
            currentVitalOil = Mathf.Max(0, currentVitalOil -
                (forced ? finalDamage : ApplyPityMechanic(finalDamage)));
        float heatLost = playerHeat != null ? Mathf.Max(0f, previousHeat - playerHeat.CurrentHeat) : 0f;
        int healthLost = previousHealth - currentHealth;
        int vitalOilLost = previousVitalOil - currentVitalOil;
        if (heatLost > 0f || healthLost > 0 || vitalOilLost > 0)
            ResourcesLostToDamage?.Invoke(heatLost, healthLost, vitalOilLost);
        if (usesHealth ? currentHealth == 0 : currentVitalOil == 0 && (!godMode || forced))
            playerState.ChangeState(PlayerState.State.Dead);
        CombatPoiseHitResult poiseHit = poise.ReceiveHit(
            Mathf.Max(0, poiseDamage), maxPoise);
        // O dano nominal do kill de debug nunca vira fator de velocidade das particulas.
        int particleRawDamage = forced
            ? Mathf.Min(reducedDamage, usesHealth ? MaxHealth : MaxVitalOil)
            : reducedDamage;
        EmitDamageParticles(particleRawDamage, healthLost + vitalOilLost,
            attackerPosition);

        // O impacto pertence ao dano confirmado; knockback e stagger
        // continuam sendo regras separadas abaixo.
        if (causedByEnemy)
        {
            CombatImpactSystem.ReportEnemyAttackImpact(
                attacker,
                transform,
                attackerPosition,
                damage,
                skipHitstop
            );
        }

        // Se chegamos a -1000,
        // PlayerHeat jÃ¡ colocou o jogador
        // no estado Dead.
        if (playerState.IsDead())
            return true;

        // Burn continua vulneravel a dano, mas nao pode ser substituido por
        // knockback/stagger: durante Burning o unico movimento permitido e
        // a caminhada lenta controlada por PlayerHeat.
        if (playerState.IsBurnStunned() || playerState.IsBurnWalking())
            return true;

        if (playerState.IsGrabbed() || !poiseHit.CanReact)
            return true;

        ApplyPoiseReaction(poiseHit, requestedReaction, attackerPosition,
            damage, causesHeavyStagger);
        return true;
    }

    /// <summary>Emite particulas de impacto e, na morte, de gore usando o perfil do player.</summary>
    private void EmitDamageParticles(int rawDamage, int resourceLost, Vector3 attackerPosition)
    {
        if (rawDamage <= 0)
            return;

        PlayerHealthSettings config = Settings;
        Vector3 position = particleRenderer != null
            ? particleRenderer.bounds.center : transform.position;
        Vector3 direction = transform.position - attackerPosition;
        direction.y = 0f;
        if (direction.sqrMagnitude <= .0001f)
            direction = transform.forward;

        // Dano realmente causado alimenta a contagem; golpes absorvidos por Heat usam o dano bruto.
        int particleDamage = resourceLost > 0 ? resourceLost : rawDamage;
        bool lethal = playerState.IsDead();
        direction.Normalize();
        GoreSet gore = config.Gore;
        CombatParticleSystem.ReportDamage(gore, particleRenderer, particleDamage,
            direction, position);
        if (!lethal)
            return;

        Vector3 inheritedVelocity = playerMovement != null
            ? playerMovement.CurrentVelocity : Vector3.zero;
        CombatParticleSystem.ReportDeath(gore, particleRenderer, particleDamage,
            direction, position, inheritedVelocity);
        EmitDeathBody(direction, particleDamage, config.bodyPartProfile,
            inheritedVelocity);
    }

    /// <summary>Separa o modelo em pedacos e oculta os renderers originais ate o respawn.</summary>
    private void EmitDeathBody(Vector3 direction, int lethalDamage,
        EnemyBodyPartProfile profile, Vector3 inheritedVelocity)
    {
        if (profile == null || bodyHidden)
            return;

        EnemyBodyPartDeathParticles.EmitParts(transform, profile, direction,
            lethalDamage, inheritedVelocity, bodyPartScratch);
        hiddenBodyRenderers.Clear();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled)
                continue;
            renderer.enabled = false;
            hiddenBodyRenderers.Add(renderer);
        }
        bodyPartScratch.Clear();
        bodyHidden = true;
    }

    private void ShowBody()
    {
        foreach (Renderer renderer in hiddenBodyRenderers)
        {
            if (renderer != null)
                renderer.enabled = true;
        }
        hiddenBodyRenderers.Clear();
        bodyHidden = false;
    }

    private int ApplyPityMechanic(int damage)
    {
        PlayerPityMechanicSettings pity = Settings.pityMechanic;
        if (damage <= 0 || pity == null || !pity.enabled || pityCooldownRemaining > 0f)
            return damage;

        int limitedDamage = damage;
        if (pity.limitDamage)
            limitedDamage = Mathf.Min(limitedDamage,
                Mathf.FloorToInt(MaxVitalOil * Mathf.Clamp01(pity.maxDamagePercent)));

        bool lethal = damage >= currentVitalOil;
        if (pity.preventLethalDamage && lethal &&
            currentVitalOil >= MaxVitalOil * Mathf.Clamp01(pity.minimumVitalOilPercent))
        {
            int protectedVitalOil = Mathf.Max(1,
                Mathf.CeilToInt(MaxVitalOil * Mathf.Clamp01(pity.survivorVitalOilPercent)));
            limitedDamage = Mathf.Min(limitedDamage, Mathf.Max(0, currentVitalOil - protectedVitalOil));
        }

        if (limitedDamage < damage)
            pityCooldownRemaining = Mathf.Max(0f, pity.cooldownSeconds);
        return limitedDamage;
    }

    private void ApplyPoiseReaction(CombatPoiseHitResult poiseHit,
        CombatReactionType requestedReaction, Vector3 attackerPosition,
        int damageDealt, bool causesHeavyStagger)
    {
        bool airborne = !playerMovement.IsGrounded || playerMovement.IsLaunched;
        CombatReactionType reaction = requestedReaction switch
        {
            CombatReactionType.LaunchUp when canBeLaunchedUp =>
                CombatReactionType.LaunchUp,
            CombatReactionType.LaunchDown when airborne && canBeLaunchedDown =>
                CombatReactionType.LaunchDown,
            CombatReactionType.LaunchForwards when canBeLaunchedForwards =>
                CombatReactionType.LaunchForwards,
            CombatReactionType.LaunchBackwards when canBeLaunchedForwards =>
                CombatReactionType.LaunchBackwards,
            CombatReactionType.Juggle when airborne && canBeJuggled =>
                CombatReactionType.Juggle,
            _ => CombatReactionType.DefaultStagger
        };

        if ((reaction == CombatReactionType.LaunchForwards ||
            reaction == CombatReactionType.LaunchBackwards) && damageDealt <= 0)
            reaction = CombatReactionType.DefaultStagger;

        bool forcedReaction = reaction != CombatReactionType.DefaultStagger;
        StartStagger(causesHeavyStagger, attackerPosition,
            applyStandardPush: !forcedReaction);
        if (!forcedReaction)
            return;

        switch (reaction)
        {
            case CombatReactionType.LaunchUp:
                playerMovement.ApplyLaunchUpReaction();
                break;
            case CombatReactionType.LaunchDown:
                playerMovement.BeginAerialDive(
                    CombatPoiseSystem.Instance.CalculateLaunchForce(damageDealt));
                break;
            case CombatReactionType.LaunchForwards:
                Vector3 direction = transform.position - attackerPosition;
                direction.y = 0f;
                if (direction.sqrMagnitude <= .0001f)
                    direction = transform.forward;
                CombatPoiseSystem rules = CombatPoiseSystem.Instance;
                playerMovement.ApplyLaunchForwards(direction.normalized,
                    rules.CalculateLaunchForce(damageDealt),
                    rules.LaunchForwardsDeceleration);
                break;
            case CombatReactionType.LaunchBackwards:
                Vector3 backwardsDirection = attackerPosition - transform.position;
                backwardsDirection.y = 0f;
                if (backwardsDirection.sqrMagnitude <= .0001f)
                    backwardsDirection = transform.forward;
                CombatPoiseSystem backwardsRules = CombatPoiseSystem.Instance;
                playerMovement.ApplyLaunchForwards(backwardsDirection.normalized,
                    backwardsRules.CalculateLaunchForce(damageDealt),
                    backwardsRules.LaunchForwardsDeceleration);
                break;
            case CombatReactionType.Juggle:
                CombatPoiseSystem juggleRules = CombatPoiseSystem.Instance;
                playerMovement.BeginAerialLight(juggleRules.JuggleLiftSpeed,
                    juggleRules.JuggleGravityMultiplier,
                    juggleRules.JuggleDuration);
                break;
        }

        if (forcedReaction)
            waitingForForcedReactionEnd = true;
    }

    private void CachePlayerMaterials()
    {
        System.Collections.Generic.List<Material> materials = new();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;

            materials.AddRange(renderer.materials);
        }

        playerMaterials = materials.ToArray();
    }

    private void SetPlayerColor(Color color)
    {
        foreach (Material material in playerMaterials)
        {
            if (material != null)
                material.color = color;
        }
    }

}

