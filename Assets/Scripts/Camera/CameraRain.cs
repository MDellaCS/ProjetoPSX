using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

/// <summary>Emite chuva em espaco mundial num volume ao redor da camera de jogo.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraRain : MonoBehaviour
{
    private static int revision;
    private ParticleSystem particles;
    private ParticleSystemRenderer particleRenderer;
    private RainProfile profile;
    private RainProfile configured;
    private int configuredRevision = -1;
    private float rate;
    private float rateVelocity;
    private float emissionCarry;
    private MaterialPropertyBlock properties;
    private static readonly int SafeRadiusId = Shader.PropertyToID("_RainSafeRadius");
    private static readonly int SafeFadeId = Shader.PropertyToID("_RainSafeFade");
    private static readonly int LightInfluenceId = Shader.PropertyToID("_RainLightInfluence");
    private static readonly int MaxLightsId = Shader.PropertyToID("_RainMaxLights");
    private Vector3 previousPosition;
    private bool hasPosition;
    private Material material;
    private Camera rainCamera;
    private readonly Plane[] viewPlanes = new Plane[6];
    private readonly Dictionary<Vector3Int, SkyExposure> skyCache = new();
    private int remainingSkyChecks;
    private bool isSecondary;
    private CameraRain secondary;
    private readonly Vector3[] velocitySamples = new Vector3[512];

    private struct SkyExposure
    {
        public bool open;
        public float expiresAt;
    }

    public static void ProfileChanged() => revision++;

    public void Initialize()
    {
        rainCamera = GetComponentInParent<Camera>();
        if (particles != null)
        {
            particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            properties ??= new MaterialPropertyBlock();
            if (secondary != null) secondary.enabled = true;
            return;
        }
        material = Resources.Load<Material>("Weather/Rain");
        if (material == null)
        {
            Debug.LogWarning("CameraRain: material Resources/Weather/Rain nao encontrado.", this);
            enabled = false;
            return;
        }
        var root = new GameObject("Rain Particles");
        root.transform.SetParent(transform, false);
        particles = root.AddComponent<ParticleSystem>();
        particleRenderer = root.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = material;
        particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        particleRenderer.cameraVelocityScale = 0f;
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
        particleRenderer.lightProbeUsage = LightProbeUsage.Off;
        particleRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var shape = particles.shape;
        shape.enabled = false;
        var emission = particles.emission;
        emission.enabled = false;
        properties = new MaterialPropertyBlock();
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (!isSecondary)
        {
            var layer = new GameObject("Secondary Rain Layer");
            layer.transform.SetParent(transform, false);
            secondary = layer.AddComponent<CameraRain>();
            secondary.isSecondary = true;
            secondary.Initialize();
        }
    }

    private void LateUpdate()
    {
        if (particles == null) return;
        RetroEnvironmentProfile environment = RetroLightSystem.ActiveEnvironment;
        RainProfile primary = environment != null ? environment.rainProfile : null;
        RainProfile next = isSecondary
            ? primary != null && primary.enabled ? primary.secondaryProfile : null
            : primary;
        if (next != profile)
        {
            profile = next;
            if (profile != null) Configure(profile);
        }
        if (profile != null && (configured != profile || configuredRevision != revision)) Configure(profile);
        float desiredRate = profile != null && profile.enabled ? Mathf.Max(0f, profile.emissionRate) : 0f;
        float duration = profile != null ? Mathf.Max(0f, profile.transitionTime) : configured != null ? Mathf.Max(0f, configured.transitionTime) : 0f;
        rate = duration <= 0f ? desiredRate : Mathf.SmoothDamp(rate, desiredRate, ref rateVelocity, duration, Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(rate - desiredRate) < .01f) rate = desiredRate;
        RainProfile active = profile != null ? profile : configured;
        if (active == null) return;
        Vector3 cameraPosition = transform.position;
        Vector3 delta = hasPosition ? cameraPosition - previousPosition : Vector3.zero;
        Vector3 lead = Vector3.ClampMagnitude(delta / Mathf.Max(Time.unscaledDeltaTime, .001f) * .1f, Mathf.Max(0f, active.movementLead));
        Vector3 center = cameraPosition + Vector3.up * active.heightOffset + lead;
        particles.transform.SetPositionAndRotation(center, Quaternion.identity);
        if (hasPosition && delta.sqrMagnitude > active.volumeSize.sqrMagnitude)
            particles.Clear(true);
        previousPosition = cameraPosition;
        hasPosition = true;
        bool useUnscaledTime = GamePauseController.IsPaused || PauseMenuHUD.IsMainMenuOpen;
        var main = particles.main;
        if (main.useUnscaledTime != useUnscaledTime)
            main.useUnscaledTime = useUnscaledTime;
        if (rate > .01f && !particles.isPlaying) particles.Play();
        else if (rate <= .01f && desiredRate == 0f && particles.isPlaying)
            particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (rate > .01f && particles.isPlaying)
        {
            if (active.onlyVisibleEmission && rainCamera != null)
                GeometryUtility.CalculateFrustumPlanes(rainCamera, viewPlanes);
            remainingSkyChecks = Mathf.Max(1, active.skyChecksPerFrame);
            EmitDrops(active, center, useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }
    }

    private void Configure(RainProfile value)
    {
        if (particleRenderer == null)
            particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        properties ??= new MaterialPropertyBlock();
        configured = value;
        configuredRevision = revision;
        skyCache.Clear();
        for (int i = 0; i < velocitySamples.Length; i++)
        {
            float inclination = Random.Range(value.angleRange.x, value.angleRange.y) * Mathf.Deg2Rad;
            float azimuth = Random.Range(value.directionRange.x, value.directionRange.y) * Mathf.Deg2Rad;
            float speed = Random.Range(value.speed.x, value.speed.y);
            velocitySamples[i] = new Vector3(Mathf.Sin(inclination) * Mathf.Sin(azimuth),
                -Mathf.Cos(inclination), Mathf.Sin(inclination) * Mathf.Cos(azimuth)) * speed;
        }
        var noise = particles.noise;
        noise.enabled = value.windTurbulence > 0f;
        noise.strength = Mathf.Max(0f, value.windTurbulence);
        noise.frequency = Mathf.Max(.01f, value.windFrequency);
        noise.scrollSpeed = Mathf.Max(0f, value.windScrollSpeed);
        noise.quality = ParticleSystemNoiseQuality.Low;
        var main = particles.main;
        main.maxParticles = Mathf.Clamp(value.maxParticles, 1, 10000);
        main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(.01f, value.lifetime.x), Mathf.Max(value.lifetime.x, value.lifetime.y));
        main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(.001f, value.dropWidth.x), Mathf.Max(value.dropWidth.x, value.dropWidth.y));
        Color color = value.color;
        float baseOpacity = Mathf.Clamp01(color.a) * (1f - Mathf.Clamp01(value.transparency));
        color.a = 1f;
        main.startColor = color;
        particleRenderer.GetPropertyBlock(properties);
        properties.SetFloat(SafeRadiusId, Mathf.Max(0f, value.cameraSafeRadius));
        properties.SetFloat(SafeFadeId, Mathf.Max(0f, value.cameraSafeFade));
        properties.SetVector(LightInfluenceId, new Vector4(Mathf.Clamp01(value.lightOpacity), Mathf.Clamp01(value.lightColorInfluence), baseOpacity, Mathf.Max(0f, value.lightGlowIntensity)));
        properties.SetFloat(MaxLightsId, Mathf.Clamp(value.maxRainLights, 0, RetroLightSystem.MaxLights));
        particleRenderer.SetPropertyBlock(properties);
        particleRenderer.lengthScale = Mathf.Max(.01f, value.lengthScale);
        particleRenderer.velocityScale = 0f;
        particleRenderer.freeformStretching = value.freeformStretching;
        var collision = particles.collision;
        collision.enabled = value.requireSkyExposure;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.collidesWith = value.shelterLayers;
        collision.quality = value.collisionQuality;
        collision.radiusScale = 1f;
        collision.lifetimeLoss = Mathf.Clamp01(value.collisionLifetimeLoss);
    }

    private void EmitDrops(RainProfile value, Vector3 center, float deltaTime)
    {
        emissionCarry += rate * Mathf.Max(0f, deltaTime);
        int count = Mathf.Min(Mathf.FloorToInt(emissionCarry), Mathf.Max(0, particles.main.maxParticles - particles.particleCount));
        emissionCarry -= Mathf.Floor(emissionCarry);
        Vector3 half = new Vector3(Mathf.Max(.1f, value.volumeSize.x), Mathf.Max(.1f, value.volumeSize.y), Mathf.Max(.1f, value.volumeSize.z)) * .5f;
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            emit.position = center + new Vector3(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y), Random.Range(-half.z, half.z));
            if (value.maxEmissionDistance > 0f && (emit.position - transform.position).sqrMagnitude > value.maxEmissionDistance * value.maxEmissionDistance)
                continue;
            if (value.onlyVisibleEmission && rainCamera != null &&
                !GeometryUtility.TestPlanesAABB(viewPlanes, new Bounds(emit.position,
                    Vector3.one * (Mathf.Max(0f, value.visibilityMargin) * 2f))))
                continue;
            if (value.requireSkyExposure && !HasSkyExposure(value, emit.position))
                continue;
            emit.velocity = velocitySamples[Random.Range(0, velocitySamples.Length)];
            particles.Emit(emit, 1);
        }
    }

    private bool HasSkyExposure(RainProfile value, Vector3 position)
    {
        float cellSize = Mathf.Max(.25f, value.skyCellSize);
        Vector3Int cell = Vector3Int.FloorToInt(position / cellSize);
        float now = Time.unscaledTime;
        if (skyCache.TryGetValue(cell, out SkyExposure cached) && now < cached.expiresAt)
            return cached.open;
        if (remainingSkyChecks <= 0)
            return false;
        remainingSkyChecks--;
        if (skyCache.Count >= 2048)
            skyCache.Clear();

        float distance = Mathf.Max(.1f, value.skyCheckDistance);
        float radius = Mathf.Max(0f, value.skyOpeningRadius);
        Vector3 origin = (new Vector3(cell.x, cell.y, cell.z) + Vector3.one * .5f) * cellSize;
        if (radius <= .0001f)
        {
            bool openDirectly = !Physics.Raycast(origin, Vector3.up, distance,
                value.shelterLayers, QueryTriggerInteraction.Ignore);
            bool result = openDirectly || Mathf.Clamp01(value.minimumSkyOpenness) <= 0f;
            skyCache[cell] = new SkyExposure { open = result, expiresAt = now + Mathf.Max(.05f, value.skyCacheDuration) };
            return result;
        }
        int openCount = 0;
        for (int i = 0; i < 5; i++)
        {
            Vector3 offset = i == 1 ? Vector3.right * radius :
                i == 2 ? Vector3.left * radius :
                i == 3 ? Vector3.forward * radius :
                i == 4 ? Vector3.back * radius : Vector3.zero;
            Vector3 ray = Vector3.up * distance + offset;
            if (!Physics.Raycast(origin, ray.normalized, ray.magnitude,
                    value.shelterLayers, QueryTriggerInteraction.Ignore))
                openCount++;
        }
        bool open = openCount / 5f >= Mathf.Clamp01(value.minimumSkyOpenness);
        skyCache[cell] = new SkyExposure { open = open,
            expiresAt = now + Mathf.Max(.05f, value.skyCacheDuration) };
        return open;
    }

    private void OnEnable()
    {
        if (secondary != null) secondary.enabled = true;
    }

    private void OnDisable()
    {
        if (secondary != null) secondary.enabled = false;
        if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        rate = rateVelocity = emissionCarry = 0f;
        hasPosition = false;
        skyCache.Clear();
    }
}

