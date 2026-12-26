using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orquestra as ondas de inimigos, o player e as barreiras de uma arena.
/// O Collider deste objeto e a area que inicia o encontro quando o player entra.
/// As ondas sao os filhos diretos com EnemyEncounterWave, na ordem da Hierarchy.
/// </summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class EnemyEncounter : MonoBehaviour
{
    public enum EncounterState { Inactive, Active, Completed }

    private static readonly HashSet<EnemyEncounter> active = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveEncounters() => active.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RebuildActiveEncounters()
    {
        foreach (EnemyEncounter encounter in UnityEngine.Object.FindObjectsByType<
            EnemyEncounter>(FindObjectsInactive.Exclude))
            active.Add(encounter);
    }

    private const string BarriersChildName = "Barriers";

    [Header("Arena")]
    [Tooltip("Player do encontro. Se vazio, usa a tag Player.")]
    [SerializeField] private Transform player;

    /// <summary>Disparado quando a conclusao comeca por causa da derrota do ultimo inimigo.</summary>
    public event Action LastEnemyDefeated;

    private readonly List<EnemyEncounterWave> waves = new();
    private readonly List<EncounterBarrier> barriers = new();
    private EncounterState state;
    private int nextWaveIndex;
    private float nextWaveTimer;
    private bool nextWaveScheduled;
    private bool completionPending;
    private float completionDelayRemaining;
    private float nextPlayerLookupTime;
    private Collider activationArea;

    public EncounterState CurrentState => state;
    public int WaveCount => waves.Count;
    public Transform Player => player;
    public int LivingEnemyCount
    {
        get
        {
            int count = 0;
            foreach (EnemyEncounterWave wave in waves)
                if (wave.Started) count += wave.LivingCount;
            return count;
        }
    }
    private static EnemyEncounterSettings Settings => EnemyEncounterSettings.Instance;

    public static bool IsPlayerInActiveEncounter(Transform target)
    {
        if (target == null) return false;
        foreach (EnemyEncounter encounter in active)
            if (encounter != null && encounter.state == EncounterState.Active &&
                encounter.player == target) return true;
        return false;
    }

    private void Reset()
    {
        if (TryGetComponent(out Collider area))
            area.isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out activationArea))
            Debug.LogWarning("EnemyEncounter sem Collider: o player nao consegue inicia-lo.", this);
        else
            ConfigureTriggerBody();
        for (int i = 0; i < transform.childCount; i++)
        {
            if (!transform.GetChild(i).TryGetComponent(out EnemyEncounterWave wave)) continue;
            waves.Add(wave);
            wave.Prepare();
        }
        CollectBarriers();
    }

    // As barreiras sao os filhos diretos de "Barriers", na ordem da Hierarchy.
    private void CollectBarriers()
    {
        Transform barrierRoot = transform.Find(BarriersChildName);
        if (barrierRoot == null) return;
        for (int i = 0; i < barrierRoot.childCount; i++)
            if (barrierRoot.GetChild(i).TryGetComponent(out EncounterBarrier barrier))
                barriers.Add(barrier);
    }

    // O collider do player e um trigger sem Rigidbody: o corpo cinematico fica aqui
    // para a Unity enviar OnTriggerEnter.
    private void ConfigureTriggerBody()
    {
        activationArea.isTrigger = true;
        if (!TryGetComponent(out Rigidbody body))
            body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeAll;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || state != EncounterState.Inactive || activationArea == null) return;
        PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
        // As barreiras filhas tambem usam este Rigidbody: so vale o contato com a area.
        if (movement != null && activationArea.bounds.Intersects(other.bounds))
            TryStartEncounter(movement.transform);
    }

    private void OnEnable()
    {
        active.Add(this);
        EnemyBase.EnemyDied += OnEnemyDied;
    }

    internal void RefreshEnemyDeathSubscription()
    {
        EnemyBase.EnemyDied -= OnEnemyDied;
        if (isActiveAndEnabled)
            EnemyBase.EnemyDied += OnEnemyDied;
    }

    private void OnDisable()
    {
        active.Remove(this);
        EnemyBase.EnemyDied -= OnEnemyDied;
    }

    private void Start() => ResolvePlayer();

    private void Update()
    {
        if (state != EncounterState.Active || GamePauseController.IsPaused) return;
        ResolvePlayer();
        foreach (EnemyEncounterWave wave in waves)
            wave.Tick(Time.deltaTime, player);

        if (nextWaveScheduled)
        {
            nextWaveTimer -= Time.deltaTime;
            if (nextWaveTimer <= 0f) StartNextWave();
        }
        if (completionPending)
            completionDelayRemaining -= Time.unscaledDeltaTime;
        ScheduleNextWave();
        TryComplete();
    }

    public void TryStartEncounter(Transform enteringPlayer)
    {
        if (state != EncounterState.Inactive) return;
        if (enteringPlayer != null) player = enteringPlayer;
        ResolvePlayer();
        state = EncounterState.Active;
        SetBarriersLocked(true);
        ScheduleNextWave();
        TryComplete();
    }

    private void OnEnemyDied(EnemyBase enemy)
    {
        if (state != EncounterState.Active || enemy == null) return;

        bool owned = false;
        foreach (EnemyEncounterWave wave in waves)
        {
            if (!wave.Owns(enemy)) continue;
            wave.NotifyEnemyDied(enemy);
            owned = true;
        }
        if (!owned) return;

        ScheduleNextWave();
        TryComplete(true);
    }

    private void ScheduleNextWave()
    {
        if (nextWaveScheduled || nextWaveIndex >= waves.Count) return;
        EnemyEncounterWave next = waves[nextWaveIndex];
        if (nextWaveIndex > 0 && next.SpawnMode != EncounterSpawnMode.Overlap &&
            !AllStartedWavesComplete()) return;
        if (nextWaveIndex > 0 && next.SpawnMode == EncounterSpawnMode.Overlap &&
            HasUnfinishedSustainWave()) return;

        nextWaveTimer = next.StartDelay;
        nextWaveScheduled = true;
        if (nextWaveTimer <= 0f) StartNextWave();
    }

    private void StartNextWave()
    {
        nextWaveScheduled = false;
        if (nextWaveIndex >= waves.Count) return;
        waves[nextWaveIndex++].Begin(player);
        ScheduleNextWave();
        TryComplete();
    }

    private bool AllStartedWavesComplete()
    {
        for (int i = 0; i < nextWaveIndex; i++)
            if (!waves[i].IsComplete) return false;
        return true;
    }

    private bool HasUnfinishedSustainWave()
    {
        for (int i = 0; i < nextWaveIndex; i++)
            if (waves[i].SpawnMode == EncounterSpawnMode.Sustain && !waves[i].IsComplete)
                return true;
        return false;
    }

    private void TryComplete(bool completedByEnemyDeath = false)
    {
        if (state != EncounterState.Active || nextWaveScheduled ||
            nextWaveIndex < waves.Count || !AllStartedWavesComplete()) return;

        if (!completionPending)
        {
            completionPending = true;
            completionDelayRemaining = Settings.CompletionDelay;
            if (completedByEnemyDeath)
                LastEnemyDefeated?.Invoke();
        }

        if (completionDelayRemaining > 0f || GameTimeScaleEffects.IsCompletionSlowMotionActive)
            return;

        state = EncounterState.Completed;
        SetBarriersLocked(false);
    }

    private void OnDrawGizmos()
    {
        if (Application.isPlaying && !DebugGizmoSettings.Enabled(DebugGizmoGroup.EncounterTriggers))
            return;
        if (!TryGetComponent(out Collider area))
            return;

        Gizmos.color = state switch
        {
            EncounterState.Active => Color.red,
            EncounterState.Completed => Color.green,
            _ => Color.cyan
        };
        Gizmos.matrix = transform.localToWorldMatrix;
        switch (area)
        {
            case BoxCollider box:
                Gizmos.DrawWireCube(box.center, box.size);
                break;
            case SphereCollider sphere:
                Gizmos.DrawWireSphere(sphere.center, sphere.radius);
                break;
            default:
                Gizmos.matrix = Matrix4x4.identity;
                Gizmos.DrawWireCube(area.bounds.center, area.bounds.size);
                break;
        }
        Gizmos.matrix = Matrix4x4.identity;
    }

    private void SetBarriersLocked(bool locked)
    {
        foreach (EncounterBarrier barrier in barriers)
        {
            if (barrier == null) continue;
            if (locked) barrier.Lock();
            else barrier.Unlock();
        }
    }

    private void ResolvePlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return;
        player = null;
        if (Time.unscaledTime < nextPlayerLookupTime)
            return;
        nextPlayerLookupTime = Time.unscaledTime + .5f;
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        if (found != null) player = found.transform;
    }
}
