using UnityEngine;

/// <summary>
/// Controla apenas o bloqueio fisico e visual de uma passagem.
/// </summary>
public class EncounterBarrier : MonoBehaviour
{
    [Header("Barrier Parts")]
    [Tooltip("Objetos que exibem a barreira e possuem seu collider no mesmo GameObject.")]
    [SerializeField] private GameObject[] barrierObjects;

    [Header("Initial State")]
    [SerializeField] private bool startsLocked;

    public bool IsLocked { get; private set; }

    private void Awake()
    {
        SetLocked(startsLocked);
    }

    public void Lock()
    {
        SetLocked(true);
    }

    public void Unlock()
    {
        SetLocked(false);
    }

    private void SetLocked(bool locked)
    {
        IsLocked = locked;

        if (barrierObjects == null)
            return;

        foreach (GameObject barrierObject in barrierObjects)
        {
            if (barrierObject == null)
                continue;

            Collider blockingCollider = barrierObject.GetComponent<Collider>();
            if (blockingCollider != null)
                blockingCollider.enabled = locked;

            barrierObject.SetActive(locked);
        }
    }
}
