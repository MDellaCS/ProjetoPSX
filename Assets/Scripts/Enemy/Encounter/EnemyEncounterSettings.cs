using UnityEngine;

/// <summary>Valores globais compartilhados por todos os encontros de inimigos.</summary>
[CreateAssetMenu(menuName = "Projeto PSX/Systems/EnemyEncounter", fileName = "EnemyEncounterSettings")]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class EnemyEncounterSettings : ScriptableObject
{
    private const string ResourcePath = "Systems/Enemy/EnemyEncounterSettings";
    private static EnemyEncounterSettings instance;

    [Tooltip("Tempo em segundos entre a derrota do ultimo inimigo e a conclusao do encontro. As barreiras permanecem fechadas nesse intervalo.")]
    [Min(0f)] [SerializeField] private float completionDelayAfterLastEnemyDeath = 2f;
    [Tooltip("Ativa a camera lenta padrao (GameSlowMotionSettings) ao derrotar o ultimo inimigo.")]
    [SerializeField] private bool slowMotionOnLastDefeat = true;
    [Tooltip("Segundos ignorando ataques apos a derrota final, para um toque antigo nao virar ataque sem querer.")]
    [Min(0f)] [SerializeField] private float ignoreAttackDuration = .1f;

    /// <summary>Asset em Resources; sem ele, usa os valores padrao do codigo.</summary>
    public static EnemyEncounterSettings Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<EnemyEncounterSettings>(ResourcePath);
                if (instance == null)
                {
                    instance = CreateInstance<EnemyEncounterSettings>();
                    instance.hideFlags = HideFlags.HideAndDontSave;
                }
            }
            return instance;
        }
    }

    public float CompletionDelay => Mathf.Max(0f, completionDelayAfterLastEnemyDeath);
    public bool SlowMotionOnLastDefeat => slowMotionOnLastDefeat;
    public float IgnoreAttackDuration => Mathf.Max(0f, ignoreAttackDuration);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;
}
