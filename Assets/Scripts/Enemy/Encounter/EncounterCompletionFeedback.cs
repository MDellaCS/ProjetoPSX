using UnityEngine;

/// <summary>Game feel da conclusao: camera lenta e limpeza de inputs. Opcional no prefab de encontro.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyEncounter))]
public sealed class EncounterCompletionFeedback : MonoBehaviour
{
    private const float FirstBufferClearDelay = .05f;
    private const float SecondBufferClearDelay = .1f;

    private EnemyEncounter encounter;
    private bool clearScheduled;
    private bool firstClearDone;
    private bool secondClearDone;
    private float firstClearAt;
    private float secondClearAt;

    private void Awake() => encounter = GetComponent<EnemyEncounter>();

    private void OnEnable() => encounter.LastEnemyDefeated += HandleLastEnemyDefeated;

    private void OnDisable() => encounter.LastEnemyDefeated -= HandleLastEnemyDefeated;

    private void HandleLastEnemyDefeated()
    {
        EnemyEncounterSettings settings = EnemyEncounterSettings.Instance;
        if (settings.SlowMotionOnLastDefeat)
            GameTimeScaleEffects.PlayDefaultSlowMotion();

        Transform target = encounter.Player;
        if (target != null && target.TryGetComponent(out PlayerInputBuffer inputBuffer))
        {
            inputBuffer.ClearBufferedInputs(ignoreNextFrame: true);
            inputBuffer.IgnoreAttackInputsFor(settings.IgnoreAttackDuration);
        }

        float now = Time.unscaledTime;
        firstClearAt = now + FirstBufferClearDelay;
        secondClearAt = now + SecondBufferClearDelay;
        firstClearDone = false;
        secondClearDone = false;
        clearScheduled = true;
    }

    private void Update()
    {
        if (!clearScheduled) return;

        Transform target = encounter.Player;
        if (target == null || !target.TryGetComponent(out PlayerInputBuffer inputBuffer))
        {
            clearScheduled = false;
            return;
        }

        if (!firstClearDone && Time.unscaledTime >= firstClearAt)
        {
            inputBuffer.ClearBufferedInputs();
            firstClearDone = true;
        }

        if (!secondClearDone && Time.unscaledTime >= secondClearAt)
        {
            inputBuffer.ClearBufferedInputs();
            secondClearDone = true;
            clearScheduled = false;
        }
    }
}
