using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Uma onda do encontro. Deve ser filha direta do EnemyEncounter, e os inimigos
/// posicionados como filhos diretos dela formam o elenco, na ordem da Hierarchy.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyEncounterWave : MonoBehaviour
{
    [Tooltip("Sequential aguarda a derrota das ondas anteriores. Overlap comeca apos o atraso mesmo com inimigos vivos. Sustain mantem um limite de inimigos vivos e repoe os mortos.")]
    [SerializeField] private EncounterSpawnMode spawnMode;
    [Tooltip("Atraso antes de iniciar esta onda. Em Sustain, tambem e o atraso apos uma morte antes de repor.")]
    [Min(0f)] [SerializeField] private float startDelay;
    [Tooltip("Intervalo entre o surgimento de cada inimigo da onda. Zero faz todos surgirem de uma vez.")]
    [ShowIf("spawnMode=Sequential", "spawnMode=Overlap")]
    [Min(0f)] [SerializeField] private float delayBetweenSpawns;
    [Tooltip("Teto de inimigos vivos desta onda quando o modo e Sustain.")]
    [ShowIf("spawnMode=Sustain")]
    [Min(1)] [SerializeField] private int maxAlive = 4;

    private readonly List<EnemyBase> enemies = new();
    private int nextEnemyIndex;
    private float spawnTimer;

    internal bool Started { get; private set; }
    internal EncounterSpawnMode SpawnMode => spawnMode;
    internal float StartDelay => Mathf.Max(0f, startDelay);
    private bool HasPendingEnemies => nextEnemyIndex < enemies.Count;
    internal bool IsComplete => Started && !HasPendingEnemies && LivingCount == 0;

    internal int LivingCount
    {
        get
        {
            int count = 0;
            foreach (EnemyBase enemy in enemies)
                if (IsAlive(enemy)) count++;
            return count;
        }
    }

    internal bool Owns(EnemyBase enemy) => enemy != null && enemies.Contains(enemy);

    /// <summary>Registra os inimigos filhos e os deixa escondidos ate a onda comecar.</summary>
    internal void Prepare()
    {
        enemies.Clear();
        nextEnemyIndex = 0;
        Started = false;
        for (int i = 0; i < transform.childCount; i++)
        {
            if (!transform.GetChild(i).TryGetComponent(out EnemyBase enemy)) continue;
            enemies.Add(enemy);
            enemy.SetWaitingForEncounter();
            enemy.gameObject.SetActive(false);
        }
    }

    internal void Begin(Transform player)
    {
        Started = true;
        spawnTimer = 0f;
        Tick(0f, player);
    }

    internal void Tick(float deltaTime, Transform player)
    {
        if (!Started) return;

        foreach (EnemyBase enemy in enemies)
            if (IsAlive(enemy) && !enemy.IsSpawning && player != null)
                enemy.SetEncounterEngaged(player);

        spawnTimer = Mathf.Max(0f, spawnTimer - deltaTime);
        if (spawnTimer > 0f || !HasPendingEnemies) return;

        // Sustain respeita o teto de vivos; os demais modos ativam todos respeitando o intervalo.
        bool sustain = spawnMode == EncounterSpawnMode.Sustain;
        int available = sustain ? Mathf.Max(0, Mathf.Max(1, maxAlive) - LivingCount) : int.MaxValue;
        while (available-- > 0 && HasPendingEnemies)
        {
            ActivateNext(player);
            if (!sustain && delayBetweenSpawns > 0f)
            {
                spawnTimer = delayBetweenSpawns;
                break;
            }
        }
    }

    internal void NotifyEnemyDied(EnemyBase enemy)
    {
        if (spawnMode == EncounterSpawnMode.Sustain && HasPendingEnemies && enemies.Contains(enemy))
            spawnTimer = Mathf.Max(spawnTimer, StartDelay);
    }

    private void ActivateNext(Transform player)
    {
        EnemyBase enemy = enemies[nextEnemyIndex++];
        if (enemy == null || enemy.IsDead) return;

        // Sai da hierarquia do encontro para os colliders nao entrarem no Rigidbody dele.
        enemy.transform.SetParent(null, true);
        enemy.gameObject.SetActive(true);
        // O alvo entra na lista de combate para receber selecao durante a apresentacao,
        // mas EnemyBase bloqueia a IA enquanto IsSpawning estiver ativo.
        if (player != null)
            enemy.SetEncounterEngaged(player);
        enemy.GetComponent<EnemySpawnPresentation>()?.PlayEncounterSpawn();
    }

    private static bool IsAlive(EnemyBase enemy) =>
        enemy != null && enemy.gameObject.activeInHierarchy && !enemy.IsDead;

    private void OnDrawGizmos()
    {
        if (Application.isPlaying && !DebugGizmoSettings.Enabled(DebugGizmoGroup.EncounterSpawnAreas))
            return;

        // Marca os inimigos que ainda nao surgiram (no Play Mode eles ficam escondidos).
        Gizmos.color = new Color(.2f, .9f, 1f, .8f);
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child.TryGetComponent(out EnemyBase _))
                Gizmos.DrawWireSphere(child.position, .5f);
        }
    }
}