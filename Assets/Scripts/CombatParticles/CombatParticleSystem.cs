using System.Collections.Generic;
using UnityEngine;

/// <summary>Perfis de gore de uma entidade (inimigo ou player), sem alocacao.</summary>
public readonly struct GoreSet
{
    public readonly CombatParticleProfile DamageProfile;
    public readonly CombatParticleProfile DeathProfile;
    public readonly float CountMultiplier;

    public GoreSet(CombatParticleProfile damageProfile,
        CombatParticleProfile deathProfile, float countMultiplier)
    {
        DamageProfile = damageProfile;
        DeathProfile = deathProfile;
        CountMultiplier = countMultiplier;
    }

    /// <summary>Perfis globais do sistema, com multiplicador neutro.</summary>
    public static GoreSet Default => new(null, null, 1f);
}

/// <summary>Servico central, pooled e independente para particulas de combate.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CombatParticleSystem : MonoBehaviour
{
    private static CombatParticleSystem instance;
    private readonly List<CombatVisualParticle> activeVisual = new();
    private readonly Queue<CombatVisualParticle> freeVisual = new();
    private readonly List<CombatVisualParticle> activeBodyParts = new();
    private readonly Queue<CombatVisualParticle> freeBodyParts = new();
    private readonly Dictionary<CombatParticleProfile, Material> profileMaterials = new();
    private Transform poolRoot;
    private Material hitMaterial;
    private Material goreMaterial;
    private Material currencyGoreMaterial;
    private CombatParticleProfile defaultHit;
    private CombatParticleProfile defaultGore;
    private int particleLayer;

    private CombatParticleSystemSettings settings;
    private CombatParticleSystemSettings Settings
    {
        get
        {
            if (settings == null)
            {
                settings = Resources.Load<CombatParticleSystemSettings>("Systems/Combat/CombatParticleSystemSettings");
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<CombatParticleSystemSettings>();
                    settings.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return settings;
        }
    }

    // Fade unico, compartilhado por todas as particulas e partes do corpo.
    private float FadeDuration => Settings.fadeProfile != null
        ? Settings.fadeProfile.fadeDuration : CombatFadeProfile.DefaultFadeDuration;
    private AnimationCurve FadeOutCurve => Settings.fadeProfile != null
        ? Settings.fadeProfile.fadeOutCurve : null;

    public static CombatParticleSystem Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<CombatParticleSystem>();
            if (instance != null) return instance;
            GameObject root = new("CombatParticleSystem");
            instance = root.AddComponent<CombatParticleSystem>();
            DontDestroyOnLoad(root);
            return instance;
        }
    }

    public static void ReportEnemyDamage(EnemyBase enemy, int damageDealt,
        bool lethal, Vector3 direction, Vector3 impactPosition,
        bool hasImpactPosition, EnemyGore gore, int finalHitDamage = 0,
        int enemyMaxHealth = 0, Vector3 inheritedVelocity = default)
    {
        if (enemy == null || damageDealt <= 0) return;
        Renderer renderer = enemy.GetComponentInChildren<Renderer>(true);
        Vector3 position = hasImpactPosition
            ? impactPosition
            : renderer != null ? renderer.bounds.center : enemy.AttackOrigin;
        GoreSet set = gore != null ? gore.Gore : GoreSet.Default;
        ReportDamage(set, renderer, damageDealt, direction, position);
        if (!lethal) return;

        int currencyGorePieces = gore != null
            ? gore.GetCurrencyGorePieceCount(finalHitDamage, enemyMaxHealth) : 0;
        ReportDeath(set, renderer, damageDealt, direction, position,
            inheritedVelocity,
            gore != null ? gore.CurrencyValueRange : default, currencyGorePieces);
        if (gore != null && gore.IsMechanical)
            ReportDeath(set, renderer, damageDealt, direction, position,
                inheritedVelocity, gore.VitalOilValue,
                Mathf.Max(1, gore.CurrencyGorePieces), true);
    }

    /// <summary>Ponto unico das particulas de dano de inimigos e do player.</summary>
    public static void ReportDamage(in GoreSet gore, Renderer source,
        int damageDealt, Vector3 direction, Vector3 position)
    {
        if (damageDealt <= 0) return;
        CombatParticleSystem system = Instance;
        system.EnsureDefaults();
        system.Emit(gore.DamageProfile, system.defaultHit, position, direction,
            damageDealt, source, gore.CountMultiplier);
    }

    /// <summary>Ponto unico das particulas de morte de inimigos e do player.</summary>
    public static void ReportDeath(in GoreSet gore, Renderer source,
        int damageDealt, Vector3 direction, Vector3 position,
        Vector3 inheritedVelocity = default,
        Vector2Int currencyValueRange = default, int currencyGorePieces = 0,
        bool vitalOil = false)
    {
        if (damageDealt <= 0) return;
        CombatParticleSystem system = Instance;
        system.EnsureDefaults();
        system.Emit(gore.DeathProfile, system.defaultGore, position, direction,
            damageDealt, source, gore.CountMultiplier, currencyValueRange,
            currencyGorePieces, vitalOil, inheritedVelocity);
    }

    /// <summary>
    /// Impulso vertical do perfil ajustado pela inclinacao do golpe. Golpes
    /// horizontais ou para cima mantem o valor original.
    /// </summary>
    public static float ResolveVerticalLift(float upwardSpeed,
        Vector3 direction, float influence) =>
        upwardSpeed * (1f - 2f * influence * Mathf.Clamp01(-direction.y));

    public void EmitTestDeath(CombatParticleProfile overrideProfile,
        Vector3 position, Vector3 direction, int damageDealt, Renderer source,
        float particleCountMultiplier = 1f)
    {
        EnsureDefaults();
        Emit(overrideProfile, defaultGore, position, direction, damageDealt,
            source, particleCountMultiplier);
    }

    /// <summary>
    /// Emissao para objetos de mundo. Sem perfil, usa o padrao de golpe ou o de
    /// morte do sistema. Com currency, cada moeda vira um fragmento coletavel.
    /// </summary>
    public void EmitWorldObjectParticles(CombatParticleProfile profile,
        bool useDeathDefault, Vector3 position, Vector3 direction,
        int damageDealt, Renderer source, float countMultiplier,
        Vector2Int currencyValueRange = default, int currencyPieces = 0)
    {
        EnsureDefaults();
        Emit(profile, useDeathDefault ? defaultGore : defaultHit, position,
            direction, damageDealt, source, countMultiplier, currencyValueRange,
            currencyPieces);
    }

    public void EmitCurrencyDeath(CombatParticleProfile profile, Vector3 position,
        Vector3 direction, int damage, Renderer source, float countMultiplier,
        Vector2Int valueRange, int currencyPieces)
    {
        EnsureDefaults();
        Emit(profile, defaultGore, position, direction, damage, source,
            countMultiplier, valueRange, currencyPieces);
    }

    public void Emit(CombatParticleProfile overrideProfile,
        CombatParticleProfile fallbackProfile, Vector3 position, Vector3 direction,
        int damageDealt, Renderer sourceRenderer,
        float particleCountMultiplier = 1f, Vector2Int currencyValueRange = default,
        int currencyGorePieces = 0, bool vitalOil = false,
        Vector3 inheritedVelocity = default)
    {
        EnsureDefaults();
        CombatParticleProfile profile = overrideProfile != null ? overrideProfile : fallbackProfile;
        int profileCount = Mathf.Clamp(
            Mathf.RoundToInt(profile.countByDamage.Evaluate(damageDealt)),
            profile.minimumCount, profile.maximumCount);
        // O multiplicador do EnemyGore e propositalmente posterior ao clamp
        // do profile: ele personaliza a densidade deste inimigo sem mudar os
        // limites compartilhados pelo perfil.
        int count = Mathf.Max(0, Mathf.RoundToInt(profileCount *
            Mathf.Max(0f, particleCountMultiplier)));
        bool emitCurrency = currencyGorePieces > 0 &&
            Mathf.Max(currencyValueRange.x, currencyValueRange.y) > 0;
        // Currency tem prioridade: cada pickup precisa de sua propria
        // particula e currencyGorePieces tambem define o minimo visual.
        if (emitCurrency)
            count = Mathf.Max(count, currencyGorePieces);
        Material material = ResolveMaterial(profile, sourceRenderer);
        Vector3 baseDirection = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
        int collectibleCount = emitCurrency ? currencyGorePieces : 0;
        int minimumValue = Mathf.Min(currencyValueRange.x, currencyValueRange.y);
        int maximumValue = Mathf.Max(currencyValueRange.x, currencyValueRange.y);
        for (int index = 0; index < count; index++)
        {
            Vector3 velocity = inheritedVelocity + baseDirection * (profile.baseSpeed + damageDealt * profile.speedPerDamage) +
                Vector3.up * ResolveVerticalLift(profile.upwardSpeed, baseDirection,
                    profile.verticalDirectionInfluence) + Random.insideUnitSphere * profile.randomSpeed;
            float size = Random.Range(profile.minimumSize, profile.maximumSize);
            Vector3 scatter = profile.useScatter
                ? Random.insideUnitSphere * profile.scatterRadius : Vector3.zero;
            Vector3 spawnPosition = position + scatter + Random.insideUnitSphere * size;
            if (scatter.sqrMagnitude > .0001f)
                velocity += scatter.normalized * profile.randomSpeed;
            int value = index < collectibleCount
                ? Random.Range(minimumValue, maximumValue + 1) : 0;
            SpawnVisual(profile, spawnPosition, velocity, size, material, value, vitalOil);
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        // Quando e filho do GameRoot, a raiz ja e persistente. Unity so
        // aceita DontDestroyOnLoad em objetos raiz; chamar aqui em um filho
        // geraria o aviso e nao acrescentaria persistencia alguma.
        if (GetComponentInParent<PersistentGameRoot>() == null)
            DontDestroyOnLoad(gameObject);
        poolRoot = new GameObject("Combat Particle Pool").transform;
        poolRoot.SetParent(transform);
        particleLayer = LayerMask.NameToLayer("CombatParticle");
        if (particleLayer >= 0)
        {
            Physics.IgnoreLayerCollision(particleLayer, particleLayer, false);
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0)
                Physics.IgnoreLayerCollision(particleLayer, enemyLayer, true);
        }
        else
            particleLayer = gameObject.layer;
        EnsureDefaults();
    }

    private void Update()
    {
        Reclaim(activeVisual, freeVisual, particle => particle.HasExpired);
        Reclaim(activeBodyParts, freeBodyParts, particle => particle.HasExpired);
    }

    /// <summary>Retorna se o collider deve participar da fisica das particulas.</summary>
    public bool CanParticleCollideWith(Collider collider)
    {
        if (collider == null)
            return false;

        // As particulas interagem umas com as outras, mas nunca empurram
        // entidades com controllers proprios ou corpos dinamicos.
        if (collider.GetComponentInParent<CombatVisualParticle>() != null)
            return true;
        if (collider.attachedRigidbody != null ||
            collider.GetComponentInParent<PlayerMovement>() != null ||
            collider.GetComponentInParent<PlayerHealth>() != null ||
            collider.GetComponentInParent<PlayerCharacterController>() != null ||
            collider.GetComponentInParent<EnemyBase>() != null ||
            collider.GetComponentInParent<EnemyMovement>() != null)
            return false;

        return (Settings.worldCollisionLayers.value & (1 << collider.gameObject.layer)) != 0;
    }

    private void SpawnVisual(CombatParticleProfile profile, Vector3 position,
        Vector3 velocity, float size, Material material, int currencyValue = 0, bool vitalOil = false)
    {
        CombatVisualParticle particle = freeVisual.Count > 0
            ? freeVisual.Dequeue()
            : activeVisual.Count < Settings.maximumVisualParticles
                ? CreateVisual()
                : ReuseOldestNonCurrencyVisual();
        particle.Initialize(profile, position, velocity, size, material, particleLayer,
            currencyValue, CurrencyGoreMaterial, Settings.currencyGoreLifetimeMultiplier,
            Settings.minimumCurrencyGoreLifetime, FadeDuration,
            Settings.currencyBlinkStartRemainingPercent,
            Settings.currencyFastBlinkStartRemainingPercent,
            Settings.currencyBlinkFrequency, Settings.currencyFastBlinkFrequency, vitalOil,
            FadeOutCurve);
        activeVisual.Add(particle);
    }

    private CombatVisualParticle ReuseOldestNonCurrencyVisual()
    {
        for (int i = 0; i < activeVisual.Count; i++)
        {
            CombatVisualParticle candidate = activeVisual[i];
            if (candidate == null)
            {
                // Particula destruida externamente: descarta o registro e tenta o proximo.
                activeVisual.RemoveAt(i--);
                continue;
            }
            if (candidate.TryGetComponent(out CurrencyGorePickup pickup) &&
                pickup.HasCurrency)
                continue;

            activeVisual.RemoveAt(i);
            candidate.gameObject.SetActive(false);
            return candidate;
        }

        // Currency ja conquistada nao pode sumir para respeitar o limite visual.
        return CreateVisual();
    }

    public void EmitBodyPart(Mesh mesh, bool ownsMesh, Vector3 position,
        Quaternion rotation, Vector3 worldScale, Vector3 velocity,
        Material[] materials, EnemyBodyPartProfile profile)
    {
        if (mesh == null || profile == null)
        {
            if (ownsMesh && mesh != null)
                Destroy(mesh);
            return;
        }

        SpawnMeshVisual(profile, mesh, ownsMesh, position, rotation,
            worldScale, velocity, materials);
    }

    private void SpawnMeshVisual(EnemyBodyPartProfile profile, Mesh mesh,
        bool ownsMesh, Vector3 position, Quaternion rotation,
        Vector3 worldScale, Vector3 velocity, Material[] materials)
    {
        // O pool de partes cresce quando necessario e nao toma slots do pool
        // limitado de gore/currency. Assim, nenhuma parte e substituida por
        // uma particula comum durante uma morte com muitos segmentos.
        CombatVisualParticle particle = freeBodyParts.Count > 0
            ? freeBodyParts.Dequeue() : CreateVisual(true);
        particle.InitializeMeshPart(profile, mesh, ownsMesh, position,
            rotation, worldScale, velocity, materials, particleLayer,
            FadeDuration, FadeOutCurve);
        activeBodyParts.Add(particle);
    }

    private CombatVisualParticle CreateVisual(bool isBodyPart = false)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = isBodyPart ? "Combat Body Part Particle" :
            "Combat Visual Particle";
        piece.transform.SetParent(poolRoot);
        MeshFilter originalFilter = piece.GetComponent<MeshFilter>();
        MeshRenderer originalRenderer = piece.GetComponent<MeshRenderer>();
        GameObject visual = new("Visual");
        visual.transform.SetParent(piece.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = originalFilter.sharedMesh;
        visual.AddComponent<MeshRenderer>().sharedMaterials = originalRenderer.sharedMaterials;
        originalRenderer.enabled = false;
        Destroy(originalFilter);
        Destroy(originalRenderer);
        piece.AddComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        piece.AddComponent<CombatParticleCollisionFilter>();
        piece.AddComponent<CurrencyGorePickup>();
        CombatVisualParticle particle = piece.AddComponent<CombatVisualParticle>();
        piece.SetActive(false);
        return particle;
    }

    private static T ReuseOldest<T>(List<T> active, Queue<T> free) where T : Component
    {
        T particle = active[0]; active.RemoveAt(0); particle.gameObject.SetActive(false); free.Enqueue(particle);
        return free.Dequeue();
    }

    private static void Reclaim<T>(List<T> active, Queue<T> free, System.Func<T, bool> expired) where T : Component
    {
        for (int index = active.Count - 1; index >= 0; index--)
        {
            T particle = active[index];
            if (particle != null && !expired(particle)) continue;
            active.RemoveAt(index);
            if (particle != null) { particle.gameObject.SetActive(false); free.Enqueue(particle); }
        }
    }

    private void EnsureDefaults()
    {
        if (defaultHit != null) return;
        hitMaterial = CreateMaterial(new Color(1f, .15f, .1f));
        goreMaterial = CreateMaterial(new Color(.75f, .05f, .05f));
        currencyGoreMaterial = CreateMaterial(new Color(1f, .72f, .08f));
        if (currencyGoreMaterial.HasProperty("_EmissionColor"))
        {
            currencyGoreMaterial.EnableKeyword("_EMISSION");
            currencyGoreMaterial.SetColor("_EmissionColor", new Color(1f, .4f, .01f));
        }
        defaultHit = ScriptableObject.CreateInstance<CombatParticleProfile>();
        defaultHit.displayName = "Default Damage Hit"; defaultHit.kind = CombatParticleKind.Mechanical;
        defaultHit.countByDamage = AnimationCurve.Linear(0, 1, 100, 12); defaultHit.maximumCount = 16;
        defaultHit.minimumSize = .04f; defaultHit.maximumSize = .11f; defaultHit.lifetime = .45f;
        defaultHit.baseSpeed = 1.5f; defaultHit.speedPerDamage = .025f; defaultHit.material = hitMaterial;
        defaultGore = ScriptableObject.CreateInstance<CombatParticleProfile>();
        defaultGore.displayName = "Default Death Gore"; defaultGore.kind = CombatParticleKind.Mechanical;
        defaultGore.countByDamage = AnimationCurve.Linear(0, 5, 100, 20); defaultGore.maximumCount = 32;
        defaultGore.minimumSize = .1f; defaultGore.maximumSize = .28f; defaultGore.lifetime = 4f;
        defaultGore.baseSpeed = 3f; defaultGore.speedPerDamage = .07f; defaultGore.upwardSpeed = 2f; defaultGore.material = goreMaterial;
    }

    private static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        Material material = new(shader) { color = color }; return material;
    }

    private Material CurrencyGoreMaterial => Settings.currencyGoreVisualMaterial != null
        ? Settings.currencyGoreVisualMaterial : currencyGoreMaterial;

    private Material ResolveMaterial(CombatParticleProfile profile, Renderer source)
    {
        if (profile.useSourceMaterial && source != null && source.sharedMaterial != null) return source.sharedMaterial;
        if (profile.material != null) return profile.material;
        if (!profileMaterials.TryGetValue(profile, out Material material) || material == null)
        {
            material = CreateMaterial(profile.testColor);
            profileMaterials[profile] = material;
        }
        return material;
    }
}

