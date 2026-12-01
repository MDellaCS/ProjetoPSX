using UnityEngine;

/// <summary>Registra em memoria o estado do jogador ao entrar na area.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
[AddComponentMenu("Projeto PSX/Save/Checkpoint")]
public sealed class GameSaveCheckpoint : MonoBehaviour
{
    [Tooltip("Nome da area exibido no resumo do checkpoint automatico.")]
    [SerializeField, HideInInspector] private string locationName = "Checkpoint";
    [Tooltip("ID do ScenePlayerSpawnPoint usado ao carregar o checkpoint. Vazio usa o spawn padrao da cena.")]
    [SerializeField, HideInInspector] private string spawnId;

    [Tooltip("Ponto onde o jogador reaparece ao morrer depois de entrar nesta area.")]
    [SerializeField] private Transform respawnPoint;

    internal string LocationName => locationName;

    private Collider trigger;
    private PlayerMovement playerMovement;
    private bool playerInside;
    private float nextPlayerLookupTime;
    private float nextCaptureAttemptTime;

    private void Awake()
    {
        trigger = GetComponent<Collider>();
        if (trigger != null) trigger.isTrigger = true;
    }

    private void Update()
    {
        if (playerMovement == null && Time.unscaledTime >= nextPlayerLookupTime)
        {
            nextPlayerLookupTime = Time.unscaledTime + .5f;
            playerMovement = FindAnyObjectByType<PlayerMovement>();
        }

        bool insideNow = PlayerAreaOverlap.ContainsPlayer(trigger, playerMovement);
        if (!insideNow)
        {
            playerInside = false;
            return;
        }

        if (!playerInside)
        {
            playerInside = true;
            nextCaptureAttemptTime = 0f;
            Debug.Log($"[Checkpoint] Jogador entrou em {name}.", this);
            if (respawnPoint == null)
                Debug.LogWarning("Checkpoint sem ponto de respawn configurado.", this);
        }

        if (respawnPoint == null || GameSaveService.IsCurrentCheckpoint(this) ||
            Time.unscaledTime < nextCaptureAttemptTime)
            return;

        // A entrada pode ocorrer durante a transicao; tente novamente quando terminar.
        nextCaptureAttemptTime = Time.unscaledTime + .5f;
        if (GameSaveService.SetSessionCheckpoint(playerMovement.gameObject, this, respawnPoint))
            Debug.Log($"[Checkpoint] {name} agora e o checkpoint atual.", this);
    }

    private void OnDrawGizmos()
    {
        if (Application.isPlaying && !DebugGizmoSettings.Enabled(DebugGizmoGroup.WorldCheckpoints)) return;
        Collider collider = trigger != null ? trigger : GetComponent<Collider>();
        if (collider == null) return;
        Color color = Application.isPlaying && GameSaveService.IsCurrentCheckpoint(this)
            ? new Color(.15f, 1f, .25f) : new Color(1f, .4f, 0f);
        InteractionGizmos.DrawCollider(collider,
            new Color(color.r, color.g, color.b, .2f),
            new Color(color.r, color.g, color.b, .95f));
#if UNITY_EDITOR
        if (collider is BoxCollider box && box.enabled)
            VolumeGizmoText.DrawBox(box.transform.localToWorldMatrix, box.center, box.size, "CHECKPOINT", color);
#endif
    }
}
