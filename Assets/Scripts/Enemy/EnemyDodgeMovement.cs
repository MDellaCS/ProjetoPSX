using UnityEngine;

/// <summary>Contrato de movimento acionado pelo sistema comum de esquiva.</summary>
public interface IEnemyDodgeMovement
{
    void Begin(EnemyBase enemy, EnemyMovement movement, Transform target, float attackReach);
    Vector3 Tick(out bool finished);
    void End(bool interrupted);
}

/// <summary>Componente opcional para substituir o salto padrao de EnemyDodge.</summary>
public abstract class EnemyDodgeMovement : MonoBehaviour, IEnemyDodgeMovement
{
    /// <summary>Valida e prepara o movimento antes de confirmar a esquiva.</summary>
    public virtual bool CanBegin(EnemyBase enemy, EnemyMovement movement, Transform target, float attackReach) => true;
    public abstract void Begin(EnemyBase enemy, EnemyMovement movement, Transform target, float attackReach);
    public abstract Vector3 Tick(out bool finished);
    public abstract void End(bool interrupted);
}
